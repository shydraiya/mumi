using System;
using System.Linq;

namespace Mumi.SampleMultiplayer
{
    public enum ObjectiveRule { NotAccused, CorrectFinalVote, OwnEvidence, DiscoverEvidence, PublicEvidence, OtherRoleNotAccused }
    [Serializable] public sealed class RoleObjective
    {
        public string id,title,evidenceId;
        public ObjectiveRule rule;
        public int points=2,otherRole=-1;
    }
    [Serializable] public sealed class ObjectiveResult
    {public string id,title,reason;public int points,earned;public bool achieved;}
    [Serializable] public sealed class PlayerScore
    {public int slot,role,total,maximum,rank;public string playerName;public ObjectiveResult[] objectives=Array.Empty<ObjectiveResult>();}

    // Host evaluates once at Reveal; discovery history is distinct from final ownership.
    public static class RoundScoring
    {
        public static PlayerScore[] Calculate(RoundSettings settings,RoundRules rules,EvidenceLedger ledger,string[] names)
        {
            if(rules.Phase!=RoundPhase.Reveal)throw new InvalidOperationException("Scores are final only at Reveal.");
            var scores=Enumerable.Range(0,4).Select(slot=>
            {
                int role=rules.Roles[slot];var score=new PlayerScore{slot=slot,role=role,playerName=names!=null&&slot<names.Length?names[slot]:"참가자 "+(slot+1)};
                if(role<0||role>=settings.roles.Length)return score;
                score.objectives=(settings.roles[role].objectives??Array.Empty<RoleObjective>()).Select(o=>Evaluate(o,slot,role,settings,rules,ledger)).ToArray();
                score.total=score.objectives.Sum(o=>o.earned);score.maximum=score.objectives.Sum(o=>o.points);return score;
            }).ToArray();
            foreach(var s in scores)s.rank=1+scores.Count(other=>other.total>s.total);
            return scores;
        }
        private static ObjectiveResult Evaluate(RoleObjective objective,int slot,int role,RoundSettings settings,RoundRules rules,EvidenceLedger ledger)
        {
            var result=new ObjectiveResult{id=objective.id,title=objective.title,points=objective.points};
            var entry=settings.FindEvidence(objective.evidenceId,settings.includeProvisionalEvidence);bool valid=entry!=null;
            switch(objective.rule)
            {
                case ObjectiveRule.NotAccused:result.achieved=rules.AccusedRole!=role;result.reason=result.achieved?"최종 지목 대상이 아님":"최종 지목 대상으로 선정됨";break;
                case ObjectiveRule.CorrectFinalVote:result.achieved=rules.Votes[slot]==settings.culpritRole;result.reason=result.achieved?"마지막 유효 투표에서 진범에게 투표":"마지막 투표가 진범 지목이 아님 (기권·미투표 포함)";break;
                case ObjectiveRule.OwnEvidence:
                    result.achieved=valid&&entry.transferable&&!entry.dialogueOnly&&ledger.Owners.TryGetValue(objective.evidenceId,out int owner)&&owner==slot;
                    result.reason=result.achieved?"종료 시 본인이 소유 (공개 여부와 무관)":"종료 시 미소유 — 조사 기록·양도 제안만으로는 득점 불가";break;
                case ObjectiveRule.DiscoverEvidence:result.achieved=valid&&ledger.Found[slot].Contains(objective.evidenceId);result.reason=result.achieved?"본인의 발견 기록에 등록됨":"본인의 발견 기록에 없음";break;
                case ObjectiveRule.PublicEvidence:result.achieved=valid&&ledger.Public.Contains(objective.evidenceId);result.reason=result.achieved?"전체 공개됨 (공개한 참가자와 무관)":"전체 공개되지 않음";break;
                case ObjectiveRule.OtherRoleNotAccused:result.achieved=objective.otherRole>=0&&objective.otherRole<4&&rules.AccusedRole!=objective.otherRole;result.reason=result.achieved?"보호할 인물이 최종 지목되지 않음":"보호할 인물이 최종 지목됨";break;
            }
            result.earned=result.achieved?result.points:0;return result;
        }
    }
}
