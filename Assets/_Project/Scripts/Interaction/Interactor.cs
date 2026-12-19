using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Player;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Ray-casts from the camera to find the <see cref="IInteractable"/> being looked at,
    /// publishes focus changes for the prompt UI, and calls Interact on button press.
    /// Put it on the Main Camera of the player.
    /// </summary>
    public class Interactor : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private float reach = 2.1f;
        [SerializeField, Tooltip("A small sphere is more forgiving than a thin ray for small objects.")]
        private float probeRadius = 0.06f;
        [SerializeField] private LayerMask layers = ~0;

        private IInteractable _focus;
        private string _focusPrompt;

        public IInteractable Focus => _focus;

        private void Awake()
        {
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
        }

        private void OnEnable() { if (input != null) input.InteractPressed += OnInteractPressed; }

        private void OnDisable()
        {
            if (input != null) input.InteractPressed -= OnInteractPressed;
            SetFocus(null);
            InteractOutline.Clear();
        }

        private void Update()
        {
            if (ControlLocks.IsLocked)
            {
                SetFocus(null);
                return;
            }

            IInteractable found = null;
            var ray = new Ray(transform.position, transform.forward);
            if (Physics.SphereCast(ray, probeRadius, out RaycastHit hit, reach, layers, QueryTriggerInteraction.Ignore))
            {
                var candidate = hit.collider.GetComponentInParent<IInteractable>();
                if (candidate != null && candidate.CanInteract(this)) found = candidate;
            }
            SetFocus(found);
        }

        private void SetFocus(IInteractable target)
        {
            string prompt = target?.GetPrompt(this);
            if (ReferenceEquals(target, _focus) && prompt == _focusPrompt) return;
            _focus = target;
            _focusPrompt = prompt;
            InteractOutline.Set(target is Component c && c != null ? c.gameObject : null);
            EventBus<InteractionFocusChanged>.Raise(new InteractionFocusChanged(target, prompt));
        }

        private void OnInteractPressed()
        {
            if (ControlLocks.IsLocked || _focus == null) return;
            if (_focus is Object unityObject && unityObject == null) return; // destroyed
            if (_focus.CanInteract(this)) _focus.Interact(this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * reach);
        }
    }
}
