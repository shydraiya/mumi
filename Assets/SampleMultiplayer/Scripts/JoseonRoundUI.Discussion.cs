using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private Text discussionClock,discussionStatus,announcementTitle,announcementBody,announcementAuthor;
        private RectTransform evidenceList,evidenceDetail;
        private Button discussionAdvance;
        private string discussionSelection="",discussionSignature="";
        private int discussionTab;
        private RoundSnapshot discussionLastState;
        private bool discussionCoolingDown;
        private Button[] evidenceTabs;
        public void SelectNotebookEvidence(string id)
        {discussionTab=0;if(!string.IsNullOrEmpty(id))discussionSelection=id;discussionSignature="";}
        private void BuildDiscussion(Vector2 size)
        {
            var frame=Frame("Discussion Evidence Desk",size,1560,1080);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"議",0,0,52);
            var title=Label("Discussion Title",frame,page==Page.Notebook?"견문록":State.solo?"조사 내용 정리":"첫 번째 논의",32,theme.paperLight,true);Top(title.rectTransform,72,0,w-400,58);
            discussionClock=Label("Discussion Clock",frame,"",21,theme.gold,false,TextAnchor.MiddleRight);Top(discussionClock.rectTransform,w-310,0,310,48);
            var hint=Label("Discussion Hint",frame,State.solo?"첫 조사부터 물증을 회수합니다. 증거를 확보한 뒤 NPC에게 다시 질문하세요. 양도·공개는 사용하지 않습니다.":State.phase==RoundPhase.Investigation1?"직접 살펴본 단서를 기록합니다. 증거 공개는 토론부터, 회수와 양도는 2차 조사부터 가능합니다.":"발견 기록과 공개 정보를 비교하세요. 소유한 증거는 상대의 수락을 받아 양도할 수 있습니다.",18,theme.paper);Top(hint.rectTransform,0,68,w,53);
            float panelY=130,panelH=h-218,gap=18,leftW=(w-2*gap)*.26f,detailW=(w-2*gap)*.39f,rightW=w-leftW-detailW-2*gap;
            if(page==Page.Notebook || State.solo)detailW=w-leftW-gap;
            var listPaper=Paper("Evidence Register",frame);Top(listPaper.rectTransform,0,panelY,leftW,panelH);
            if(State.solo && discussionTab==2 || !State.solo && State.phase!=RoundPhase.InvestigationDiscussion2 && discussionTab==1)discussionTab=0;
            evidenceTabs=new Button[3];
            int tabCount=!State.solo && State.phase==RoundPhase.InvestigationDiscussion2?3:2;
            for(int i=0;i<tabCount;i++){int tab=State.solo?i:tabCount==3?i:i==0?0:2;evidenceTabs[tab]=MakeButton("Evidence Tab "+tab,listPaper.transform,tab==0?"발견 기록":tab==1?"소유 증거":"공개 정보",()=>{discussionTab=tab;discussionSelection="";discussionSignature="";});Top((RectTransform)evidenceTabs[tab].transform,16,24+i*44,leftW-32,38);}
            foreach(var tab in evidenceTabs)if(tab!=null){var caption=tab.GetComponentInChildren<Text>();caption.fontSize=18;Stretch(caption.rectTransform,3);}
            var listScroll=Scroll("Evidence Register Scroll",listPaper.transform,out evidenceList);Top((RectTransform)listScroll.transform,18,36+tabCount*44,leftW-36,panelH-54-tabCount*44);DiscussionLayout(evidenceList);
            var detailPaper=Paper("Evidence Detail Paper",frame);Top(detailPaper.rectTransform,leftW+gap,panelY,detailW,panelH);
            var detailScroll=Scroll("Evidence Detail Scroll",detailPaper.transform,out evidenceDetail);Top((RectTransform)detailScroll.transform,24,28,detailW-48,panelH-54);DiscussionLayout(evidenceDetail);
            if(page==Page.Discussion && !State.solo)
            {
            var board=Paper("Shared Evidence Board",frame);Top(board.rectTransform,leftW+detailW+2*gap,panelY,rightW,panelH);
            var boardLabel=Label("Shared Board Heading",board.transform,"모두에게 제시된 증거",24,theme.vermilion,true);Top(boardLabel.rectTransform,22,27,rightW-44,72);
            announcementAuthor=Label("Shared Evidence Presenter",board.transform,"",17,theme.muted);Top(announcementAuthor.rectTransform,22,104,rightW-44,66);
            announcementTitle=Label("Shared Evidence Title",board.transform,"",25,theme.ink,true);Top(announcementTitle.rectTransform,22,182,rightW-44,96);
            var sharedScroll=Scroll("Shared Evidence Scroll",board.transform,out var sharedContent);Top((RectTransform)sharedScroll.transform,22,290,rightW-44,panelH-312);DiscussionLayout(sharedContent);
            announcementBody=DiscussionText(sharedContent,"Shared Evidence Body","",21,theme.ink);
            }
            var leave=MakeButton("Leave Discussion",frame,page==Page.Notebook?"닫기 · Tab":"환경 설정",()=>{if(previewState==null){if(page==Page.Notebook)session.ToggleNotebook();else session.OpenSettingsPanel();}},false,true);Top((RectTransform)leave.transform,0,h-60,160,48);
            var brief=MakeButton("Discussion Role Brief",frame,"나의 배역서",()=>{if(previewState==null)session.OpenRoleBrief();},false,true);Top((RectTransform)brief.transform,174,h-60,180,48);
            discussionAdvance=MakeButton("Advance Discussion",frame,State.solo?(page==Page.Notebook?"조사 마치기":"정리 마치기"):page==Page.Notebook?"현재 단계 마치기":"토론 마치기",()=>Command("advance"),true);Top((RectTransform)discussionAdvance.transform,w-186,h-60,186,48);
            discussionStatus=Label("Discussion Status",frame,"",17,theme.paper);Top(discussionStatus.rectTransform,376,h-64,w-586,64);
            var options=MakeButton("Notebook Settings",frame,"설정",()=>{if(previewState==null)session.OpenSettingsPanel();},false,true);
            Top((RectTransform)options.transform,w-110,64,110,44);
            Top(hint.rectTransform,0,68,w-130,53);
            discussionSignature="";
        }
        private void DiscussionLayout(RectTransform content)
        {
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.spacing=14;layout.padding.right=12;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        }
        private Text DiscussionText(Transform parent,string name,string text,int size,Color color)
        {return Label(name,parent,text,size,color,name.Contains("Title"));}
        private Button DiscussionButton(Transform parent,string name,string text,Action action,bool primary=false)
        {var button=MakeButton(name,parent,text,action,primary);button.gameObject.AddComponent<LayoutElement>().preferredHeight=82;return button;}
        private void EvidenceCommand(string kind,string id,int target=0)
        {
#if UNITY_EDITOR
            if(previewState!=null){PreviewCommand?.Invoke(new RoundCommand{kind=kind,id=id,value=target});return;}
#endif
            session.Send(new RoundCommand{kind=kind,id=id,value=target});
        }
        private static void ClearDiscussionContent(RectTransform content)
        {foreach(Transform child in content.Cast<Transform>().ToArray()){child.gameObject.SetActive(false);if(Application.isPlaying)Destroy(child.gameObject);else DestroyImmediate(child.gameObject);}}
        private void UpdateDiscussion()
        {
            var state=State;if(state==null)return;
            int seconds=previewState!=null?(int)Math.Max(0,state.deadline-state.serverTime):session.RemainingPhaseSeconds;
            discussionClock.text=state.paused?"참가자 재접속 대기":$"남은 시간  {seconds/60:00}:{seconds%60:00}";
            discussionAdvance.gameObject.SetActive(previewState!=null || session.Manager.IsServer);discussionAdvance.interactable=!state.paused && !state.loading;
            double cooldown=previewState!=null?0:session.HighlightCooldown;
            discussionStatus.text=state.solo?"1인 시연 · 증거로 NPC를 추궁하세요.":state.phase==RoundPhase.Investigation1?"나만의 발견 기록입니다.\n공개는 토론부터 가능합니다.":state.paused?"진행 시간이 멈췄습니다.\n참가자의 재접속을 기다립니다.":cooldown>0?"다음 증거 제시까지 "+Math.Ceiling(cooldown)+"초":state.phase==RoundPhase.InvestigationDiscussion2?"공개 정보와 소유 증거를 확인하세요.\n발견 기록은 양도 후에도 유지됩니다.":"전체 공개는 증거를 공개합니다.\n공개 정보와 발견 기록은 유지됩니다.";
            if(page==Page.Discussion && !state.solo)
            {
            var shared=state.highlighted;
            announcementTitle.text=shared==null?"아직 제시된 증거가 없습니다":shared.name;
            announcementBody.text=shared==null?"왼쪽에서 증거를 고른 뒤 ‘전체 공개’를 누르면 이곳에 모든 참가자가 함께 볼 증거가 표시됩니다.":shared.description;
            announcementAuthor.text=shared==null?"공동 논의판":Role(state.players[Mathf.Clamp(state.highlightedBy,0,3)].role)+" 제시\n제시 순서 · "+state.highlightRevision;
            }
            if(discussionLastState==state && discussionSignature!="" && discussionCoolingDown==(cooldown>0))return;
            discussionLastState=state;discussionCoolingDown=cooldown>0;
            string signature=discussionTab+"|"+discussionSelection+"|"+JsonUtility.ToJson(new DiscussionEntries{found=state.found,published=state.published})+"|"+state.paused+"|"+(cooldown>0);
            if(signature==discussionSignature)return;discussionSignature=signature;
            ClearDiscussionContent(evidenceList);ClearDiscussionContent(evidenceDetail);
            for(int i=0;i<3;i++)if(evidenceTabs[i]!=null)evidenceTabs[i].interactable=i!=discussionTab;
            var entries=discussionTab==2?state.published:discussionTab==1?state.found.Where(e=>e.owned).ToArray():state.found;
            if(entries.Length==0)DiscussionText(evidenceList,"Empty Evidence Register",discussionTab==2?"아직 공개된 정보가 없습니다.":discussionTab==1?"소유한 증거가 없습니다.":"발견 기록이나 양도 제안이 없습니다.",20,theme.muted);
            foreach(var entry in entries)
            {
                string id=entry.id;DiscussionButton(evidenceList,"Select Evidence "+id,entry.name+(entry.incoming?" · 양도 제안":entry.owned?" · 소유":""),()=>{discussionSelection=id;discussionSignature="";},id==discussionSelection);
            }
            var selected=entries.FirstOrDefault(e=>e.id==discussionSelection);
            if(selected==null){DiscussionText(evidenceDetail,"Evidence Selection Hint","왼쪽 목록에서 증거를 선택하세요.",24,theme.muted);return;}
            bool active=!state.paused && !state.loading && (state.phase==RoundPhase.Discussion1 || state.phase==RoundPhase.InvestigationDiscussion2);
            bool known=selected.discovered || state.published.Any(e=>e.id==selected.id);
            var header=Rect("Evidence Detail Header",evidenceDetail);
            var headerLayout=header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerLayout.childControlWidth=true;headerLayout.childControlHeight=true;
            headerLayout.childForceExpandWidth=false;headerLayout.childForceExpandHeight=false;
            headerLayout.childAlignment=TextAnchor.UpperLeft;headerLayout.spacing=12;
            header.gameObject.AddComponent<LayoutElement>().minHeight=44;
            var evidenceTitle=DiscussionText(header,"Evidence Detail Title",selected.name,25,theme.ink);
            evidenceTitle.fontStyle=FontStyle.Bold;
            var titleSize=evidenceTitle.gameObject.AddComponent<LayoutElement>();
            titleSize.minWidth=0;titleSize.preferredWidth=0;titleSize.flexibleWidth=1;
            if(known && !state.solo)
            {
                var publish=MakeButton("Highlight Evidence",header,"전체 공개",()=>EvidenceCommand("highlight",selected.id),true);
                var buttonSize=publish.gameObject.AddComponent<LayoutElement>();
                buttonSize.minWidth=104;buttonSize.preferredWidth=104;buttonSize.preferredHeight=38;
                publish.GetComponentInChildren<Text>().fontSize=18;
                publish.interactable=active && state.phase==RoundPhase.Discussion1 && cooldown<=0;
                publish.gameObject.SetActive(state.phase==RoundPhase.Discussion1);
                if(!state.published.Any(e=>e.id==selected.id))DiscussionButton(evidenceDetail,"Publish Evidence","공개 정보에 올리기 · 회수 불가",()=>EvidenceCommand("publish",selected.id)).interactable=active;
            }
            var definition=session.settings.evidence.FirstOrDefault(e=>e.item!=null && e.item.Id==selected.id);
            if(known && definition?.item.Image!=null)
            {
                var illustration=Panel("Evidence Illustration",evidenceDetail,Color.white);
                illustration.sprite=definition.item.Image;illustration.preserveAspect=true;
                illustration.gameObject.AddComponent<LayoutElement>().preferredHeight=220;
            }
            DiscussionText(evidenceDetail,"Evidence Detail Body",selected.description,22,theme.ink);
            if(!state.solo && selected.incoming && state.phase==RoundPhase.InvestigationDiscussion2)
            {
                DiscussionText(evidenceDetail,"Transfer Offer Hint","이 증거의 양도 제안이 도착했습니다.",18,theme.muted);
                DiscussionButton(evidenceDetail,"Accept Evidence","양도 수락",()=>EvidenceCommand("accept",selected.id)).interactable=active;
                DiscussionButton(evidenceDetail,"Reject Evidence","양도 거절",()=>EvidenceCommand("reject",selected.id)).interactable=active;
            }
            if(!state.solo && selected.owned && state.phase==RoundPhase.InvestigationDiscussion2)
            {
                DiscussionText(evidenceDetail,"Transfer Heading","소유 증거 양도 · 상대방 수락 필요",18,theme.muted);
                for(int i=0;i<4;i++)if(i!=state.slot){int slot=i;DiscussionButton(evidenceDetail,"Offer Evidence "+i,Role(state.players[i].role)+"에게 양도 제안",()=>EvidenceCommand("offer",selected.id,slot)).interactable=active && state.players[i].connected;}
                DiscussionButton(evidenceDetail,"Cancel Evidence Offer","양도 제안 취소",()=>EvidenceCommand("cancel",selected.id)).interactable=active;
            }
        }
        [Serializable] private sealed class DiscussionEntries {public RoundEvidenceView[] found,published;}
    }
}
