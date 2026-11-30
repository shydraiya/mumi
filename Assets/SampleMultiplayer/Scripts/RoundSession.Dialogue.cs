using System;
using System.Linq;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [Serializable] public sealed class DialogueQuestionView {public string id,question;}
    [Serializable] public sealed class DialogueView
    {
        public string npcId,name,greeting,answerId,answerTitle,answer;
        public DialogueQuestionView[] questions=Array.Empty<DialogueQuestionView>();
    }

    public sealed partial class RoundSession
    {
        private NpcDialogueActor ReachableNpc(int slot,string id)
        {
            if(string.IsNullOrWhiteSpace(id) || !Manager.ConnectedClients.TryGetValue(seats[slot].client,out var client) || client.PlayerObject==null)return null;
            var actors=FindObjectsByType<NpcDialogueActor>(FindObjectsSortMode.None)
                .Where(n=>n.dialogue!=null && n.dialogue.npcId==id && (!n.dialogue.soloOnly || SoloMode)).ToArray();
            if(actors.Length!=1)return null; // Duplicate IDs cannot select an arbitrary actor.
            var player=client.PlayerObject.transform;
            var camera=client.PlayerObject.GetComponentInChildren<Camera>(true);
            return actors[0].CanTalkFrom(camera!=null?camera.transform.position:player.position+Vector3.up*1.5f,player)?actors[0]:null;
        }

        private bool TopicAllowed(int slot,NpcTopic topic)
        {
            if(topic==null || topic.testimony==null || string.IsNullOrWhiteSpace(topic.question))return false;
            var definition=KnownEvidence(topic.testimony.Id);
            return definition!=null && definition.item==topic.testimony && !definition.transferable && definition.dialogueOnly &&
                AccessAllowed(slot,definition.access) && AccessAllowed(slot,topic.access);
        }
        private bool AccessAllowed(int slot,EvidenceAccess access)=>access==null ||
            access.Allows(Rules.Roles[slot],Rules.Phase,Evidence.Found[slot]) ||
            (SoloMode && Rules.Phase==RoundPhase.Investigation1 && access.Allows(Rules.Roles[slot],RoundPhase.InvestigationDiscussion2,Evidence.Found[slot]));

        private DialogueView DialogueFor(int slot)
        {
            if(!Rules.CanMove || waitingScene || seats.Any(s=>s==null || !s.connected || s.loaded!=SceneFor(Rules.Phase)))return null;
            var actor=ReachableNpc(slot,seats[slot].dialogue);
            if(actor==null)return null;
            var topics=(actor.dialogue.topics??Array.Empty<NpcTopic>()).Where(t=>TopicAllowed(slot,t)).ToArray();
            string answerId=seats[slot].dialogueAnswer;
            var answerTopic=topics.FirstOrDefault(t=>(t.testimony.Id==answerId || t.truth?.Id==answerId) && Evidence.Found[slot].Contains(answerId));
            var answer=answerTopic==null?null:answerTopic.truth?.Id==answerId?answerTopic.truth:answerTopic.testimony;
            return new DialogueView{npcId=actor.dialogue.npcId,name=actor.dialogue.displayName,greeting=actor.dialogue.greeting,
                answerId=answer?.Id,answerTitle=answer?.DisplayName,answer=answer?.Description,
                questions=topics.GroupBy(t=>t.testimony.Id).Select(g=>new DialogueQuestionView{id=g.Key,question=(g.First().HasProof(Evidence,slot)?"증거 제시 · ":"")+g.First().question}).ToArray()};
        }

        private void AnswerQuestion(int slot,string id)
        {
            var actor=ReachableNpc(slot,seats[slot].dialogue);
            if(actor==null)return;
            var topic=(actor.dialogue.topics??Array.Empty<NpcTopic>()).FirstOrDefault(t=>t?.testimony?.Id==id && TopicAllowed(slot,t));
            if(topic==null)return;
            // Testimony is a private discovery, never a world pickup or ownership.
            var answer=topic.HasProof(Evidence,slot)?topic.truth:topic.testimony;
            var definition=KnownEvidence(answer.Id);if(definition==null || !definition.dialogueOnly || definition.transferable)return;
            Rules.DiscoverEvidence(Evidence,slot,answer.Id,false);
            seats[slot].dialogueAnswer=answer.Id;
        }

        public void TalkTo(string npcId)=>Send(new RoundCommand{kind="talk",id=npcId});
        public void AskQuestion(string id)
        {
            Send(new RoundCommand{kind="question",id=id});
        }
        public void CloseDialogue()=>Send(new RoundCommand{kind="closeDialogue"});
    }
}
