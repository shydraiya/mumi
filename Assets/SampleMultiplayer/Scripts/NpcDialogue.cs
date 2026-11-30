using System;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [CreateAssetMenu(menuName="Mumi/NPC Dialogue")]
    public sealed class NpcDialogue : ScriptableObject
    {
        public string npcId;
        public string displayName;
        public bool soloOnly;
        public int soloRole=-1;
        [TextArea(2,5)] public string greeting;
        public NpcTopic[] topics=Array.Empty<NpcTopic>();
        private void OnValidate(){if(string.IsNullOrWhiteSpace(npcId))npcId=Guid.NewGuid().ToString("N");}
    }

    [Serializable]
    public sealed class NpcTopic
    {
        public string question;
        public DiscoveryItem testimony;
        public EvidenceAccess access=new EvidenceAccess();
        public DiscoveryItem truth;
        public string[] requiredOwned=Array.Empty<string>();
        public string[] requiredRecorded=Array.Empty<string>();
        public bool HasProof(EvidenceLedger ledger,int slot)=>truth!=null && slot>=0 && slot<4 &&
            ((requiredOwned?.Length??0)+(requiredRecorded?.Length??0)>0) &&
            Array.TrueForAll(requiredOwned??Array.Empty<string>(),id=>ledger.Owners.TryGetValue(id,out int owner)&&owner==slot) &&
            Array.TrueForAll(requiredRecorded??Array.Empty<string>(),id=>ledger.Found[slot].Contains(id));
    }
}
