using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class PrologueSoloVerification
    {
        public static bool Running {get;private set;}
        private static RoundSession session;
        private static double started,next;
        private static int observed=-1;
        private static bool earlyAttempt;
        public static void Start()
        {
            session=RoundSession.Instance;
            if(!Application.isPlaying || session==null || session.Manager.IsListening)throw new Exception("Start in MainMenu without a room.");
            if(!session.StartRoom(true,"127.0.0.1",17881))throw new Exception("Solo host failed");
            started=EditorApplication.timeSinceStartup;next=0;observed=-1;earlyAttempt=false;Running=true;
            EditorApplication.update+=Tick;
        }
        private static void Tick()
        {
            if(!Running || EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.3;
            try
            {
                if(EditorApplication.timeSinceStartup-started>120)throw new Exception("Solo prologue timeout");
                var view=session.View;if(view==null || view.loading || view.paused || session.IsSceneLoading)return;
                if(!session.SoloMode){session.EnableSoloMode();return;}
                switch(view.phase)
                {
                    case RoundPhase.Lobby:
                        if(view.players[view.slot].loaded && !view.players[view.slot].ready)session.Send(new RoundCommand{kind="ready"});break;
                    case RoundPhase.Background:session.Send(new RoundCommand{kind="read"});break;
                    case RoundPhase.CharacterSelection:
                        if(view.players[view.slot].role!=1)throw new Exception("Solo role is not the husband");
                        else if(!view.players[view.slot].ready)session.Send(new RoundCommand{kind="ready"});
                        else if(view.players.All(p=>p.ready))session.Send(new RoundCommand{kind="start"});break;
                    case RoundPhase.RoleReading:session.Send(new RoundCommand{kind="read"});break;
                    case RoundPhase.RulesBriefing:session.Send(new RoundCommand{kind="read",value=session.settings.GetRulesPages(true).Length});break;
                    case RoundPhase.Prologue:
                        if(view.prologueStep==0 && !earlyAttempt){session.AdvancePrologue();earlyAttempt=true;return;}
                        if(view.prologueStep>0 && observed<0)throw new Exception("Early cinematic advance was accepted");
                        if(view.prologueElapsed<PrologueScript.At(view.prologueStep).minimumSeconds+.2f)return;
                        if(!RoundSession.IsPrologueReader(view))throw new Exception("Solo stand-in cannot read current line");
                        observed=view.prologueStep;session.AdvancePrologue();break;
                    case RoundPhase.Investigation1:
                        if(GameObject.Find("Prologue Camera")!=null)return;
                        if(observed!=PrologueScript.Lines.Length-1 || !session.MovementAllowed)throw new Exception("Solo prologue did not finish");
                        Directory.CreateDirectory("Artifacts/Prologue");
                        File.WriteAllText("Artifacts/Prologue/solo.txt","PASS husband fixed; all 23 lines including magistrate narration and merchant chief can be read by the solo stand-in; premature cinematic advance rejected; returns to first investigation and restores camera.\n");
                        Finish();break;
                }
            }
            catch(Exception ex){Directory.CreateDirectory("Artifacts/Prologue");File.WriteAllText("Artifacts/Prologue/solo.txt",ex.ToString());Debug.LogError(ex);Finish();}
        }
        private static void Finish(){Running=false;EditorApplication.update-=Tick;if(session!=null)session.Leave();}
    }
}
