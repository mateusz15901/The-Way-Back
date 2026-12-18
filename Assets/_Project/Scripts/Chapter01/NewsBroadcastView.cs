using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Narrative;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Placeholder TV news graphics: channel bug, live clock, lower-third headline and a scrolling ticker.
    /// The real version should be a proper motion-graphics pass; the data fields stay the same.
    /// </summary>
    public class NewsBroadcastView : MonoBehaviour
    {
        [SerializeField] private Text headline;
        [SerializeField] private Text subheadline;
        [SerializeField] private Text clock;
        [SerializeField] private RectTransform ticker;
        [SerializeField] private float tickerSpeed = 120f;
        [SerializeField, Tooltip("Displayed broadcast time, e.g. 06:12. Kept static and in-world, not the player's clock.")]
        private string broadcastTime = "06:12";

        [SerializeField, Tooltip("How far subtitles are raised (1080p reference pixels) so they sit above the lower third and ticker.")]
        private float subtitleRaise = 230f;

        [TextArea] public string headlineText;
        [TextArea] public string subheadlineText;

        private float _tickerStartX;

        private void Start()
        {
            if (headline != null) headline.text = headlineText;
            if (subheadline != null) subheadline.text = subheadlineText;
            if (clock != null) clock.text = broadcastTime;
            if (ticker != null) _tickerStartX = ticker.anchoredPosition.x;
            if (Services.Get<ISubtitleDisplay>() is SubtitleView subtitles) subtitles.SetVerticalOffset(subtitleRaise);
        }

        private void OnDestroy()
        {
            if (Services.Get<ISubtitleDisplay>() is SubtitleView subtitles) subtitles.ResetOffset();
        }

        private void Update()
        {
            if (ticker == null) return;
            Vector2 p = ticker.anchoredPosition;
            p.x -= tickerSpeed * Time.deltaTime;
            if (p.x < _tickerStartX - ticker.rect.width - Screen.width) p.x = _tickerStartX;
            ticker.anchoredPosition = p;
        }
    }
}
