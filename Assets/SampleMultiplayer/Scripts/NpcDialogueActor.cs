using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    // Uses the existing first-hit, distance and wall-occlusion checks. Leave the
    // InspectableObject item empty: testimony must go through the server dialogue.
    [DisallowMultipleComponent,RequireComponent(typeof(InspectableObject))]
    public sealed class NpcDialogueActor : MonoBehaviour
    {
        public NpcDialogue dialogue;
        public bool CanTalkFrom(Vector3 eye,Transform observer)=>isActiveAndEnabled && dialogue!=null &&
            GetComponent<InspectableObject>().CanInspectFrom(eye,3.5f,observer);
    }
}
