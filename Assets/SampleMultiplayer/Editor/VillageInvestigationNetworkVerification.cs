using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    // Exercises placed story NPCs through the same commands and UI used by E/Tab.
    public static class VillageInvestigationNetworkVerification
    {
        private sealed class Job { public NpcDialogueActor actor;public NpcTopic topic;public Vector3 approach; }
        private static List<Job> jobs;
        private static int index,stage;
        private static readonly List<string> report=new List<string>();
        public static void Reset(){jobs=null;index=stage=0;report.Clear();}
        public static bool Tick(RoundSession session,RoundSnapshot[] otherViews)
        {
            if(jobs==null)
            {
                var content=Object.FindFirstObjectByType<VillageInvestigationLayout>();
                Check(content!=null && content.actors.Length==3,"Three placed story NPCs loaded");jobs=new List<Job>();
                foreach(var actor in content.actors)
                foreach(var topic in actor.dialogue.topics.Where(t=>t.access==null || t.access.Allows(session.Rules.Roles[0],session.Rules.Phase,session.Evidence.Found[0])))
                    jobs.Add(new Job{actor=actor,topic=topic,approach=content.points.Single(p=>p.target==actor.GetComponent<InspectableObject>()).approach});
                Check(jobs.Count==5,"Five initial-investigation questions available; later prerequisite topic stays locked");
            }
            if(index==jobs.Count)
            {
                Directory.CreateDirectory("Artifacts/VillageInvestigation");File.WriteAllLines("Artifacts/VillageInvestigation/network-interaction.txt",report);return true;
            }
            var job=jobs[index];var view=session.View;var ui=session.GetComponent<JoseonRoundUI>();
            switch(stage)
            {
                case 0:
                    var player=session.Manager.LocalClient.PlayerObject;
                    player.GetComponent<SampleNetworkPlayer>().enabled=false;player.GetComponent<CharacterController>().enabled=false;
                    var forward=job.actor.transform.position-job.approach;forward.y=0;
                    player.GetComponent<SampleOwnerNetworkTransform>().Teleport(job.approach,Quaternion.LookRotation(forward),Vector3.one);
                    var camera=player.GetComponentInChildren<Camera>(true);camera.transform.LookAt(job.actor.transform.position+Vector3.up*1.1f);Physics.SyncTransforms();
                    Check(job.actor.CanTalkFrom(camera.transform.position,player.transform),"Actual NPC reachable: "+job.actor.dialogue.displayName);
                    session.TalkTo(job.actor.dialogue.npcId);stage=1;break;
                case 1:
                    if(view.dialogue?.npcId!=job.actor.dialogue.npcId)return false;
                    Check(otherViews.All(v=>v.dialogue==null),"Conversation stays private: "+job.actor.dialogue.displayName);
                    var question=ui.Canvas.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="NPC Question "+job.topic.testimony.Id);
                    if(question==null)return false;question.onClick.Invoke();stage=2;break;
                case 2:
                    if(view.dialogue?.answerId!=job.topic.testimony.Id)return false;
                    Check(view.dialogue.answer==job.topic.testimony.Description,"Exact NPC answer shown: "+job.topic.testimony.Id);
                    Check(view.found.Any(e=>e.id==job.topic.testimony.Id) && !session.Evidence.Owners.ContainsKey(job.topic.testimony.Id),"Testimony automatically recorded without ownership: "+job.topic.testimony.Id);
                    Check(otherViews.All(v=>v.found.All(e=>e.id!=job.topic.testimony.Id)),"Undisclosed testimony absent from other notebooks: "+job.topic.testimony.Id);
                    var answer=ui.Canvas.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.name=="NPC Answer Body");
                    if(answer==null || answer.text!=job.topic.testimony.Description)return false;
                    if(index==0)Capture(ui,"Dialogue","npc-answer");
                    session.CloseDialogue();stage=3;break;
                case 3:
                    if(view.dialogue!=null)return false;
                    session.ToggleNotebook();Check(session.PanelOpen,"Tab-equivalent opens notebook after conversation");stage=4;break;
                case 4:
                    var entry=ui.Canvas.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="Select Evidence "+job.topic.testimony.Id);
                    if(entry==null)return false;entry.onClick.Invoke();stage=5;break;
                case 5:
                    var detail=ui.Canvas.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.name=="Evidence Detail Body");
                    if(detail==null || detail.text!=job.topic.testimony.Description)return false;
                    Check(true,"Tab notebook displays recorded NPC information: "+job.topic.testimony.Id);
                    if(index==0)Capture(ui,"Notebook","notebook-testimony");
                    session.ToggleNotebook();Check(!session.PanelOpen,"Notebook closes back to village");index++;stage=0;break;
            }
            return false;
        }
        private static void Capture(JoseonRoundUI ui,string page,string name)
        {
            Directory.CreateDirectory("Artifacts/VillageInvestigation");var go=new GameObject("Placed NPC verification capture",typeof(Camera));var camera=go.GetComponent<Camera>();camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            var mode=ui.Canvas.renderMode;var oldCamera=ui.Canvas.worldCamera;var previous=RenderTexture.active;
            var target=new RenderTexture(1600,900,24);var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=1;
                ui.Preview(page,RoundSession.Instance.View,new Vector2(1600,900));Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
                File.WriteAllBytes("Artifacts/VillageInvestigation/"+name+".png",image.EncodeToPNG());
            }
            finally {camera.targetTexture=null;RenderTexture.active=previous;ui.Canvas.renderMode=mode;ui.Canvas.worldCamera=oldCamera;ui.EndPreview();Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(go);}
        }
        private static void Check(bool ok,string label)
        {
            report.Add((ok?"PASS ":"FAIL ")+label);
            if(!ok){Directory.CreateDirectory("Artifacts/VillageInvestigation");File.WriteAllLines("Artifacts/VillageInvestigation/network-interaction.txt",report);throw new Exception(label);}
        }
    }
}
