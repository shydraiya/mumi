using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterAnimationShowcase : MonoBehaviour
    {
        [SerializeField, Min(0)] private float jumpHeight = .7f;
        private Animator animator;
        private Vector3 anchor;

        private void OnEnable()
        {
            animator = GetComponent<Animator>();
            anchor = transform.localPosition;
        }

        private void LateUpdate()
        {
            float height = Height(animator.GetCurrentAnimatorStateInfo(0));
            if (animator.IsInTransition(0))
                height = Mathf.Lerp(height, Height(animator.GetNextAnimatorStateInfo(0)), animator.GetAnimatorTransitionInfo(0).normalizedTime);
            transform.localPosition = anchor + Vector3.up * (height * jumpHeight);
        }

        private static float Height(AnimatorStateInfo state)
        {
            float phase = Mathf.Clamp01(state.normalizedTime);
            if (state.IsName("Jump")) return Mathf.Sin(phase * Mathf.PI * .5f);
            if (state.IsName("Fall")) return Mathf.Cos(phase * Mathf.PI * .5f);
            return 0;
        }

        private void OnDisable() => transform.localPosition = anchor;
    }
}
