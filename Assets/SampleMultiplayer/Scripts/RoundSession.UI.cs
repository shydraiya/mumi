using System;
using System.Linq;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class RoundSession
    {
        private bool showSettings;
        private Vector2 scroll;
        private string selectedEvidence="";
        private bool publicTab;
        public float PrologueLineElapsed=>View==null?0:View.prologueElapsed+
            (View.paused || View.loading?0:(float)(Time.realtimeSinceStartupAsDouble-receivedAt));
        public static bool IsPrologueReader(RoundSnapshot view)
        {
            var line=PrologueScript.At(view?.prologueStep??-1);
            if(view==null || view.phase!=RoundPhase.Prologue || line==null || view.slot<0 || view.slot>=view.players.Length)return false;
            return view.solo || view.players[view.slot]?.role==line.readerRole;
        }
        public void AdvancePrologue()=>Send(new RoundCommand{kind="prologueNext",value=View?.prologueStep??-1});
        public float EpilogueLineElapsed=>View==null?0:View.epilogueElapsed+
            (View.paused || View.loading?0:(float)(Time.realtimeSinceStartupAsDouble-receivedAt));
        public static bool IsEpilogueReader(RoundSnapshot view)
        {
            var line=view?.epilogue?.At(view.epilogueStep);
            return view?.phase==RoundPhase.Epilogue && line!=null && view.slot>=0 && view.slot<view.players.Length &&
                (view.solo || view.players[view.slot]?.role==line.readerRole);
        }
        public void AdvanceEpilogue()=>Send(new RoundCommand{kind="epilogueNext",value=View?.epilogueStep??-1});
        public bool RoleBriefOpen {get;private set;}
        public double HighlightCooldown=>View==null?0:Math.Max(0,View.highlightReadyAt-View.serverTime-(View.paused?0:Time.realtimeSinceStartupAsDouble-receivedAt));
        public int RemainingPhaseSeconds
        {
            get
            {
                if(View==null || View.deadline<=0)return 0;
                double elapsed=View.paused||View.loading?0:Time.realtimeSinceStartupAsDouble-receivedAt;
                return Math.Max(0,(int)Math.Ceiling(View.deadline-View.serverTime-elapsed));
            }
        }
        public void OpenRoleBrief()
        {
            if(themedUI?.PhaseConfirmationOpen==true)return;
            if(View==null || View.slot<0 || View.players[View.slot].role<0)return;
            if(View.dialogue!=null)CloseDialogue();
            SettingsPanelOpen=false;RoleBriefOpen=true;PanelOpen=true;CloseLocalJournal();
        }
        public void CloseRoleBrief(bool returnToVillage=false)
        {RoleBriefOpen=false;PanelOpen=!returnToVillage;}
        private GUIStyle heading,body,small;
        public bool HasOverlay => themedUI?.PhaseConfirmationOpen==true || View==null || View.paused || View.loading || sceneLoading || PanelOpen || View.dialogue!=null || View.phase==RoundPhase.Discussion1 || !IsWorldPhase(View.phase);
        public float LookSensitivity => PlayerPrefs.GetFloat("Mumi.MouseSensitivity",.12f);
        private void ApplyPreferences()=>AudioListener.volume=PlayerPrefs.GetFloat("Mumi.Volume",1f);
        public string ConnectionError=>error;
        public string MenuPlayerName {get=>playerName;set=>playerName=value;}
        public string MenuAddress {get=>address;set=>address=value;}
        public string MenuPort {get=>port;set=>port=value;}
        public void ConnectFromDesignedUI(bool host)=>ConnectFromUI(host);
        public static string PhaseName(RoundPhase phase)=>phase switch {
            RoundPhase.Lobby=>"참가자 대기방",RoundPhase.Background=>"이야기의 배경",RoundPhase.CharacterSelection=>"캐릭터 선택",RoundPhase.RulesBriefing=>"진행 규칙 안내",RoundPhase.Prologue=>"프롤로그 · 어사의 죽음",RoundPhase.RoleReading=>"RP 숙지",
            RoundPhase.Investigation1=>"1차 조사",RoundPhase.Discussion1=>"1차 토론",
            RoundPhase.SuspicionVote=>"의심 투표",RoundPhase.InvestigationDiscussion2=>"2차 조사 + 토론",
            RoundPhase.FinalVote=>"최종 투표",RoundPhase.Epilogue=>"에필로그 · 마지막 선택",_=>"사건의 전말"};
        private string RoleName(int role)=>role>=0 && role<settings.roles.Length?settings.roles[role].name:"미선택";
        private void Button(string title,string kind,int value=0,string id=null,bool enabled=true)
        {
            bool previous=GUI.enabled;GUI.enabled=previous && enabled;
            if(GUILayout.Button(title,GUILayout.MinHeight(36)))Send(new RoundCommand{kind=kind,value=value,id=id});
            GUI.enabled=previous;
        }
        private void OnGUI()
        {
            if(settings==null)return;
            if(themedUI!=null && themedUI.HandlesCurrentScreen)return;
            float scale=Mathf.Min(Screen.width/1280f,Screen.height/800f);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1280*scale)*.5f,(Screen.height-800*scale)*.5f,0),Quaternion.identity,Vector3.one*scale);
            GUI.skin.font=font;
            if(heading==null)
            {
                heading=new GUIStyle(GUI.skin.label){fontSize=28,fontStyle=FontStyle.Bold,wordWrap=true};
                body=new GUIStyle(GUI.skin.label){fontSize=18,wordWrap=true};
                small=new GUIStyle(GUI.skin.label){fontSize=15,wordWrap=true};
            }
            if(!Manager.IsConnectedClient || View==null){MainUI();return;}
            if(HasOverlay){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
            if(View.loading || sceneLoading)
            {PanelStart();GUILayout.Label("장면을 준비하고 있습니다",heading);GUILayout.Label("모든 참가자의 로딩이 끝나면 함께 시작합니다.",body);Players();PanelEnd();return;}
            if(IsWorldPhase(View.phase) && !PanelOpen && !View.paused)
            {
                GUILayout.BeginArea(new Rect(18,12,930,115),GUI.skin.box);
                Header();GUILayout.Label((MovementAllowed?"WASD 이동 · E 조사/대화/문 · Tab 수첩 · ":"이동 잠금 · ")+"B 배역서 · Esc 설정 · "+(SoloMode?"1인 시연":"외부 음성 채팅"),small);
                GUILayout.EndArea();return;
            }
            PanelStart();Header();
            if(View.paused){GUILayout.Label("연결이 끊긴 참가자를 기다리는 중입니다. 진행 시간과 행동이 정지되었습니다.",body);Players();}
            else switch(View.phase)
            {
                case RoundPhase.Lobby: LobbyUI();break;
                case RoundPhase.RoleReading:
                    GUILayout.Label("나의 배역 · "+RoleName(View.players[View.slot].role),heading);
                    scroll=GUILayout.BeginScrollView(scroll,GUILayout.Height(380));GUILayout.Label(View.brief??"배역서를 준비 중입니다.",body);GUILayout.EndScrollView();
                    GUILayout.Label("이 내용은 본인에게만 표시됩니다. 게임 중 B 메뉴에서 다시 확인할 수 있습니다.",small);
                    Button(View.players[View.slot].read?"숙지 완료 · 다른 참가자를 기다리는 중":"숙지 완료","read",enabled:!View.players[View.slot].read);Players();break;
                case RoundPhase.SuspicionVote: case RoundPhase.FinalVote: VoteUI();break;
                case RoundPhase.Reveal: RevealUI();break;
                default: EvidenceUI();break;
            }
            GUILayout.FlexibleSpace();
            if(!string.IsNullOrEmpty(View.notice))GUILayout.Label(View.notice,small);
            GUILayout.BeginHorizontal();
            if(IsWorldPhase(View.phase) && !View.paused && GUILayout.Button("마을로 돌아가기 · B",GUILayout.Height(36)))PanelOpen=false;
            if(Manager.IsServer && View.phase!=RoundPhase.Lobby && View.phase!=RoundPhase.Reveal)
                Button("현재 단계 조기 종료","advance",enabled:!View.paused && !View.loading);
            if(GUILayout.Button("방 나가기",GUILayout.Height(36)))Leave();
            GUILayout.EndHorizontal();PanelEnd();
        }
        private void Header()
        {
            string time="";
            if(View.deadline>0 && View.phase!=RoundPhase.Lobby && View.phase!=RoundPhase.Reveal)
            {
                double elapsed=View.paused||View.loading?0:Time.realtimeSinceStartupAsDouble-receivedAt;
                int seconds=Math.Max(0,(int)Math.Ceiling(View.deadline-View.serverTime-elapsed));
                time=$"  ·  {seconds/60:00}:{seconds%60:00}";
            }
            GUILayout.Label(PhaseName(View.phase)+(View.runoff?" · 재투표":"")+time,heading);
            if(View.penalty>=0)GUILayout.Label("최종 투표 가산표: "+RoleName(View.penalty)+" +1표",small);
        }
        private void PanelStart()=>GUILayout.BeginArea(new Rect(90,35,1100,730),GUI.skin.box);
        private void PanelEnd()=>GUILayout.EndArea();
        private void MainUI()
        {
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            GUILayout.BeginArea(new Rect(350,95,580,610),GUI.skin.box);
            GUILayout.Label(settings.title,heading);GUILayout.Label("4인의 비밀 · 외부 음성 채팅을 연결해 주세요",body);GUILayout.Space(20);
            if(!string.IsNullOrEmpty(error))GUILayout.Label(error,body);
            if(Manager.IsListening || Manager.ShutdownInProgress)
            {GUILayout.Label("방에 연결하고 있습니다…",body);if(GUILayout.Button("연결 취소",GUILayout.Height(40)))Leave();}
            else if(showSettings)
            {
                GUILayout.Label("음량",body);float volume=GUILayout.HorizontalSlider(PlayerPrefs.GetFloat("Mumi.Volume",1f),0f,1f);PlayerPrefs.SetFloat("Mumi.Volume",volume);AudioListener.volume=volume;
                GUILayout.Space(12);GUILayout.Label("마우스 감도",body);float mouse=GUILayout.HorizontalSlider(LookSensitivity,.03f,.4f);PlayerPrefs.SetFloat("Mumi.MouseSensitivity",mouse);
                GUILayout.Space(16);GUILayout.Label("진행 시간은 RoundSettings 에셋에서 단계별로 변경할 수 있습니다.",body);
                if(GUILayout.Button("돌아가기",GUILayout.Height(40))){showSettings=false;PlayerPrefs.Save();}
            }
            else
            {
                GUILayout.Label("참가자 이름",small);playerName=GUILayout.TextField(playerName,16,GUILayout.Height(32));
                GUILayout.Label("호스트 IP",small);address=GUILayout.TextField(address,64,GUILayout.Height(32));
                GUILayout.Label("포트",small);port=GUILayout.TextField(port,5,GUILayout.Height(32));
                GUILayout.Space(18);
                if(GUILayout.Button("방 만들기",GUILayout.Height(48)))ConnectFromUI(true);
                if(GUILayout.Button("방 참가",GUILayout.Height(48)))ConnectFromUI(false);
                if(GUILayout.Button("설정",GUILayout.Height(40)))showSettings=true;
            }
            GUILayout.EndArea();
        }
        private void ConnectFromUI(bool host)
        {if(!ushort.TryParse(port,out ushort number)||number==0){error="포트는 1~65535 사이여야 합니다.";return;}StartRoom(host,address.Trim(),number);}
        private void Players()
        {
            GUILayout.BeginHorizontal();
            for(int i=0;i<4;i++)
            {
                var p=View.players[i];GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label((i==View.slot?"나 · ":"")+p.name,body);GUILayout.Label(RoleName(p.role),small);
                GUILayout.Label(!p.connected?"미접속":!p.loaded?"로딩 중":View.phase==RoundPhase.RoleReading?(p.read?"숙지 완료":"읽는 중"):(p.ready?"준비 완료":"대기 중"),small);GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
        }
        private void LobbyUI()
        {
            GUILayout.Label("네 사람이 배역을 고르고 준비를 완료하면 방장이 시작합니다.",body);Players();GUILayout.Space(15);
            for(int i=0;i<4;i++)
            {
                bool taken=View.players.Where((p,s)=>s!=View.slot).Any(p=>p.role==i);
                Button(RoleName(i)+(taken?" · 다른 참가자 선택":View.players[View.slot].role==i?" · 내 배역":""),"choose",i,enabled:!taken);
            }
            GUILayout.Space(10);Button(View.players[View.slot].ready?"준비 취소":"준비 완료","ready",enabled:View.players[View.slot].role>=0);
            if(Manager.IsServer)Button("4인 게임 시작","start",enabled:View.players.All(p=>p.connected && p.loaded && p.ready && p.role>=0));
        }
        private void VoteUI()
        {
            GUILayout.Label(View.phase==RoundPhase.SuspicionVote?"가장 수상한 사람을 선택하세요. 최다 득표자는 최종 피투표 +1표를 받습니다.":"범인이라고 생각하는 사람에게 투표하세요. 의심 투표 가산표를 합산합니다.",body);
            GUILayout.Label("비밀투표 · 자기 자신 제외 · 확정 후 변경 불가 · 시간 초과는 기권",small);
            GUILayout.Label("투표 완료: "+View.players.Count(p=>p.voted)+" / 4",body);
            for(int i=0;i<4;i++)
                Button(RoleName(i)+(View.penalty==i && View.phase==RoundPhase.FinalVote?" · 가산 1표":""),"vote",i,
                    enabled:!View.ownVoteSubmitted && View.candidates[i] && View.players[View.slot].role!=i);
            Button("기권 확정","vote",-1,enabled:!View.ownVoteSubmitted);
            if(View.ownVoteSubmitted)GUILayout.Label("투표를 제출했습니다. 다른 참가자를 기다려 주세요.",body);
        }
        private void EvidenceUI()
        {
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("발견 기록 · 소유 증거",GUILayout.Height(32))){publicTab=false;selectedEvidence="";}
            if(GUILayout.Button("공개 정보",GUILayout.Height(32))){publicTab=true;selectedEvidence="";}
            if(GUILayout.Button("나의 배역서",GUILayout.Height(32)))OpenRoleBrief();
            GUILayout.EndHorizontal();
            scroll=GUILayout.BeginScrollView(scroll,GUILayout.Height(440));
            if(selectedEvidence=="@role")GUILayout.Label(View.brief,body);
            else
            {
                var entries=publicTab?View.published:View.found;
                if(entries.Length==0)GUILayout.Label(publicTab?"아직 공개된 정보가 없습니다.":"발견한 증거가 없습니다. 마을에서 E로 조사하세요.",body);
                GUILayout.BeginHorizontal();GUILayout.BeginVertical(GUILayout.Width(350));
                foreach(var e in entries)if(GUILayout.Button(e.name+(e.incoming?" · 양도 제안":e.owned?" · 소유 중":" · 기록"),GUILayout.Height(36)))selectedEvidence=e.id;
                GUILayout.EndVertical();GUILayout.BeginVertical();
                var selected=entries.FirstOrDefault(e=>e.id==selectedEvidence);
                if(selected!=null)
                {
                    GUILayout.Label(selected.name,heading);GUILayout.Label(selected.description,body);
                    bool share=View.phase==RoundPhase.Discussion1 || View.phase==RoundPhase.InvestigationDiscussion2;
                    if(selected.incoming)
                    {Button("양도 수락","accept",id:selected.id,enabled:share);Button("양도 거절","reject",id:selected.id);}
                    else
                    {
                        Button("모두에게 공개 · 회수 불가","publish",id:selected.id,enabled:share);
                        if(selected.owned)
                        {
                            GUILayout.Label("소유 증거 양도 · 상대방 수락 필요",small);
                            for(int i=0;i<4;i++)if(i!=View.slot)Button(View.players[i].name+"에게 양도 제안","offer",i,selected.id,share && View.players[i].connected);
                            Button("양도 제안 취소","cancel",id:selected.id);
                        }
                    }
                }
                GUILayout.EndVertical();GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label(View.phase==RoundPhase.Investigation1?"1차 조사는 발견 기록만 남깁니다. 증거 소유·회수는 2차 조사부터 가능합니다.":"2차 조사에서는 현장에서 E로 증거를 회수합니다. 양도 후에도 발견 기록과 공개 정보는 유지됩니다.",small);
        }
        private void RevealUI()
        {
            foreach(var score in View.scores??Array.Empty<PlayerScore>())GUILayout.Label(score.rank+"위 · "+RoleName(score.role)+" · "+score.total+" / "+score.maximum+"점",body);
            GUILayout.Label(View.accused<0?"최종 지목 실패 · 재동률 또는 유효표 없음":"최종 지목: "+RoleName(View.accused)+(View.accused==View.culprit?" · 범인 지목 성공":" · 범인 지목 실패"),body);
            for(int i=0;i<4;i++)GUILayout.Label(RoleName(i)+": "+View.tallies[i]+"표"+(i==View.penalty?" (의심 투표 가산 1표 포함)":""),small);
            scroll=GUILayout.BeginScrollView(scroll,GUILayout.Height(360));GUILayout.Label(View.revelation,body);GUILayout.EndScrollView();
            GUILayout.Label("다시 플레이하려면 방을 나간 뒤 새 방을 만들어 주세요.",small);
        }
    }
}
