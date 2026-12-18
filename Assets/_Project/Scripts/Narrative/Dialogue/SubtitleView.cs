using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;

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

        private void Awake()
        {
            Hide();
            Services.Register<ISubtitleDisplay>(this);
        }

        private void OnDestroy() => Services.Unregister<ISubtitleDisplay>(this);

        public void Show(string speaker, string line, Color speakerColor)
        {
            if (text == null) return;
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

        public void Hide()
        {
            if (group != null) group.alpha = 0f;
            if (text != null) text.text = string.Empty;
        }
    }
}
