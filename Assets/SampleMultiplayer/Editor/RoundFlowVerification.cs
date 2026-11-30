using System;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class RoundFlowVerification
    {
        private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
        [MenuItem("Mumi/Round Flow/Verify Rules")]
        public static void Rules()
        {
            GoalScoringVerification.Rules();
            NpcDialogueVerification.VerifyConfiguration();
            var emptySnapshot=RoundSnapshot.FromJson(JsonUtility.ToJson(new RoundSnapshot()));
            Check(emptySnapshot.dialogue==null && emptySnapshot.highlighted==null,"Absent private dialogue and highlighted evidence survive JsonUtility round trip");
            var access=new EvidenceAccess{roleMask=1,phaseMask=1<<(int)RoundPhase.InvestigationDiscussion2,requiredDiscoveries=new[]{"key"}};
            var known=new System.Collections.Generic.HashSet<string>{"key"};
            Check(access.Allows(0,RoundPhase.InvestigationDiscussion2,known),"Matching role, phase and prerequisite allows evidence");
            Check(!access.Allows(1,RoundPhase.InvestigationDiscussion2,known) && !access.Allows(0,RoundPhase.Investigation1,known),"Role and phase conditions are enforced");
            Check(!access.Allows(0,RoundPhase.InvestigationDiscussion2,new System.Collections.Generic.HashSet<string>()) && !access.Allows(-1,RoundPhase.InvestigationDiscussion2,known),"Missing prerequisite and unassigned roles are rejected");
            const string sharedSeed="0123456789abcdef0123456789abcdef";
            var instanceTokens=Enumerable.Range(1,4).Select(i=>RoundClientIdentity.DeriveToken(sharedSeed,
                RoundClientIdentity.ResolveProfile(new[]{"Unity.exe","-name","Player"+i},true))).ToArray();
            Check(instanceTokens.Distinct().Count()==4 && instanceTokens.All(t=>t.Length==32),"Shared PlayerPrefs still give four distinct instance identities");
            Check(instanceTokens[1]==RoundClientIdentity.DeriveToken(sharedSeed,"instance:Player2"),"Same instance keeps reconnect identity");
            Check(RoundClientIdentity.ResolveProfile(new[]{"Game.exe","-mumiProfile","test-b","-name","Player2"},false)=="profile:test-b","Explicit local profile overrides instance name");
            var r=new RoundRules();r.Begin(RoundPhase.CharacterSelection);for(int i=0;i<4;i++){Check(r.Choose(i,i),"Choose role");r.Ready[i]=true;}
            Check(r.AllReady,"Four ready players");Check(!r.Choose(0,1),"Duplicate role rejected");
            r.Begin(RoundPhase.SuspicionVote);Check(!r.SubmitVote(0,0),"Self vote rejected");
            Check(r.SubmitVote(0,1),"Vote accepted");Check(!r.SubmitVote(0,2),"Vote immutable");
            r.SubmitVote(1,0);r.SubmitVote(2,0);r.SubmitVote(3,0);
            Check(r.FinishVote() && r.PenaltyRole==0,"Suspicion winner penalty");
            r.Begin(RoundPhase.FinalVote);r.SubmitVote(0,2);r.SubmitVote(1,2);r.SubmitVote(2,3);r.SubmitVote(3,2);
            Check(r.FinishVote() && r.AccusedRole==2 && r.Tallies[0]==1 && r.Tallies[2]==3,"Final tally includes penalty");
            r=new RoundRules();r.Begin(RoundPhase.CharacterSelection);for(int i=0;i<4;i++)r.Choose(i,i);
            r.Begin(RoundPhase.SuspicionVote);r.SubmitVote(0,1);r.SubmitVote(1,0);r.SubmitVote(2,0);r.SubmitVote(3,1);
            Check(!r.FinishVote() && r.Runoff && r.Candidates[0] && !r.Candidates[2],"One tied-candidate runoff");
            Check(!r.SubmitVote(0,2),"Non-candidate runoff vote rejected");
            r.SubmitVote(0,1);r.SubmitVote(1,0);r.SubmitVote(2,0);r.SubmitVote(3,1);
            Check(r.FinishVote() && r.PenaltyRole==-1,"Second tie gives no penalty");
            r.Begin(RoundPhase.FinalVote);Check(r.FinishVote() && r.AccusedRole==-1,"All timeout: no winner");
            var e=new EvidenceLedger();e.Discover(0,"paper",true);e.Discover(1,"paper",true);
            Check(e.Owners["paper"]==0,"First collector owns evidence");Check(e.Publish(0,"paper"),"Publish discovered evidence");
            Check(!e.Offer(1,"paper",2),"Non-owner cannot transfer");Check(e.Offer(0,"paper",2),"Owner offers transfer");
            Check(!e.Accept(1,"paper"),"Only recipient accepts");Check(e.Accept(2,"paper"),"Recipient accepts");
            Check(e.Owners["paper"]==2 && e.Found[0].Contains("paper") && e.Found[2].Contains("paper") && e.Public.Contains("paper"),"Ownership, history, public information stay separate");
            r=new RoundRules();e=new EvidenceLedger();r.Begin(RoundPhase.Investigation1);
            Check(!r.CanCollect && !r.CanTransfer,"First investigation cannot collect or transfer");
            for(int i=0;i<4;i++)Check(r.DiscoverEvidence(e,i,"shared",true),"Everyone can inspect first-phase evidence");
            Check(e.Owners.Count==0 && e.Found.All(f=>f.Contains("shared")),"First investigation records remain without world pickup");
            e.Publish(0,"shared");r.Begin(RoundPhase.Discussion1);
            Check(!r.CanCollect && !r.CanTransfer && r.CanShare && !r.DiscoverEvidence(e,0,"other",true),"First discussion can publish but cannot acquire evidence");
            Check(!e.Offer(0,"shared",1),"Unowned first-phase evidence cannot be transferred");
            r.Begin(RoundPhase.InvestigationDiscussion2);
            Check(r.CanCollect && r.CanTransfer && r.DiscoverEvidence(e,2,"shared",true),"Earlier discovery can be collected in the final investigation");
            Check(e.Owners["shared"]==2 && !r.DiscoverEvidence(e,1,"shared",true),"Final investigation has one collector");
            Check(e.Found.All(f=>f.Contains("shared")) && e.Public.Contains("shared"),"Collection preserves existing records and public information");
            Check(r.DiscoverEvidence(e,1,"observation",false) && !e.Owners.ContainsKey("observation"),"Non-transferable observations stay in the world");
            Check(e.Offer(2,"shared",1) && e.Accept(1,"shared") && e.Owners["shared"]==1,"Final investigation allows ownership transfer");
            r.Begin(RoundPhase.FinalVote);Check(!r.CanCollect && !r.CanTransfer && !r.DiscoverEvidence(e,0,"late",true),"Voting cannot acquire evidence");
            r=new RoundRules();Check(!r.Choose(0,0),"Roles cannot be selected before the background");
            for(int i=0;i<4;i++)Check(r.ToggleReady(i),"Room readiness does not require a role");
            Check(r.AllParticipantsReady && !r.AllReady && r.NextPhase==RoundPhase.Background,"Ready room advances to background before role selection");
            r.Begin(r.NextPhase);Check(r.IsSharedReading && !r.CanMove && r.Read.All(x=>!x),"Background waits for reading confirmations");
            for(int i=0;i<4;i++)Check(r.ConfirmReading(i),"Every player confirms the shared background");
            Check(r.Read.All(x=>x) && r.NextPhase==RoundPhase.CharacterSelection,"Background leads to role selection");
            r.Begin(r.NextPhase);Check(r.Ready.All(x=>!x) && !r.ToggleReady(0) && !r.ConfirmReading(0),"Character selection resets readiness and requires a role");
            for(int i=0;i<4;i++){Check(r.Choose(i,i),"Choose a unique role after background");r.ToggleReady(i);}
            Check(r.AllReady && r.NextPhase==RoundPhase.RoleReading,"Selected roles ready for private briefs");
            r.Begin(r.NextPhase);Check(r.Read.All(x=>!x),"Background confirmations do not skip private reading");
            for(int i=0;i<4;i++)r.ConfirmReading(i);
            Check(r.NextPhase==RoundPhase.RulesBriefing,"Private reading leads to shared rules");
            r.Begin(r.NextPhase);Check(r.IsSharedReading && r.Read.All(x=>!x) && !r.CanMove,"Private confirmations do not skip rules or unlock movement");
            for(int i=0;i<4;i++)r.ConfirmReading(i);
            Check(r.Read.All(x=>x) && r.NextPhase==RoundPhase.Prologue,"Confirmed rules lead to the prologue");
            r.Begin(r.NextPhase);Check(!r.CanMove && !r.IsReading,"Prologue does not unlock movement or reading confirmation");
            for(int line=0;line<PrologueScript.Lines.Length;line++)
            {
                int reader=PrologueScript.At(line).readerRole;
                for(int wrong=0;wrong<4;wrong++)if(wrong!=reader)Check(!r.AdvancePrologue(wrong,line),"Other readers cannot advance a line");
                Check(!r.AdvancePrologue(reader,line+1),"Out-of-order line rejected");
                Check(r.AdvancePrologue(reader,line),"Designated reader advances line");
                Check(!r.AdvancePrologue(reader,line),"Repeated line rejected");
            }
            Check(r.PrologueComplete && r.NextPhase==RoundPhase.Investigation1,"Completed prologue leads to investigation");
            r.Begin(r.NextPhase);Check(r.CanMove && !r.IsReading && !r.ConfirmReading(0),"Investigation starts only after introductions");
            Debug.Log("PASS: round rules, ballot guards, penalty, runoff, timeout and evidence ownership/history/public separation.");
        }

        private static NetworkManager[] clients;
        private static RoundSnapshot[] views;
        private static RoundSession session;
        private static double next,started;
        private static int step;
        private static string item;
        private static double pausedRemaining;
        private static bool sawBlackLoading,sawLoadProgress,sawSpinnerMotion;
        private static Quaternion? firstSpinnerRotation;
        private static ThreadPriority originalLoadingPriority;
        private static bool roleReviewChecked;
        private static bool dialogueChecked;
        private static bool clothingChecked;
        private static NpcDialogueVerification dialogueFixture;
        private static int startingCount;
        private static int prologueGuardStep=-1;
        private static int epilogueGuardStep=-1;
        public static bool Running {get;private set;}
        public static bool CleaningUp {get;private set;}
        private static double cleanupStarted;
        [MenuItem("Mumi/Round Flow/Run Four Client Smoke Test (Play Mode)")]
        public static void StartNetwork()
        {
            Check(Application.isPlaying,"Enter Play mode in MainMenu first");
            Check(!Running && !CleaningUp,"Previous smoke test is still running or shutting down");Rules();
            session=RoundSession.Instance;Check(session!=null,"Round session missing");Check(!session.Manager.IsListening,"Stop current room first");
            startingCount=session.settings.roles.Sum(r=>r.startingEvidence?.Length??0);
            VillageInvestigationNetworkVerification.Reset();
            PrologueVerification.Reset();prologueGuardStep=-1;
            epilogueGuardStep=-1;
            Check(session.StartRoom(true,"127.0.0.1",17879),"Host start");
            clients=new NetworkManager[3];views=new RoundSnapshot[3];step=0;item=null;
            sawBlackLoading=sawLoadProgress=sawSpinnerMotion=roleReviewChecked=dialogueChecked=clothingChecked=false;firstSpinnerRotation=null;originalLoadingPriority=Application.backgroundLoadingPriority;
            for(int i=0;i<3;i++)
            {
                int index=i;var go=new GameObject("Round Test Client "+i);UnityEngine.Object.DontDestroyOnLoad(go);
                var transport=go.AddComponent<UnityTransport>();transport.SetConnectionData("127.0.0.1",17879);
                transport.DisconnectTimeoutMS=session.settings.sceneLoadTimeoutSeconds*1000;
                var client=go.AddComponent<NetworkManager>();clients[i]=client;
                client.NetworkConfig=new NetworkConfig{NetworkTransport=transport,EnableSceneManagement=false,ConnectionApproval=true,PlayerPrefab=null};
                client.NetworkConfig.ConnectionData=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new RoundIdentity{token=RoundClientIdentity.TokenForProfile("instance:Player"+(i+2)),name="검증 참가자 "+(i+2)}));
                foreach(var list in session.Manager.NetworkConfig.Prefabs.NetworkPrefabsLists)client.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
                client.OnClientConnectedCallback+=id=>
                {
                    client.CustomMessagingManager.RegisterNamedMessageHandler("Mumi.Round.Snapshot.v1",(sender,reader)=>
                    {
                        reader.ReadValueSafe(out string json);views[index]=RoundSnapshot.FromJson(json);
                        if(!views[index].players[views[index].slot].loaded)
                            SendClient(index,"loaded",id:views[index].scene);
                    });
                    SendClient(index,"sync");
                };
                Check(client.StartClient(),"Client start "+i);
            }
            started=EditorApplication.timeSinceStartup;next=started+1;Running=true;
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        private static void SendClient(int index,string kind,int value=0,string id=null)
        {
            var c=clients[index];if(!c.IsConnectedClient)return;
            string json=JsonUtility.ToJson(new RoundCommand{kind=kind,value=value,id=id,epoch=views[index]?.epoch??0});
            using(var writer=new FastBufferWriter(json.Length*2+16,Allocator.Temp))
            {writer.WriteValueSafe(json);c.CustomMessagingManager.SendNamedMessage("Mumi.Round.Command.v1",0,writer,NetworkDelivery.ReliableFragmentedSequenced);}
        }
        private static void Host(string kind,int value=0,string id=null)=>session.Send(new RoundCommand{kind=kind,value=value,id=id});
        private static void Tick()
        {
            if(!Running)return;
            if(Application.isPlaying && session!=null && session.IsSceneLoading)
            {
                var ui=session.GetComponent<JoseonRoundUI>();
                sawBlackLoading|=ui.Canvas.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.name=="Full Screen Loading Blackout" && i.color==Color.black);
                sawLoadProgress|=session.SceneLoadProgress>0 && session.SceneLoadProgress<1;
                var spinner=ui.Canvas.GetComponentInChildren<JoseonLoadingSpinner>();
                if(spinner!=null)
                {
                    if(firstSpinnerRotation==null)firstSpinnerRotation=spinner.transform.localRotation;
                    else sawSpinnerMotion|=Quaternion.Angle(firstSpinnerRotation.Value,spinner.transform.localRotation)>5;
                }
            }
            if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.4;
            var phaseConfirmation=session?.GetComponent<JoseonRoundUI>();
            if(phaseConfirmation?.PhaseConfirmationOpen==true){phaseConfirmation.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="Confirm Phase Transition").onClick.Invoke();return;}
            try
            {
                Check(Application.isPlaying,"Play mode ended");Check(EditorApplication.timeSinceStartup-started<300,"Smoke test timeout at step "+step);
                var v=session.View;if(v==null || (step<90 && clients.Any(c=>!c.IsConnectedClient)) || views.Any(s=>s==null))return;
                if(v.phase!=RoundPhase.Reveal)Check((v.scores?.Length??0)==0&&views.Where(s=>s.phase!=RoundPhase.Reveal).All(s=>(s.scores?.Length??0)==0),"Goal scores remain absent from host and clients before Reveal");
                if(v.loading)return;
                switch(step)
                {
                    case 0:if(v.players.Any(p=>p==null || !p.loaded))return;Check(session.Manager.ConnectedClients.Count==4 && v.players.All(p=>p.role<0),"4 clients join before selecting roles");Host("ready");for(int i=0;i<3;i++)SendClient(i,"ready");step++;break;
                    case 1:
                        if(v.phase!=RoundPhase.Background || !views.All(s=>s.phase==RoundPhase.Background))return;
                        Check(v.scene==session.settings.lobbyScene && v.readingBody==session.settings.backgroundText && string.IsNullOrEmpty(v.brief),"Shared background precedes roles and map loading");
                        var backgroundButton=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Complete Shared Reading");
                        if(backgroundButton==null)return;backgroundButton.onClick.Invoke();for(int i=0;i<3;i++)SendClient(i,"read");step=14;break;
                    case 14:
                        if(v.phase!=RoundPhase.CharacterSelection || !views.All(s=>s.phase==RoundPhase.CharacterSelection))return;
                        Check(v.players.All(p=>!p.ready),"Character selection has fresh readiness");
                        Host("choose",0);for(int i=0;i<3;i++)SendClient(i,"choose",i+1);step=15;break;
                    case 15:
                        if(v.players.Any(p=>p.role<0))return;
                        Check(string.IsNullOrEmpty(v.brief) && views.All(s=>string.IsNullOrEmpty(s.brief)),"Private role sheets stay hidden until selection ends");
                        Host("ready");for(int i=0;i<3;i++)SendClient(i,"ready");step=2;break;
                    case 2:if(v.players.Any(p=>!p.ready || !p.loaded))return;Host("start");step++;break;
                    case 3:
                        if(v.phase!=RoundPhase.RoleReading)return;
                        var roleUI=session.GetComponent<JoseonRoundUI>();
                        var readButton=roleUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Complete Role Reading");
                        if(readButton==null)return;
                        Check(roleUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.name=="Full Screen Loading Blackout" && i.color==Color.black),"Role reading fully hides the map");
                        Check(roleUI.RoleReadingSource==JoseonRoundUI.ReadingText(v.brief),"Only local player's private role brief is displayed");
                        Check(sawBlackLoading && sawLoadProgress && sawSpinnerMotion,"Opaque loading overlay, measured progress and unscaled spinner");
                        Check(!session.IsSceneLoading && session.SceneLoadProgress==1 && Application.backgroundLoadingPriority==originalLoadingPriority,"Loading completes and restores background priority");
                        for(int i=0;i<3;i++)Check(views[i].brief==session.settings.roles[i+1].brief && views[i].culprit==-1 && string.IsNullOrEmpty(views[i].revelation),"Private role snapshot and hidden ending");
                        Check(session.Manager.ConnectedClients.Values.All(c=>c.PlayerObject!=null),"4 players spawned");
                        Check(session.Evidence.Owners.Count==startingCount,"Starting possession is granted once before investigation");
                        for(int slot=0;slot<4;slot++)
                            foreach(var initial in session.settings.roles[slot].startingEvidence??Array.Empty<DiscoveryItem>())
                            {
                                Check(session.Evidence.Owners[initial.Id]==slot && session.Evidence.Found[slot].Contains(initial.Id),"Starting evidence belongs to its selected role");
                                Check(Enumerable.Range(0,4).Where(other=>other!=slot).All(other=>!session.Evidence.Found[other].Contains(initial.Id)),"Starting evidence is private");
                            }
                        readButton.onClick.Invoke();for(int i=0;i<3;i++)SendClient(i,"read");step=30;break;
                    case 30:
                        if(v.phase!=RoundPhase.RulesBriefing || !views.All(s=>s.phase==RoundPhase.RulesBriefing))return;
                        Check(v.players.All(p=>!p.read) && !session.MovementAllowed && v.readingBody==session.settings.rulesText,"Rules follow private reading with fresh acknowledgements and locked movement");
                        var rulesButton=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Complete Shared Reading");
                        if(rulesButton==null)return;
                        var nextRules=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Next Rules Page");
                        if(nextRules!=null && nextRules.interactable){nextRules.onClick.Invoke();break;}
                        rulesButton.onClick.Invoke();for(int i=0;i<3;i++)SendClient(i,"read",session.settings.GetRulesPages().Length);step=31;break;
                    case 31:
                        if(v.phase==RoundPhase.Investigation1){step=4;break;}
                        if(v.phase!=RoundPhase.Prologue || v.loading || v.paused || !views.All(s=>s.phase==RoundPhase.Prologue && s.prologueStep==v.prologueStep))return;
                        if(v.prologueStep==0 && v.prologueElapsed<1)
                        {
                            Check(!session.MovementAllowed && !session.InspectionAllowed,"Prologue locks investigation controls");
                            Host("advance");SendClient(0,"prologueNext",v.prologueStep);return;
                        }
                        var prologueLine=PrologueScript.At(v.prologueStep);
                        if(v.prologueElapsed<prologueLine.minimumSeconds+.3f)return;
                        PrologueVerification.Observe(session);
                        if(prologueGuardStep!=v.prologueStep)
                        {
                            prologueGuardStep=v.prologueStep;
                            Host("advance");
                            int wrong=(prologueLine.readerRole+1)%4;
                            if(wrong==0)Host("prologueNext",v.prologueStep);else SendClient(wrong-1,"prologueNext",v.prologueStep);
                            return;
                        }
                        if(prologueLine.readerRole==0)Host("prologueNext",v.prologueStep);
                        else SendClient(prologueLine.readerRole-1,"prologueNext",v.prologueStep);
                        break;
                    case 4:
                        if(v.phase!=RoundPhase.Investigation1)return;Check(session.MovementAllowed,"Investigation movement");
                        if(!clothingChecked){SendClient(0,"discover",id:MagistrateObservationSetup.ItemId);step=48;break;}
                        if(!roleReviewChecked){session.OpenRoleBrief();step=40;break;}
                        if(!dialogueChecked)
                        {
                            Check(!v.includeProvisionalEvidence,"Confirmed-story regression excludes prototype content");
                            Check(UnityEngine.Object.FindObjectsByType<ProvisionalEvidenceGroup>(FindObjectsInactive.Include,FindObjectsSortMode.None).All(g=>!g.gameObject.activeSelf),"Provisional stands are hidden in confirmed mode");
                            var pending=session.settings.evidence.FirstOrDefault(e=>e.provisional);
                            if(pending!=null)Host("discover",id:pending.item.Id);
                            Check(session.Evidence.Found.All(f=>!f.Any(id=>session.settings.evidence.Any(e=>e.provisional && e.item.Id==id))),"Server refuses every provisional discovery request");
                            dialogueFixture=new NpcDialogueVerification(session);Host("talk",id:NpcDialogueVerification.NpcId);step=43;break;
                        }
                        var door=UnityEngine.Object.FindFirstObjectByType<SceneDoorNetwork>();Check(door!=null && door.doors.Length>0 && door.doors.All(d=>d.gameObject.activeInHierarchy),"Active village doors rebound without archived map doors");door.doors[0].SetOpen(true,true);
                        var clue=UnityEngine.Object.FindObjectsByType<InspectableObject>(FindObjectsSortMode.None).First(o=>o.Item!=null && o.Item.Id=="VL_WRAPPED_OBJECT");
                        item=clue.Item.Id;var player=session.Manager.LocalClient.PlayerObject;
                        player.GetComponent<SampleNetworkPlayer>().enabled=false;player.GetComponent<CharacterController>().enabled=false;
                        var eyeOffset=player.GetComponentInChildren<Camera>(true).transform.position-player.transform.position;
                        Vector3 approach=Vector3.zero;bool reachable=false;
                        for(int direction=0;direction<16;direction++)
                        {
                            var candidate=clue.transform.position+Quaternion.Euler(0,direction*22.5f,0)*Vector3.forward*1.2f;
                            candidate.y=Terrain.activeTerrain.SampleHeight(candidate)+Terrain.activeTerrain.transform.position.y+.06f;
                            if(!clue.CanInspectFrom(candidate+eyeOffset,3.5f,player.transform))continue;
                            approach=candidate;reachable=true;break;
                        }
                        Check(reachable,"Current clue placement has a reachable approach");
                        player.GetComponent<SampleOwnerNetworkTransform>().Teleport(approach,Quaternion.identity,Vector3.one);
                        Physics.SyncTransforms();Host("discover",id:item);step++;break;
                    case 40:
                        var reviewUI=session.GetComponent<JoseonRoundUI>();
                        var back=reviewUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Return to Evidence");
                        if(back==null)return;
                        Check(session.RoleBriefOpen && session.HasOverlay,"Reopened role brief blocks world input");
                        Check(reviewUI.RoleReadingSource==JoseonRoundUI.ReadingText(v.brief),"Reopened brief stays private");
                        back.onClick.Invoke();Check(!session.RoleBriefOpen && session.PanelOpen,"Role brief returns to evidence menu");
                        session.TogglePanel();Check(!session.PanelOpen,"Esc closes notebook into village");
                        session.ToggleNotebook();Check(session.PanelOpen && !session.SettingsPanelOpen,"Tab opens unified notebook");step=41;break;
                    case 41:
                        var notebookUI=session.GetComponent<JoseonRoundUI>();
                        if(!notebookUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().Any(b=>b.name=="Notebook Settings"))return;
                        Check(notebookUI.HandlesCurrentScreen && session.HasOverlay,"Notebook uses themed Canvas and blocks world input");
                        notebookUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="Notebook Settings").onClick.Invoke();step=42;break;
                    case 42:
                        var settingsUI=session.GetComponent<JoseonRoundUI>();
                        if(!settingsUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().Any(b=>b.name=="Settings Notebook"))return;
                        Check(session.SettingsPanelOpen && settingsUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Slider>().Length==3,"In-game settings share volume, sensitivity and UI scale controls");
                        settingsUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="Settings Notebook").onClick.Invoke();
                        Check(session.PanelOpen && !session.SettingsPanelOpen,"Settings returns to notebook");
                        session.ToggleNotebook();Check(!session.HasOverlay,"Tab closes notebook and restores world input");
                        session.TogglePanel();Check(session.SettingsPanelOpen && session.HasOverlay,"Esc in village opens settings");
                        session.TogglePanel();Check(!session.HasOverlay,"Esc closes settings");
                        roleReviewChecked=true;step=4;break;
                    case 43:
                        if(v.dialogue==null)return;
                        Check(v.dialogue.questions.Length==1 && v.dialogue.questions[0].id==NpcDialogueVerification.BasicId,"NPC hides role-locked and prerequisite-locked questions");
                        Check(views.All(s=>s.dialogue==null),"NPC conversation is private to the requesting participant");
                        Host("discover",id:NpcDialogueVerification.BasicId);Host("question",id:NpcDialogueVerification.PrivateId);
                        SendClient(0,"question",id:NpcDialogueVerification.BasicId);step=44;break;
                    case 44:
                        Check(!session.Evidence.Found.Any(f=>f.Contains(NpcDialogueVerification.BasicId) || f.Contains(NpcDialogueVerification.PrivateId)),"Direct discovery and forged/locked dialogue requests rejected");
                        var question=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="NPC Question "+NpcDialogueVerification.BasicId);
                        if(question==null)return;question.onClick.Invoke();step=45;break;
                    case 45:
                        if(!v.found.Any(e=>e.id==NpcDialogueVerification.BasicId))return;
                        Check(!session.Evidence.Owners.ContainsKey(NpcDialogueVerification.BasicId) && views.All(s=>s.found.All(e=>e.id!=NpcDialogueVerification.BasicId)),"Testimony is private and never owned");
                        Check(v.dialogue?.answerId==NpcDialogueVerification.BasicId && v.dialogue.answer=="Synthetic private testimony: "+NpcDialogueVerification.BasicId,"Answer remains visible in the private conversation");
                        session.ToggleNotebook();Check(session.PanelOpen,"Tab opens notebook after testimony");session.ToggleNotebook();Host("talk",id:NpcDialogueVerification.NpcId);step=46;break;
                    case 46:
                        if(v.dialogue==null)return;
                        Check(v.dialogue.questions.Any(q=>q.id==NpcDialogueVerification.PrivateId) && v.dialogue.questions.All(q=>q.id!=NpcDialogueVerification.DeniedId),"Prerequisite unlock preserves role restriction");
                        dialogueFixture.MoveOutOfRange();Host("question",id:NpcDialogueVerification.PrivateId);step=47;break;
                    case 47:
                        Check(!session.Evidence.Found[0].Contains(NpcDialogueVerification.PrivateId) && v.dialogue==null,"Server rechecks NPC distance at answer time");
                        step=70;break;
                    case 70:
                        if(VillageInvestigationNetworkVerification.Tick(session,views)){dialogueChecked=true;step=4;}
                        break;
                    case 48:
                        if(!views[0].found.Any(e=>e.id==MagistrateObservationSetup.ItemId))return;
                        Check(session.Evidence.Found[1].Contains(MagistrateObservationSetup.ItemId) && !session.Evidence.Found[0].Contains(MagistrateObservationSetup.ItemId),"Another player privately observes magistrate clothing");
                        Check(!session.Evidence.Owners.ContainsKey(MagistrateObservationSetup.ItemId),"Player clothing cannot be collected");
                        clothingChecked=true;step=4;break;
                    case 5:Check(session.Evidence.Found[0].Contains(item) && session.Evidence.Owners.Count==startingCount && v.collected.Length==startingCount,"First investigation records evidence without collecting it");Host("advance");step++;break;
                    case 6:
                        if(v.phase!=RoundPhase.Discussion1)return;
                        Check(!session.MovementAllowed && session.HasOverlay,"Discussion movement and look locked");
                        var discussionUI=session.GetComponent<JoseonRoundUI>();
                        var select=discussionUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Select Evidence "+item);
                        if(select==null)return;
                        Check(discussionUI.Canvas.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.name=="Full Screen Loading Blackout" && i.color==Color.black),"Discussion hides world behind opaque blackout");
                        session.TogglePanel();Check(session.HasOverlay && discussionUI.HandlesCurrentScreen,"Esc cannot uncover the map in discussion");
                        select.onClick.Invoke();step=60;break;
                    case 60:
                        var highlight=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b=>b.name=="Highlight Evidence");
                        if(highlight==null)return;
                        highlight.onClick.Invoke();Check(session.View.highlighted?.id==item && session.HighlightCooldown>0,"Actual highlight button publishes evidence with cooldown");step=61;break;
                    case 61:
                        if(!views.All(s=>s.highlighted!=null && s.highlighted.id==item))return;
                        Check(session.Evidence.Public.Contains(item) && views.All(s=>s.highlightedBy==0 && s.highlightRevision==1),"All clients share presenter, evidence and revision");
                        SendClient(0,"highlight",id:session.settings.evidence.First(e=>e.item.Id!=item && session.settings.IsEvidenceAvailable(e,false)).item.Id);
                        Host("highlight",id:item);step=62;break;
                    case 62:
                        Check(v.highlightRevision==1,"Cooldown rejects repeated highlight requests");
                        if(session.HighlightCooldown>0)return;
                        SendClient(0,"highlight",id:session.settings.evidence.First(e=>e.item.Id!=item && session.settings.IsEvidenceAvailable(e,false)).item.Id);step=63;break;
                    case 63:
                        Check(v.highlightRevision==1,"Undiscovered evidence cannot be highlighted after cooldown");
                        SendClient(0,"highlight",id:item);step=64;break;
                    case 64:
                        if(!views.All(s=>s.highlightRevision==2))return;
                        Check(v.highlightRevision==2 && v.highlightedBy==1 && views.All(s=>s.highlightedBy==1),"Any player can re-present public evidence");step=7;break;
                    case 7:Check(session.Evidence.Public.Contains(item),"Public evidence");Host("offer",1,item);step++;break;
                    case 8:Check(session.Evidence.Offers.Count==0 && !views[0].found.Any(e=>e.incoming),"First discussion rejects transfer offers");SendClient(0,"accept",id:item);step++;break;
                    case 9:
                        Check(session.Evidence.Owners.Count==startingCount && session.Evidence.Found[0].Contains(item),"First discussion retains records without new ownership");
                        clients[0].Shutdown();step=90;break;
                    case 90:
                        if(!v.paused)return;pausedRemaining=v.deadline-v.serverTime;step=91;next=EditorApplication.timeSinceStartup+1.2;break;
                    case 91:
                        Check(v.paused && Math.Abs(pausedRemaining-(v.deadline-v.serverTime))<.75,"Disconnected player pauses timer");
                        Check(clients[0].StartClient(),"Reconnect transport");step=92;break;
                    case 92:
                        if(v.paused || !v.players[1].loaded)return;
                        Check(v.highlighted?.id==item && views[0].highlighted?.id==item,"Reconnection restores shared evidence board");
                        Check(v.players[1].role==1 && session.Evidence.Owners.Count==startingCount && session.Evidence.Found[0].Contains(item),"Reconnect preserves seat and first-phase evidence records");
                        Check(views[0].found.Any(e=>e.id==MagistrateObservationSetup.ItemId),"Reconnect restores player observation record");
                        Host("advance");step=10;break;
                    case 10:if(v.phase!=RoundPhase.SuspicionVote)return;Check(v.highlighted==null,"Shared highlight clears at phase end");Host("vote",1);for(int i=0;i<3;i++)SendClient(i,"vote",0);step++;break;
                    case 11:
                        if(v.phase!=RoundPhase.InvestigationDiscussion2)return;Check(v.penalty==0 && session.MovementAllowed,"Suspicion penalty and second investigation");
                        Check(UnityEngine.Object.FindFirstObjectByType<SceneDoorNetwork>().doors[0].IsOpen,"Door state persisted across discussion");
                        var remaining=UnityEngine.Object.FindObjectsByType<InspectableObject>(FindObjectsSortMode.None).First(o=>o.Item?.Id==item);
                        Check(remaining.GetComponentsInChildren<Collider>().Any(c=>c.enabled),"Evidence remains available until final investigation");
                        Host("discover",id:item);step=110;break;
                    case 110:
                        if(!views.All(s=>s.collected.Contains(item)))return;
                        Check(session.Evidence.Owners[item]==0 && session.Evidence.Found[0].Contains(item) && session.Evidence.Public.Contains(item),"Final investigation collects an earlier discovery and preserves public information");
                        var pickup=UnityEngine.Object.FindObjectsByType<RoundEvidencePickup>(FindObjectsSortMode.None).First(p=>p.itemId==item);
                        Check(pickup.GetComponentsInChildren<Renderer>().All(r=>!r.enabled) && pickup.GetComponentsInChildren<Collider>().All(c=>!c.enabled),"Collected evidence disappears from world");
                        Host("offer",1,item);step=111;break;
                    case 111:
                        if(!views[0].found.Any(e=>e.id==item && e.incoming))return;
                        SendClient(0,"accept",id:item);step=112;break;
                    case 112:
                        if(!session.Evidence.Owners.TryGetValue(item,out int finalOwner) || finalOwner!=1)return;
                        Check(session.Evidence.Found[0].Contains(item) && session.Evidence.Found[1].Contains(item),"Final investigation transfer preserves both players records");
                        Host("advance");step=12;break;
                    case 12:if(v.phase!=RoundPhase.FinalVote)return;Host("vote",2);SendClient(0,"vote",2);SendClient(1,"vote",3);SendClient(2,"vote",2);step++;break;
                    case 13:
                        if(v.phase==RoundPhase.Epilogue)
                        {
                            if(v.loading || v.paused || !views.All(s=>s.phase==RoundPhase.Epilogue && s.epilogueStep==v.epilogueStep))return;
                            Check(v.epilogue!=null && views.All(s=>JsonUtility.ToJson(s.epilogue)==JsonUtility.ToJson(v.epilogue)),"All clients receive identical frozen ending plan");
                            var endingLine=v.epilogue.At(v.epilogueStep);if(v.epilogueElapsed<endingLine.minimumSeconds+.3f)return;
                            EpilogueVerification.Observe(session);
                            if(epilogueGuardStep!=v.epilogueStep)
                            {
                                epilogueGuardStep=v.epilogueStep;Host("advance");int wrong=(endingLine.readerRole+1)%4;
                                if(wrong==0)Host("epilogueNext",v.epilogueStep);else SendClient(wrong-1,"epilogueNext",v.epilogueStep);return;
                            }
                            if(endingLine.readerRole==0)Host("epilogueNext",v.epilogueStep);else SendClient(endingLine.readerRole-1,"epilogueNext",v.epilogueStep);
                            return;
                        }
                        if(v.phase!=RoundPhase.Reveal)return;Check(v.accused==2 && v.culprit==2 && v.tallies[0]==1 && v.tallies[2]==3,"Final tally and reveal");
                        Check(dialogueChecked,"NPC dialogue regression completed");
                        Debug.Log("PASS: NPC private question UI, role and prerequisite filtering, forged request guards, private non-transferable testimony and answer-time distance validation.");
                        Check(views.All(s=>s.phase==RoundPhase.Reveal && s.accused==2),"All clients received reveal");
                        if(!session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.name=="Final Scores Heading"))return;
                        GoalScoringVerification.Network(session,views);
                        Finish(true,"PASS: unified notebook open/close, settings navigation and three sliders, Escape world-input restoration, four-client lobby, roles, private briefs, scene acknowledgements, player spawning, investigation/discussion permissions, first investigation record-only discovery, final investigation pickup and transfer, public information, opaque discussion desk, actual highlight button, shared highlight/presenter, cooldown guards, restored shared board, accepted transfer, disconnect timer pause, reconnect seat/role/evidence restoration, door persistence, suspicion penalty and final reveal.");break;
                }
            }
            catch(Exception ex){Finish(false,ex.ToString());}
        }
        private static void Finish(bool success,string text)
        {
            Running=false;EditorApplication.update-=Tick;
            dialogueFixture?.Dispose();dialogueFixture=null;
            Directory.CreateDirectory("Artifacts/RoundFlow");File.WriteAllText("Artifacts/RoundFlow/network-smoke.txt",text);
            if(success)Debug.Log(text);else Debug.LogError(text);
            // Shutdown is deferred until NGO's next network update. Destroying the
            // GameObject here can dispose its transport before NGO disconnects it.
            foreach(var c in clients)if(c!=null)c.Shutdown();
            CleaningUp=true;cleanupStarted=EditorApplication.timeSinceStartup;
            EditorApplication.update-=Cleanup;EditorApplication.update+=Cleanup;
        }
        private static void Cleanup()
        {
            if(!Application.isPlaying)
            {CleaningUp=false;EditorApplication.update-=Cleanup;return;}
            if(clients.Any(c=>c!=null && (c.IsListening || c.ShutdownInProgress)))
            {
                if(EditorApplication.timeSinceStartup-cleanupStarted>15)
                {
                    CleaningUp=false;EditorApplication.update-=Cleanup;
                    const string failure="FAIL: smoke-test clients did not finish shutdown within 15 seconds; objects were retained for diagnosis.";
                    File.AppendAllText("Artifacts/RoundFlow/network-smoke.txt","\n"+failure);Debug.LogError(failure);
                }
                return;
            }
            foreach(var c in clients)if(c!=null)UnityEngine.Object.Destroy(c.gameObject);
            clients=Array.Empty<NetworkManager>();
            if(session!=null)session.Leave();
            CleaningUp=false;EditorApplication.update-=Cleanup;
            File.AppendAllText("Artifacts/RoundFlow/network-smoke.txt","\nPASS: test clients completed deferred NGO shutdown before destruction.");
        }
    }
}
