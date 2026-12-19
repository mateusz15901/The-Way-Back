using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Full-screen reading view for <see cref="ReadableNote"/>. Pauses player control while open.
    /// Lives on the Systems prefab canvas.
    /// </summary>
    public class NoteView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Text titleText;
        [SerializeField] private Text bodyText;
        [SerializeField] private InputAction closeAction = new InputAction("CloseNote", InputActionType.Button);

        private float _openedAt;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            if (closeAction.bindings.Count == 0)
            {
                closeAction.AddBinding("<Keyboard>/e");
                closeAction.AddBinding("<Keyboard>/escape");
                closeAction.AddBinding("<Mouse>/rightButton");
                closeAction.AddBinding("<Gamepad>/buttonEast");
                closeAction.AddBinding("<Gamepad>/buttonNorth");
            }
            if (group != null) PaperLook.Apply(group.transform);
            SetVisible(false);
            Services.Register(this);
        }

        private void OnDestroy()
        {
            closeAction.Disable();
            Services.Unregister(this);
        }

        public void Show(string title, string body)
        {
            if (titleText != null) titleText.text = title;
            if (bodyText != null) bodyText.text = body;
            _openedAt = Time.unscaledTime;
            SetVisible(true);
            ControlLocks.Add(this);
            closeAction.Enable();
        }

        public void Hide()
        {
            SetVisible(false);
            closeAction.Disable();
            ControlLocks.Remove(this);
        }

        private void Update()
        {
            // Small guard so the same key press that opened the note doesn't close it.
            if (IsOpen && Time.unscaledTime - _openedAt > 0.25f && closeAction.WasPressedThisFrame()) Hide();
        }

        private void SetVisible(bool visible)
        {
            IsOpen = visible;
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
        }
    }
}
