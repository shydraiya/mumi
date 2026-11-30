using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class PrologueVerification
    {
        private static int checkedStep=-1;
        public static void Reset(){checkedStep=-1;Directory.CreateDirectory("Artifacts/Prologue");File.WriteAllText("Artifacts/Prologue/network.txt","");}
        public static void Rules()
        {
            var rules=new RoundRules();rules.Begin(RoundPhase.CharacterSelection);
            var roles=new[]{2,0,3,1};for(int slot=0;slot<4;slot++)rules.Choose(slot,roles[slot]);
            rules.Begin(RoundPhase.Prologue);
            for(int step=0;step<PrologueScript.Lines.Length;step++)
            {
                int reader=Array.IndexOf(roles,PrologueScript.At(step).readerRole);
                for(int slot=0;slot<4;slot++)
                {
                    var snapshot=new RoundSnapshot{phase=RoundPhase.Prologue,slot=slot,prologueStep=step,players=roles.Select(r=>new RoundPlayerView{role=r}).ToArray()};
                    if(RoundSession.IsPrologueReader(snapshot)!=(slot==reader))throw new Exception("UI reader mapping failed");
                    if(slot!=reader && rules.AdvancePrologue(slot,step))throw new Exception("Wrong role advanced");
                }
                if(rules.AdvancePrologue(reader,step+1) || !rules.AdvancePrologue(reader,step) || rules.AdvancePrologue(reader,step))throw new Exception("Sequence guard failed");
            }
            if(!rules.PrologueComplete || rules.NextPhase!=RoundPhase.Investigation1)throw new Exception("Prologue end failed");
            var copy=RoundSnapshot.FromJson(JsonUtility.ToJson(new RoundSnapshot{phase=RoundPhase.Prologue,prologueStep=8,prologueElapsed=2.5f}));
            if(copy.prologueStep!=8 || copy.prologueElapsed!=2.5f)throw new Exception("Snapshot serialization failed");
            Directory.CreateDirectory("Artifacts/Prologue");File.WriteAllText("Artifacts/Prologue/rules.txt","PASS 23 lines × 4 permuted role slots; designated reader only; wrong, stale and future indices rejected; completed prologue leads to investigation; snapshot serialization.\n");
        }
        public static void Observe(RoundSession session)
        {
            var view=session.View;if(view.prologueStep==checkedStep)return;
            var stage=UnityEngine.Object.FindFirstObjectByType<PrologueStage>();
            var camera=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c=>c.name=="Prologue Camera");
            var chief=GameObject.Find("Prologue Chief");
            var button=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="Prologue Next");
            if(stage==null || camera==null || !camera.enabled || chief==null || button==null)throw new Exception("Prologue scene/camera/UI missing");
            if(button.interactable!=RoundSession.IsPrologueReader(view))throw new Exception("Only the reader may use Next");
            if(session.MovementAllowed || session.InspectionAllowed)throw new Exception("Investigation input unlocked during prologue");
            if(view.prologueStep>PrologueScript.GatherStep)
            {
                var local=session.Manager.LocalClient.PlayerObject.transform;var mark=stage.playerMarks[view.players[view.slot].role];
                if(Vector2.Distance(new Vector2(local.position.x,local.position.z),new Vector2(mark.position.x,mark.position.z))>.3f)throw new Exception("Local player did not gather at corpse");
                int role=0;
                foreach(var client in session.Manager.ConnectedClients.Values.OrderBy(c=>c.ClientId))
                {
                    var target=stage.playerMarks[role++].position;var position=client.PlayerObject.transform.position;
                    if(Vector2.Distance(new Vector2(target.x,target.z),new Vector2(position.x,position.z))>.35f)throw new Exception("A remote player did not gather at corpse");
                }
            }
            checkedStep=view.prologueStep;
            File.AppendAllText("Artifacts/Prologue/network.txt","PASS line "+checkedStep+": shared index, designated reader button, camera, chief, movement lock and gathering.\n");
            if(checkedStep==0 || checkedStep==3 || checkedStep==18)
                ScreenCapture.CaptureScreenshot("Artifacts/Prologue/scene-line-"+checkedStep+".png");
        }
    }
}
