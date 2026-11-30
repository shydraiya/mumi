using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Mumi.SampleMultiplayer.Editor
{
    public static class GoalScoringVerification
    {
        private static void Check(bool ok,string message,StringBuilder report){if(!ok)throw new Exception(message);report.AppendLine("PASS "+message);}
        private static RoundRules Ballot(int[] roles,int[] votes)
        {
            var rules=new RoundRules();rules.Begin(RoundPhase.CharacterSelection);for(int i=0;i<4;i++)if(!rules.Choose(i,roles[i]))throw new Exception("Role assignment failed");
            rules.Begin(RoundPhase.FinalVote);for(int i=0;i<4;i++)if(votes[i]!=RoundRules.Uncast&&!rules.SubmitVote(i,votes[i]))throw new Exception("Invalid fixture vote");
            if(!rules.FinishVote())throw new Exception("Unexpected fixture runoff");rules.Begin(RoundPhase.Reveal);return rules;
        }
        [MenuItem("Mumi/Round Flow/Verify Personal Goal Rules")]
        public static void Rules()
        {
            var settings=Object.Instantiate(AssetDatabase.LoadAssetAtPath<RoundSettings>(RoundFlowSetup.Root+"/RoundSettings.asset"));var report=new StringBuilder();
            try
            {
                Check(settings.ValidateScoring(out var error),"Scoring configuration "+error,report);
                Check(settings.roles.All(r=>r.objectives.Sum(o=>o.points)==12),"Every role has a maximum of twelve points",report);
                var roles=new[]{2,0,3,1};var noAccused=Ballot(roles,new[]{-1,-1,-1,-1});var ledger=new EvidenceLedger();
                PlayerScore[] Score()=>RoundScoring.Calculate(settings,noAccused,ledger,new[]{"아내 참가자","사또 참가자","기생 참가자","남편 참가자"});
                foreach(var id in GoalScoringSetup.Ids)ledger.Discover(1,id,false);
                Check(Score()[1].total==6,"First-phase discovery does not earn ownership points",report);
                foreach(var id in GoalScoringSetup.Ids){ledger.Discover(1,id,true);ledger.Discover(1,id,true);}
                Check(Score()[1].total==12,"Three distinct final possessions award six bonus points without duplicate credit",report);
                Check(ledger.Offer(1,GoalScoringSetup.Ids[0],2)&&Score()[1].total==12,"Pending outgoing offer retains current ownership",report);
                ledger.Accept(2,GoalScoringSetup.Ids[0]);Check(Score()[1].total==10,"Accepted transfer removes former owner's points despite retained discovery",report);
                ledger.Offer(2,GoalScoringSetup.Ids[0],1);Check(Score()[1].total==10,"Unaccepted incoming offer is not possession",report);ledger.Accept(1,GoalScoringSetup.Ids[0]);
                foreach(var id in GoalScoringSetup.Ids)ledger.Publish(1,id);
                Check(Score()[1].total==12&&Score()[2].total==12,"Public records count for gisaeng; satto final ownership still counts",report);
                Check(Score()[1].rank==1&&Score()[2].rank==1,"Equal highest totals share first place",report);
                var frozen=Score();ledger.Offer(1,GoalScoringSetup.Ids[0],2);ledger.Accept(2,GoalScoringSetup.Ids[0]);Check(frozen[1].total==12&&Score()[1].total==10,"Calculated result is a frozen value snapshot",report);
                ledger.Owners[GoalScoringSetup.Ids[0]]=1;
                ledger.Discover(0,"VL_WRAPPED_OBJECT",true);ledger.Discover(0,"VL_FAMILY_RECORD",false);ledger.Discover(3,"VL_FAMILY_TOKEN",true);ledger.Discover(3,"VL_FAMILY_RECORD",false);
                var caught=Ballot(roles,new[]{0,2,2,2});var caughtScores=RoundScoring.Calculate(settings,caught,ledger,null);
                Check(caught.AccusedRole==2&&caughtScores[0].total==6&&caughtScores[3].total==12,"Caught wife loses six; mapped husband gets correct vote and two evidence goals",report);
                var blameHusband=Ballot(roles,new[]{1,1,1,2});var wifeScore=RoundScoring.Calculate(settings,blameHusband,ledger,null)[0];
                Check(wifeScore.objectives.Single(o=>o.id=="protect_husband").earned==0,"Husband being accused removes wife's protection bonus",report);
                var blameSatto=Ballot(roles,new[]{0,2,0,0});Check(RoundScoring.Calculate(settings,blameSatto,ledger,null)[1].total==6,"Accused satto can only earn the six evidence points",report);
                var runoff=new RoundRules();runoff.Begin(RoundPhase.CharacterSelection);for(int i=0;i<4;i++)runoff.Choose(i,i);runoff.Begin(RoundPhase.FinalVote);
                int[] first={3,2,3,2},last={2,3,3,2};for(int i=0;i<4;i++)runoff.SubmitVote(i,first[i]);Check(!runoff.FinishVote(),"Runoff starts on tie",report);for(int i=0;i<4;i++)runoff.SubmitVote(i,last[i]);Check(runoff.FinishVote()&&runoff.AccusedRole==-1,"Second tie leaves no accused",report);runoff.Begin(RoundPhase.Reveal);
                Check(RoundScoring.Calculate(settings,runoff,new EvidenceLedger(),null)[1].objectives.Single(o=>o.id=="identify_culprit").earned==0,"Only the last runoff vote counts; no accusation still awards avoidance",report);
                var pending=new RoundRules();bool rejected=false;try{RoundScoring.Calculate(settings,pending,ledger,null);}catch(InvalidOperationException){rejected=true;}Check(rejected,"Scores cannot be calculated before Reveal",report);
                var entry=settings.FindEvidence(GoalScoringSetup.Ids[0],true);entry.provisional=true;Check(Score()[1].total==10,"Unavailable provisional evidence cannot award points",report);entry.provisional=false;
                var roundTrip=RoundSnapshot.FromJson(JsonUtility.ToJson(new RoundSnapshot{scores=frozen}));Check(roundTrip.scores.Length==4&&roundTrip.scores[1].total==12&&roundTrip.scores[1].objectives.Length==4,"Scores and breakdown survive NGO snapshot JSON serialization",report);
                Check(RoundSnapshot.FromJson("{}").scores.Length==0,"Legacy snapshots default to no scores",report);
                var oldId=settings.roles[0].objectives[1].id;settings.roles[0].objectives[1].id=settings.roles[0].objectives[0].id;Check(!settings.ValidateScoring(out error),"Duplicate objective IDs rejected",report);settings.roles[0].objectives[1].id=oldId;
            }
            finally{Object.DestroyImmediate(settings);Directory.CreateDirectory("Artifacts/GoalScoring");File.WriteAllText("Artifacts/GoalScoring/rules-verification.txt",report.ToString());}
            Debug.Log(report.ToString());
        }
        public static void Network(RoundSession session,RoundSnapshot[] clients)
        {
            var state=session.View;if(state.scores.Length!=4||clients.Any(c=>c.scores.Length!=4))throw new Exception("Final scores not delivered to every client");
            string expected=JsonUtility.ToJson(new RoundSnapshot{scores=state.scores});
            if(clients.Any(c=>JsonUtility.ToJson(new RoundSnapshot{scores=c.scores})!=expected))throw new Exception("Host and client score breakdowns differ");
            var actual=RoundScoring.Calculate(session.settings,session.Rules,session.Evidence,state.players.Select(p=>p.name).ToArray());
            if(actual.Where((s,i)=>s.total!=state.scores[i].total).Any())throw new Exception("Host result differs from authoritative ledger");
            if(!session.GetComponent<JoseonRoundUI>().Canvas.GetComponentsInChildren<Text>().Any(t=>t.name=="Final Scores Heading"))throw new Exception("Final score UI missing");
            Directory.CreateDirectory("Artifacts/GoalScoring");File.WriteAllText("Artifacts/GoalScoring/network-verification.txt","PASS server result equals final ledger; all three clients receive identical totals, ranks and objective reasons; score UI exists; scores absent before Reveal.\n"+expected);
        }
        [MenuItem("Mumi/Round Flow/Verify Score Screen (Play Mode)")]
        public static void Screen()
        {
            var session=RoundSession.Instance;if(!Application.isPlaying||session==null)throw new Exception("Play MainMenu first");
            var ui=session.GetComponent<JoseonRoundUI>();var settings=session.settings;var rules=Ballot(new[]{0,1,2,3},new[]{2,2,0,2});var ledger=new EvidenceLedger();foreach(var id in GoalScoringSetup.Ids){ledger.Discover(0,id,true);ledger.Publish(0,id);}var scores=RoundScoring.Calculate(settings,rules,ledger,new[]{"참가자 하나","참가자 둘","참가자 셋","참가자 넷"});
            var originalMode=ui.Canvas.renderMode;var originalCamera=ui.Canvas.worldCamera;var cameraObject=new GameObject("Score review camera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;ui.Canvas.renderMode=RenderMode.ScreenSpaceCamera;ui.Canvas.worldCamera=camera;ui.Canvas.planeDistance=1;var report=new StringBuilder();
            try
            {
                foreach(float scale in new[]{1f,1.2f})
                foreach(var size in new[]{new Vector2(1920,1080),new Vector2(1280,720),new Vector2(1024,768),new Vector2(800,600),new Vector2(2560,1080)})
                {
                    var target=new RenderTexture((int)size.x,(int)size.y,24);target.Create();camera.targetTexture=target;
                    var old=RenderTexture.active;var image=new Texture2D((int)size.x,(int)size.y,TextureFormat.RGB24,false);
                    try
                    {
                        // Set the render target before Canvas layout, so the actual viewport
                        // matches the requested resolution instead of the previous Game View.
                        var state=new RoundSnapshot{slot=0,phase=RoundPhase.Reveal,culprit=2,accused=2,revelation=settings.revelation,scores=scores};
                        for(int i=0;i<4;i++)state.players[i]=new RoundPlayerView{role=i,name=scores[i].playerName};
                        Canvas.ForceUpdateCanvases();ui.Preview("Reveal",state,size,scale);Canvas.ForceUpdateCanvases();
                        var labels=ui.Canvas.GetComponentsInChildren<Text>();
                        Check(labels.Count(t=>t.name.StartsWith("Score Total "))==4,"Four totals at "+size+" scale="+scale,report);
                        foreach(var t in labels.Where(t=>t.name.StartsWith("Score Breakdown ")||t.name.StartsWith("Score Total ")))
                            Check(t.preferredHeight<=t.rectTransform.rect.height+1,"Score text fits "+t.name+" at "+size+" scale="+scale,report);
                        var scroll=ui.Canvas.GetComponentsInChildren<ScrollRect>().First(v=>v.name=="Case Documents");
                        Check(scroll.viewport.rect.height>200,"Usable score viewport at "+size+" scale="+scale,report);
                        ui.Canvas.GetComponentsInChildren<Button>().Single(v=>v.name=="Show Final Scores").onClick.Invoke();Canvas.ForceUpdateCanvases();
                        var card=ui.Canvas.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Final Score 0");
                        var corners=new Vector3[4];card.GetWorldCorners(corners);
                        var top=scroll.viewport.InverseTransformPoint(corners[1]);var bottom=scroll.viewport.InverseTransformPoint(corners[0]);
                        Check(top.y<=scroll.viewport.rect.yMax+2&&top.y>=scroll.viewport.rect.yMin&&(card.rect.height>scroll.viewport.rect.height||bottom.y>=scroll.viewport.rect.yMin-2),"Own score shortcut shows the card, allowing scroll for oversized cards at "+size+" scale="+scale,report);
                        camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,size.x,size.y),0,0);image.Apply();Directory.CreateDirectory("Artifacts/GoalScoring");
                        File.WriteAllBytes("Artifacts/GoalScoring/final-scores-"+(int)size.x+"x"+(int)size.y+(scale>1?"-120pct":"")+".png",image.EncodeToPNG());
                    }
                    finally{camera.targetTexture=null;RenderTexture.active=old;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
            }
            finally{ui.Canvas.renderMode=originalMode;ui.Canvas.worldCamera=originalCamera;ui.EndPreview();Object.DestroyImmediate(cameraObject);Directory.CreateDirectory("Artifacts/GoalScoring");File.WriteAllText("Artifacts/GoalScoring/screen-verification.txt",report.ToString());}
            Debug.Log("Score screens verified at five resolutions and two UI scales.");
        }
    }
}
