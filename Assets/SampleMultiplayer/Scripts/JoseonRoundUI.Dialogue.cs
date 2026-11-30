using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private string lastDialogueKey;
        private void BuildDialogue(Vector2 size)
        {
            var dialogue=State?.dialogue;if(dialogue==null)return;
            var frame=Frame("NPC Conversation",size,1280,880);float w=frame.sizeDelta.x,h=frame.sizeDelta.y;
            var paper=Paper("Conversation Paper",frame);Top(paper.rectTransform,0,0,w,h);
            var title=Label("NPC Name",paper.transform,dialogue.name,30,theme.ink,true);Top(title.rectTransform,28,24,w-56,48);
            var hint=Label("Conversation Hint",paper.transform,State.solo?"확보한 증거가 있으면 같은 질문으로 추궁할 수 있습니다. 진술은 Tab에 기록됩니다.":"궁금한 일을 물어보세요. 들은 이야기는 나의 견문록에 기록됩니다.",18,theme.muted);Top(hint.rectTransform,28,80,w-56,46);
            float questionsWidth=(w-80)*.37f;
            var scroll=Scroll("Conversation Questions",paper.transform,out var content);Top((RectTransform)scroll.transform,28,142,questionsWidth,h-248);
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childControlWidth=true;layout.childForceExpandHeight=false;layout.spacing=14;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            if(dialogue.questions.Length==0)
            {var empty=Label("No Questions",content,"지금은 더 물어볼 이야기가 없습니다.",20,theme.muted);empty.gameObject.AddComponent<LayoutElement>().minHeight=80;}
            foreach(var question in dialogue.questions)
            {
                string id=question.id;
                var button=MakeButton("NPC Question "+id,content,question.question,()=>{if(previewState==null)session.AskQuestion(id);});
                var text=button.GetComponentInChildren<Text>();text.horizontalOverflow=HorizontalWrapMode.Wrap;
                float height=Mathf.Max(72,text.cachedTextGeneratorForLayout.GetPreferredHeight(question.question,new TextGenerationSettings
                    {font=text.font,fontSize=text.fontSize,scaleFactor=1,generationExtents=new Vector2(questionsWidth-32,0),horizontalOverflow=HorizontalWrapMode.Wrap,verticalOverflow=VerticalWrapMode.Overflow,lineSpacing=1})+32);
                button.gameObject.AddComponent<LayoutElement>().minHeight=height;
            }
            float answerX=questionsWidth+54,answerWidth=w-answerX-28;
            var divider=Panel("Conversation Divider",paper.transform,theme.gold);Top(divider.rectTransform,answerX-14,142,1,h-248);
            bool answered=!string.IsNullOrEmpty(dialogue.answerId);
            var heading=Label("NPC Answer Title",paper.transform,answered?dialogue.answerTitle:"이야기를 나누기",23,theme.ink,true);Top(heading.rectTransform,answerX,140,answerWidth,60);
            var answerScroll=Scroll("Conversation Answer",paper.transform,out var answerContent);Top((RectTransform)answerScroll.transform,answerX,212,answerWidth,h-378);
            var answerLayout=answerContent.gameObject.AddComponent<VerticalLayoutGroup>();answerLayout.childControlHeight=true;answerLayout.childControlWidth=true;answerLayout.childForceExpandHeight=false;answerLayout.padding.right=12;
            answerContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var body=Label("NPC Answer Body",answerContent,answered?dialogue.answer:string.IsNullOrWhiteSpace(dialogue.greeting)?"무엇이 궁금하시오?":dialogue.greeting,22,theme.ink);body.lineSpacing=1.35f;
            var recorded=Label("Conversation Record Notice",paper.transform,answered?"견문록에 기록되었습니다. 대화를 마친 뒤 Tab으로 다시 확인할 수 있습니다.":"질문을 선택하면 답변을 들을 수 있습니다.",17,theme.muted);Top(recorded.rectTransform,answerX,h-152,answerWidth,60);
            if(answered)
            {
                string id=dialogue.answerId;
                var notebook=MakeButton("Read Testimony in Notebook",paper.transform,"견문록에서 보기",()=>{if(previewState==null)session.OpenNotebook(id);});
                Top((RectTransform)notebook.transform,answerX,h-80,answerWidth,52);
            }
            var close=MakeButton("Close Conversation",paper.transform,"대화 마치기 · Esc",()=>{if(previewState==null)session.CloseDialogue();},true);
            Top((RectTransform)close.transform,28,h-80,questionsWidth,52);
        }
    }
}
