using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayBack.Core;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// "What Blake sees" effects for the rescue and hospital scenes:
    ///  - eyelids: two black UI bars that close from top and bottom (pipeline-independent)
    ///  - blur: drives the weight of a Volume whose profile contains Depth of Field (URP: Gaussian or Bokeh)
    ///  - edge darkening: a UI vignette image alpha (works without post-processing)
    /// Controlled from Timeline with the Vision track, or from code with Blink()/SetEyelids()/SetBlur().
    /// Lives on the Systems prefab; the blur Volume is global, priority above scene volumes.
    /// </summary>
    public class VisionEffects : MonoBehaviour
    {
        [SerializeField] private RectTransform upperLid;
        [SerializeField] private RectTransform lowerLid;
        [SerializeField] private CanvasGroup vignette;
        [SerializeField] private Volume blurVolume;

        private Coroutine _blink;

        public float Openness { get; private set; } = 1f;
        public float Blur { get; private set; }

        private void Awake()
        {
            Services.Register(this);
            ResetEffects();
        }

        private void OnDestroy() => Services.Unregister(this);

        private void OnEnable() => EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        private void OnDisable() => EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);

        // A new scene should never inherit half-closed eyes from the previous one.
        private void OnSegmentStarted(SegmentStarted _) { if (_blink == null) ResetEffects(); }

        public void ResetEffects()
        {
            SetEyelids(1f);
            SetBlur(0f);
            SetVignette(0f);
        }

        /// <summary>0 = eyes closed, 1 = fully open.</summary>
        public void SetEyelids(float openness)
        {
            Openness = Mathf.Clamp01(openness);
            // Each lid covers half the screen when closed. Anchors are set up so scale.y does the work.
            float cover = 1f - Openness;
            if (upperLid != null) upperLid.localScale = new Vector3(1f, cover, 1f);
            if (lowerLid != null) lowerLid.localScale = new Vector3(1f, cover, 1f);
        }

        /// <summary>0 = sharp, 1 = maximum blur.</summary>
        public void SetBlur(float amount)
        {
            Blur = Mathf.Clamp01(amount);
            if (blurVolume != null) blurVolume.weight = Blur;
        }

        public void SetVignette(float amount)
        {
            if (vignette != null) vignette.alpha = Mathf.Clamp01(amount);
        }

        /// <summary>A heavy, slow blink, for gameplay moments outside Timeline.</summary>
        public void Blink(float closeSeconds = 0.18f, float holdSeconds = 0.08f, float openSeconds = 0.35f)
        {
            if (_blink != null) StopCoroutine(_blink);
            _blink = StartCoroutine(BlinkRoutine(closeSeconds, holdSeconds, openSeconds));
        }

        private IEnumerator BlinkRoutine(float close, float hold, float open)
        {
            float start = Openness;
            for (float t = 0; t < close; t += Time.deltaTime) { SetEyelids(Mathf.Lerp(start, 0f, t / close)); yield return null; }
            SetEyelids(0f);
            yield return new WaitForSeconds(hold);
            for (float t = 0; t < open; t += Time.deltaTime) { SetEyelids(Mathf.SmoothStep(0f, start, t / open)); yield return null; }
            SetEyelids(start);
            _blink = null;
        }
    }
}
