using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Menu
{
    /// <summary>
    /// The menu's opening beat and the title's idle life:
    ///  1. a black cover fades away over the drifting forest road,
    ///  2. the title fades in out of wide letter-spacing and settles,
    ///  3. the subtitle and each menu entry reveal one after another,
    ///  4. afterwards the title breathes slightly and now and then flickers like a failing bulb.
    /// </summary>
    public class MenuIntro : MonoBehaviour
    {
        [SerializeField] private CanvasGroup cover;
        [SerializeField] private CanvasGroup title;
        [SerializeField] private LetterSpacing titleSpacing;
        [SerializeField] private CanvasGroup subtitle;
        [SerializeField, Tooltip("Revealed in order, one after another.")] private CanvasGroup[] entries = new CanvasGroup[0];
        [SerializeField] private float coverFadeSeconds = 3.5f;
        [SerializeField] private float titleDelay = 1.4f;
        [SerializeField] private float settledSpacing = 14f;
        [SerializeField] private float startSpacing = 46f;

        private float _t;
        private bool _revealed;
        private float _nextFlicker;

        private void Start()
        {
            if (cover != null) cover.alpha = 1f;
            if (title != null) title.alpha = 0f;
            if (subtitle != null) subtitle.alpha = 0f;
            // Entries are inert until they have faded in: no clicks, no hover sounds on invisible buttons.
            foreach (var e in entries) SetUsable(e, false);
            if (titleSpacing != null) titleSpacing.Spacing = startSpacing;
            _nextFlicker = Random.Range(6f, 12f);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return FadeGroup(cover, 1f, 0f, coverFadeSeconds);
            if (cover != null) cover.gameObject.SetActive(false);
        }

        private IEnumerator RevealRoutine()
        {
            float duration = 3.2f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (title != null) title.alpha = k;
                if (titleSpacing != null) titleSpacing.Spacing = Mathf.Lerp(startSpacing, settledSpacing, k);
                yield return null;
            }
            if (title != null) title.alpha = 1f;
            if (titleSpacing != null) titleSpacing.Spacing = settledSpacing;

            yield return FadeGroup(subtitle, 0f, 1f, 1.2f);
            foreach (var entry in entries)
            {
                if (entry != null) StartCoroutine(RevealEntry(entry));
                yield return new WaitForSecondsRealtime(0.18f);
            }
        }

        private IEnumerator RevealEntry(CanvasGroup entry)
        {
            yield return FadeGroup(entry, 0f, 1f, 0.7f);
            SetUsable(entry, true);
        }

        private static void SetUsable(CanvasGroup group, bool usable)
        {
            if (group == null) return;
            group.alpha = usable ? 1f : 0f;
            group.interactable = usable;
            group.blocksRaycasts = usable;
        }

        private static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float seconds)
        {
            if (group == null) yield break;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            group.alpha = to;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            if (!_revealed && _t >= titleDelay)
            {
                _revealed = true;
                StartCoroutine(RevealRoutine());
            }
            if (!_revealed || title == null || title.alpha < 1f - 0.001f && _t < titleDelay + 3.4f) return;

            // Idle: a very slow breath in the tracking, plus an occasional brief dip in brightness.
            if (titleSpacing != null) titleSpacing.Spacing = settledSpacing + Mathf.Sin(_t * 0.35f) * 1.6f;
            if (_t >= _nextFlicker)
            {
                StartCoroutine(Flicker());
                _nextFlicker = _t + Random.Range(7f, 16f);
            }
        }

        private IEnumerator Flicker()
        {
            float[] levels = { 0.35f, 0.9f, 0.5f, 1f };
            foreach (float level in levels)
            {
                title.alpha = level;
                yield return new WaitForSecondsRealtime(Random.Range(0.04f, 0.09f));
            }
            title.alpha = 1f;
        }
    }
}
