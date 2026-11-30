using UnityEngine;
using Unity.Netcode;

namespace Mumi.SampleMultiplayer
{
    using UnityEngine.Rendering;

#if ENABLE_INPUT_SYSTEM
    using UnityEngine.InputSystem;
#endif

    [RequireComponent(typeof(CharacterController))]
    public sealed class SampleNetworkPlayer : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform viewTransform;
        [SerializeField] private Animator animator;
        [SerializeField] private bool hideLocalBody = true;
        [SerializeField] private GameObject crosshairPrefab;

        private GameObject crosshairInstance;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 4f;
        [SerializeField, Min(0f)] private float sprintSpeed = 7f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
        [SerializeField, Min(0f)] private float gravity = 24f;

        [Header("Look")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
        [SerializeField, Range(45f, 90f)] private float verticalLookLimit = 85f;

        private readonly NetworkVariable<float> networkSpeed = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> networkPitch = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private float nextStateTime;
        private CharacterController controller;
        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private float verticalVelocity;
        private float pitch;
        private bool initialPlacementPending;
        private bool prologueCameraActive;
        public bool IsMenuOpen { get; private set; }
        private PlayerDiscovery discovery;
        public bool IsDiscoveryOpen => discovery != null && discovery.IsOpen;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            discovery = GetComponent<PlayerDiscovery>();
            // Netcode applies the approved spawn pose after instantiating the prefab.
            controller.enabled = false;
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

            SetCameraActive(false);
        }



        public override void OnNetworkSpawn()
        {
            if (RoundSession.Instance != null) DontDestroyOnLoad(gameObject);
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            initialPlacementPending = IsOwner;
            SetCameraActive(IsOwner);
            SetLocalBodyVisibility(!IsOwner || !hideLocalBody);
            if (IsOwner)
            {
                if (crosshairPrefab != null && crosshairInstance == null)
                    crosshairInstance = Instantiate(crosshairPrefab, transform);
                SetMenuOpen(false);
                if (discovery != null) discovery.Initialize();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (discovery != null) discovery.Shutdown();
            if (crosshairInstance != null) Destroy(crosshairInstance);
            if (IsOwner) SetCursorLocked(false);
            SetCameraActive(false);
        }

        private void SetCameraActive(bool active)
        {
            foreach (var camera in GetComponentsInChildren<Camera>(true)) camera.enabled = active;
            foreach (var listener in GetComponentsInChildren<AudioListener>(true)) listener.enabled = active;
        }

        private void OnDisable()
        {
            if (crosshairInstance != null) crosshairInstance.SetActive(false);
            if (IsOwner) SetCursorLocked(false);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (initialPlacementPending)
            {
                // All NetworkBehaviours have initialized before the first Update.
                // Use the same teleport path as R before enabling movement.
                initialPlacementPending = false;
                ResetToInitialPosition();
                return;
            }
            if (!IsOwner)
            {
                if (animator != null) animator.SetFloat(SpeedParameter, networkSpeed.Value, 0.1f, Time.deltaTime);
                if (viewTransform != null) viewTransform.localRotation = Quaternion.Euler(networkPitch.Value, 0f, 0f);
                return;
            }
            if (!FlowOverlay && discovery != null && discovery.HandleInput()) return;
            if (PressedReset() && !IsMenuOpen && FlowMovement && !FlowOverlay)
            {
                ResetToInitialPosition();
                return;
            }

            if (PressedEscape())
            {
                if (RoundSession.Instance != null) RoundSession.Instance.TogglePanel();
                else SetMenuOpen(!IsMenuOpen);
            }

            if (!IsMenuOpen && !FlowOverlay && Application.isFocused)
            {
                Look(ReadLook());
            }

            if (!IsMenuOpen && !FlowOverlay && FlowMovement && Application.isFocused) Move(ReadMovement(), IsSprinting(), PressedJump());
            else
            {
                // Keep gravity and landing active while the menu blocks player input.
                Move(Vector2.zero, false, false);
            }
        }

        public void SetMenuOpen(bool open)
        {
            if (!IsOwner) return;
            IsMenuOpen = open;
            if (open && discovery != null) discovery.ClearFocus();
            SetCursorLocked(!open && !FlowOverlay && Application.isFocused);
            UpdateCrosshairVisibility();
        }

        private void LateUpdate()
        {
            UpdateCrosshairVisibility();
            if (IsSpawned && IsOwner)
                SetCursorLocked(!IsMenuOpen && !FlowOverlay && Application.isFocused);
        }

        private void UpdateCrosshairVisibility()
        {
            if (crosshairInstance == null) return;
            bool visible = IsSpawned && IsOwner && !IsMenuOpen && !FlowOverlay && Application.isFocused;
            if (crosshairInstance.activeSelf != visible) crosshairInstance.SetActive(visible);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (IsSpawned && IsOwner)
                SetCursorLocked(focused && !IsMenuOpen && !FlowOverlay);
        }
        private bool FlowMovement => RoundSession.Instance == null || RoundSession.Instance.MovementAllowed;
        private bool FlowOverlay => RoundSession.Instance != null && RoundSession.Instance.HasOverlay;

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
            float sensitivity = RoundSession.Instance != null ? RoundSession.Instance.LookSensitivity : mouseSensitivity;
            transform.Rotate(Vector3.up, lookDelta.x * sensitivity, Space.Self);

            pitch = Mathf.Clamp(
                pitch - lookDelta.y * sensitivity,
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
                if (Time.unscaledTime >= nextStateTime)
                {
                    networkSpeed.Value = normalizedSpeed;
                    networkPitch.Value = pitch;
                    nextStateTime = Time.unscaledTime + 0.05f;
                }
            }
        }

        private void ResetToInitialPosition()
        {
            controller.enabled = false;
            GetComponent<SampleOwnerNetworkTransform>().Teleport(initialPosition, initialRotation, transform.localScale);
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
                networkSpeed.Value = 0f;
                networkPitch.Value = 0f;
            }

        }

        public void PlaceForPrologue(Vector3 position,Quaternion rotation)
        {
            if(!IsSpawned || !IsOwner)return;
            initialPosition=position;initialRotation=rotation;initialPlacementPending=false;
            ResetToInitialPosition();
        }

        [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]
        public void PlaceForPrologueRpc(Vector3 position,Quaternion rotation)=>PlaceForPrologue(position,rotation);

        public void SetPrologueCamera(bool cinematic)
        {
            if(!IsSpawned || !IsOwner)return;
            if(prologueCameraActive==cinematic)return;
            prologueCameraActive=cinematic;
            SetCameraActive(!cinematic);
            SetLocalBodyVisibility(cinematic || !hideLocalBody);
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

    }

