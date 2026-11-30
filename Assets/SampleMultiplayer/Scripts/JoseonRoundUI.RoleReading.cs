using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private Text roleTimer,roleReadyCount,roleReadingHint,rolePageCounter,roleLeftBody,roleRightBody,roleLeftNumber,roleRightNumber;
        private Button roleReadButton,roleAdvanceButton,rolePreviousButton,roleNextButton;
        private bool reviewingRole;
        private RoleManuscriptPagination.Leaf[] roleLeaves;
        private string roleBookSource;
        private int roleSpread,roleBookRole=-1;
        public string RoleReadingSource=>roleBookSource;
        public int RoleReadingPageCount=>roleLeaves?.Length??0;
        public int RoleReadingSpreadIndex=>roleSpread;

        public static string ReadingText(string brief)
        {
            string text=brief??"";
            int note=text.IndexOf("\n\n제작 가안을 바탕으로 한 초기 배역서.",StringComparison.Ordinal);
            return (note>=0?text.Substring(0,note):text).Trim();
        }
        private void BuildRoleReading(Vector2 size)
        {
            var state=State;if(state==null)return;
            int slot=Mathf.Clamp(state.slot,0,3),role=state.players[slot].role;
            reviewingRole=state.phase!=RoundPhase.RoleReading;
            var frame=Frame("Private Role Manuscript",size,10000,10000);
            frame.sizeDelta=new Vector2(size.x-32,size.y-28);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            Seal(frame,"密",0,2,40);
            var title=Label("Role Reading Title",frame,RoleTitle(role)+"  /  개인 설정서",27,theme.paperLight,true);Top(title.rectTransform,56,1,w-430,38);
            var privacy=Label("Role Privacy Reminder",frame,"나에게만 전해진 이야기 · 다른 참가자에게 공개하지 마세요.",14,theme.gold);Top(privacy.rectTransform,57,36,w-430,22);
            roleTimer=Label("Role Reading Timer",frame,"",20,theme.paper,false,TextAnchor.MiddleRight);Top(roleTimer.rectTransform,w-300,0,300,30);
            roleReadyCount=Label("Role Ready Count",frame,"",15,theme.gold,false,TextAnchor.MiddleRight);Top(roleReadyCount.rectTransform,w-300,33,300,23);

            float paperHeight=h-114;
            var book=Paper("Sealed Role Manuscript",frame);Top(book.rectTransform,0,60,w,paperHeight);
            var fold=Panel("Manuscript Centre Fold",book.transform,new Color(theme.gold.r,theme.gold.g,theme.gold.b,.32f));Top(fold.rectTransform,w*.5f,27,1,paperHeight-48);
            float margin=28,gutter=48,columnWidth=(w-margin*2-gutter)*.5f;
            float textHeight=paperHeight-86;
            roleLeftBody=Label("Role Brief Body",book.transform,"",23,theme.ink);roleLeftBody.lineSpacing=1.3f;
            Top(roleLeftBody.rectTransform,margin,28,columnWidth,textHeight);
            roleRightBody=Label("Role Brief Body Right",book.transform,"",23,theme.ink);roleRightBody.lineSpacing=1.3f;
            Top(roleRightBody.rectTransform,w*.5f+gutter*.5f,28,columnWidth,textHeight);
            roleLeftNumber=Label("Left Folio Number",book.transform,"",15,theme.muted,false,TextAnchor.MiddleCenter);Top(roleLeftNumber.rectTransform,w*.25f-45,paperHeight-42,90,24);
            roleRightNumber=Label("Right Folio Number",book.transform,"",15,theme.muted,false,TextAnchor.MiddleCenter);Top(roleRightNumber.rectTransform,w*.75f-45,paperHeight-42,90,24);

            rolePreviousButton=MakeButton("Previous Role Pages",book.transform,"← 이전",()=>{roleSpread--;ShowRoleSpread();},false);Top((RectTransform)rolePreviousButton.transform,24,paperHeight-48,110,36);
            roleNextButton=MakeButton("Next Role Pages",book.transform,"다음 →",()=>{roleSpread++;ShowRoleSpread();},false);Top((RectTransform)roleNextButton.transform,w-134,paperHeight-48,110,36);
            foreach(var button in new[]{rolePreviousButton,roleNextButton})
            {var label=button.GetComponentInChildren<Text>();label.fontSize=18;Stretch(label.rectTransform,4);}
            rolePageCounter=Label("Role Page Counter",frame,"",15,theme.gold,false,TextAnchor.MiddleCenter);Top(rolePageCounter.rectTransform,w*.5f-100,h-43,200,32);

            string source=ReadingText(state.brief);int anchor=0;
            if(source==roleBookSource && role==roleBookRole && roleLeaves!=null)anchor=roleLeaves[Mathf.Min(roleSpread*2,roleLeaves.Length-1)].start;
            roleBookSource=source;roleBookRole=role;
            var generation=roleLeftBody.GetGenerationSettings(new Vector2(columnWidth,textHeight));
            generation.verticalOverflow=VerticalWrapMode.Overflow;generation.generateOutOfBounds=true;
            var measure=new TextGenerator();
            roleLeaves=RoleManuscriptPagination.Paginate(source,text=>measure.GetPreferredHeight(text,generation)/roleLeftBody.pixelsPerUnit<=textHeight-3);
            int leaf=Array.FindLastIndex(roleLeaves,p=>p.start<=anchor);roleSpread=Mathf.Max(0,leaf)/2;
            ShowRoleSpread();

            if(!reviewingRole)
            {
                roleReadingHint=Label("Role Reading Footer Hint",frame,"",16,theme.paper);Top(roleReadingHint.rectTransform,0,h-42,Mathf.Max(150,w*.5f-130),34);
                var leave=MakeButton("Leave Role Reading",frame,"나가기",()=>{if(previewState==null)session.Leave();},false,true);Top((RectTransform)leave.transform,w-484,h-44,92,40);
                roleAdvanceButton=MakeButton("Advance Role Reading",frame,"숙지 시간 마치기",()=>Command("advance"),false,true);Top((RectTransform)roleAdvanceButton.transform,w-382,h-44,182,40);
                roleReadButton=MakeButton("Complete Role Reading",frame,"배역 숙지 완료",()=>Command("read"),true);Top((RectTransform)roleReadButton.transform,w-190,h-44,190,40);
            }
            else
            {
                var reminder=Label("Private Reading Reminder",frame,"배역과 비밀은 본인에게만 표시됩니다.",16,theme.paper);Top(reminder.rectTransform,0,h-42,w*.5f-140,34);
                var back=MakeButton("Return to Evidence",frame,"증거 목록으로",()=>{if(previewState==null)session.CloseRoleBrief();},false,true);Top((RectTransform)back.transform,w-400,h-44,190,40);
                var close=MakeButton("Close Role Review",frame,state.phase==RoundPhase.Discussion1?"토론으로 돌아가기":"마을로 돌아가기",()=>{if(previewState==null)session.CloseRoleBrief(true);},true);Top((RectTransform)close.transform,w-200,h-44,200,40);
            }
        }
        private void ShowRoleSpread()
        {
            int count=roleLeaves.Length;roleSpread=Mathf.Clamp(roleSpread,0,(count-1)/2);int left=roleSpread*2;
            roleLeftBody.text=roleLeaves[left].text;
            roleRightBody.text=left+1<count?roleLeaves[left+1].text:"";
            roleLeftNumber.text=(left+1).ToString();roleRightNumber.text=left+1<count?(left+2).ToString():"";
            rolePreviousButton.interactable=roleSpread>0;roleNextButton.interactable=left+2<count;
            rolePageCounter.text=(left+1)+(left+1<count?"–"+(left+2):"")+" / "+count+"쪽";
        }
        private void UpdateRoleReading()
        {
            var state=State;if(state==null)return;int slot=Mathf.Clamp(state.slot,0,3);
            int seconds=previewState!=null?Math.Max(0,(int)Math.Ceiling(state.deadline-state.serverTime)):session.RemainingPhaseSeconds;
            roleTimer.text=state.paused?"참가자 재접속 대기":$"남은 시간  {seconds/60:00}:{seconds%60:00}";
            if(reviewingRole){roleReadyCount.text=RoundSession.PhaseName(state.phase);return;}
            roleReadyCount.text="숙지 완료  "+state.players.Count(p=>p.read)+" / 4";
            bool done=state.players[slot].read;
            SetButtonText(roleReadButton,done?"숙지 완료됨":"배역 숙지 완료");roleReadButton.interactable=!done && !state.paused && !state.loading;
            roleAdvanceButton.gameObject.SetActive(previewState!=null || session.Manager.IsServer);roleAdvanceButton.interactable=!state.paused && !state.loading;
            roleReadingHint.text=state.paused?"진행 시간이 멈췄습니다. 재접속을 기다립니다.":done?"준비 완료 · 다른 참가자를 기다리고 있습니다.":"좌 → 우 순서로 읽고 준비되면 숙지 완료를 눌러 주세요.";
        }
    }
}
