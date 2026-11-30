using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [Serializable]
    public sealed class EvidenceAccess
    {
        [Tooltip("배역 슬롯 비트: 사또 1, 남편 2, 아내 4, 기생 8. -1은 모두.")]
        public int roleMask=-1;
        [Tooltip("RoundPhase 값의 비트. -1은 모든 단계. 실제 조사는 조사 단계에서만 허용됩니다.")]
        public int phaseMask=-1;
        public string[] requiredDiscoveries=Array.Empty<string>();

        public bool Allows(int role,RoundPhase phase,ICollection<string> discoveries)
        {
            int phaseId=(int)phase;
            return role>=0 && role<4 && phaseId>=0 && phaseId<31 &&
                (roleMask&(1<<role))!=0 && (phaseMask&(1<<phaseId))!=0 &&
                (requiredDiscoveries??Array.Empty<string>()).All(id=>!string.IsNullOrWhiteSpace(id) && discoveries!=null && discoveries.Contains(id));
        }
    }
}
