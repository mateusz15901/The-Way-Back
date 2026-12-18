using UnityEngine;
using UnityEngine.InputSystem;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Lets the player turn the head a little during a cinematic (e.g. Blake in the passenger seat looking at Jack),
    /// within a yaw/pitch range around the shot's framing. The edges are soft, so the view slows before it stops.
    /// Put it on a pivot above the camera (the camera keeps its own <see cref="CameraShake"/>).
    /// Works while player control is locked, because it never moves the player, only the view.
    /// </summary>
    public class CinematicHeadLook : MonoBehaviour
    {
        [SerializeField, Tooltip("Degrees left (negative) and right (positive) of the starting direction.")]
        private Vector2 yawRange = new Vector2(-60f, 40f);
        [SerializeField, Tooltip("Degrees down (negative) and up (positive) of the starting direction.")]
        private Vector2 pitchRange = new Vector2(-25f, 15f);
        [SerializeField, Tooltip("Degrees per mouse count.")] private float mouseSensitivity = 0.07f;
        [SerializeField, Tooltip("Degrees per second at full stick.")] private float stickSpeed = 90f;
        [SerializeField, Tooltip("How quickly the view catches up with the input. Higher = snappier.")]
        private float smoothing = 12f;
        [SerializeField, Tooltip("Degrees from each edge where movement starts to slow.")] private float softEdge = 12f;
        [SerializeField, Tooltip("Lock the OS cursor to the window (hidden) while this is active. " +
                                 "Turn off to leave the system cursor free; mouse look still works but stops at screen edges.")]
        private bool lockCursor = true;

        [SerializeField] private InputAction lookAction = new InputAction("CinematicLook", InputActionType.Value);

        private Quaternion _rest;
        private float _yaw, _pitch, _targetYaw, _targetPitch;

        private void Awake()
        {
            _rest = transform.localRotation;
            if (lookAction.bindings.Count == 0)
            {
                lookAction.AddBinding("<Mouse>/delta");
                lookAction.AddBinding("<Gamepad>/rightStick");
            }
        }

        private void OnEnable()
        {
            lookAction.Enable();
            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            lookAction.Disable();
            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void Update()
        {
            Vector2 input = lookAction.ReadValue<Vector2>();
            var control = lookAction.activeControl;
            bool stick = control != null && control.device is Gamepad;
            Vector2 delta = stick ? input * (stickSpeed * Time.deltaTime) : input * mouseSensitivity;

            _targetYaw = SoftAdd(_targetYaw, delta.x, yawRange);
            _targetPitch = SoftAdd(_targetPitch, delta.y, pitchRange);

            float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            _yaw = Mathf.Lerp(_yaw, _targetYaw, k);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, k);
            transform.localRotation = _rest * Quaternion.Euler(-_pitch, _yaw, 0f);
        }

        /// <summary>Adds 'delta' to 'value', slowing it near the ends of 'range' and never passing them.</summary>
        private float SoftAdd(float value, float delta, Vector2 range)
        {
            if (Mathf.Abs(delta) < 1e-6f) return value;
            float edge = delta > 0f ? range.y : range.x;
            float room = Mathf.Abs(edge - value);
            float scale = softEdge > 0f ? Mathf.Clamp01(room / softEdge) : 1f;
            return Mathf.Clamp(value + delta * Mathf.Max(scale, 0.05f), range.x, range.y);
        }
    }
}
