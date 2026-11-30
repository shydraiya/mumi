using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private Text waitingCount,waitingHint,sharedCount,sharedHint;
        private Text[] waitingSeats,sharedReaders;
        private Button waitingReady,sharedRead,sharedPrevious,sharedNext;
        private Text sharedPageTitle,sharedBody,sharedPageCount;
        private ScrollRect sharedScroll;
        private RoundGuidePage[] sharedPages;
        private int sharedPageIndex,sharedPageEpoch=-1;
        private RoundPhase sharedReadingPhase;
        private void MoveSharedPage(int delta)
        {
            sharedPageIndex=Mathf.Clamp(sharedPageIndex+delta,0,sharedPages.Length-1);
            RefreshSharedPage();UpdateSharedReading();
        }
        private void RefreshSharedPage()
        {
            var entry=sharedPages[sharedPageIndex];sharedBody.text=entry.text??"";
            if(sharedPageTitle!=null)sharedPageTitle.text=entry.title??"";
            if(sharedPageCount!=null)sharedPageCount.text=(sharedPageIndex+1)+" / "+sharedPages.Length;
            if(sharedPrevious!=null)sharedPrevious.interactable=sharedPageIndex>0;
            if(sharedNext!=null)sharedNext.interactable=sharedPageIndex<sharedPages.Length-1;
            Canvas.ForceUpdateCanvases();sharedScroll.verticalNormalizedPosition=1;
        }
        private void BuildWaiting(Vector2 size)
        {
            var frame=Frame("Room Waiting Register",size,1120,780);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"集",0,2,54);
            var title=Label("Waiting Title",frame,"네 사람이 모이는 밤",36,theme.paperLight,true);Top(title.rectTransform,76,4,w-340,76);
            waitingCount=Label("Waiting Count",frame,"",21,theme.gold,false,TextAnchor.MiddleRight);Top(waitingCount.rectTransform,w-240,4,240,48);
            var hint=Label("Waiting Instructions",frame,"모두 입장하고 준비를 마치면 이야기의 배경을 함께 읽습니다.\n배경을 읽은 다음, 각자 맡을 인물을 선택합니다.",21,theme.paper);Top(hint.rectTransform,0,100,w,90);
            waitingSeats=new Text[4];float rowH=Mathf.Min(150,(h-300)/2);
            for(int i=0;i<4;i++)
            {
                var paper=Paper("Waiting Participant "+i,frame);Top(paper.rectTransform,i%2*(w+20)/2,210+i/2*(rowH+18),(w-20)/2,rowH);
                waitingSeats[i]=Label("Waiting Participant Status",paper.transform,"",23,theme.ink,false,TextAnchor.MiddleLeft);Stretch(waitingSeats[i].rectTransform,24);
            }
            var leave=MakeButton("Leave Waiting Room",frame,"방 나가기",()=>{if(previewState==null)session.Leave();},false,true);Top((RectTransform)leave.transform,0,h-58,164,48);
            waitingReady=MakeButton("Ready For Background",frame,"준비 완료",()=>Command("ready"),true);Top((RectTransform)waitingReady.transform,w-240,h-58,240,48);
            waitingHint=Label("Waiting Footer",frame,"",18,theme.paper);Top(waitingHint.rectTransform,190,h-64,w-456,64);
        }
        private void UpdateWaiting()
        {
            var state=State;if(state==null)return;int slot=Mathf.Clamp(state.slot,0,3);
            waitingCount.text=state.solo?"1인 시연 · 자동 배역 3":"참가  "+state.players.Count(p=>p.connected)+" / 4";
            for(int i=0;i<4;i++)
            {
                var player=state.players[i];string name=player.name??"빈 자리";
                waitingSeats[i].text=(i==slot?"나 · ":"")+name+"\n"+(!player.connected?"참가자를 기다리는 중":!player.loaded?"입장 중":player.ready?"준비 완료":"준비를 기다리는 중");
            }
            waitingReady.interactable=state.players[slot].connected && state.players[slot].loaded && !state.loading;
            SetButtonText(waitingReady,state.players[slot].ready?"준비 취소":"준비 완료");
            waitingHint.text=state.solo?"1인 시연 · 준비 완료를 눌러 시작하세요.":!string.IsNullOrEmpty(state.notice)?state.notice:"준비 완료  "+state.players.Count(p=>p.connected && p.ready)+" / 4\n방장 P: 1인 시연 · 전원 준비 시 시작";
        }
        private void BuildSharedReading(Vector2 size)
        {
            var state=State;bool background=page==Page.Background;
            sharedPages=background?new[]{new RoundGuidePage{text=state?.readingBody??session.settings.backgroundText}}:
                state?.readingPages!=null && state.readingPages.Length>0?state.readingPages:session.settings.GetRulesPages();
            if(sharedPageEpoch!=state.epoch || sharedReadingPhase!=state.phase){sharedPageIndex=0;sharedPageEpoch=state.epoch;sharedReadingPhase=state.phase;}
            sharedPageIndex=Mathf.Clamp(sharedPageIndex,0,sharedPages.Length-1);
            sharedPrevious=sharedNext=null;sharedPageTitle=sharedPageCount=null;
            var frame=Frame("Shared Introduction Manuscript",size,1440,960);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,background?"序":"則",0,2,54);
            var tag=Label("Shared Reading Eyebrow",frame,background?"서문  /  모두에게 전하는 이야기":"약조  /  이야기를 풀어갈 방법",17,theme.gold);Top(tag.rectTransform,76,0,w-360,30);
            var title=Label("Shared Reading Title",frame,state?.readingTitle??(background?session.settings.backgroundTitle:session.settings.rulesTitle),32,theme.paperLight,true);Top(title.rectTransform,74,36,w-360,62);
            sharedCount=Label("Shared Reading Count",frame,"",20,theme.gold,false,TextAnchor.MiddleRight);Top(sharedCount.rectTransform,w-270,20,270,50);
            var paper=Paper("Shared Reading Paper",frame);float paperHeight=h-260;Top(paper.rectTransform,0,116,w,paperHeight);
            sharedScroll=Scroll("Shared Reading Scroll",paper.transform,out var content);
            Top((RectTransform)sharedScroll.transform,36,background?32:88,w-72,paperHeight-(background?64:166));
            if(!background)
            {
                sharedPageTitle=Label("Shared Rules Page Title",paper.transform,"",26,theme.ink,true);sharedPageTitle.fontStyle=FontStyle.Bold;Top(sharedPageTitle.rectTransform,36,26,w-72,54);
                sharedPrevious=MakeButton("Previous Rules Page",paper.transform,"이전",()=>MoveSharedPage(-1));Top((RectTransform)sharedPrevious.transform,36,paperHeight-60,112,40);
                sharedNext=MakeButton("Next Rules Page",paper.transform,"다음",()=>MoveSharedPage(1));Top((RectTransform)sharedNext.transform,w-148,paperHeight-60,112,40);
                sharedPageCount=Label("Rules Page Counter",paper.transform,"",19,theme.muted,false,TextAnchor.MiddleCenter);Top(sharedPageCount.rectTransform,162,paperHeight-60,w-324,40);
            }
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.padding.right=18;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            sharedBody=Label("Shared Reading Body",content,"",23,theme.ink);sharedBody.lineSpacing=1.5f;
            RefreshSharedPage();
            sharedReaders=new Text[4];
            for(int i=0;i<4;i++)
            {
                var cell=Panel("Shared Reader "+i,frame,new Color(.11f,.13f,.13f,1));Top(cell.rectTransform,i*(w+16)/4,h-126,(w-48)/4,56);
                sharedReaders[i]=Label("Shared Reader Status",cell.transform,"",18,theme.paper,false,TextAnchor.MiddleCenter);Stretch(sharedReaders[i].rectTransform,4);sharedReaders[i].lineSpacing=1.05f;
            }
            var leave=MakeButton("Leave Shared Reading",frame,"방 나가기",()=>{if(previewState==null)session.Leave();},false,true);Top((RectTransform)leave.transform,0,h-60,168,48);
            sharedHint=Label("Shared Reading Hint",frame,"",18,theme.paper);Top(sharedHint.rectTransform,192,h-64,w-498,64);
            sharedRead=MakeButton("Complete Shared Reading",frame,background?"배경 읽기 완료":"규칙 확인 완료",()=>{if(background || sharedPageIndex==sharedPages.Length-1)Command("read",background?0:sharedPages.Length);},true);Top((RectTransform)sharedRead.transform,w-280,h-60,280,48);
        }
        private void UpdateSharedReading()
        {
            var state=State;if(state==null)return;int slot=Mathf.Clamp(state.slot,0,3);bool background=page==Page.Background;
            sharedCount.text=state.paused?"참가자 재접속 대기":"읽기 완료  "+state.players.Count(p=>p.read)+" / 4";
            for(int i=0;i<4;i++)
            {
                var player=state.players[i];string name=player.name??"";if(name.Length>9)name=name.Substring(0,8)+"…";
                sharedReaders[i].text=(i==slot?"나 · ":"")+name+"\n"+(!player.connected?"재접속 대기":player.read?"읽기 완료":"읽는 중");sharedReaders[i].color=player.read?theme.gold:theme.paper;
            }
            bool done=state.players[slot].read;sharedRead.interactable=!done && !state.paused && !state.loading && (background || sharedPageIndex==sharedPages.Length-1);
            SetButtonText(sharedRead,done?"확인 완료 · 대기 중":background?"배경 읽기 완료":"규칙 확인 완료");
            sharedHint.text=state.paused?"참가자가 돌아오면 함께 진행합니다.":background?"모두 읽으면 캐릭터 선택으로 넘어갑니다.":sharedPageIndex<sharedPages.Length-1?"다음 페이지의 기본 규칙도 확인해 주세요.":"모두 확인하면 프롤로그를 시작합니다.";
        }
    }
}
