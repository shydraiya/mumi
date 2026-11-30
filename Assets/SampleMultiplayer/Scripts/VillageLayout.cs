using System;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [Serializable] public sealed class VillagePlace
    {
        public string key,label;
        public Transform anchor;
        public Vector3 approach;
    }

    // Scene layout only. These anchors do not create evidence or define story events.
    public sealed class VillageLayout : MonoBehaviour
    {
        public Bounds playableBounds=new Bounds(new Vector3(0,10,7.5f),new Vector3(60,60,75));
        public Terrain terrain;
        public VillagePlace[] places=Array.Empty<VillagePlace>();
        public BoxCollider[] boundaryWalls=Array.Empty<BoxCollider>();
        public Vector3[] trail=Array.Empty<Vector3>();
        private void OnDrawGizmosSelected()
        {
            Gizmos.color=new Color(.9f,.7f,.25f,.7f);Gizmos.DrawWireCube(playableBounds.center,playableBounds.size);
            foreach(var place in places)
            {
                if(place.anchor==null)continue;Gizmos.DrawWireSphere(place.approach,.4f);
#if UNITY_EDITOR
                UnityEditor.Handles.Label(place.anchor.position+Vector3.up*2,place.label);
#endif
            }
        }
    }
}
