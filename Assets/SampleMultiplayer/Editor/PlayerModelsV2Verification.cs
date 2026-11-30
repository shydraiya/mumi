using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class PlayerModelsV2Verification
    {
        private static Animator[] actors;
        private static Transform[][] bones;
        private static Quaternion[][] first;
        private static Vector3[] anchors;
        private static string[] folders;
        private static double stageStarted,nextFrame;
        private static int stage,frame;
        private static bool sampled,checkedStage;
        private static StringBuilder report;
        public static bool Running{get;private set;}
        public static string Result{get;private set;}
        private static readonly string[] States={"Idle","Walk","Run","Jump","Fall","Land","Idle","Walk","Run","Jump","Fall","Land","Idle"};
        [MenuItem("Mumi/Player Models V2/Verify Motions in Play Mode")]
        public static void Start()
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Run PlayerMotionReview scene first.");
            if(Running)throw new InvalidOperationException("Review already running.");
            Application.runInBackground=true;
            actors=Object.FindObjectsByType<PlayerModelMotionReview>(FindObjectsSortMode.None).OrderBy(r=>r.name).Select(r=>r.GetComponent<Animator>()).ToArray();
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            folders=actors.Select(a=>Path.GetDirectoryName(AssetDatabase.GetAssetPath(settings.roles[a.name=="Magistrate"?0:1].playerPrefab)).Replace('\\','/')).ToArray();
            if(actors.Length!=2)throw new Exception("Expected two actors.");
            foreach(var a in actors)a.GetComponent<PlayerModelMotionReview>().enabled=false;
            anchors=actors.Select(a=>a.transform.localPosition).ToArray();for(int i=0;i<2;i++)anchors[i].y=0;
            bones=actors.Select(a=>a.GetComponentsInChildren<Transform>()).ToArray();first=new Quaternion[2][];
            report=new StringBuilder("Player models V2 / real Play Mode Animator verification\n"+DateTime.Now+"\n");
            Directory.CreateDirectory("Artifacts/PlayerModelsV2/RuntimeFrames");stage=0;frame=0;Running=true;Result="RUNNING";
            EnterStage();EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        private static void EnterStage()
        {
            stageStarted=Time.unscaledTime;nextFrame=EditorApplication.timeSinceStartup;sampled=checkedStage=false;
            foreach(var a in actors)
            {
                if(stage<6){a.Play(States[stage],0,0);a.Update(0);}
                else
                {
                    if(stage==6){a.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<AnimatorController>(folders[Array.IndexOf(actors,a)]+"/Locomotion.controller");a.Rebind();a.Update(0);}
                    a.SetFloat("Speed",stage==7?4f/7:stage==8?1:0);a.SetBool("Grounded",stage!=9&&stage!=10);a.SetFloat("VerticalSpeed",stage==9?5:stage==10?-5:0);
                }
            }
        }
        private static void Check(bool value,string message){report.AppendLine((value?"PASS ":"FAIL ")+message);if(!value)throw new Exception(message);}
        private static void Tick()
        {
            if(!Running)return;
            try
            {
                if(!Application.isPlaying)throw new Exception("Play Mode ended during verification.");
                EditorApplication.QueuePlayerLoopUpdate();
                double now=EditorApplication.timeSinceStartup;float age=Time.unscaledTime-(float)stageStarted;
                for(int i=0;i<2;i++)
                {
                    float y=stage==3||stage==9?Mathf.Sin(Mathf.Clamp01(age/.4f)*Mathf.PI*.5f)*.7f:stage==4||stage==10?Mathf.Cos(Mathf.Clamp01(age/.4f)*Mathf.PI*.5f)*.7f:0;
                    actors[i].transform.localPosition=anchors[i]+Vector3.up*y;
                }
                if(!sampled&&age>.025f){for(int i=0;i<2;i++)first[i]=bones[i].Select(t=>t.localRotation).ToArray();sampled=true;}
                if(!checkedStage&&age>.23f)
                {
                    for(int i=0;i<2;i++)
                    {
                        var a=actors[i];var current=a.GetCurrentAnimatorStateInfo(0);
                        string expected=stage<6?States[stage]:stage==9||stage==10?"Airborne":stage==11?"Landing":"Locomotion";
                        Check(current.IsName(expected)||a.IsInTransition(0)&&a.GetNextAnimatorStateInfo(0).IsName(expected),a.name+" "+stage+" "+States[stage]+" state "+expected);
                        float delta=bones[i].Select((b,j)=>Quaternion.Angle(first[i][j],b.localRotation)).Max();
                        bool heldFall=stage==10&&current.normalizedTime>=1&&a.GetCurrentAnimatorClipInfo(0).Any(c=>c.clip.name=="Fall"&&c.weight>.95f);
                        // A background editor hitch can make the two wall-clock checkpoints
                        // fall in the same rendered frame. Evaluate another Animator step
                        // before judging the clip's actual bone deformation.
                        if(delta<.02f&&!heldFall){a.Update(.1f);delta=bones[i].Select((b,j)=>Quaternion.Angle(first[i][j],b.localRotation)).Max();}
                        Check(delta>.02f||heldFall,a.name+" "+States[stage]+(heldFall?" authored final fall pose held until contact":" bone motion "+delta.ToString("F2")+" degrees"));
                        var bounds=PlayerModelsV2Setup.ModelBounds(a.gameObject);
                        Check(float.IsFinite(bounds.size.x)&&bounds.size.x<2.5f&&bounds.size.y<2.5f,a.name+" finite skin bounds without stretched spikes");
                        if(stage<3||stage==5||stage==6||stage==7||stage==8||stage==12)Check(Mathf.Abs(bounds.min.y)<.055f,a.name+" "+States[stage]+" ground contact "+bounds.min.y.ToString("F4"));
                        Check(Mathf.Abs(a.transform.position.x-anchors[i].x)<.001f&&Mathf.Abs(a.transform.position.z-anchors[i].z)<.001f,a.name+" no accumulated root drift");
                    }
                    checkedStage=true;
                }
                if(now>=nextFrame){Capture("Artifacts/PlayerModelsV2/RuntimeFrames/frame"+frame.ToString("D4")+".png");frame++;nextFrame=now+.1;}
                if(age>(stage<6?1.8f:1f))
                {
                    Capture("Artifacts/PlayerModelsV2/runtime-"+stage.ToString("D2")+"-"+States[stage]+".png");
                    if(++stage==States.Length){report.AppendLine("PASS all 12 character/motion cases and 14 gameplay controller states; "+frame+" runtime frames.");Finish(true);}
                    else EnterStage();
                }
            }
            catch(Exception ex){report.AppendLine("FAIL "+ex);Finish(false);}
        }
        public static void Capture(string path)
        {
            var camera=Camera.main;var target=new RenderTexture(1280,900,24);var old=RenderTexture.active;var image=new Texture2D(1280,900,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1280,900),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        private static void Finish(bool success)
        {
            Running=false;Result=success?"PASS":"FAIL";EditorApplication.update-=Tick;File.WriteAllText("Artifacts/PlayerModelsV2/motion-verification.txt",report.ToString());
            Debug.Log("Player model runtime verification: "+Result);
            foreach(var a in actors)if(a!=null){a.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<AnimatorController>(folders[Array.IndexOf(actors,a)]+"/MotionReview.controller");a.GetComponent<PlayerModelMotionReview>().enabled=true;}
        }
    }
}
