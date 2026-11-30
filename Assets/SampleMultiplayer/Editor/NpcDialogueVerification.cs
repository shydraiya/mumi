using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mumi.SampleMultiplayer.Editor
{
    // Synthetic fixtures only. No story NPC, testimony or scene asset is authored.
    internal sealed class NpcDialogueVerification : IDisposable
    {
        internal const string NpcId="__verification_npc",BasicId="__verification_testimony",PrivateId="__verification_private",DeniedId="__verification_denied",PhysicalId="__verification_physical";
        private readonly RoundSession session;
        private readonly RoundSettings original,temporary;
        private readonly GameObject actor;
        private readonly GameObject physical;
        private readonly NpcDialogue dialogue;
        private readonly DiscoveryItem[] items;

        internal NpcDialogueVerification(RoundSession session)
        {
            this.session=session;original=session.settings;temporary=UnityEngine.Object.Instantiate(original);session.settings=temporary;
            items=new[]{Item(BasicId),Item(PrivateId),Item(DeniedId),Item(PhysicalId)};
            temporary.evidence=temporary.evidence.Concat(items.Select((item,index)=>new EvidenceDefinition{item=item,dialogueOnly=index<3,transferable=index==3})).ToArray();
            physical=GameObject.CreatePrimitive(PrimitiveType.Cube);physical.name="Temporary Physical Evidence Verification";
            physical.transform.position=temporary.spawnOrigin+Vector3.up;
            var inspection=physical.AddComponent<InspectableObject>();var reference=new SerializedObject(inspection);
            reference.FindProperty("item").objectReferenceValue=items[3];reference.ApplyModifiedPropertiesWithoutUndo();
            physical.AddComponent<RoundEvidencePickup>().itemId=PhysicalId;
            dialogue=ScriptableObject.CreateInstance<NpcDialogue>();dialogue.npcId=NpcId;dialogue.displayName="검증용 증언자";
            dialogue.topics=new[]{
                new NpcTopic{question="기본 질문",testimony=items[0]},
                new NpcTopic{question="배역과 선행 발견 조건 질문",testimony=items[1],access=new EvidenceAccess{roleMask=1,requiredDiscoveries=new[]{BasicId}}},
                new NpcTopic{question="다른 배역 전용 질문",testimony=items[2],access=new EvidenceAccess{roleMask=4}}
            };
            actor=GameObject.CreatePrimitive(PrimitiveType.Cube);actor.name="Temporary NPC Dialogue Verification";
            actor.transform.position=new Vector3(10000,10000,10000);
            actor.AddComponent<NpcDialogueActor>().dialogue=dialogue;
            var player=session.Manager.LocalClient.PlayerObject;
            player.GetComponent<SampleNetworkPlayer>().enabled=false;player.GetComponent<CharacterController>().enabled=false;
            var camera=player.GetComponentInChildren<Camera>(true);
            Vector3 delta=actor.transform.position+Vector3.back*2-camera.transform.position;
            player.GetComponent<SampleOwnerNetworkTransform>().Teleport(player.transform.position+delta,Quaternion.identity,Vector3.one);
            Physics.SyncTransforms();
        }
        private static DiscoveryItem Item(string id)
        {
            var item=ScriptableObject.CreateInstance<DiscoveryItem>();var so=new SerializedObject(item);
            so.FindProperty("itemId").stringValue=id;so.FindProperty("displayName").stringValue=id;
            so.FindProperty("description").stringValue="Synthetic private testimony: "+id;so.ApplyModifiedPropertiesWithoutUndo();return item;
        }
        internal static void VerifyConfiguration()
        {
            var settings=ScriptableObject.CreateInstance<RoundSettings>();var item=Item("__configuration_initial");
            try
            {
                settings.roles=Enumerable.Range(0,4).Select(i=>new RoleDefinition()).ToArray();
                settings.roles[0].startingEvidence=new[]{item};
                settings.evidence=new[]{new EvidenceDefinition{item=item,transferable=true}};
                if(!settings.ValidateEvidence(out _))throw new Exception("Valid starting evidence rejected");
                settings.evidence[0].provisional=true;
                if(settings.ValidateEvidence(out _) || settings.FindEvidence(item.Id,false)!=null)throw new Exception("Unreviewed starting evidence accepted in confirmed mode");
                settings.includeProvisionalEvidence=true;
                if(!settings.ValidateEvidence(out _) || settings.FindEvidence(item.Id,true)==null)throw new Exception("Explicit prototype mode rejected its evidence");
                settings.includeProvisionalEvidence=false;settings.evidence[0].provisional=false;
                settings.roles[1].startingEvidence=new[]{item};
                if(settings.ValidateEvidence(out _))throw new Exception("Duplicate starting ownership accepted");
                settings.roles[1].startingEvidence=Array.Empty<DiscoveryItem>();
                settings.evidence[0].dialogueOnly=true;
                if(settings.ValidateEvidence(out _))throw new Exception("Transferable NPC testimony accepted");
                settings.evidence[0].dialogueOnly=false;settings.evidence[0].transferable=false;
                if(settings.ValidateEvidence(out _))throw new Exception("Nonphysical starting evidence accepted");
                settings.roles[0].startingEvidence=Array.Empty<DiscoveryItem>();
                settings.evidence=new[]{new EvidenceDefinition{item=item},new EvidenceDefinition{item=item}};
                if(settings.ValidateEvidence(out _))throw new Exception("Duplicate evidence catalog accepted");
            }
            finally{UnityEngine.Object.DestroyImmediate(settings);UnityEngine.Object.DestroyImmediate(item);}
        }
        internal void MoveOutOfRange(){actor.transform.position+=Vector3.forward*20;Physics.SyncTransforms();}
        public void Dispose()
        {
            if(session!=null)
            {
                session.settings=original;
                foreach(var id in new[]{BasicId,PrivateId,DeniedId,PhysicalId})
                {foreach(var found in session.Evidence.Found)found.Remove(id);session.Evidence.Public.Remove(id);session.Evidence.Owners.Remove(id);session.Evidence.Offers.Remove(id);}
            }
            UnityEngine.Object.DestroyImmediate(actor);UnityEngine.Object.DestroyImmediate(physical);UnityEngine.Object.DestroyImmediate(dialogue);
            foreach(var item in items)UnityEngine.Object.DestroyImmediate(item);
            UnityEngine.Object.DestroyImmediate(temporary);
        }
    }
}
