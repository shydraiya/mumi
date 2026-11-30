using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class EpilogueVerification
    {
        private static int observed=-1;
        public static void Rules()
        {
            Directory.CreateDirectory("Artifacts/Epilogue");var report=new StringBuilder();int count=0;
            foreach(var roles in new[]{new[]{0,1,2,3},new[]{2,0,3,1}})
            for(int a=-1;a<4;a++)for(int b=-1;b<4;b++)for(int c=-1;c<4;c++)for(int ornament=-1;ornament<4;ornament++)for(int accused=-1;accused<4;accused++)
            {
                var ledger=new EvidenceLedger();var owners=new[]{a,b,c};for(int i=0;i<3;i++)if(owners[i]>=0)ledger.Owners[EpilogueScript.Records[i]]=owners[i];
                if(ornament>=0)ledger.Owners[EpilogueScript.SisterOrnament]=ornament;
                var plan=EpilogueScript.Build(accused,roles,ledger);
                bool sister=c>=0 && roles[c]==3 || ornament>=0 && roles[ornament]==3;bool three=owners.All(o=>o>=0 && roles[o]!=0);
                var expected=sister?MagistrateEnding.SisterAccusation:three?MagistrateEnding.ThreeRecords:MagistrateEnding.None;
                if(plan.magistrateEnding!=expected)throw new Exception("Ending precedence/ownership mismatch");
                var departures=plan.lines.Where(l=>l.escortRole>=0).Select(l=>l.escortRole).ToArray();
                if(departures.Distinct().Count()!=departures.Length)throw new Exception("Same person escorted twice");
                if((accused>=0 && !departures.Contains(accused)) || (accused<0 && departures.Any(r=>r!=0)))throw new Exception("Wrong accused departure");
                if((accused==0 || expected!=MagistrateEnding.None)!=departures.Contains(0))throw new Exception("Wrong magistrate departure");
                bool confession=plan.lines.Any(l=>l.readerRole==2 && l.text.Contains("그분을 죽인 건 저예요"));
                if(confession!=(accused==2))throw new Exception("Wife confession in wrong branch");
                for(int step=0;step<plan.lines.Length;step++)
                    for(int role=0;role<4;role++)
                        if(EpilogueScript.CanAdvance(plan,step,step,role)!=(role==plan.At(step).readerRole) || EpilogueScript.CanAdvance(plan,step,step+1,role))throw new Exception("Epilogue line authority failed");
                var clone=RoundSnapshot.FromJson(JsonUtility.ToJson(new RoundSnapshot{phase=RoundPhase.Epilogue,epilogue=plan,epilogueStep=1,epilogueElapsed=2}));
                if(clone.epilogue?.lines.Length!=plan.lines.Length || clone.epilogue.magistrateEnding!=expected)throw new Exception("Ending serialization mismatch");
                count++;
            }
            var discovered=new EvidenceLedger();foreach(var id in EpilogueScript.Records){discovered.Discover(3,id,false);discovered.Publish(3,id);}
            discovered.Discover(3,EpilogueScript.SisterOrnament,false);discovered.Publish(3,EpilogueScript.SisterOrnament);
            if(EpilogueScript.Build(-1,new[]{0,1,2,3},discovered).magistrateEnding!=MagistrateEnding.None)throw new Exception("Discovery/publication incorrectly counted as ownership");
            report.AppendLine("PASS "+count+" ending combinations; priority 4 over 3; final ownership by role, including permuted slots; no duplicate arrests; wife confession only when accused; no-accused branch; correct reader and stale-step rejection; snapshot serialization.");
            report.AppendLine("PASS discovery and public records alone do not trigger ownership endings.");
            File.WriteAllText("Artifacts/Epilogue/rules.txt",report.ToString());observed=-1;File.WriteAllText("Artifacts/Epilogue/network.txt","");
            Export();
        }
        private static void Export()
        {
            var doc=new StringBuilder("에필로그 · 마지막 선택\n\n최종 투표 종료 시 실제 소유로 판정합니다. 기생이 SC_PAST_MURDER(5년 전 살인 관련 기록) 또는 ST_SISTER_ORNAMENT(언니의 장신구)를 소유하면 고발 결말(4번)이 우선입니다. 아니면 세 기록 모두 사또 아닌 사람의 소유일 때 기록 결말(3번)입니다. 미회수·발견·공개만으로는 소유로 보지 않습니다.\n촌장 낭독: 남편 / 나레이션: 사또 / 각 인물의 대사: 해당 배역\n같은 인물은 한 번만 끌려갑니다. 추가 체포는 기존 점수 규칙을 바꾸지 않습니다.\n\n");
            for(int sample=0;sample<4;sample++)
            {
                var ledger=new EvidenceLedger();if(sample==2)foreach(var id in EpilogueScript.Records)ledger.Owners[id]=3;
                if(sample==3)foreach(var id in EpilogueScript.Records)ledger.Owners[id]=1;
                int accused=sample==0||sample==2?2:1;var plan=EpilogueScript.Build(accused,new[]{0,1,2,3},ledger);
                doc.AppendLine("=== "+new[]{"아내 지목 · 추가 고발 없음","상인 오인 지목 · 추가 고발 없음","아내 지목 + 기생의 고발 (4번 우선)","상인 오인 지목 + 세 기록 (3번)"}[sample]+" ===");
                foreach(var line in plan.lines)doc.AppendLine("["+line.speaker+" / 낭독: "+new[]{"사또","남편(상인)","아내","기생"}[line.readerRole]+"]\n"+line.text+(line.escortRole>=0?"\n(연출: "+new[]{"사또","남편","아내","기생"}[line.escortRole]+" 퇴장)":"")+"\n");
            }
            File.WriteAllText("Docs/Story/에필로그_상황극.txt",doc.ToString(),new UTF8Encoding(true));
        }
        public static void Observe(RoundSession session)
        {
            var view=session.View;if(observed==view.epilogueStep)return;
            var camera=GameObject.Find("Epilogue Camera");if(camera==null || !camera.GetComponent<Camera>().enabled)throw new Exception("Epilogue camera missing");
            var button=session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name=="Epilogue Next");
            if(button==null || button.interactable!=RoundSession.IsEpilogueReader(view))throw new Exception("Epilogue reader UI mismatch");
            if(session.MovementAllowed || session.InspectionAllowed || session.Manager.ConnectedClients.Values.Any(c=>c.PlayerObject!=null))throw new Exception("Epilogue gameplay controls/players not locked");
            observed=view.epilogueStep;File.AppendAllText("Artifacts/Epilogue/network.txt","PASS line "+observed+": frozen plan synchronized; designated reader; camera; no investigation input.\n");
            if(view.epilogue.At(observed).escortRole>=0 || observed==2)ScreenCapture.CaptureScreenshot("Artifacts/Epilogue/line-"+observed+".png");
        }
    }
}
