using System;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed partial class JoseonRoundUI
    {
        private float BuildFinalScores(RectTransform parent,float width,float top,PlayerScore[] scores)
        {
            if(scores==null||scores.Length==0)return top;
            var heading=Label("Final Scores Heading",parent,"개인 목표 점수  /  종료 시 확정",28,theme.paperLight,true);Top(heading.rectTransform,0,top,width,48);top+=62;
            int columns=width>=1050?2:1;float cardWidth=(width-(columns-1)*20)/columns;float rowTop=top,rowHeight=0;
            var ordered=scores.OrderBy(s=>s.rank).ThenBy(s=>s.slot).ToArray();
            for(int i=0;i<ordered.Length;i++)
            {
                var s=ordered[i];int column=i%columns;if(column==0&&i>0){rowTop+=rowHeight+18;rowHeight=0;}
                var card=Paper("Final Score "+s.slot,parent);Top(card.rectTransform,column*(cardWidth+20),rowTop,cardWidth,180);
                var title=Label("Score Total "+s.slot,card.transform,s.rank+"위  ·  "+Role(s.role)+"  "+s.total+" / "+s.maximum+"점"+(State.slot==s.slot?"  · 나":""),23,theme.ink,true);Top(title.rectTransform,24,20,cardWidth-48,45);
                float titleHeight=Mathf.Max(45,Mathf.Ceil(title.preferredHeight)+4);Top(title.rectTransform,24,20,cardWidth-48,titleHeight);float nameY=24+titleHeight,detailY=nameY+37;
                var name=Label("Score Player "+s.slot,card.transform,s.playerName??"",16,theme.muted);Top(name.rectTransform,24,nameY,cardWidth-48,27);
                var text=new StringBuilder();foreach(var o in s.objectives??Array.Empty<ObjectiveResult>())text.AppendLine((o.achieved?"달성":"미달성")+"  "+o.earned+" / "+o.points+"점  ·  "+o.title+"\n"+o.reason+"\n");
                var detail=Label("Score Breakdown "+s.slot,card.transform,text.ToString().TrimEnd(),18,theme.ink);Top(detail.rectTransform,24,detailY,cardWidth-48,100);
                float body=Mathf.Ceil(detail.preferredHeight)+8;Top(detail.rectTransform,24,detailY,cardWidth-48,body);float height=detailY+body+24;card.rectTransform.sizeDelta=new Vector2(cardWidth,height);rowHeight=Mathf.Max(rowHeight,height);
            }
            return rowTop+rowHeight+24;
        }
    }
}
