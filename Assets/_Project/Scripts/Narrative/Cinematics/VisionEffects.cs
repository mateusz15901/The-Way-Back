using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TheWayBack.Core;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// "What Blake sees" effects for the rescue and hospital scenes:
    ///  - eyelids: a soft almond-shaped eye opening drawn into a small mask texture (feathered edge on plain black),
    ///    pipeline-independent.
    ///    The old two-bar objects (upperLid/lowerLid) stay in the prefab but are hidden.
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

        // Eyelid mask: a low-resolution texture stretched over the screen; bilinear filtering adds to the feathering.
        private const int MaskWidth = 192;
        private const int MaskHeight = 108;
        private Texture2D _mask;
        private Color32[] _pixels;
        private RawImage _maskImage;
        private float _drawnOpenness = -1f;

        public float Openness { get; private set; } = 1f;
        public float Blur { get; private set; }

        private void Awake()
        {
            Services.Register(this);
            BuildMask();
            ResetEffects();
        }

        private void OnDestroy()
        {
            Services.Unregister(this);
            if (_mask != null) Destroy(_mask);
        }

        private void BuildMask()
        {
            if (upperLid != null) upperLid.gameObject.SetActive(false);
            if (lowerLid != null) lowerLid.gameObject.SetActive(false);

            _mask = new Texture2D(MaskWidth, MaskHeight, TextureFormat.RGBA32, false)
            {
                name = "EyelidMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            _pixels = new Color32[MaskWidth * MaskHeight];

            var go = new GameObject("EyelidMask", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _maskImage = go.AddComponent<RawImage>();
            _maskImage.texture = _mask;
            _maskImage.raycastTarget = false;
            _maskImage.enabled = false;
            // Same place in the stack as the old bars: above the vignette.
            rect.SetAsLastSibling();
        }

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
            if (_maskImage == null) return;
            if (Openness >= 0.999f) { _maskImage.enabled = false; _drawnOpenness = -1f; return; }
            _maskImage.enabled = true;
            if (Mathf.Abs(Openness - _drawnOpenness) < 0.002f) return;
            _drawnOpenness = Openness;
            DrawMask(Openness);
        }

        /// <summary>
        /// Draws the lids for an eye that is <paramref name="open"/> (0..1) open: a wide almond/ellipse of clear picture on
        /// black with a soft feathered edge. The ellipse is short and narrower than the screen when the eye is nearly shut and
        /// grows past every corner at 1. Plain black, no colour.
        /// </summary>
        private void DrawMask(float open)
        {
            float e = open * open * (3f - 2f * open) * 0.35f + open * 0.65f;
            float hh = e * 1.5f;                                  // half-height of the opening, in screen-height units
            float w = Mathf.Lerp(0.8f, 3f, e * e);                // half-width, in screen-width units
            float feather = Mathf.Lerp(0.12f, 0.4f, e);
            for (int y = 0; y < MaskHeight; y++)
            {
                float ny = ((y + 0.5f) / MaskHeight) * 2f - 1f;
                float py = ny / Mathf.Max(0.001f, hh);
                for (int x = 0; x < MaskWidth; x++)
                {
                    float nx = ((x + 0.5f) / MaskWidth) * 2f - 1f;
                    float px = nx / w;
                    // r = 1 on the edge of the ellipse. Slightly pointed ends, like the corners of a real eye.
                    float r = Mathf.Sqrt(px * px + py * py) + 0.12f * Mathf.Abs(px) * Mathf.Abs(py);
                    float t = Mathf.Clamp01((r - 1f + feather * 0.5f) / feather);
                    t = t * t * (3f - 2f * t);
                    if (e < 0.02f) t = 1f;
                    _pixels[y * MaskWidth + x] = new Color(0f, 0f, 0f, t);
                }
            }
            _mask.SetPixels32(_pixels);
            _mask.Apply(false);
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
