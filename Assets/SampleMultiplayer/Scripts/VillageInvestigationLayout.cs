using System;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [Serializable] public sealed class VillageInteractionPoint
    { public string key;public InspectableObject target;public Vector3 approach; }

    // Authoring references used to review the scene's actual reachable interactions.
    public sealed class VillageInvestigationLayout : MonoBehaviour
    {
        public string contentVersion="village-investigation-v1";
        public NpcDialogueActor[] actors=Array.Empty<NpcDialogueActor>();
        public VillageInteractionPoint[] points=Array.Empty<VillageInteractionPoint>();
        private void OnDrawGizmosSelected()
        {
            Gizmos.color=new Color(.85f,.68f,.24f);
            foreach(var point in points)
            {
                Gizmos.DrawWireSphere(point.approach,.3f);
#if UNITY_EDITOR
                UnityEditor.Handles.Label(point.approach+Vector3.up*.3f,point.key);
#endif
            }
        }
    }
}
