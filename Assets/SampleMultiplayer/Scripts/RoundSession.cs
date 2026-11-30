using System;
using System.Collections;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mumi.SampleMultiplayer
{
    [Serializable] public sealed class RoundCommand
    {public string kind, id;public int value, epoch;}
    [Serializable] public sealed class RoundPlayerView
    {public string name;public int role=-1;public bool connected,ready,read,loaded,voted;}
    [Serializable] public sealed class RoundEvidenceView
    {public string id,name,description;public bool owned,incoming,discovered;}
    [Serializable] public sealed class RoundSnapshot
    {
        public RoundPhase phase;
        public int epoch,slot=-1,penalty=-1,accused=-1,culprit=-1;
        public string scene,brief,revelation,notice,readingTitle,readingBody;
        public RoundGuidePage[] readingPages=Array.Empty<RoundGuidePage>();
        public bool paused,loading,runoff,solo;
        public bool includeProvisionalEvidence;
        public double deadline,serverTime;
        public RoundPlayerView[] players=new RoundPlayerView[4];
        public int[] tallies=new int[4];
        public bool[] candidates={true,true,true,true};
        public RoundEvidenceView[] found=Array.Empty<RoundEvidenceView>(),published=Array.Empty<RoundEvidenceView>();
        public RoundEvidenceView highlighted;
        public DialogueView dialogue;
        public PlayerScore[] scores=Array.Empty<PlayerScore>();
        public int highlightedBy=-1,highlightRevision;
        public double highlightReadyAt;
        public bool ownVoteSubmitted;
        public int prologueStep;
        public float prologueElapsed;
        public EpiloguePlan epilogue;
        public int epilogueStep;
        public float epilogueElapsed;
        public string[] collected=Array.Empty<string>();
        public static RoundSnapshot FromJson(string json)
        {
            var snapshot=JsonUtility.FromJson<RoundSnapshot>(json);
            if(snapshot==null)return null;
            // JsonUtility writes null nested serializable objects as empty objects.
            if(string.IsNullOrEmpty(snapshot.dialogue?.npcId))snapshot.dialogue=null;
            if(string.IsNullOrEmpty(snapshot.highlighted?.id))snapshot.highlighted=null;
            if(snapshot.scores==null)snapshot.scores=Array.Empty<PlayerScore>();
            if(snapshot.epilogue?.lines==null || snapshot.epilogue.lines.Length==0)snapshot.epilogue=null;
            return snapshot;
        }
    }
    [Serializable] public sealed class RoundIdentity {public string token,name;}

    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(NetworkManager),typeof(UnityTransport))]
    public sealed partial class RoundSession : MonoBehaviour
    {
        public static RoundSession Instance {get;private set;}
        public RoundSettings settings;
        public RoundSnapshot View {get;private set;}
        public RoundRules Rules {get;private set;}=new RoundRules();
        public EvidenceLedger Evidence {get;private set;}=new EvidenceLedger();
        public NetworkManager Manager {get;private set;}
        public bool MovementAllowed => View!=null && !View.paused && !View.loading &&
            (View.phase==RoundPhase.Investigation1 || View.phase==RoundPhase.InvestigationDiscussion2);
        public bool InspectionAllowed => MovementAllowed;
        public bool PanelOpen {get;private set;}
        private const string CommandMessage="Mumi.Round.Command.v1", SnapshotMessage="Mumi.Round.Snapshot.v1";
        private sealed class Seat
        {public string token,name,loaded="",dialogue,dialogueAnswer;public ulong client;public bool connected,virtualSeat;public double commandWindow;public int commandCount;}
        private readonly Seat[] seats=new Seat[4];
        private CustomMessagingManager messaging;
        private string localScene="",desiredScene="",error="",address="127.0.0.1",port="7777",playerName="나그네";
        private bool sceneLoading,leaving,wasListening;
        private int epoch;
        private double deadline;
        private bool waitingScene;
        private bool finishingScene;
        private bool startingEvidenceGranted;
        private PlayerScore[] finalScores=Array.Empty<PlayerScore>();
        public bool IsSceneLoading => sceneLoading;
        public float SceneLoadProgress {get;private set;}
        public string SceneLoadStatus {get;private set;}="장면을 준비하고 있습니다.";
        private float nextSnapshot,nextSync;
        private string notice="";
        private string highlightedId;
        private int highlightedBy=-1,highlightRevision;
        private double highlightReadyAt;
        private Font font;
        private double receivedAt;
        private float prologueElapsed;
        private bool prologueGathered;
        private EpiloguePlan epiloguePlan;
        private int epilogueStep;
        private float epilogueElapsed;
        private SceneDoorNetwork doorNetwork;
        private JoseonRoundUI themedUI;

        private void Awake()
        {
            if(Instance!=null && Instance!=this){Destroy(gameObject);return;}
            Instance=this;DontDestroyOnLoad(gameObject);
            Manager=GetComponent<NetworkManager>();
            Manager.NetworkConfig.NetworkTransport=GetComponent<UnityTransport>();
            Manager.NetworkConfig.EnableSceneManagement=false;
            Manager.NetworkConfig.ConnectionApproval=true;
            Manager.NetworkConfig.PlayerPrefab=null;
            Manager.ConnectionApprovalCallback=Approve;
            Manager.OnServerStarted+=BindMessages;Manager.OnClientStarted+=BindMessages;
            Manager.OnClientConnectedCallback+=Connected;Manager.OnClientDisconnectCallback+=Disconnected;
            Manager.OnTransportFailure+=TransportFailure;
            localScene=SceneManager.GetActiveScene().name;
            playerName=PlayerPrefs.GetString("Mumi.PlayerName","나그네");
            font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Arial"},20);
            ApplyPreferences();
            themedUI=gameObject.AddComponent<JoseonRoundUI>();themedUI.Initialize(this);
            gameObject.AddComponent<RoundMusicPlayer>();
            gameObject.AddComponent<RoundSoundPlayer>();
            gameObject.AddComponent<PrologueDirector>();
            gameObject.AddComponent<EpilogueDirector>();
            gameObject.AddComponent<SoloInvestigationActors>();
        }
        public bool StartRoom(bool host,string ip="127.0.0.1",ushort number=7777)
        {
            if(Manager.IsListening || Manager.ShutdownInProgress)return false;
            if(settings==null || settings.roles.Length!=4 || settings.roles.Any(r=>r==null || r.playerPrefab==null))
            {error="4인 배역과 플레이어 프리팹 설정을 확인하세요.";return false;}
            if(!settings.ValidateEvidence(out error))return false;
            if(!settings.ValidateScoring(out error))return false;
            if(!System.Net.IPAddress.TryParse(ip,out _)){error="올바른 IP 주소를 입력하세요.";return false;}
            SoloMode=false;
            if(host)finalScores=Array.Empty<PlayerScore>();
            if(host){highlightedId=null;highlightedBy=-1;highlightRevision=0;highlightReadyAt=0;Rules=new RoundRules();Evidence=new EvidenceLedger();startingEvidenceGranted=false;Array.Clear(seats,0,4);epoch=0;deadline=0;notice="";waitingScene=false;}
            string token=RoundClientIdentity.CurrentToken;
            PlayerPrefs.SetString("Mumi.PlayerName",playerName);PlayerPrefs.Save();
            Manager.NetworkConfig.ConnectionData=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new RoundIdentity{token=token,name=playerName}));
            GetComponent<UnityTransport>().SetConnectionData(ip,number,"0.0.0.0");
            GetComponent<UnityTransport>().DisconnectTimeoutMS=Math.Max(30000,settings.sceneLoadTimeoutSeconds*1000);
            leaving=false;error="";View=null;RoleBriefOpen=false;
            bool ok=host?Manager.StartHost():Manager.StartClient();
            wasListening=ok;return ok;
        }
        private void BindMessages()
        {
            if(messaging==Manager.CustomMessagingManager)return;
            messaging=Manager.CustomMessagingManager;
            messaging.RegisterNamedMessageHandler(CommandMessage,ReceiveCommand);
            messaging.RegisterNamedMessageHandler(SnapshotMessage,ReceiveSnapshot);
        }
        private void Approve(NetworkManager.ConnectionApprovalRequest request,NetworkManager.ConnectionApprovalResponse response)
        {
            if(SoloMode){response.Approved=false;response.CreatePlayerObject=false;response.Reason="1인 시연 중인 방에는 참가할 수 없습니다.";return;}
            response.CreatePlayerObject=false;response.Pending=false;response.Approved=false;
            RoundIdentity id=null;
            try {if(request.Payload.Length<=512)id=JsonUtility.FromJson<RoundIdentity>(Encoding.UTF8.GetString(request.Payload));}catch(Exception){}
            if(id==null || id.token==null || id.token.Length!=32){response.Reason="접속 정보가 올바르지 않습니다.";return;}
            int slot=Array.FindIndex(seats,s=>s!=null && s.token==id.token);
            if(slot>=0 && seats[slot].connected){response.Reason="이미 연결된 참가자입니다.";return;}
            if(slot<0)
            {
                if(Rules.Phase!=RoundPhase.Lobby){response.Reason="게임이 진행 중입니다. 기존 참가자만 재접속할 수 있습니다.";return;}
                slot=Array.FindIndex(seats,s=>s==null);
                if(slot<0){response.Reason="방이 가득 찼습니다. 최대 4명입니다.";return;}
                string name=string.IsNullOrWhiteSpace(id.name)?"나그네":id.name.Trim();
                seats[slot]=new Seat{token=id.token,name=name.Substring(0,Math.Min(name.Length,16))};
            }
            seats[slot].client=request.ClientNetworkId;seats[slot].connected=true;seats[slot].loaded="";
            response.Approved=true;
        }
        private int Slot(ulong client)=>Array.FindIndex(seats,s=>s!=null && s.connected && s.client==client);
        private void Connected(ulong client)
        {
            BindMessages();
            if(Manager.IsServer)Broadcast();
            if(client==Manager.LocalClientId)Send(new RoundCommand{kind="sync"});
        }
        private void Disconnected(ulong client)
        {
            if(Manager.IsServer)
            {
                int slot=Slot(client);
                if(slot>=0)
                {
                    if(Rules.Phase==RoundPhase.Lobby){seats[slot]=null;Rules.Roles[slot]=-1;Rules.Ready[slot]=false;}
                    else {seats[slot].connected=false;seats[slot].loaded="";seats[slot].dialogue=null;}
                    Broadcast();
                }
            }
            if(client==Manager.LocalClientId && !Manager.IsServer && !leaving)
                error=string.IsNullOrEmpty(Manager.DisconnectReason)?"연결이 끊겼습니다. 같은 참가자로 다시 접속할 수 있습니다.":Manager.DisconnectReason;
        }
        private void TransportFailure()=>error="연결에 실패했습니다. IP·포트·방화벽을 확인하세요.";
        private void Update()
        {
            HandleSoloShortcut();
            if(Manager.IsListening)
            {
                wasListening=true;BindMessages();
                if(Manager.IsServer)
                {
                    UpdateSoloSeats();
                    bool missing=seats.Any(s=>s==null || !s.connected || s.loaded!=SceneFor(Rules.Phase));
                    bool loaded=seats.All(s=>s!=null && s.connected && s.loaded==SceneFor(Rules.Phase));
                    if(Rules.Phase==RoundPhase.Prologue && loaded && !waitingScene)prologueElapsed+=Time.unscaledDeltaTime;
                    if(Rules.Phase==RoundPhase.Epilogue && loaded && !waitingScene)epilogueElapsed+=Time.unscaledDeltaTime;
                    if(Rules.Phase==RoundPhase.Prologue && !prologueGathered && Rules.PrologueStep>=PrologueScript.GatherStep &&
                        (Rules.PrologueStep>PrologueScript.GatherStep || prologueElapsed>=.65f) && loaded && !waitingScene)
                    {
                        var stage=FindFirstObjectByType<PrologueStage>();
                        if(stage!=null)
                        {
                            foreach(var client in Manager.ConnectedClients.Values)
                            {
                                int slot=Slot(client.ClientId);if(slot<0 || client.PlayerObject==null)continue;
                                int role=Rules.Roles[slot];if(role<0 || role>=stage.playerMarks.Length || stage.playerMarks[role]==null)continue;
                                var mark=stage.playerMarks[role];client.PlayerObject.GetComponent<SampleNetworkPlayer>().PlaceForPrologueRpc(mark.position,mark.rotation);
                            }
                            prologueGathered=true;
                        }
                    }
                    if(Rules.Phase==RoundPhase.Lobby && loaded && Rules.AllParticipantsReady)Transition(RoundPhase.Background);
                    if(Rules.Phase!=RoundPhase.Lobby && waitingScene && loaded && !finishingScene)
                        StartCoroutine(FinishScenePreparation());
                    if(Rules.Phase!=RoundPhase.Lobby && Rules.Phase!=RoundPhase.Reveal)
                    {
                        if(missing || waitingScene){if(deadline>0)deadline+=Time.unscaledDeltaTime;}
                        else if((Rules.IsReading && Rules.Read.All(x=>x)) || (Rules.IsVote && Rules.AllVoted) || (deadline>0 && Now>=deadline))Advance();
                    }
                    if(Time.unscaledTime>=nextSnapshot){nextSnapshot=Time.unscaledTime+.5f;Broadcast();}
                }
                else if(Manager.IsConnectedClient && Time.unscaledTime>=nextSync)
                {nextSync=Time.unscaledTime+2f;Send(new RoundCommand{kind="sync"});}
            }
            else if(wasListening && !Manager.ShutdownInProgress)
            {
                wasListening=false;messaging=null;View=null;PanelOpen=false;RoleBriefOpen=false;SettingsPanelOpen=false;
                if(doorNetwork!=null){Destroy(doorNetwork);doorNetwork=null;}
                RequestScene(settings.mainScene);
            }
            if(View!=null && Manager.IsConnectedClient)RequestScene(View.scene);
            if(Manager.IsConnectedClient && View!=null && IsWorldPhase(View.phase))
            {
#if ENABLE_INPUT_SYSTEM
                var keyboard=UnityEngine.InputSystem.Keyboard.current;
                if(keyboard!=null && keyboard.tabKey.wasPressedThisFrame)ToggleNotebook();
                if(keyboard!=null && keyboard.bKey.wasPressedThisFrame){if(RoleBriefOpen)CloseRoleBrief();else OpenRoleBrief();}
#else
                if(Input.GetKeyDown(KeyCode.Tab))ToggleNotebook();
                if(Input.GetKeyDown(KeyCode.B)){if(RoleBriefOpen)CloseRoleBrief();else OpenRoleBrief();}
#endif
            }
        }
        private double Now=>Manager.IsServer?Manager.ServerTime.Time:Manager.LocalTime.Time;
        public void Send(RoundCommand command)
        {
            if(!Manager.IsConnectedClient || messaging==null)return;
            command.epoch=View!=null?View.epoch:epoch;
            if(Manager.IsServer){Handle(Manager.LocalClientId,command);return;}
            SendJson(CommandMessage,NetworkManager.ServerClientId,JsonUtility.ToJson(command));
        }
        private void ReceiveCommand(ulong sender,FastBufferReader reader)
        {
            if(!Manager.IsServer)return;
            try {reader.ReadValueSafe(out string json);if(json.Length<=2048)Handle(sender,JsonUtility.FromJson<RoundCommand>(json));}
            catch(Exception ex){Debug.LogWarning("Invalid round request: "+ex.GetType().Name);}
        }
        private void Handle(ulong sender,RoundCommand command)
        {
            int slot=Slot(sender);if(slot<0 || command==null)return;
            if(command.kind=="sync"){SendSnapshot(slot);return;}
            if(command.kind=="loaded")
            {if(command.id==SceneFor(Rules.Phase)){seats[slot].loaded=command.id;if(Rules.Phase!=RoundPhase.Lobby && !waitingScene)SpawnPlayers();Broadcast();}return;}
            if(command.epoch!=epoch)return;
            double requestTime=Time.realtimeSinceStartupAsDouble;
            if(requestTime-seats[slot].commandWindow>=1){seats[slot].commandWindow=requestTime;seats[slot].commandCount=0;}
            if(++seats[slot].commandCount>20)return;
            bool connected=seats.All(s=>s!=null && s.connected);
            bool playable=connected && !waitingScene && seats.All(s=>s.loaded==SceneFor(Rules.Phase));
            switch(command.kind)
            {
                case "choose": if(!SoloMode && Rules.Phase==RoundPhase.CharacterSelection && playable && command.value>=0 && command.value<4)Rules.Choose(slot,command.value);break;
                case "ready":if(seats[slot].loaded==SceneFor(Rules.Phase))Rules.ToggleReady(slot);break;
                case "start":if(sender==NetworkManager.ServerClientId && Rules.Phase==RoundPhase.CharacterSelection && Rules.AllReady && connected && seats.All(s=>s.loaded==settings.lobbyScene))Transition(RoundPhase.RoleReading);break;
                case "read":if(playable && (Rules.Phase!=RoundPhase.RulesBriefing || command.value==settings.GetRulesPages(SoloMode).Length))Rules.ConfirmReading(slot);break;
                case "advance":if(sender==NetworkManager.ServerClientId && playable && Rules.Phase!=RoundPhase.Lobby && Rules.Phase!=RoundPhase.CharacterSelection && !Rules.IsSharedReading && Rules.Phase!=RoundPhase.Reveal && Rules.Phase!=RoundPhase.Prologue && Rules.Phase!=RoundPhase.Epilogue)Advance();break;
                case "epilogueNext":
                    if(playable && Rules.Phase==RoundPhase.Epilogue && epiloguePlan?.At(epilogueStep)!=null && epilogueElapsed>=epiloguePlan.At(epilogueStep).minimumSeconds)
                    {
                        int role=Rules.Roles[slot];int required=epiloguePlan.At(epilogueStep).readerRole;
                        int companion=Array.IndexOf(Rules.Roles,required);
                        if(SoloMode && sender==NetworkManager.ServerClientId && companion>=0 && seats[companion]?.virtualSeat==true)role=required;
                        if(EpilogueScript.CanAdvance(epiloguePlan,epilogueStep,command.value,role))
                        {epilogueStep++;epilogueElapsed=0;if(epilogueStep>=epiloguePlan.lines.Length)Transition(RoundPhase.Reveal);}
                    }
                    break;
                case "prologueNext":
                    if(playable && Rules.Phase==RoundPhase.Prologue && prologueElapsed>=(PrologueScript.At(Rules.PrologueStep)?.minimumSeconds??float.MaxValue))
                    {
                        int reader=slot;
                        if(SoloMode && sender==NetworkManager.ServerClientId)
                        {
                            int required=PrologueScript.At(Rules.PrologueStep)?.readerRole??-1;
                            int companion=Array.IndexOf(Rules.Roles,required);
                            if(companion>=0 && seats[companion]?.virtualSeat==true)reader=companion;
                        }
                        if(Rules.AdvancePrologue(reader,command.value))
                        {prologueElapsed=0;if(Rules.PrologueComplete)Transition(RoundPhase.Investigation1);}
                    }
                    break;
                case "vote":if(playable)Rules.SubmitVote(slot,command.value);break;
                case "discover":if(playable && Rules.CanMove)Discover(slot,command.id);break;
                case "talk":if(playable && Rules.CanMove && ReachableNpc(slot,command.id)!=null){seats[slot].dialogue=command.id;seats[slot].dialogueAnswer=null;}break;
                case "question":if(playable && Rules.CanMove)AnswerQuestion(slot,command.id);break;
                case "closeDialogue":seats[slot].dialogue=null;break;
                case "publish":if(playable && Rules.CanShare && KnownEvidence(command.id)!=null)Evidence.Publish(slot,command.id);break;
                case "highlight":
                    if(playable && Rules.CanShare && Rules.Phase==RoundPhase.Discussion1 && Now>=highlightReadyAt && KnownEvidence(command.id)!=null &&
                        (Evidence.Found[slot].Contains(command.id) || Evidence.Public.Contains(command.id)))
                    {
                        Evidence.Publish(slot,command.id);highlightedId=command.id;highlightedBy=slot;highlightRevision++;highlightReadyAt=Now+3;
                    }
                    break;
                case "offer":if(playable && Rules.CanTransfer && KnownEvidence(command.id)?.transferable==true && seats.ElementAtOrDefault(command.value)?.connected==true)Evidence.Offer(slot,command.id,command.value);break;
                case "accept":if(playable && Rules.CanTransfer)Evidence.Accept(slot,command.id);break;
                case "reject":if(Evidence.Offers.TryGetValue(command.id??"",out int target) && target==slot)Evidence.Offers.Remove(command.id);break;
                case "cancel":if(Evidence.Owners.TryGetValue(command.id??"",out int owner) && owner==slot)Evidence.Offers.Remove(command.id);break;
            }
            UpdateSoloSeats();Broadcast();
        }
        private EvidenceDefinition KnownEvidence(string id)=>settings.FindEvidence(id,settings.includeProvisionalEvidence);
        public bool CanInspectItem(DiscoveryItem item)=>item!=null && settings.FindEvidence(item.Id,View?.includeProvisionalEvidence??settings.includeProvisionalEvidence)?.item==item;
        private void Discover(int slot,string id)
        {
            var definition=KnownEvidence(id);if(definition==null || definition.dialogueOnly ||
                !AccessAllowed(slot,definition.access))return;
            if(!Manager.ConnectedClients.TryGetValue(seats[slot].client,out var client) || client.PlayerObject==null)return;
            var player=client.PlayerObject.transform;var viewCamera=client.PlayerObject.GetComponentInChildren<Camera>(true);
            Vector3 eye=viewCamera!=null?viewCamera.transform.position:player.position+Vector3.up*1.5f;
            foreach(var obj in FindObjectsByType<InspectableObject>(FindObjectsSortMode.None))
            {
                if(obj.Item!=definition.item)continue;
                if(definition.transferable && Evidence.Owners.TryGetValue(id,out int owner) && owner!=slot)return;
                if(!obj.CanInspectFrom(eye,3.5f,player))continue;
                Rules.DiscoverEvidence(Evidence,slot,id,definition.transferable);return;
            }
        }
        private void Advance()
        {
            if(Rules.IsVote)
            {
                if(!Rules.FinishVote()){epoch++;deadline=Now+settings.runoffSeconds;notice="동률입니다. 동률 후보끼리 한 번 재투표합니다.";Broadcast();return;}
                notice=Rules.Phase==RoundPhase.SuspicionVote?(Rules.PenaltyRole<0?"의심 투표: 가산표 없음":"의심 투표: "+settings.roles[Rules.PenaltyRole].name+" · 최종 피투표 +1표"):"최종 투표가 종료되었습니다.";
            }
            Transition(Rules.NextPhase);
        }
        private void Transition(RoundPhase phase)
        {
            string before=SceneFor(Rules.Phase);Rules.Begin(phase);epoch++;
            if(phase==RoundPhase.Prologue){prologueElapsed=0;prologueGathered=false;}
            if(phase==RoundPhase.Epilogue){epiloguePlan=EpilogueScript.Build(Rules.AccusedRole,Rules.Roles,Evidence);epilogueStep=0;epilogueElapsed=0;}
            if(phase==RoundPhase.Reveal)finalScores=RoundScoring.Calculate(settings,Rules,Evidence,seats.Select(s=>s?.name??"빈 자리").ToArray());
            if(phase==RoundPhase.RoleReading && !startingEvidenceGranted)
            {
                for(int slot=0;slot<4;slot++)
                    foreach(var item in SoloMode && seats[slot].virtualSeat?Array.Empty<DiscoveryItem>():settings.roles[Rules.Roles[slot]].startingEvidence??Array.Empty<DiscoveryItem>())
                        if(item!=null)Evidence.Discover(slot,item.Id,true);
                startingEvidenceGranted=true;
            }
            Evidence.Offers.Clear();highlightedId=null;highlightedBy=-1;highlightReadyAt=0;PanelOpen=false;RoleBriefOpen=false;SettingsPanelOpen=false;
            foreach(var seat in seats)if(seat!=null)seat.dialogue=null;
            waitingScene=SceneFor(phase)!=before;
            deadline=settings.Duration(phase)>0?Now+settings.Duration(phase):0;
            if(waitingScene)foreach(var s in seats)if(s!=null)s.loaded="";
            if(phase==RoundPhase.FinalVote)
                foreach(var c in Manager.ConnectedClients.Values.ToArray())if(c.PlayerObject!=null)c.PlayerObject.Despawn(true);
            UpdateSoloSeats();Broadcast();
        }
        private void SpawnPlayers()
        {
            for(int i=0;i<4;i++)SpawnPlayer(i);
        }
        private void SpawnPlayer(int i)
        {
            if(Rules.Phase==RoundPhase.Epilogue)return;
            var s=seats[i];if(s==null || s.virtualSeat || !s.connected || s.loaded!=settings.villageScene || Rules.Roles[i]<0)return;
            if(!Manager.ConnectedClients.TryGetValue(s.client,out var c) || c.PlayerObject!=null)return;
            var prefab=settings.roles[Rules.Roles[i]].playerPrefab.GetComponent<NetworkObject>();
            Manager.SpawnManager.InstantiateAndSpawn(prefab,s.client,destroyWithScene:false,isPlayerObject:true,
                position:settings.spawnOrigin+new Vector3(i*1.5f,0,0),rotation:Quaternion.identity);
        }
        private IEnumerator FinishScenePreparation()
        {
            finishingScene=true;
            try
            {
                if(Rules.Phase!=RoundPhase.FinalVote && Rules.Phase!=RoundPhase.Reveal)
                    for(int i=0;i<4;i++)
                    {
                        if(!Manager.IsListening || !Manager.IsServer)yield break;
                        SceneLoadStatus="인물을 준비하고 있습니다. "+(i+1)+" / 4";
                        SpawnPlayer(i);
                        // Leave a rendered frame between character instantiations.
                        yield return null;
                    }
                if(Manager.IsListening && Manager.IsServer && seats.All(s=>s!=null && s.connected && s.loaded==SceneFor(Rules.Phase)))
                {waitingScene=false;deadline=settings.Duration(Rules.Phase)>0?Now+settings.Duration(Rules.Phase):0;Broadcast();}
            }
            finally{finishingScene=false;}
        }
        private string SceneFor(RoundPhase phase)=>settings.SceneFor(phase);
        private static bool IsWorldPhase(RoundPhase phase)=>phase==RoundPhase.Investigation1 || phase==RoundPhase.Discussion1 || phase==RoundPhase.InvestigationDiscussion2;
        private void Broadcast(){if(!Manager.IsServer || messaging==null)return;for(int i=0;i<4;i++)if(seats[i]!=null && seats[i].connected && !seats[i].virtualSeat)SendSnapshot(i);}
        private RoundEvidenceView EvidenceView(string id,int slot)
        {
            var e=KnownEvidence(id);return new RoundEvidenceView{id=id,name=e?.item.DisplayName??id,description=e?.item.Description??"",
                owned=Evidence.Owners.TryGetValue(id,out int owner)&&owner==slot,incoming=Evidence.Offers.TryGetValue(id,out int target)&&target==slot,discovered=Evidence.Found[slot].Contains(id)};
        }
        private void SendSnapshot(int slot)
        {
            var snapshot=new RoundSnapshot{solo=SoloMode,includeProvisionalEvidence=settings.includeProvisionalEvidence,phase=Rules.Phase,epoch=epoch,slot=slot,scene=SceneFor(Rules.Phase),
                prologueStep=Rules.PrologueStep,prologueElapsed=prologueElapsed,
                epilogue=Rules.Phase==RoundPhase.Epilogue?epiloguePlan:null,epilogueStep=epilogueStep,epilogueElapsed=epilogueElapsed,
                deadline=deadline,serverTime=Now,penalty=Rules.PenaltyRole,accused=Rules.AccusedRole,
                paused=Rules.Phase!=RoundPhase.Lobby && seats.Any(s=>s==null || !s.connected || s.loaded!=SceneFor(Rules.Phase)),loading=waitingScene,runoff=Rules.Runoff,
                candidates=(bool[])Rules.Candidates.Clone(),notice=notice,ownVoteSubmitted=Rules.Votes[slot]!=RoundRules.Uncast};
            snapshot.highlighted=highlightedId==null?null:EvidenceView(highlightedId,slot);
            snapshot.dialogue=DialogueFor(slot);
            snapshot.highlightedBy=highlightedBy;snapshot.highlightRevision=highlightRevision;snapshot.highlightReadyAt=highlightReadyAt;
            snapshot.collected=Evidence.Owners.Keys.OrderBy(x=>x).ToArray();
            for(int i=0;i<4;i++)snapshot.players[i]=new RoundPlayerView{name=seats[i]?.name??"빈 자리",role=Rules.Roles[i],connected=seats[i]?.connected==true,
                ready=Rules.Ready[i],read=Rules.Read[i],loaded=seats[i]?.loaded==snapshot.scene,voted=Rules.Votes[i]!=RoundRules.Uncast};
            if(Rules.Phase==RoundPhase.RulesBriefing)snapshot.readingPages=settings.GetRulesPages(SoloMode);
            if(Rules.IsSharedReading){snapshot.readingTitle=Rules.Phase==RoundPhase.Background?settings.backgroundTitle:settings.rulesTitle;snapshot.readingBody=Rules.Phase==RoundPhase.Background?settings.backgroundText:SoloMode?RoundSettings.SoloRulesText:settings.rulesText;}
            if(Rules.Roles[slot]>=0 && Rules.Phase!=RoundPhase.Lobby && Rules.Phase!=RoundPhase.CharacterSelection && Rules.Phase!=RoundPhase.Background)snapshot.brief=settings.roles[Rules.Roles[slot]].brief;
            if(Rules.Phase==RoundPhase.Reveal){snapshot.culprit=settings.culpritRole;snapshot.revelation=settings.revelation;snapshot.tallies=(int[])Rules.Tallies.Clone();snapshot.scores=finalScores;}
            snapshot.found=Evidence.Found[slot].Concat(Evidence.Offers.Where(o=>o.Value==slot).Select(o=>o.Key)).Distinct().OrderBy(x=>x).Select(id=>EvidenceView(id,slot)).ToArray();
            snapshot.published=Evidence.Public.OrderBy(x=>x).Select(id=>EvidenceView(id,slot)).ToArray();
            if(seats[slot].client==Manager.LocalClientId){ApplySnapshot(snapshot);return;}
            SendJson(SnapshotMessage,seats[slot].client,JsonUtility.ToJson(snapshot));
        }
        private void SendJson(string name,ulong client,string json)
        {
            using(var writer=new FastBufferWriter(Encoding.UTF8.GetByteCount(json)*2+16,Allocator.Temp))
            {writer.WriteValueSafe(json);messaging.SendNamedMessage(name,client,writer,NetworkDelivery.ReliableFragmentedSequenced);}
        }
        private void ReceiveSnapshot(ulong sender,FastBufferReader reader)
        {
            if(sender!=NetworkManager.ServerClientId || Manager.IsServer)return;
            try{reader.ReadValueSafe(out string json);ApplySnapshot(RoundSnapshot.FromJson(json));}catch(Exception ex){Debug.LogWarning(ex.Message);}
        }
        private void ApplySnapshot(RoundSnapshot snapshot)
        {
            if(snapshot==null || (View!=null && snapshot.epoch<View.epoch))return;
            if(View==null || snapshot.epoch!=View.epoch){PanelOpen=false;RoleBriefOpen=false;SettingsPanelOpen=false;CloseLocalJournal();}
            GetComponent<RoundSoundPlayer>()?.ObserveSnapshot(View,snapshot);
            View=snapshot;receivedAt=Time.realtimeSinceStartupAsDouble;
            ApplyEvidenceGroups(snapshot.includeProvisionalEvidence);
            foreach(var evidence in FindObjectsByType<RoundEvidencePickup>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                evidence.ApplyCollected(snapshot.collected);
            Manager.LocalClient?.PlayerObject?.GetComponent<PlayerDiscovery>()?.RefreshRoundJournal();
        }
        private void RequestScene(string scene)
        {
            if(string.IsNullOrEmpty(scene))return;
            desiredScene=scene;
            if(!sceneLoading && localScene!=scene)StartCoroutine(LoadScene(scene));
            else if(!sceneLoading && Manager.IsConnectedClient && View!=null && !View.players[View.slot].loaded)Send(new RoundCommand{kind="loaded",id=scene});
        }
        private IEnumerator LoadScene(string scene)
        {
            sceneLoading=true;PanelOpen=false;SceneLoadProgress=0;
            SceneLoadStatus="다음 장면을 준비하고 있습니다.";
            themedUI?.PresentLoadingScreen();
            // Draw the opaque loading screen before Unity starts loading/integrating assets.
            yield return null;yield return null;
            if(doorNetwork!=null){Destroy(doorNetwork);doorNetwork=null;yield return null;}
            var priority=Application.backgroundLoadingPriority;
            try
            {
                Application.backgroundLoadingPriority=ThreadPriority.BelowNormal;
                var op=SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
                if(op==null){error="씬을 불러오지 못했습니다: "+scene;yield break;}
                op.allowSceneActivation=false;SceneLoadStatus="장면을 불러오고 있습니다.";
                while(op.progress<.9f)
                {SceneLoadProgress=Mathf.Clamp01(op.progress/.9f)*.85f;yield return null;}
                SceneLoadProgress=.9f;SceneLoadStatus="마지막 준비를 하고 있습니다.";
                yield return null;yield return null;
                op.allowSceneActivation=true;
                while(!op.isDone)yield return null;
                localScene=scene;SceneLoadProgress=.95f;SceneLoadStatus="조사 지점과 문을 준비하고 있습니다.";
                ApplyEvidenceGroups(View?.includeProvisionalEvidence??settings.includeProvisionalEvidence);
                yield return null;
                if(scene==settings.villageScene)
                {
                    doorNetwork=gameObject.AddComponent<SceneDoorNetwork>();
                    doorNetwork.ConfigureDoors(FindObjectsByType<InteractiveDoor>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                        .Where(d=>d.gameObject.activeInHierarchy)
                        .OrderBy(d=>DoorPath(d.transform),StringComparer.Ordinal).ToArray());
                }
                SceneLoadProgress=1;SceneLoadStatus="내 준비가 끝났습니다. 다른 참가자를 기다리고 있습니다.";
            }
            finally{Application.backgroundLoadingPriority=priority;sceneLoading=false;}
            if(Manager.IsConnectedClient)Send(new RoundCommand{kind="loaded",id=scene});
            if(desiredScene!=localScene)RequestScene(desiredScene);
        }
        private static string DoorPath(Transform t)=>t.parent==null?t.GetSiblingIndex()+":"+t.name:DoorPath(t.parent)+"/"+t.GetSiblingIndex()+":"+t.name;
        private static void ApplyEvidenceGroups(bool includeProvisional)
        {
            foreach(var group in FindObjectsByType<ProvisionalEvidenceGroup>(FindObjectsInactive.Include,FindObjectsSortMode.None))group.Apply(includeProvisional);
        }
        public void Leave()
        {leaving=true;SoloMode=false;Manager.Shutdown();PanelOpen=false;RoleBriefOpen=false;SettingsPanelOpen=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        public bool SettingsPanelOpen { get; private set; }
        public void OpenNotebook(string evidenceId=null)
        {
            if(themedUI?.PhaseConfirmationOpen==true)return;
            if(View==null || !IsWorldPhase(View.phase))return;
            if(View.dialogue!=null)CloseDialogue();
            SettingsPanelOpen=false;RoleBriefOpen=false;PanelOpen=true;CloseLocalJournal();
            themedUI?.SelectNotebookEvidence(evidenceId);
        }
        public void ToggleNotebook()
        {
            if(themedUI?.PhaseConfirmationOpen==true)return;
            if(View==null || !IsWorldPhase(View.phase))return;
            if(PanelOpen && !SettingsPanelOpen && !RoleBriefOpen){PanelOpen=View.phase==RoundPhase.Discussion1;return;}
            OpenNotebook();
        }
        public void TogglePanel()
        {
            if(themedUI?.CancelPhaseConfirmation()==true)return;
            if(View==null || !IsWorldPhase(View.phase))return;
            if(View.dialogue!=null){CloseDialogue();return;}
            if(RoleBriefOpen){CloseRoleBrief();return;}
            if(SettingsPanelOpen){PlayerPrefs.Save();SettingsPanelOpen=false;PanelOpen=View.phase==RoundPhase.Discussion1;return;}
            if(View.phase==RoundPhase.Discussion1){PanelOpen=true;CloseLocalJournal();return;}
            if(PanelOpen){PanelOpen=View.phase==RoundPhase.Discussion1;return;}
            OpenSettingsPanel();
        }
        public void OpenSettingsPanel()
        {SettingsPanelOpen=true;RoleBriefOpen=false;PanelOpen=true;CloseLocalJournal();}
        private void CloseLocalJournal()
        {
            var player=Manager.LocalClient?.PlayerObject?.GetComponent<SampleNetworkPlayer>();
            if(player==null)return;
            var discovery=player.GetComponent<PlayerDiscovery>();
            if(discovery!=null)discovery.Close();
            player.SetMenuOpen(false);
        }
        private void OnDestroy()
        {
            if(Instance!=this)return;Instance=null;
            if(Manager!=null){Manager.OnServerStarted-=BindMessages;Manager.OnClientStarted-=BindMessages;Manager.OnClientConnectedCallback-=Connected;Manager.OnClientDisconnectCallback-=Disconnected;Manager.OnTransportFailure-=TransportFailure;}
        }
    }
}
