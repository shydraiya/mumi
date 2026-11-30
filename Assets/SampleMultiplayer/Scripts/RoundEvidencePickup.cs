using System;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed class RoundEvidencePickup : MonoBehaviour
    {
        public string itemId;
        // Only attached to transferable evidence; world observations stay in place.
        public void ApplyCollected(string[] collected)
        {
            bool available=Array.IndexOf(collected,itemId)<0;
            foreach(var r in GetComponentsInChildren<Renderer>(true))r.enabled=available;
            foreach(var c in GetComponentsInChildren<Collider>(true))c.enabled=available;
        }
    }
}
