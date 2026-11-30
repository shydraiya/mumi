using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class SoloInvestigationVerification
    {
        public static bool Running {get;private set;}
        private static RoundSession session;
        private static int stage,index,interaction;
        private static double started,next,waiting;
        private static string pending;
        private static readonly List<string> report=new List<string>();
        private static readonly string[] pickups={"SC_OFFICE_BRIBERY","SC_ILLEGAL_TAX","SC_PAST_MURDER","VL_WRAPPED_OBJECT","ST_MAGISTRATE_LETTERS","VL_INSPECTOR_REPLY","VL_FAMILY_TOKEN","VL_FAMILY_RECORD","ST_MAGISTRATE_BLOOD"};
        private static readonly string[] witnesses={"VL_RESIDENT_LAST_SEEN","VL_RESIDENT_RETURN","VL_CHIEF_OLD_FRIEND"};
        private static KeyValuePair<NpcDialogue,NpcTopic>[] jobs;
        public static void Rules()
        {
            var r=new RoundRules();r.ConfigureSolo(2);r.Begin(RoundPhase.CharacterSelection);SoloRoundRules.Update(r,2);
            if(r.Roles[2]!=1 || r.Choose(2,0) || r.Roles.Distinct().Count()!=4)throw new Exception("Solo role pin failed");
            r.ToggleReady(2);SoloRoundRules.Update(r,2);if(!r.Ready[2])throw new Exception("Solo readiness reset");
            r.Begin(RoundPhase.Investigation1);var ledger=new EvidenceLedger();
            if(!r.CanCollect || !r.DiscoverEvidence(ledger,2,"physical",true) || ledger.Owners["physical"]!=2 || r.CanTransfer || r.CanShare)throw new Exception("Solo pickup permissions failed");
            r.Begin(RoundPhase.Discussion1);if(r.CanShare || r.CanTransfer || r.NextPhase!=RoundPhase.FinalVote)throw new Exception("Solo sharing/middle vote enabled");
            r.Begin(RoundPhase.SuspicionVote);if(r.NextPhase!=RoundPhase.FinalVote)throw new Exception("Solo second investigation not skipped");
            var normal=new RoundRules();normal.Begin(RoundPhase.Investigation1);if(normal.CanCollect)throw new Exception("Multiplayer collection changed");normal.Begin(RoundPhase.SuspicionVote);if(normal.NextPhase!=RoundPhase.InvestigationDiscussion2)throw new Exception("Multiplayer flow changed");
            var settings=AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset");
            int topics=0;foreach(var actor in settings.soloRoleDialogues)foreach(var topic in actor.topics)
            {
                topics++;var proof=new EvidenceLedger();
                foreach(var id in topic.requiredOwned){if(settings.FindEvidence(id,false)?.transferable!=true)throw new Exception("Invalid owned proof "+id);proof.Discover(0,id,false);}
                if(topic.HasProof(proof,0))throw new Exception("Discovery accepted as ownership");
                foreach(var id in topic.requiredOwned)proof.Discover(0,id,true);
                foreach(var id in topic.requiredRecorded)proof.Discover(0,id,false);
                if(!topic.HasProof(proof,0) || topic.HasProof(proof,1))throw new Exception("Proof ownership/record scope failed");
            }
            if(topics!=9)throw new Exception("Expected nine interrogation topics");
            Directory.CreateDirectory("Artifacts/SoloInvestigation");File.WriteAllText("Artifacts/SoloInvestigation/rules.txt","PASS husband pinned, unique companion roles, readiness stable, immediate pickup, no share/transfer, no second investigation, multiplayer rules unchanged, all nine topic proof conditions respect ownership and personal records.\n");
        }
        public static void Start()
        {
            session=RoundSession.Instance;if(!Application.isPlaying || session==null || session.Manager.IsListening)throw new Exception("Use MainMenu without a room");
            if(!session.StartRoom(true,"127.0.0.1",17881))throw new Exception("Solo host failed");
            jobs=session.settings.soloRoleDialogues.SelectMany(a=>a.topics.Select(t=>new KeyValuePair<NpcDialogue,NpcTopic>(a,t))).ToArray();
            report.Clear();stage=0;index=0;interaction=0;pending=null;started=EditorApplication.timeSinceStartup;next=0;Running=true;EditorApplication.update+=Tick;
        }
        private static void Check(bool ok,string message){if(!ok)throw new Exception(message);report.Add("PASS "+message);}
        private static void Tick()
        {
            if(!Running || EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.25;
            try
            {
                if(EditorApplication.timeSinceStartup-started>280)throw new Exception("Solo verification timeout: stage="+stage+" index="+index);
                var view=session.View;if(view==null || view.loading || view.paused || session.IsSceneLoading)return;
                if(view.phase==RoundPhase.InvestigationDiscussion2 || view.phase==RoundPhase.SuspicionVote)throw new Exception("Solo entered skipped investigation/vote phase");
                var confirmationUI=session.GetComponent<JoseonRoundUI>();
                if(confirmationUI.PhaseConfirmationOpen){confirmationUI.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="Confirm Phase Transition").onClick.Invoke();return;}
                if(!session.SoloMode){session.EnableSoloMode();return;}
                if(view.players[view.slot].role!=1)throw new Exception("Solo role changed from husband");
                if(stage==0)
                {
                    switch(view.phase)
                    {
                        case RoundPhase.Lobby:if(view.players[view.slot].loaded&&!view.players[view.slot].ready)session.Send(new RoundCommand{kind="ready"});break;
                        case RoundPhase.Background:session.Send(new RoundCommand{kind="read"});break;
                        case RoundPhase.CharacterSelection:session.Send(new RoundCommand{kind="choose",value=2});if(!view.players[view.slot].ready)session.Send(new RoundCommand{kind="ready"});else if(view.players.All(p=>p.ready))session.Send(new RoundCommand{kind="start"});break;
                        case RoundPhase.RoleReading:session.Send(new RoundCommand{kind="read"});break;
                        case RoundPhase.RulesBriefing:session.Send(new RoundCommand{kind="read",value=session.settings.GetRulesPages(true).Length});break;
                        case RoundPhase.Prologue:if(view.prologueElapsed>=PrologueScript.At(view.prologueStep).minimumSeconds+.2f)session.AdvancePrologue();break;
                        case RoundPhase.Investigation1:
                            if(GameObject.Find("Prologue Camera")!=null || GameObject.Find("Solo Investigation · 사또 아내 기생")==null)return;
                            Check(session.Rules.CanCollect,"first investigation permits collection");Check(!session.Evidence.Owners.ContainsKey("VL_INSPECTOR_REPLY"),"virtual gisaeng does not lock reply ownership");
                            Check(UnityEngine.Object.FindObjectsByType<NpcDialogueActor>(FindObjectsSortMode.None).Count(a=>a.dialogue.soloOnly)==3,"three solo role NPCs spawned after prologue");stage=1;break;
                    }
                    return;
                }
                if(stage==1 || stage==4)
                {
                    if(index==jobs.Length){index=0;stage=stage==1?2:5;return;}
                    var job=jobs[index];var expected=stage==1?job.Value.testimony:job.Value.truth;
                    if(Ask(job.Key,job.Value,expected)){Check(session.Evidence.Found[view.slot].Contains(expected.Id),"recorded "+expected.Id);if(stage==4)Check(session.Evidence.Found[view.slot].Contains(job.Value.testimony.Id),"initial statement retained beside truth");index++;}return;
                }
                if(stage==2)
                {
                    if(index==pickups.Length){index=0;stage=3;return;}
                    if(Collect(pickups[index])){Check(true,"collected/observed "+pickups[index]);index++;}return;
                }
                if(stage==3)
                {
                    if(index==witnesses.Length){index=0;stage=4;return;}
                    var actor=UnityEngine.Object.FindObjectsByType<NpcDialogueActor>(FindObjectsSortMode.None).First(a=>a.dialogue.topics.Any(t=>t.testimony.Id==witnesses[index]));var topic=actor.dialogue.topics.First(t=>t.testimony.Id==witnesses[index]);
                    if(Ask(actor.dialogue,topic,topic.testimony)){Check(true,"recorded witness "+witnesses[index]);index++;}return;
                }
                if(stage==5){session.OpenNotebook("SC_OFFICE_BRIBERY");stage=6;return;}
                if(stage==6)
                {
                    var ui=session.GetComponent<JoseonRoundUI>();var button=ui.Canvas.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="Select Evidence SC_OFFICE_BRIBERY");if(button==null)return;button.onClick.Invoke();stage=7;return;
                }
                if(stage==7)
                {
                    var buttons=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<Button>();
                    if(!buttons.Any(b=>b.name=="Evidence Tab 1"))return;
                    Check(!buttons.Any(b=>b.name=="Evidence Tab 2" || b.name=="Publish Evidence" || b.name=="Highlight Evidence" || b.name.StartsWith("Offer Evidence")),"solo notebook shows ownership and hides share/transfer");
                    session.Send(new RoundCommand{kind="publish",id="SC_OFFICE_BRIBERY"});session.Send(new RoundCommand{kind="highlight",id="SC_OFFICE_BRIBERY"});session.Send(new RoundCommand{kind="offer",id="SC_OFFICE_BRIBERY",value=1});
                    Check(session.Evidence.Public.Count==0&&session.Evidence.Offers.Count==0,"server rejects solo publication and transfer commands");
                    var advance=buttons.Single(b=>b.name=="Advance Discussion");advance.onClick.Invoke();
                    Check(confirmationUI.PhaseConfirmationOpen && session.View.phase==RoundPhase.Investigation1,"advance opens confirmation without moving phase");
                    confirmationUI.Canvas.GetComponentsInChildren<Button>().Single(b=>b.name=="Cancel Phase Transition").onClick.Invoke();
                    Check(!confirmationUI.PhaseConfirmationOpen && session.View.phase==RoundPhase.Investigation1,"cancel keeps current phase");
                    advance.onClick.Invoke();stage=8;return;
                }
                if(stage==8){if(view.phase!=RoundPhase.Discussion1)return;session.Send(new RoundCommand{kind="advance"});stage=10;return;}
                if(stage==9 || stage==10)
                {
                    var phase=stage==9?RoundPhase.SuspicionVote:RoundPhase.FinalVote;if(view.phase!=phase)return;
                    var buttons=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<Button>();var target=buttons.FirstOrDefault(b=>b.name=="Vote Candidate 2");if(target==null)return;
                    Check(!buttons.Single(b=>b.name=="Vote Candidate 1").interactable,"ballot disallows husband's self vote");target.onClick.Invoke();var submit=buttons.Single(b=>b.name=="Submit Ballot");Check(submit.interactable,"themed ballot confirms selected wife");submit.onClick.Invoke();stage++;return;
                }
                if(stage==11)
                {
                    if(view.phase==RoundPhase.Epilogue){if(view.epilogueElapsed>=view.epilogue.At(view.epilogueStep).minimumSeconds+.2f)session.AdvanceEpilogue();return;}
                    if(view.phase!=RoundPhase.Reveal || view.scores.Length!=4)return;
                    Check(view.accused==2 && view.penalty==-1,"solo final vote has no intermediate vote or penalty");Check(view.scores.Single(s=>s.slot==view.slot).total==12,"husband's existing objectives remain attainable: 12 points");
                    Check(session.Manager.ConnectedClients.Count==1,"solo uses one real connection");Finish(null);
                }
            }
            catch(Exception ex){Finish(ex);}
        }
        private static bool Ask(NpcDialogue dialogue,NpcTopic topic,DiscoveryItem expected)
        {
            if(interaction==0){var actor=UnityEngine.Object.FindObjectsByType<NpcDialogueActor>(FindObjectsSortMode.None).Single(a=>a.dialogue==dialogue);Approach(actor.GetComponent<InspectableObject>());session.TalkTo(dialogue.npcId);interaction=1;waiting=EditorApplication.timeSinceStartup;return false;}
            if(EditorApplication.timeSinceStartup-waiting>8)throw new Exception("Question timeout "+dialogue.npcId+" "+topic.question);
            if(interaction==1){if(session.View.dialogue?.npcId!=dialogue.npcId)return false;session.AskQuestion(topic.testimony.Id);interaction=2;return false;}
            if(session.View.dialogue?.answerId!=expected.Id)return false;
            if(!session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<Text>().Any(t=>t.name=="NPC Answer Body" && t.text==expected.Description))return false;
            session.CloseDialogue();interaction=0;return true;
        }
        private static bool Collect(string id)
        {
            int slot=session.View.slot;var definition=session.settings.FindEvidence(id,false);
            if(definition.transferable?session.Evidence.Owners.TryGetValue(id,out int owner)&&owner==slot:session.Evidence.Found[slot].Contains(id)){pending=null;return true;}
            if(pending==id){if(EditorApplication.timeSinceStartup-waiting>6)throw new Exception("Collection timeout "+id);return false;}
            var target=UnityEngine.Object.FindObjectsByType<InspectableObject>(FindObjectsSortMode.None).First(i=>i.Item?.Id==id && i.GetComponentsInChildren<Collider>().Any(c=>c.enabled));Approach(target);session.Send(new RoundCommand{kind="discover",id=id});pending=id;waiting=EditorApplication.timeSinceStartup;return false;
        }
        private static void Approach(InspectableObject target)
        {
            var player=session.Manager.LocalClient.PlayerObject;player.GetComponent<SampleNetworkPlayer>().enabled=false;player.GetComponent<CharacterController>().enabled=false;
            var camera=player.GetComponentInChildren<Camera>(true);var offset=camera.transform.position-player.transform.position;var center=target.GetComponent<Collider>().bounds.center;
            for(int angle=0;angle<24;angle++)
            {
                var point=center+Quaternion.Euler(0,angle*15,0)*Vector3.forward*1.25f;point.y=Terrain.activeTerrain.SampleHeight(point)+Terrain.activeTerrain.transform.position.y+.06f;
                if(!target.CanInspectFrom(point+offset,3.5f,player.transform))continue;
                player.GetComponent<SampleOwnerNetworkTransform>().Teleport(point,Quaternion.identity,Vector3.one);camera.transform.LookAt(center);Physics.SyncTransforms();return;
            }
            throw new Exception("No reachable approach to "+target.name);
        }
        private static void Finish(Exception error)
        {
            Running=false;EditorApplication.update-=Tick;Directory.CreateDirectory("Artifacts/SoloInvestigation");if(error!=null){report.Add("FAIL "+error);Debug.LogError(error);}File.WriteAllLines("Artifacts/SoloInvestigation/network.txt",report);session.Leave();
        }
    }
}
