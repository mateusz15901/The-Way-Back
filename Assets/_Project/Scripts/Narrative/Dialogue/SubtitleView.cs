using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Settings;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Bottom-of-screen subtitles with a speaker name. Placeholder uses legacy UI Text so it works without
    /// importing TextMeshPro resources; swap to TMP_Text when doing the UI art pass.
    /// </summary>
    public class SubtitleView : MonoBehaviour, ISubtitleDisplay
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Text text;
        [SerializeField] private bool showSpeakerNames = true;

        private RectTransform _rect;
        private Vector2 _defaultPosition;
        private int _baseFontSize;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _defaultPosition = _rect.anchoredPosition;
            EnsureReadable();
            if (text != null) _baseFontSize = text.fontSize;
            ApplyUserSettings();
            Hide();
            Services.Register<ISubtitleDisplay>(this);
        }

        private void OnEnable() => GameSettings.Changed += ApplyUserSettings;
        private void OnDisable() => GameSettings.Changed -= ApplyUserSettings;

        private void OnDestroy() => Services.Unregister<ISubtitleDisplay>(this);

        // Subtitle size from the Settings screen.
        private void ApplyUserSettings()
        {
            if (text != null && _baseFontSize > 0) text.fontSize = Mathf.RoundToInt(_baseFontSize * GameSettings.SubtitleScale);
        }

        public void Show(string speaker, string line, Color speakerColor)
        {
            if (text == null || !GameSettings.SubtitlesEnabled) return;
            if (showSpeakerNames && !string.IsNullOrEmpty(speaker))
            {
                string hex = ColorUtility.ToHtmlStringRGB(speakerColor);
                text.text = $"<color=#{hex}>{speaker}</color>\n{line}";
            }
            else
            {
                text.text = line;
            }
            if (group != null) group.alpha = 1f;
        }

        /// <summary>
        /// Moves subtitles up by this many reference pixels (1080p canvas), e.g. above a TV lower third or ticker.
        /// Call <see cref="ResetOffset"/> when the scene ends.
        /// </summary>
        public void SetVerticalOffset(float pixels) => _rect.anchoredPosition = _defaultPosition + new Vector2(0f, pixels);

        public void ResetOffset() => _rect.anchoredPosition = _defaultPosition;

        // A dark outline keeps subtitles legible over bright or busy backgrounds (news graphics, headlights).
        private void EnsureReadable()
        {
            if (text == null || text.GetComponent<Outline>() != null) return;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
        }

        public void Hide()
        {
            if (group != null) group.alpha = 0f;
            if (text != null) text.text = string.Empty;
        }
    }
}
