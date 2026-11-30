using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class MagistrateRigPreview
    {
        [MenuItem("Mumi/Preview Magistrate Animations")]
        public static void Render()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SampleMultiplayer/Prefabs/StoryCharacters/Magistrate_Incognito.prefab");
            var model = Object.Instantiate(prefab);
            model.transform.position = new Vector3(30, 0, 0);
            model.GetComponent<Animator>().enabled = false;
            var cameraObject = new GameObject("Rig validation camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 40; camera.nearClipPlane = .05f;
            cameraObject.transform.position = new Vector3(30, 1.25f, 3.3f);
            cameraObject.transform.LookAt(new Vector3(30, .98f, 0));
            var target = new RenderTexture(500, 650, 24);
            var previous = RenderTexture.active;
            var sheet = new Texture2D(1500, 1950, TextureFormat.RGB24, false);
            var copies = new List<GameObject>();
            var frames = new[] { .125f, .375f, .625f };
            var clips = new[] { "Male_Idle", "Male_Walk", "Male_Run" };
            try
            {
                camera.targetTexture = target;
                for (int col = 0; col < 3; col++)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/CustomPackage/Animations/" + clips[col] + ".anim");
                    for (int row = 0; row < 3; row++)
                    {
                        clip.SampleAnimation(model, clip.length * frames[row]);
                        var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                        foreach (var skin in skins)
                        {
                            var mesh = new Mesh(); skin.BakeMesh(mesh);
                            foreach (var vertex in mesh.vertices)
                                if (float.IsNaN(vertex.x) || float.IsInfinity(vertex.y) || vertex.magnitude > 5)
                                    throw new System.InvalidOperationException("Invalid deformation: " + skin.name);
                            var copy = new GameObject("Baked animation preview");
                            copy.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                            copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                            copy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                            copies.Add(copy); skin.enabled = false;
                        }
                        camera.Render(); RenderTexture.active = target;
                        var frame = new Texture2D(500, 650, TextureFormat.RGB24, false);
                        frame.ReadPixels(new Rect(0, 0, 500, 650), 0, 0); frame.Apply();
                        sheet.SetPixels(col*500, (2-row)*650, 500, 650, frame.GetPixels());
                        Object.DestroyImmediate(frame);
                        Clear(copies);
                        foreach (var skin in skins) skin.enabled = true;
                    }
                }
                sheet.Apply(); Directory.CreateDirectory("Artifacts");
                File.WriteAllBytes("Artifacts/Magistrate_Rig_AnimationReview.png", sheet.EncodeToPNG());
                Debug.Log("Magistrate animation review: idle/walk/run, 9 valid sampled poses. Saved Artifacts/Magistrate_Rig_AnimationReview.png");
            }
            finally
            {
                Clear(copies); camera.targetTexture = null; RenderTexture.active = previous;
                target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(sheet);
                Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(model);
            }
        }

        private static void Clear(List<GameObject> copies)
        {
            foreach (var copy in copies)
            { Object.DestroyImmediate(copy.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(copy); }
            copies.Clear();
        }
    }
}
