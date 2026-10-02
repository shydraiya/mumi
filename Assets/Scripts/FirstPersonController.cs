using UnityEngine;
using UnityEngine.Rendering;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public sealed class FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform viewTransform;
    [SerializeField] private Animator animator;
    [SerializeField] private bool hideLocalBody = true;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkSpeed = 4f;
    [SerializeField, Min(0f)] private float sprintSpeed = 7f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
    [SerializeField, Min(0f)] private float gravity = 24f;

    [Header("Look")]
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Range(45f, 90f)] private float verticalLookLimit = 85f;

    private CharacterController controller;
    private static readonly int SpeedParameter = Animator.StringToHash("Speed");
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private float verticalVelocity;
    private float pitch;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (viewTransform == null && Camera.main != null)
        {
            viewTransform = Camera.main.transform;
        }

        SetLocalBodyVisibility(!hideLocalBody);
    }

    private void OnEnable()
    {
        SetCursorLocked(true);
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
    }

    private void Update()
    {
        if (PressedReset())
        {
            ResetToInitialPosition();
            return;
        }

        if (PressedEscape())
        {
            SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
        }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Look(ReadLook());
        }

        Move(ReadMovement(), IsSprinting(), PressedJump());
    }

    public void SetViewTransform(Transform target)
    {
        viewTransform = target;
    }

    private void SetLocalBodyVisibility(bool visible)
    {
        foreach (Renderer bodyRenderer in GetComponentsInChildren<Renderer>(true))
        {
            if (viewTransform != null && bodyRenderer.transform.IsChildOf(viewTransform))
            {
                continue;
            }

            bodyRenderer.shadowCastingMode = visible
                ? ShadowCastingMode.On
                : ShadowCastingMode.ShadowsOnly;
        }
    }

    private void Look(Vector2 lookDelta)
    {
        transform.Rotate(Vector3.up, lookDelta.x * mouseSensitivity, Space.Self);

        pitch = Mathf.Clamp(
            pitch - lookDelta.y * mouseSensitivity,
            -verticalLookLimit,
            verticalLookLimit);

        if (viewTransform != null)
        {
            viewTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private void Move(Vector2 input, bool sprinting, bool jumpPressed)
    {
        Vector3 direction = transform.right * input.x + transform.forward * input.y;
        direction = Vector3.ClampMagnitude(direction, 1f);

        if (controller.isGrounded)
        {
            verticalVelocity = -2f;
            if (jumpPressed)
            {
                verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);
            }
        }
        else
        {
            verticalVelocity -= gravity * Time.deltaTime;
        }

        float speed = sprinting ? sprintSpeed : walkSpeed;
        Vector3 positionBeforeMove = transform.position;
        Vector3 velocity = direction * speed + Vector3.up * verticalVelocity;
        CollisionFlags collisionFlags = controller.Move(velocity * Time.deltaTime);

        if ((collisionFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }

        if (animator != null)
        {
            Vector3 displacement = transform.position - positionBeforeMove;
            displacement.y = 0f;
            float actualSpeed = displacement.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            float normalizedSpeed = Mathf.Clamp01(actualSpeed / Mathf.Max(sprintSpeed, 0.0001f));
            animator.SetFloat(SpeedParameter, normalizedSpeed, 0.1f, Time.deltaTime);
        }
    }

    private void ResetToInitialPosition()
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(initialPosition, initialRotation);
        controller.enabled = true;

        verticalVelocity = 0f;
        pitch = 0f;
        if (viewTransform != null)
        {
            viewTransform.localRotation = Quaternion.identity;
        }

        if (animator != null)
        {
            animator.SetFloat(SpeedParameter, 0f);
        }

    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private static Vector2 ReadMovement()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current == null)
        {
            return Vector2.zero;
        }

        Vector2 movement = Vector2.zero;
        movement.x = (Keyboard.current.dKey.isPressed ? 1f : 0f) -
                     (Keyboard.current.aKey.isPressed ? 1f : 0f);
        movement.y = (Keyboard.current.wKey.isPressed ? 1f : 0f) -
                     (Keyboard.current.sKey.isPressed ? 1f : 0f);
        return movement;
#else
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
    }

    private static Vector2 ReadLook()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
        return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
#endif
    }

    private static bool IsSprinting()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
               (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
#else
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
    }

    private static bool PressedJump()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetButtonDown("Jump");
#endif
    }

    private static bool PressedEscape()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    private static bool PressedReset()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}
