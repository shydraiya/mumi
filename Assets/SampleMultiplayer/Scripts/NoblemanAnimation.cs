using Unity.Netcode;
using UnityEngine;

namespace Mumi.SampleMultiplayer
{
    // The CharacterController remains authoritative for motion; this only drives presentation.
    [RequireComponent(typeof(SampleNetworkPlayer), typeof(CharacterController))]
    public sealed class NoblemanAnimation : NetworkBehaviour
    {
        [SerializeField] private Animator animator;
        private readonly NetworkVariable<bool> grounded = new(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> verticalSpeed = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> movementYaw = new(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private CharacterController controller;
        private float nextSend;
        private float visualYaw;
        private static readonly int Grounded = Animator.StringToHash("Grounded");
        private static readonly int VerticalSpeed = Animator.StringToHash("VerticalSpeed");

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        private void LateUpdate()
        {
            if (!IsSpawned || animator == null) return;
            bool onGround = grounded.Value;
            float speed = verticalSpeed.Value;
            float yaw = movementYaw.Value;
            if (IsOwner)
            {
                if (!controller.enabled) return;
                speed = controller.velocity.y;
                onGround = controller.isGrounded && speed <= .1f;
                var direction = transform.InverseTransformDirection(controller.velocity);
                direction.y = 0;
                yaw = direction.sqrMagnitude > .04f ? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg : 0;
                if (onGround != grounded.Value || Time.unscaledTime >= nextSend)
                {
                    grounded.Value = onGround;
                    verticalSpeed.Value = speed;
                    movementYaw.Value = yaw;
                    nextSend = Time.unscaledTime + .05f;
                }
            }
            animator.SetBool(Grounded, onGround);
            animator.SetFloat(VerticalSpeed, speed);
            visualYaw = Mathf.MoveTowardsAngle(visualYaw, yaw, 720f * Time.deltaTime);
            animator.transform.localRotation = Quaternion.Euler(0, visualYaw, 0);
        }
    }
}
