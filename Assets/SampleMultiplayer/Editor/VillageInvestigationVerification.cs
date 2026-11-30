using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class VillageInvestigationVerification
    {
        [MenuItem("Mumi/Valley Map/Verify Placed Investigation")]
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Use Edit mode with Village open.");
            var layout=Object.FindFirstObjectByType<VillageLayout>();var content=layout.GetComponentInChildren<VillageInvestigationLayout>();
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            var report=new StringBuilder();
            Check(settings.ValidateEvidence(out string error),"Evidence configuration: "+error,report);
            Check(content.actors.Length==3 && content.actors.Select(a=>a.dialogue.npcId).Distinct().Count()==3,"Three distinct live NPCs",report);
            Check(content.points.Length==13,"Ten world observations/objects and three NPC approach points",report);
            var corpse=content.transform.Find("Inspector at crime scene").gameObject;
            Check(VillageNpcSetup.SkinnedBounds(corpse).size.y<1.2f,"Corpse remains prone rather than upright",report);
            float clearance=float.PositiveInfinity;
            foreach(var skin in corpse.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=new Mesh();skin.BakeMesh(mesh);
                foreach(var vertex in mesh.vertices){var p=skin.transform.TransformPoint(vertex);clearance=Mathf.Min(clearance,p.y-layout.terrain.SampleHeight(p)-layout.terrain.transform.position.y);}
                Object.DestroyImmediate(mesh);
            }
            Check(clearance>=-.02f && clearance<.1f,"Actual deformed corpse touches terrain: "+clearance.ToString("F3")+"m",report);
            var probe=new GameObject("Temporary investigation controller");var cc=probe.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.4f;cc.center=Vector3.up*.9f;cc.stepOffset=.25f;cc.slopeLimit=50;
            var doors=layout.GetComponentsInChildren<InteractiveDoor>();
            try
            {
                foreach(var door in doors)door.SetOpen(true,true);Physics.SyncTransforms();
                foreach(var point in content.points)
                {
                    bool reachable=Walk(cc,new Vector3(0,.1f,-4),point.approach);
                    // The rear of the couple's house is reached around its north wall, not through the house.
                    if(!reachable && (point.key=="VL_WRAPPED_OBJECT" || point.key=="VL_RETURN_TRAIL"))
                    {reachable=Walk(cc,new Vector3(0,.1f,-4),Ground(layout,8,13));if(reachable)reachable=Walk(cc,cc.transform.position,Ground(layout,21,13));if(reachable)reachable=Walk(cc,cc.transform.position,point.approach);}
                    Check(reachable,"Walking approach: "+point.key+" actual="+cc.transform.position,report);
                    var eye=point.approach+Vector3.up*1.55f;
                    Check(point.target.CanInspectFrom(eye,3f,probe.transform),"Visible within E interaction distance: "+point.key,report);
                    Check(layout.playableBounds.Contains(new Vector3(point.approach.x,10,point.approach.z)),"Inside playable boundary: "+point.key,report);
                    if(point.target.Item!=null)Check(settings.FindEvidence(point.target.Item.Id,false)?.item==point.target.Item,"Live world evidence registered: "+point.key,report);
                }
                foreach(var actor in content.actors)
                {
                    Check(actor.dialogue.topics.Length>0 && actor.dialogue.topics.All(t=>t.testimony!=null && settings.FindEvidence(t.testimony.Id,false)?.dialogueOnly==true && !settings.FindEvidence(t.testimony.Id,false).transferable),"Notebook testimony registration: "+actor.dialogue.displayName,report);
                    var animator=actor.GetComponentInChildren<Animator>();Check(animator!=null && animator.runtimeAnimatorController!=null,"Idle attached: "+actor.dialogue.displayName,report);
                    Check(!actor.CanTalkFrom(actor.transform.position+Vector3.right*8+Vector3.up*1.6f,probe.transform),"NPC rejects distant conversation: "+actor.dialogue.displayName,report);
                }
            }
            finally {foreach(var door in doors)door.SetOpen(false,true);Object.DestroyImmediate(probe);Physics.SyncTransforms();}
            Directory.CreateDirectory("Artifacts/VillageInvestigation");File.WriteAllText("Artifacts/VillageInvestigation/placement-verification.txt",report.ToString());Debug.Log(report.ToString());
            if(report.ToString().Contains("FAIL"))throw new Exception("Placed investigation verification failed.");
        }
        private static Vector3 Ground(VillageLayout l,float x,float z)=>new Vector3(x,l.terrain.SampleHeight(new Vector3(x,0,z))+l.terrain.transform.position.y+.08f,z);
        private static bool Walk(CharacterController cc,Vector3 from,Vector3 to)
        {
            cc.enabled=false;cc.transform.position=from;cc.enabled=true;Physics.SyncTransforms();
            for(int i=0;i<1300;i++){var delta=to-cc.transform.position;delta.y=0;if(delta.magnitude<.18f)return true;cc.Move(Vector3.ClampMagnitude(delta,.07f)+Vector3.down*.06f);}return false;
        }
        private static void Check(bool ok,string label,StringBuilder report)=>report.AppendLine((ok?"PASS ":"FAIL ")+label);
    }
}
