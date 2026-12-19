using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheWayBack.Player
{
    /// <summary>
    /// Reads the "Player" action map of the project-wide input actions (Assets/InputSystem_Actions.inputactions)
    /// and exposes it as simple properties/events, so gameplay code never touches devices directly.
    /// Rebinding later only needs changes here.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField, Tooltip("Leave empty to use the project-wide actions (Project Settings > Input System Package).")]
        private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Player";

        [Header("Extra actions not in the template asset")]
        [SerializeField] private InputAction flashlightAction =
            new InputAction("Flashlight", InputActionType.Button, "<Keyboard>/f");

        [Header("Look")]
        [SerializeField, Tooltip("Degrees per second at full stick deflection.")]
        private float gamepadLookSpeed = 140f;

        private InputActionMap _map;
        private InputAction _move, _look, _sprint, _crouch, _interact;

        public Vector2 Move { get; private set; }

        /// <summary>Look delta for this frame in "mouse pixels"; gamepad input is converted to match.</summary>
        public Vector2 LookDelta { get; private set; }

        public bool LookIsFromGamepad { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchHeld { get; private set; }

        public event Action InteractPressed;
        public event Action FlashlightPressed;

        public float GamepadLookSpeed => gamepadLookSpeed;

        /// <summary>Name of the Interact key as bound right now ("E"), for on-screen prompts.</summary>
        public string InteractKeyLabel
        {
            get
            {
                if (_interact == null) return "E";
                string label = _interact.GetBindingDisplayString(InputBinding.DisplayStringOptions.DontIncludeInteractions);
                if (string.IsNullOrEmpty(label)) return "E";
                int slash = label.IndexOf(" | ", StringComparison.Ordinal);
                return slash > 0 ? label.Substring(0, slash) : label;
            }
        }

        private void Awake()
        {
            var asset = actions != null ? actions : InputSystem.actions;
            if (asset == null)
            {
                Debug.LogError("[Input] No InputActionAsset assigned and no project-wide actions configured.");
                enabled = false;
                return;
            }

            _map = asset.FindActionMap(actionMapName, throwIfNotFound: true);
            _move = _map.FindAction("Move", true);
            _look = _map.FindAction("Look", true);
            _sprint = _map.FindAction("Sprint", true);
            _crouch = _map.FindAction("Crouch", true);
            _interact = _map.FindAction("Interact", true);

            if (flashlightAction.bindings.Count < 2) flashlightAction.AddBinding("<Gamepad>/dpad/up");
        }

        private void OnEnable()
        {
            _map?.Enable();
            flashlightAction.Enable();
        }

        private void OnDisable()
        {
            flashlightAction.Disable();
            Move = Vector2.zero;
            LookDelta = Vector2.zero;
        }

        private void Update()
        {
            if (_map == null) return;

            Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);

            Vector2 look = _look.ReadValue<Vector2>();
            LookIsFromGamepad = _look.activeControl != null && _look.activeControl.device is Gamepad;
            LookDelta = look;

            SprintHeld = _sprint.IsPressed();
            CrouchHeld = _crouch.IsPressed() || (Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed);   // hold Left Ctrl (or C) to crouch

            // Polled rather than using 'performed', because the template binds Interact with a Hold interaction.
            if (_interact.WasPressedThisFrame()) InteractPressed?.Invoke();
            if (flashlightAction.WasPressedThisFrame()) FlashlightPressed?.Invoke();
        }
    }
}
