using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Core.UI
{
    /// <summary>
    /// Main-menu credits: shows a full-screen panel whose text comes from a TextAsset in Resources
    /// (default "TheWayOut/Credits", i.e. Assets/Game/Shared/Resources/TheWayOut/Credits.txt) and scrolls it upwards.
    /// Wire a menu button to <see cref="Show"/> and the panel's Back button to <see cref="Hide"/>.
    /// Keeping the text in one file means third-party credits (licence lines) are edited in one place.
    /// </summary>
    public class CreditsScreen : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private Text body;
        [Tooltip("Resources path of the credits TextAsset, without extension.")]
        [SerializeField] private string resourcePath = "TheWayOut/Credits";
        [Tooltip("Scroll speed in canvas units per second.")]
        [SerializeField] private float scrollSpeed = 45f;
        [Tooltip("Selected when the panel closes, so keyboard/gamepad focus returns to the menu.")]
        [SerializeField] private GameObject returnSelection;
        [SerializeField] private GameObject backButton;
        [Tooltip("Off when something else (the menu's screen manager) shows and hides the panel; the credits then restart from the top every time the panel is enabled.")]
        [SerializeField] private bool manageVisibility = true;

        private RectTransform _bodyRect;
        private float _startY;

        private void Awake()
        {
            if (manageVisibility && panel != null) panel.SetActive(false);
            if (body == null) return;
            _bodyRect = body.rectTransform;
            _startY = _bodyRect.anchoredPosition.y;
            var credits = Resources.Load<TextAsset>(resourcePath);
            body.text = credits != null ? credits.text : "Credits file missing: Resources/" + resourcePath;
        }

        private void OnEnable()
        {
            if (!manageVisibility && _bodyRect != null)
                _bodyRect.anchoredPosition = new Vector2(_bodyRect.anchoredPosition.x, _startY);
        }

        /// <summary>Opens the credits from the top.</summary>
        public void Show()
        {
            if (panel == null) return;
            panel.SetActive(true);
            if (_bodyRect != null) _bodyRect.anchoredPosition = new Vector2(_bodyRect.anchoredPosition.x, _startY);
            Select(backButton);
        }

        /// <summary>Closes the credits and gives focus back to the menu.</summary>
        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
            Select(returnSelection);
        }

        private void Update()
        {
            if (panel == null || !panel.activeSelf || _bodyRect == null) return;
            // Scroll until the last line has passed the top, then hold.
            float end = _startY + body.preferredHeight + 200f;
            float y = Mathf.Min(end, _bodyRect.anchoredPosition.y + scrollSpeed * Time.unscaledDeltaTime);
            _bodyRect.anchoredPosition = new Vector2(_bodyRect.anchoredPosition.x, y);
        }

        private static void Select(GameObject target)
        {
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem != null && target != null) eventSystem.SetSelectedGameObject(target);
        }
    }
}
