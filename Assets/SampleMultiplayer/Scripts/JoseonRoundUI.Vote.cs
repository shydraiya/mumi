using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private int pendingVote=RoundRules.Uncast,voteEpoch=-1;
        private RoundPhase votePhase;
        private Text voteClock,voteHint,voteStatus;
        private Button voteSubmit,voteAbstain;
        private readonly Button[] voteChoices=new Button[4];
        private readonly Image[] votePapers=new Image[4];
        private readonly Text[] voteCaptions=new Text[4];
        private void BuildVote(Vector2 size)
        {
            var frame=Frame("Secret Ballot",size,1520,980);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"票",0,0,54);
            var title=Label("Ballot Title",frame,State.phase==RoundPhase.FinalVote?"최종 투표":"의심 투표",34,theme.paperLight,true);Top(title.rectTransform,76,10,w-400,52);
            voteClock=Label("Ballot Clock",frame,"",20,theme.gold,false,TextAnchor.MiddleRight);Top(voteClock.rectTransform,w-300,12,300,45);
            var leave=MakeButton("Leave Ballot",frame,"방 나가기",()=>{if(previewState==null)session.Leave();},false,true);Top((RectTransform)leave.transform,w-470,12,142,42);
            voteHint=Label("Ballot Hint",frame,"",18,theme.paper);Top(voteHint.rectTransform,0,82,w,72);
            var scroll=Scroll("Ballot Candidates",frame,out var content);Top((RectTransform)scroll.transform,0,158,w,h-258);
            bool compact=w<1300;int columns=compact?2:4;float gap=18,cw=(w-gap*(columns-1))/columns,ch=compact?220:450;
            for(int role=0;role<4;role++)
            {
                int selected=role;var paper=Paper("Ballot Role "+role,content);Top(paper.rectTransform,(role%columns)*(cw+gap),(role/columns)*(ch+gap),cw,ch);votePapers[role]=paper;
                float pw=compact?Mathf.Min(165,cw*.30f):cw-36,ph=compact?ch-34:ch-210;
                var portrait=Panel("Ballot Portrait "+role,paper.transform,theme.ink);Top(portrait.rectTransform,compact?14:18,18,pw,ph);
                if(theme.portraits!=null && role<theme.portraits.Length && theme.portraits[role]!=null){var visual=Panel("Ballot Character "+role,portrait.transform,Color.white);Stretch(visual.rectTransform);visual.sprite=theme.portraits[role];visual.preserveAspect=true;}
                float tx=compact?pw+30:20,tw=compact?cw-tx-18:cw-40,ty=compact?24:ph+32;
                var name=Label("Ballot Name "+role,paper.transform,RoleTitle(role),26,theme.ink,true);Top(name.rectTransform,tx,ty,tw,42);
                voteCaptions[role]=Label("Ballot Eligibility "+role,paper.transform,"",17,theme.muted);Top(voteCaptions[role].rectTransform,tx,ty+52,tw,54);
                voteChoices[role]=MakeButton("Vote Candidate "+role,paper.transform,"이 인물 선택",()=>{pendingVote=selected;UpdateVote();});
                Top((RectTransform)voteChoices[role].transform,tx,ch-60,tw,42);
            }
            content.sizeDelta=new Vector2(0,Mathf.CeilToInt(4f/columns)*(ch+gap)-gap);
            voteAbstain=MakeButton("Vote Abstain",frame,"기권 선택",()=>{pendingVote=RoundRules.Abstain;UpdateVote();},false,true);Top((RectTransform)voteAbstain.transform,0,h-66,158,48);
            voteSubmit=MakeButton("Submit Ballot",frame,"투표 제출",()=>Command("vote",pendingVote),true);Top((RectTransform)voteSubmit.transform,w-300,h-66,300,48);
            voteStatus=Label("Ballot Status",frame,"",17,theme.paper);Top(voteStatus.rectTransform,182,h-72,w-506,66);
        }
        private void UpdateVote()
        {
            var state=State;if(state==null)return;
            if(voteEpoch!=state.epoch || votePhase!=state.phase){pendingVote=RoundRules.Uncast;voteEpoch=state.epoch;votePhase=state.phase;}
            int own=state.slot>=0 && state.slot<state.players.Length?state.players[state.slot].role:-1;
            bool enabled=!state.paused && !state.loading && !state.ownVoteSubmitted;
            int seconds=previewState!=null?(int)Math.Max(0,state.deadline-state.serverTime):session.RemainingPhaseSeconds;
            voteClock.text=state.paused?"참가자 재접속 대기":$"남은 시간  {seconds/60:00}:{seconds%60:00}";
            voteHint.text=(state.runoff?"동률 재투표 · 동률 후보 중에서 선택하세요.\n":state.phase==RoundPhase.SuspicionVote?"가장 의심되는 인물에게 투표합니다. 최다 득표자는 최종 투표에서 가산표 1표를 받습니다.\n":"어사를 살해했다고 생각하는 인물에게 투표하세요.\n")+
                (state.phase==RoundPhase.FinalVote && state.penalty>=0?"의심 투표 가산표 · "+RoleTitle(state.penalty)+" +1표. ":"")+"선택 후 제출 · 제출 뒤 변경 불가 · 본인 선택 불가";
            for(int role=0;role<4;role++)
            {
                bool candidate=state.candidates!=null && role<state.candidates.Length && state.candidates[role];
                voteChoices[role].interactable=enabled && candidate && role!=own;
                voteCaptions[role].text=role==own?"내 배역 · 투표할 수 없습니다":!candidate?"이번 재투표 대상이 아닙니다":pendingVote==role?"투표할 인물로 선택했습니다":"아직 제출하지 않은 비밀 투표입니다";
                votePapers[role].color=pendingVote==role?theme.paperLight:theme.paper;
                SetButtonText(voteChoices[role],role==own?"내 배역":!candidate?"선택 불가":pendingVote==role?"선택한 인물":"이 인물 선택");
            }
            bool valid=pendingVote==RoundRules.Abstain || pendingVote>=0 && pendingVote<4 && pendingVote!=own && state.candidates[pendingVote];
            voteSubmit.interactable=enabled && valid;voteAbstain.interactable=enabled;
            SetButtonText(voteSubmit,state.ownVoteSubmitted?"제출 완료":pendingVote==RoundRules.Abstain?"기권 제출":"투표 제출");
            voteStatus.text=state.ownVoteSubmitted?"투표를 제출했습니다. 결과를 기다려 주세요.":state.solo?"1인 시연 · 내 투표만 반영됩니다.":"제출 "+state.players.Count(p=>p!=null&&p.voted)+" / 4 · 다른 사람의 선택은 보이지 않습니다.";
        }
    }
}
