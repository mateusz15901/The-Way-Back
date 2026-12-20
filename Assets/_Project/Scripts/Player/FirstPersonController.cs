using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Settings;

namespace TheWayBack.Player
{
    /// <summary>
    /// Grounded first-person movement tuned for a slow, heavy, realistic feel: no jumping, short sprint,
    /// crouching with head-clearance check, and optional look limits for seated/lying scenes (car, hospital bed).
    ///
    /// Hierarchy expected:
    ///   Player (CharacterController, this, PlayerInputReader)  tag = Player
    ///     CameraPivot   (pitch rotates here, at eye height)
    ///       CameraBob   (HeadBob writes local offsets here)
    ///         Main Camera (Camera, AudioListener, CameraShake)
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Transform cameraPivot;

        [Header("Movement (m/s)")]
        [SerializeField] private float walkSpeed = 1.9f;
        [SerializeField] private float sprintSpeed = 3.8f;
        [SerializeField] private float crouchSpeed = 1.0f;
        [SerializeField] private float acceleration = 9f;
        [SerializeField] private float gravity = -18f;

        [Header("Crouch")]
        [SerializeField] private float standingHeight = 1.75f;
        [SerializeField] private float crouchHeight = 1.15f;
        [SerializeField] private float eyeBelowTop = 0.12f;
        [SerializeField] private float crouchTransitionSpeed = 7f;

        [Header("Look")]
        [SerializeField, Tooltip("Degrees per mouse pixel.")]
        private float mouseSensitivity = 0.09f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        /// <summary>Crouch walking is a slow creep: this scales <c>crouchSpeed</c> (kept in code so scenes saved with the old value follow).</summary>
        private const float CrouchSlowdown = 0.6f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _yaw;
        private float _pitch;
        private float _currentHeight;

        private bool _movementEnabled = true;
        private bool _lookEnabled = true;
        private bool _yawLimited;
        private float _yawCenter, _yawHalfRange;

        public bool IsGrounded => _controller.isGrounded;
        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public Vector3 HorizontalVelocity => _horizontalVelocity;
        public float Yaw => _yaw;
        /// <summary>Multiplies walk, sprint and crouch speed (1 = normal). Used for a limp.</summary>
        public float SpeedScale { get; set; } = 1f;
        public float Pitch => _pitch;
        public float StandingHeight => standingHeight;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (input == null) input = GetComponent<PlayerInputReader>();
            _yaw = transform.eulerAngles.y;
            _currentHeight = standingHeight;
            ApplyHeight(standingHeight);
        }

        private void OnEnable()
        {
            ControlLocks.Changed += OnControlLocksChanged;
            OnControlLocksChanged(ControlLocks.IsLocked);
            GameSettings.Changed += ApplyFieldOfView;
            ApplyFieldOfView();
        }

        private void OnDisable()
        {
            ControlLocks.Changed -= OnControlLocksChanged;
            GameSettings.Changed -= ApplyFieldOfView;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Player-chosen field of view (Settings screen). Cinematic cameras keep their authored FOV.
        private void ApplyFieldOfView()
        {
            var cam = GetComponentInChildren<Camera>(true);
            if (cam != null) cam.fieldOfView = GameSettings.FieldOfView;
        }

        private void OnControlLocksChanged(bool locked)
        {
            // Keep the cursor captured during cinematics too: they are part of the game, not a menu.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            bool locked = ControlLocks.IsLocked;
            if (_lookEnabled && !locked) HandleLook();
            HandleCrouch(_movementEnabled && !locked && input.CrouchHeld);
            HandleMovement(_movementEnabled && !locked ? input.Move : Vector2.zero);
        }

        private void HandleLook()
        {
            Vector2 delta = input.LookDelta;
            Vector2 degrees = input.LookIsFromGamepad
                ? delta * (input.GamepadLookSpeed * Time.deltaTime)
                : delta * mouseSensitivity;

            if (!input.LookIsFromGamepad) degrees *= GameSettings.MouseSensitivity;
            if (GameSettings.InvertY) degrees.y = -degrees.y;

            _yaw += degrees.x;
            _pitch = Mathf.Clamp(_pitch - degrees.y, minPitch, maxPitch);

            if (_yawLimited)
            {
                float offset = Mathf.DeltaAngle(_yawCenter, _yaw);
                _yaw = _yawCenter + Mathf.Clamp(offset, -_yawHalfRange, _yawHalfRange);
            }

            ApplyRotation();
        }

        private void HandleMovement(Vector2 move)
        {
            IsSprinting = input.SprintHeld && !IsCrouching && move.y > 0.1f;
            float targetSpeed = IsCrouching ? crouchSpeed * CrouchSlowdown : IsSprinting ? sprintSpeed : walkSpeed;
            targetSpeed *= SpeedScale;

            Vector3 wishDirection = transform.right * move.x + transform.forward * move.y;
            Vector3 targetVelocity = wishDirection * targetSpeed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, acceleration * Time.deltaTime);

            if (_controller.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f; // keeps us stuck to slopes/stairs
            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 motion = (_horizontalVelocity + Vector3.up * _verticalVelocity) * Time.deltaTime;
            if (_controller.enabled) _controller.Move(motion);
        }

        private void HandleCrouch(bool wantsCrouch)
        {
            if (!wantsCrouch && IsCrouching && !HasHeadroom()) wantsCrouch = true;
            IsCrouching = wantsCrouch;

            float target = IsCrouching ? crouchHeight : standingHeight;
            if (Mathf.Approximately(_currentHeight, target)) return;
            _currentHeight = Mathf.MoveTowards(_currentHeight, target, crouchTransitionSpeed * Time.deltaTime);
            ApplyHeight(_currentHeight);
        }

        private bool HasHeadroom()
        {
            float radius = _controller.radius * 0.95f;
            Vector3 origin = transform.position + Vector3.up * (_currentHeight - radius);
            float distance = standingHeight - _currentHeight;
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, distance, ~0, QueryTriggerInteraction.Ignore);
        }

        private void ApplyHeight(float height)
        {
            _controller.height = height;
            _controller.center = new Vector3(0f, height * 0.5f, 0f);
            if (cameraPivot != null)
                cameraPivot.localPosition = new Vector3(0f, height - eyeBelowTop, 0f);
        }

        private void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        // ---------------------------------------------------------------- public API

        /// <summary>Allow/forbid walking (e.g. Blake seated in the car can look around but not move).</summary>
        public void SetMovementEnabled(bool value) => _movementEnabled = value;

        public void SetLookEnabled(bool value) => _lookEnabled = value;

        /// <summary>Clamp yaw to +/- halfRange around the current facing (seated or lying scenes). halfRange &lt;= 0 removes it.</summary>
        public void SetYawLimit(float halfRangeDegrees)
        {
            _yawLimited = halfRangeDegrees > 0f;
            _yawCenter = _yaw;
            _yawHalfRange = halfRangeDegrees;
        }

        public void SetPitchLimits(float min, float max)
        {
            minPitch = min;
            maxPitch = max;
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            ApplyRotation();
        }

        /// <summary>Moves the player instantly (spawn points, loading a save). CharacterController must be disabled to teleport.</summary>
        public void Teleport(Vector3 position, float yaw, float pitch)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.position = position;
            _yaw = yaw;
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            ApplyRotation();
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _controller.enabled = wasEnabled;
        }

        public void SetCrouched(bool crouched)
        {
            IsCrouching = crouched;
            _currentHeight = crouched ? crouchHeight : standingHeight;
            ApplyHeight(_currentHeight);
        }
    }
}
