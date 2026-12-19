using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Core
{
    /// <summary>
    /// Plain full-screen loading screen shown by <see cref="Flow.SceneLoader"/> when a game starts or a save is loaded.
    /// Built at runtime (no prefab or scene setup): black background, a line of text, a smooth progress bar and a percentage.
    /// The bar is driven by real loading stages and eased, so it never jumps or runs ahead of the work.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        private static LoadingScreen _instance;

        private CanvasGroup _root;
        private RectTransform _barFill;
        private Text _status, _percent;
        private float _displayed, _velocity, _target;
        private bool _visible;

        /// <summary>The bar value currently drawn, 0..1.</summary>
        public float Displayed => _displayed;

        /// <summary>True once the bar has visually reached the end.</summary>
        public bool IsFull => _displayed >= 0.995f;

        public static LoadingScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[LoadingScreen]");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<LoadingScreen>();
                    _instance.Build();
                }
                return _instance;
            }
        }

        /// <summary>Shows the screen from empty and fades it in. Yield on the result.</summary>
        public IEnumerator Show()
        {
            _visible = true;
            _displayed = _target = _velocity = 0f;
            SetStatus("Loading");
            Apply();
            _root.gameObject.SetActive(true);
            _root.blocksRaycasts = true;
            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                _root.alpha = Mathf.SmoothStep(0f, 1f, t / 0.4f);
                yield return null;
            }
            _root.alpha = 1f;
        }

        /// <summary>Sets where the bar should head (0..1) and the line above it.</summary>
        public void Report(float target, string status)
        {
            _target = Mathf.Max(_target, Mathf.Clamp01(target));
            if (status != null) SetStatus(status);
        }

        /// <summary>Fades the screen out and switches it off. Yield on the result.</summary>
        public IEnumerator Hide(float seconds = 0.8f)
        {
            _root.blocksRaycasts = false;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                _root.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / seconds);
                yield return null;
            }
            _root.alpha = 0f;
            _visible = false;
            _root.gameObject.SetActive(false);
        }

        private void SetStatus(string s) => _status.text = s;

        private void Update()
        {
            if (!_visible) return;
            // Smooth, never-backwards bar. SmoothDamp gives the soft ease in and out.
            _displayed = Mathf.Max(_displayed, Mathf.SmoothDamp(_displayed, _target, ref _velocity, 0.55f, 0.6f, Time.unscaledDeltaTime));
            if (_target >= 1f && _displayed > 0.995f) _displayed = 1f;
            Apply();
        }

        private void Apply()
        {
            _barFill.anchorMax = new Vector2(_displayed, 1f);
            _percent.text = Mathf.FloorToInt(_displayed * 100f + 0.001f) + "%";
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Text MakeText(Transform parent, string name, Font font, int size, TextAnchor anchor, Vector2 pos, Vector2 box)
        {
            var rt = Rect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = new Color(0.9f, 0.9f, 0.9f, 1f); t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private void Build()
        {
            var font = Resources.Load<Font>("TheWayOut/Fonts/CourierPrime-Regular");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000; // above the fader, below the chapter cards
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _root = canvasGo.AddComponent<CanvasGroup>();
            var rootRt = (RectTransform)canvasGo.transform;

            // Plain black background.
            var bg = Rect("Background", rootRt);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one;
            bg.offsetMin = bg.offsetMax = Vector2.zero;
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = Color.black; bgImg.raycastTarget = true;

            // Bar track and fill, lower centre.
            var track = Rect("BarTrack", rootRt);
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 0f);
            track.anchoredPosition = new Vector2(0f, 140f); track.sizeDelta = new Vector2(900f, 8f);
            track.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);
            var fill = Rect("Fill", track);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = new Color(0.92f, 0.92f, 0.92f, 1f);
            _barFill = fill;

            _status = MakeText(rootRt, "Status", font, 30, TextAnchor.MiddleCenter, new Vector2(0f, 190f), new Vector2(900f, 40f));
            _percent = MakeText(rootRt, "Percent", font, 26, TextAnchor.MiddleCenter, new Vector2(0f, 100f), new Vector2(300f, 36f));

            _root.alpha = 0f;
            _root.blocksRaycasts = false;
            _root.gameObject.SetActive(false);
        }
    }
}
