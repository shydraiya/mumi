using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class ValleyVillageVerification
    {
        private static StringBuilder report;
        private static void Check(bool ok,string message)
        { report.AppendLine((ok?"PASS ":"FAIL ")+message); }

        [MenuItem("Mumi/Valley Map/Verify Layout")]
        public static void Verify()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Verify in Edit mode.");
            report=new StringBuilder();
            var layout=Object.FindFirstObjectByType<VillageLayout>();
            if(layout==null)throw new InvalidOperationException("Open Village first.");
            Physics.SyncTransforms();
            Check(layout.places.Length==7 && layout.places.Select(p=>p.key).Distinct().Count()==7,"Seven distinct place anchors");
            Check(layout.boundaryWalls.Length==4 && layout.boundaryWalls.All(w=>w.enabled && !w.isTrigger && w.GetComponent<Renderer>()==null),"Four solid invisible boundary walls");
            Check(GameObject.Find("Original Scene Archive")==null,"Original scene archive inactive");
            var doors=Object.FindObjectsByType<InteractiveDoor>(FindObjectsSortMode.None);
            Check(doors.Length==24,"24 active doors on the four reused houses");
            var probe=new GameObject("Temporary movement verification");
            var cc=probe.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.4f;cc.center=new Vector3(0,.9f,0);cc.stepOffset=.25f;cc.slopeLimit=50;
            try
            {
                foreach(var p in layout.places)
                {
                    var start=new Vector3(0,Ground(layout,Vector3.zero)+.08f,0);
                    Check(Walk(cc,start,p.approach),"Walk from clearing to "+p.key+" approach");
                }
                for(int i=1;i<layout.trail.Length;i++)
                    Check(Walk(cc,layout.trail[i-1]+Vector3.up*.05f,layout.trail[i]),"Mountain trail segment "+i);
                foreach(var house in new[]{"Couple House","Chief House","Resident House A","Resident House B"})
                {
                    var h=layout.transform.Find(house);
                    var ramp=h.Find("Low entrance ramp").GetComponent<MeshFilter>().sharedMesh.vertices;
                    var top=(ramp[4]+ramp[5])*.5f;var bottom=(ramp[0]+ramp[1])*.5f;
                    var direction=top-bottom;direction.y=0;direction.Normalize();
                    foreach(var d in h.GetComponentsInChildren<InteractiveDoor>())d.SetOpen(true,true);
                    Physics.SyncTransforms();
                    Check(Walk(cc,bottom+Vector3.up*.08f,top+direction*.65f),"Open doorway and ramp traversable: "+house+" from="+bottom+" target="+(top+direction*.65f)+" actual="+cc.transform.position);
                    foreach(var d in h.GetComponentsInChildren<InteractiveDoor>())d.SetOpen(false,true);
                    Physics.SyncTransforms();
                }
                var inside=new[]{new Vector3(27,0,0),new Vector3(-27,0,0),new Vector3(0,0,42),new Vector3(0,0,-27)};
                var outside=new[]{new Vector3(34,0,0),new Vector3(-34,0,0),new Vector3(0,0,49),new Vector3(0,0,-34)};
                for(int i=0;i<4;i++)
                {
                    inside[i].y=Ground(layout,inside[i])+.1f;outside[i].y=inside[i].y;
                    Walk(cc,inside[i],outside[i]);var p=cc.transform.position;
                    Check(p.x>-30 && p.x<30 && p.z>-30 && p.z<45,"Boundary blocks controller: side "+i);
                }
                for(int i=0;i<4;i++)
                {
                    var p=new Vector3(i*1.5f,.12f,-4);
                    cc.enabled=false;cc.transform.position=p;cc.enabled=true;Physics.SyncTransforms();
                    cc.Move(Vector3.down*.1f);
                    Check(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(cc.transform.position.x,cc.transform.position.z))<.1f,"Spawn slot clear: "+i);
                }
            }
            finally {Object.DestroyImmediate(probe);}
            Directory.CreateDirectory("Artifacts/ValleyMap");File.WriteAllText("Artifacts/ValleyMap/layout-verification.txt",report.ToString());
            Debug.Log(report.ToString());
            if(report.ToString().Contains("FAIL"))throw new Exception("Map verification failed; see Artifacts/ValleyMap/layout-verification.txt");
        }
        private static float Ground(VillageLayout l,Vector3 p)=>l.terrain.SampleHeight(p)+l.terrain.transform.position.y;
        private static bool Walk(CharacterController cc,Vector3 from,Vector3 to)
        {
            cc.enabled=false;cc.transform.position=from;cc.enabled=true;Physics.SyncTransforms();
            for(int i=0;i<1000;i++)
            {
                var delta=to-cc.transform.position;delta.y=0;
                if(delta.magnitude<.16f)return true;
                cc.Move(Vector3.ClampMagnitude(delta,.07f)+Vector3.down*.06f);
            }
            return false;
        }
        [MenuItem("Mumi/Valley Map/Capture Views")]
        public static void Capture()
        {
            var l=Object.FindFirstObjectByType<VillageLayout>();
            var go=new GameObject("Temporary valley capture");var c=go.AddComponent<Camera>();c.fieldOfView=62;c.nearClipPlane=.05f;
            var rt=new RenderTexture(1400,900,24);var tex=new Texture2D(1400,900,TextureFormat.RGB24,false);var previous=RenderTexture.active;
            try
            {
                c.targetTexture=rt;Directory.CreateDirectory("Artifacts/ValleyMap");
                var positions=new[]{new Vector3(0,53,-44),new Vector3(0,1.65f,-7),new Vector3(4,1.65f,2),new Vector3(8,0,18),new Vector3(-2,0,35)};
                var targets=new[]{new Vector3(0,0,8),new Vector3(-1,1.4f,10),new Vector3(16,1.5f,-1),new Vector3(10,1.4f,24),new Vector3(0,1.4f,3)};
                var names=new[]{"overview","clearing","couple-house","crime-area","rear-trail"};
                for(int i=0;i<names.Length;i++)
                {
                    var p=positions[i];var t=targets[i];if(i>=3){p.y=Ground(l,p)+1.65f;t.y+=Ground(l,t);}
                    c.transform.position=p;c.transform.LookAt(t);c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1400,900),0,0);tex.Apply();
                    File.WriteAllBytes("Artifacts/ValleyMap/"+names[i]+".png",tex.EncodeToPNG());
                }
            }
            finally {RenderTexture.active=previous;c.targetTexture=null;Object.DestroyImmediate(tex);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
        }
    }
}
