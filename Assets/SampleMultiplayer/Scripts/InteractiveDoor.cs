using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    public sealed class InteractiveDoor : MonoBehaviour
    {
        public enum Motion { Hinged, Sliding }
        public Motion motion;
        public Vector3 slideOffset;
        public Vector3 hingePoint;
        public float openAngle = 95f;
        public float duration = .65f;
        public Collider interactionCollider;
        public InteractiveDoor pairedDoor;
        public bool IsOpen { get; private set; }
        private Vector3 closedPosition;
        private Quaternion closedRotation;
        private float progress;
        private bool initialized;

        private void Awake() => Initialize();
        public void Initialize()
        {
            if (initialized) return;
            closedPosition = transform.localPosition;
            closedRotation = transform.localRotation;
            initialized = true;
        }
        public void SetOpen(bool value, bool immediate = false)
        {
            Initialize();
            if(value!=IsOpen && !immediate && Application.isPlaying &&
                (pairedDoor==null || GetInstanceID()<pairedDoor.GetInstanceID()))
                RoundSession.Instance?.GetComponent<RoundSoundPlayer>()?.PlayDoor(value,transform.position);
            IsOpen = value;
            if (immediate) { progress = value ? 1f : 0f; ApplyPose(); }
        }
#if UNITY_EDITOR
        public void PreviewOpenAmount(float amount)
        {Initialize();progress=Mathf.Clamp01(amount);IsOpen=progress>0;ApplyPose();}
#endif
        private void Update()
        {
            progress = Mathf.MoveTowards(progress, IsOpen ? 1f : 0f, Time.deltaTime / Mathf.Max(.01f, duration));
            ApplyPose();
        }
        private void ApplyPose()
        {
            float t = Mathf.SmoothStep(0f, 1f, progress);
            if (motion == Motion.Sliding)
            {
                transform.localPosition = closedPosition + closedRotation * slideOffset * t;
                transform.localRotation = closedRotation;
            }
            else
            {
                var rotation = Quaternion.AngleAxis(openAngle * t, Vector3.up);
                transform.localRotation = closedRotation * rotation;
                transform.localPosition = closedPosition + closedRotation * (hingePoint - rotation * hingePoint);
            }
        }
    }
}
