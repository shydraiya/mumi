using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class VillageNpcVerification
    {
        [MenuItem("Mumi/Village NPCs/Verify and Capture")]
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit mode.");
            var previous=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.OpenScene(VillageNpcSetup.Output+"/NpcAppearanceReview.unity",OpenSceneMode.Additive);
            var report=new StringBuilder();var oldActive=RenderTexture.active;
            SceneManager.SetActiveScene(scene);
            var camera=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>()).Single();
            var rt=new RenderTexture(1500,900,24);var texture=new Texture2D(1500,900,TextureFormat.RGB24,false);
            var disabled=previous.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();
            foreach(var g in disabled)g.SetActive(false);
            try
            {
                Directory.CreateDirectory("Artifacts/NpcGeneration");
                foreach(var key in VillageNpcSetup.Keys)
                {
                    var npc=scene.GetRootGameObjects().Single(g=>g.name=="VillageNPC_"+key);
                    var animator=npc.GetComponentInChildren<Animator>();var visual=animator.gameObject;
                    var clip=animator.runtimeAnimatorController.animationClips.Single();
                    Check(clip.isLooping && Mathf.Abs(clip.length-4)<.01f,key+": four-second looping idle",report);
                    var bindings=AnimationUtility.GetCurveBindings(clip);
                    Check(bindings.All(b=>string.IsNullOrEmpty(b.path) || visual.transform.Find(b.path)!=null),key+": every animation path resolves",report);
                    var skins=npc.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Check(skins.Length>0 && skins.All(s=>s.bones.Length>20 && s.bones.All(b=>b!=null) && s.sharedMaterials.All(m=>m!=null && m.shader.isSupported && m.mainTexture!=null)),key+": bones, skin and textured URP material valid",report);
                    int triangles=skins.Sum(s=>s.sharedMesh.triangles.Length/3);
                    Check(triangles<=18000,key+": "+triangles+" triangles",report);
                    clip.SampleAnimation(visual,0);var transforms=visual.GetComponentsInChildren<Transform>();
                    var first=transforms.Select(t=>t.localRotation).ToArray();var start=transforms.Select(t=>t.position).ToArray();
                    var bounds=VillageNpcSetup.SkinnedBounds(npc);float min=bounds.min.y,max=bounds.min.y;
                    for(int i=1;i<=8;i++){clip.SampleAnimation(visual,i*.5f);var b=VillageNpcSetup.SkinnedBounds(npc);min=Mathf.Min(min,b.min.y);max=Mathf.Max(max,b.min.y);Check(float.IsFinite(b.size.x) && b.size.x<2.5f && b.size.y<2.1f,key+": finite skin bounds frame "+i,report);}
                    Check(min>-.025f && max<.025f,key+": planted feet within 2.5cm of floor ("+min.ToString("F4")+".."+max.ToString("F4")+")",report);
                    Check(transforms.Select((t,i)=>Quaternion.Angle(t.localRotation,first[i])).Max()<.05f,key+": loop seam has no rotation pop",report);
                    Check(transforms.Select((t,i)=>Vector3.Distance(t.position,start[i])).Max()<.001f,key+": loop seam has no translation pop",report);
                    clip.SampleAnimation(visual,2);
                    Check(transforms.Select((t,i)=>Quaternion.Angle(t.localRotation,first[i])).Max()>.5f,key+": breathing visibly changes the skeleton",report);
                    animator.Rebind();animator.Play("Idle",0,0);animator.Update(0);
                    var spine=transforms.First(t=>t.name=="Spine");var rotation=spine.localRotation;
                    animator.Update(1.8f);
                    Check(Quaternion.Angle(rotation,spine.localRotation)>.1f,key+": Animator controller actually advances idle",report);
                    clip.SampleAnimation(visual,1);
                    camera.transform.position=npc.transform.position+new Vector3(.35f,1.05f,3.2f);camera.transform.LookAt(npc.transform.position+Vector3.up*.86f);camera.fieldOfView=38;
                    Capture(camera,rt,texture,key+"-idle-front");
                    camera.transform.position=npc.transform.position+new Vector3(1.8f,1.05f,2.7f);camera.transform.LookAt(npc.transform.position+Vector3.up*.86f);
                    Capture(camera,rt,texture,key+"-idle-angle");
                    clip.SampleAnimation(visual,2.5f);
                    Capture(camera,rt,texture,key+"-idle-breath");
                }
                camera.transform.position=new Vector3(0,1.05f,4.8f);camera.transform.LookAt(new Vector3(0,.9f,0));camera.fieldOfView=32;
                Capture(camera,rt,texture,"npc-lineup");
                File.WriteAllText("Artifacts/NpcGeneration/verification.txt",report.ToString());
                Debug.Log(report.ToString());
                if(report.ToString().Contains("FAIL"))throw new Exception("NPC verification failed; see Artifacts/NpcGeneration/verification.txt");
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=oldActive;Object.DestroyImmediate(texture);Object.DestroyImmediate(rt);
                foreach(var g in disabled)g.SetActive(true);
                SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);
            }
        }
        private static void Check(bool value,string label,StringBuilder report)=>report.AppendLine((value?"PASS ":"FAIL ")+label);
        private static void Capture(Camera camera,RenderTexture rt,Texture2D image,string name)
        {
            camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
            File.WriteAllBytes("Artifacts/NpcGeneration/"+name+".png",image.EncodeToPNG());camera.targetTexture=null;
        }
    }
}
