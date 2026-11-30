using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    // Scene character authoring. The magistrate uses the playable skeleton; the gisaeng is a static draft.
    public static class StoryCharacterSetup
    {
        private const string Folder = "Assets/SampleMultiplayer/Prefabs/StoryCharacters";
        private const string Wear = "Assets/Joseon_Royal_Wear/Meshes/";

        [MenuItem("Mumi/Create Story Characters")]
        public static void Create()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Exit Play mode first.");
            if (GameObject.Find("Story Characters") != null)
                throw new System.InvalidOperationException("Story Characters already exist. Edit the placed prefabs directly.");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/SampleMultiplayer/Prefabs", "StoryCharacters");
            var group = new GameObject("Story Characters");
            Undo.RegisterCreatedObjectUndo(group, "Place story characters");

            var magistrate = MagistrateRigging.CreateModel(false);
            SaveAndPlace(magistrate, "Magistrate_Incognito", group.transform, new Vector3(8.2f, .02f, -1.1f), 25f);

            var gisaeng = Body("Gisaeng", "Assets/CustomPackage/Characters/SM_Peddler_Female_2 1.fbx", true);
            Clothing(gisaeng, "Female/SM_jeogori01b.fbx", "Ivory Jeogori", new Vector3(0, -.055f, 0), new Color(.88f, .75f, .59f), true);
            Clothing(gisaeng, "Female/SM_skirt.fbx", "Plum Chima", Vector3.zero, new Color(.35f, .075f, .15f));
            Clothing(gisaeng, "Female/SM_Jjokmeori.fbx", "Dressed Hair", new Vector3(0, -.09f, 0), new Color(.045f, .025f, .025f));
            Clothing(gisaeng, "Female/SM_Norigae.fbx", "Norigae", new Vector3(0, -.04f, -.015f), new Color(.72f, .48f, .16f));
            SaveAndPlace(gisaeng, "Gisaeng", group.transform, new Vector3(14.8f, .02f, -1.4f), -30f);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(group.scene);
            EditorSceneManager.SaveScene(group.scene);
            Selection.activeGameObject = group;
        }

        private static GameObject Body(string name, string path, bool female)
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var root = new GameObject(name);
            try
            {
                foreach (var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skin.bones.Length != 53) continue;
                    var baked = new Mesh { name = female ? "Gisaeng_Body" : "Magistrate_Body" };
                    skin.BakeMesh(baked);
                    var verts = baked.vertices;
                    var weights = skin.sharedMesh.boneWeights;
                    var materials = skin.sharedMaterials;
                    for (int sub = 0; sub < baked.subMeshCount; sub++)
                    {
                        bool keep = female
                            ? sub == 0 || sub == 1 || sub == 3 || sub == 5 || sub == 10 || sub == 11 || sub == 12
                            : sub == 1 || (sub >= 2 && sub <= 9) || sub == 15;
                        var triangles = baked.GetTriangles(sub);
                        var kept = new List<int>();
                        if (keep) for (int i = 0; i < triangles.Length; i += 3)
                        {
                            var c = (verts[triangles[i]] + verts[triangles[i + 1]] + verts[triangles[i + 2]]) / 3;
                            bool bodyPart = female ? sub == 0 : sub == 8;
                            if (bodyPart)
                            {
                                float hand = 0;
                                for (int j = 0; j < 3; j++)
                                {
                                    var w = weights[triangles[i + j]];
                                    hand += Hand(skin, w.boneIndex0, w.weight0) + Hand(skin, w.boneIndex1, w.weight1)
                                          + Hand(skin, w.boneIndex2, w.weight2) + Hand(skin, w.boneIndex3, w.weight3);
                                }
                                if (hand / 3 < .65f) continue;
                            }
                            if (!female && sub == 7 && c.y < 1.47f) continue;
                            kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]);
                        }
                        baked.SetTriangles(kept, sub);
                    }
                    if (female)
                    {
                        for (int i = 0; i < verts.Length; i++)
                            if (Mathf.Abs(verts[i].x) > .4f)
                                verts[i] += verts[i].x > 0
                                    ? new Vector3(-.095f, -.10f, .055f)
                                    : new Vector3(.025f, -.16f, .015f);
                        baked.vertices = verts;
                        baked.RecalculateBounds();
                    }
                    baked = SaveAsset(baked, Folder + "/" + baked.name + ".asset");
                    var part = new GameObject("Head Hands Feet");
                    part.transform.SetParent(root.transform, false);
                    part.transform.localPosition = skin.transform.position;
                    part.transform.localRotation = skin.transform.rotation;
                    part.AddComponent<MeshFilter>().sharedMesh = baked;
                    part.AddComponent<MeshRenderer>().sharedMaterials = materials;
                }
                var collider = root.AddComponent<CapsuleCollider>();
                collider.center = new Vector3(0, .86f, 0); collider.height = 1.72f; collider.radius = .28f;
                return root;
            }
            finally { Object.DestroyImmediate(source); }
        }

        private static void Clothing(GameObject root, string model, string label, Vector3 offset, Color color, bool fitSleeves = false)
        {
            var source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Wear + model));
            try
            {
                foreach (var filter in source.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = Object.Instantiate(filter.sharedMesh);
                    mesh.name = root.name.Replace(" ", "_") + "_" + label.Replace(" ", "_");
                    var vertices = mesh.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var v = source.transform.worldToLocalMatrix.MultiplyPoint3x4(filter.transform.TransformPoint(vertices[i]));
                        if (fitSleeves && Mathf.Abs(v.x) > .23f && v.y > .95f)
                        {
                            v.y -= (Mathf.Abs(v.x) - .23f) * .32f;
                            v.x *= 1.06f;
                        }
                        if (label == "Plum Chima")
                        {
                            float upper = Mathf.InverseLerp(.9f, 1.2f, v.y);
                            v.x *= Mathf.Lerp(1, .72f, upper);
                            v.z *= Mathf.Lerp(1, .5f, upper);
                        }
                        vertices[i] = v + offset;
                    }
                    mesh.vertices = vertices; mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                    mesh = SaveAsset(mesh, Folder + "/" + mesh.name + ".asset");
                    var part = new GameObject(label); part.transform.SetParent(root.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = mesh.name };
                    material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .18f);
                    var original = filter.GetComponent<Renderer>().sharedMaterial;
                    if (original != null)
                    {
                        foreach (var prop in new[] { "_basecolor", "_BC", "_BaseColorMap", "_Base_map" })
                            if (original.HasProperty(prop) && original.GetTexture(prop) != null)
                                material.SetTexture("_BaseMap", original.GetTexture(prop));
                        if (original.HasProperty("_Nomal") && original.GetTexture("_Nomal") != null)
                        {
                            material.SetTexture("_BumpMap", original.GetTexture("_Nomal"));
                            material.EnableKeyword("_NORMALMAP");
                        }
                    }
                    if (label == "Plum Chima") material.SetTexture("_BaseMap", null);
                    material = SaveAsset(material, Folder + "/" + mesh.name + ".mat");
                    part.AddComponent<MeshRenderer>().sharedMaterial = material;
                }
            }
            finally { Object.DestroyImmediate(source); }
        }

        private static T SaveAsset<T>(T asset, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null) { AssetDatabase.CreateAsset(asset, path); return asset; }
            EditorUtility.CopySerialized(asset, existing);
            if (existing is Mesh mesh)
            {
                mesh.vertices = mesh.vertices;
                mesh.UploadMeshData(false);
            }
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(asset);
            return existing;
        }

        private static float Hand(SkinnedMeshRenderer skin, int index, float weight)
        {
            string bone = skin.bones[index].name;
            return bone.Contains("Hand") || bone.Contains("Finger") ? weight : 0;
        }

        private static void SaveAndPlace(GameObject model, string file, Transform group, Vector3 position, float yaw)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(model, Folder + "/" + file + ".prefab");
            Object.DestroyImmediate(model);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Place " + file);
            instance.transform.SetParent(group, false);
            instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
        }
    }
}
