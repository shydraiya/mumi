using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private Button prologueNext;
        private Text prologueReader;
        private Image prologueFade;
        private PrologueLine performanceLine;
        private void BuildPrologue(Vector2 size)
        {
            bool epilogue=page==Page.Epilogue;var endingLine=State.epilogue?.At(State.epilogueStep);
            performanceLine=epilogue?(endingLine==null?null:new PrologueLine(endingLine.readerRole,endingLine.speaker,endingLine.text,endingLine.minimumSeconds)):PrologueScript.At(State.prologueStep);
            var line=performanceLine;if(line==null)return;
            var header=Panel("Prologue Header",screen,new Color(.035f,.07f,.065f,.88f));Top(header.rectTransform,0,0,size.x,66);
            var title=Label("Prologue Title",header.transform,epilogue?"에필로그 · 마지막 선택":"프롤로그 · 어사의 죽음",24,theme.paperLight,true);Top(title.rectTransform,28,17,size.x-220,40);
            var count=Label("Prologue Progress",header.transform,epilogue?(State.epilogueStep+1)+" / "+State.epilogue.lines.Length:(State.prologueStep+1)+" / "+PrologueScript.Lines.Length,18,theme.gold,false,TextAnchor.MiddleRight);Top(count.rectTransform,size.x-170,18,140,36);
            float w=Mathf.Min(1400,size.x-56),h=Mathf.Min(300,size.y*.4f);
            var panel=Paper("Prologue Dialogue",screen);var rect=panel.rectTransform;
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(0,24);rect.sizeDelta=new Vector2(w,h);
            var speaker=Label("Prologue Speaker",panel.transform,line.speaker,26,theme.ink,true);Top(speaker.rectTransform,26,22,w-52,40);
            var scroll=Scroll("Prologue Lines",panel.transform,out var content);Top((RectTransform)scroll.transform,26,68,w-52,h-154);
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;layout.padding.right=14;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var body=Label("Prologue Body",content,line.text,22,theme.ink);body.lineSpacing=1.3f;
            prologueReader=Label("Prologue Reader Hint",panel.transform,"",17,theme.muted);Top(prologueReader.rectTransform,26,h-66,w-330,54);
            int lineIndex=epilogue?State.epilogueStep:State.prologueStep;
            prologueNext=MakeButton(epilogue?"Epilogue Next":"Prologue Next",panel.transform,"대사를 읽었습니다 · 다음",()=>Command(epilogue?"epilogueNext":"prologueNext",lineIndex),true);
            Top((RectTransform)prologueNext.transform,w-294,h-66,268,48);
            prologueFade=Panel("Prologue Fade",screen,Color.black);Stretch(prologueFade.rectTransform);prologueFade.raycastTarget=false;
        }
        private void UpdatePrologue()
        {
            var view=State;var line=performanceLine;if(line==null)return;bool epilogue=page==Page.Epilogue;
            float elapsed=epilogue?(previewState!=null?view.epilogueElapsed:session.EpilogueLineElapsed):(previewState!=null?view.prologueElapsed:session.PrologueLineElapsed);
            bool reader=epilogue?RoundSession.IsEpilogueReader(view):RoundSession.IsPrologueReader(view);
            bool waiting=view.paused || view.loading;
            prologueNext.interactable=reader && !waiting && elapsed>=line.minimumSeconds;
            string who=session.settings.roles[line.readerRole].name;
            bool substitute=view.solo && view.players[view.slot]?.role!=line.readerRole;
            prologueReader.text=waiting?"참가자 연결·준비를 기다립니다.":
                substitute?"1인 시연 · 자동 배역의 대사를 대신 읽어 주세요.":
                reader?"내 차례 · 대사를 읽고 다음을 눌러 주세요.":who+"의 차례 · 듣고 기다려 주세요.";
            float alpha=epilogue?(view.epilogueStep==0?1-Mathf.Clamp01(elapsed/.7f):0):view.prologueStep==0?1-Mathf.Clamp01(elapsed/.7f):
                view.prologueStep==PrologueScript.GatherStep?(elapsed<.65f?Mathf.Clamp01(elapsed/.4f):1-Mathf.Clamp01((elapsed-.85f)/.85f)):0;
            prologueFade.color=new Color(0,0,0,alpha);
        }
    }
}
