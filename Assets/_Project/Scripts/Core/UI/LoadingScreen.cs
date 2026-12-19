using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Core
{
    /// <summary>
    /// Full-screen loading screen shown by <see cref="Flow.SceneLoader"/> when a game starts or a save is loaded.
    /// Built entirely at runtime (no prefab or scene setup): a dark foggy forest-road mood with drifting mist,
    /// a slow headlight glow, falling rain specks, the title, a rotating hint and a smooth progress bar.
    /// The bar is driven by real loading stages and eased, so it never jumps or runs ahead of the work.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        private static LoadingScreen _instance;

        private static readonly string[] Hints =
        {
            "Trust what you can see. Be careful about what you can only hear.",
            "Lights draw attention. Darkness hides you, and hides things from you.",
            "Read everything. The people who were here left things behind.",
            "Water and food matter more than courage.",
            "If a door is locked, there is always another way, or someone with a key.",
            "Take your time. Nobody is coming to rush you. Yet.",
        };

        private CanvasGroup _root;
        private RectTransform _barFill, _barGlow;
        private Text _status, _percent, _hint, _title;
        private RawImage _fogA, _fogB;
        private RectTransform _headlight;
        private Image _headlightImg;
        private RectTransform[] _specks;
        private float[] _speckSpeed, _speckPhase;
        private float _displayed, _velocity, _target, _hintTimer;
        private int _hintIndex;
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
            _hintIndex = Random.Range(0, Hints.Length);
            _hint.text = Hints[_hintIndex];
            _hintTimer = 0f;
            SetStatus("Preparing");
            Apply();
            _root.gameObject.SetActive(true);
            _root.blocksRaycasts = true;
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                _root.alpha = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                yield return null;
            }
            _root.alpha = 1f;
        }

        /// <summary>Sets where the bar should head (0..1) and the line under it.</summary>
        public void Report(float target, string status)
        {
            _target = Mathf.Max(_target, Mathf.Clamp01(target));
            if (status != null) SetStatus(status);
        }

        /// <summary>Fades the screen out and switches it off. Yield on the result.</summary>
        public IEnumerator Hide(float seconds = 1.1f)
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

        private void SetStatus(string s) => _status.text = s.ToUpperInvariant();

        // ---------------------------------------------------------------- update

        private void Update()
        {
            if (!_visible) return;
            float dt = Time.unscaledDeltaTime;
            float time = Time.unscaledTime;

            // Smooth, never-backwards bar. SmoothDamp gives the soft ease in and out.
            _displayed = Mathf.Max(_displayed, Mathf.SmoothDamp(_displayed, _target, ref _velocity, 0.55f, 0.6f, dt));
            if (_target >= 1f && _displayed > 0.995f) _displayed = 1f;
            Apply();

            // Fog drifts in two directions at different speeds.
            _fogA.uvRect = new UnityEngine.Rect(time * 0.012f, time * 0.003f, 1.4f, 0.8f);
            _fogB.uvRect = new UnityEngine.Rect(-time * 0.021f + 0.37f, time * 0.006f, 2.1f, 1.1f);

            // Headlight glow breathes slowly.
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 0.7f);
            _headlightImg.color = new Color(1f, 0.78f, 0.45f, 0.10f + 0.06f * pulse);
            _headlight.localScale = Vector3.one * (1f + 0.04f * pulse);

            // Rain specks fall and wrap.
            for (int i = 0; i < _specks.Length; i++)
            {
                var p = _specks[i].anchoredPosition;
                p.y -= _speckSpeed[i] * dt;
                p.x += 18f * dt;
                if (p.y < -60f) { p.y = 1140f; p.x = Random.Range(-60f, 1980f); }
                if (p.x > 1980f) p.x = -40f;
                _specks[i].anchoredPosition = p;
            }

            // Title flickers faintly like a dying bulb, rarely.
            float flick = Mathf.PerlinNoise(time * 2.3f, 7f);
            var tc = _title.color; tc.a = flick > 0.93f ? 0.55f : 0.92f; _title.color = tc;

            _hintTimer += dt;
            if (_hintTimer > 7f) { _hintTimer = 0f; _hintIndex = (_hintIndex + 1) % Hints.Length; _hint.text = Hints[_hintIndex]; }
        }

        private void Apply()
        {
            const float width = 1100f;
            float w = width * _displayed;
            _barFill.sizeDelta = new Vector2(w, _barFill.sizeDelta.y);
            _barGlow.anchoredPosition = new Vector2(w, 0f);
            var glowImg = _barGlow.GetComponent<Image>();
            glowImg.color = new Color(1f, 0.85f, 0.6f, _displayed > 0.002f ? 0.9f : 0f);
            _percent.text = Mathf.FloorToInt(_displayed * 100f + 0.001f) + "%";
        }

        // ---------------------------------------------------------------- building

        private static Texture2D SoftDisc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // smooth gaussian-like falloff
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        /// <summary>Tileable cloud texture from periodic sine sums (no visible seam when scrolled).</summary>
        private static Texture2D FogTexture(int size, int seed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var rng = new System.Random(seed);
            const int waves = 14;
            var fx = new int[waves]; var fy = new int[waves]; var ph = new float[waves]; var amp = new float[waves];
            for (int i = 0; i < waves; i++)
            {
                fx[i] = rng.Next(1, 6); fy[i] = rng.Next(1, 6);
                ph[i] = (float)rng.NextDouble() * 6.2832f;
                amp[i] = 1f / (fx[i] + fy[i]);
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * 6.2832f, v = y / (float)size * 6.2832f, s = 0f, norm = 0f;
                    for (int i = 0; i < waves; i++)
                    {
                        s += amp[i] * Mathf.Sin(fx[i] * u + fy[i] * v + ph[i]);
                        norm += amp[i];
                    }
                    float n = Mathf.Clamp01(0.5f + 0.5f * s / norm * 1.8f);
                    n = n * n;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(n * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Text MakeText(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor, Vector2 pos, Vector2 box, Vector2 anchorPoint)
        {
            var rt = Rect(name, parent);
            rt.anchorMin = rt.anchorMax = anchorPoint; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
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

            // Background: near black, a touch of cold blue at the top.
            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<RawImage>();
            bg.transform.SetParent(rootRt, false); Stretch(bg.rectTransform);
            var grad = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float k = y / 63f; // 0 bottom, 1 top
                grad.SetPixel(0, y, Color.Lerp(new Color(0.012f, 0.014f, 0.016f), new Color(0.030f, 0.043f, 0.058f), Mathf.Pow(k, 1.4f)));
            }
            grad.Apply(false, true);
            bg.texture = grad; bg.raycastTarget = true;

            // Headlight glow low and to the right, as if a car is coming through the fog.
            var disc = SoftDisc(128);
            var hl = Rect("Headlight", rootRt);
            hl.anchorMin = hl.anchorMax = new Vector2(0.72f, 0.36f);
            hl.sizeDelta = new Vector2(1500, 900);
            _headlightImg = hl.gameObject.AddComponent<Image>();
            _headlightImg.sprite = Sprite.Create(disc, new UnityEngine.Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));
            _headlightImg.raycastTarget = false;
            _headlight = hl;

            // Two drifting fog layers.
            _fogA = FogLayer(rootRt, "FogA", FogTexture(256, 11), new Color(0.55f, 0.65f, 0.72f, 0.10f));
            _fogB = FogLayer(rootRt, "FogB", FogTexture(256, 47), new Color(0.50f, 0.58f, 0.64f, 0.07f));

            // Rain specks.
            const int count = 70;
            _specks = new RectTransform[count]; _speckSpeed = new float[count]; _speckPhase = new float[count];
            var speckParent = Rect("Rain", rootRt); Stretch(speckParent);
            for (int i = 0; i < count; i++)
            {
                var r = Rect("s", speckParent);
                r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0.5f);
                float len = Random.Range(10f, 26f);
                r.sizeDelta = new Vector2(1.5f, len);
                r.localRotation = Quaternion.Euler(0, 0, 8f);
                r.anchoredPosition = new Vector2(Random.Range(-60f, 1980f), Random.Range(-60f, 1140f));
                var img = r.gameObject.AddComponent<Image>();
                img.color = new Color(0.75f, 0.85f, 0.95f, Random.Range(0.05f, 0.16f));
                img.raycastTarget = false;
                _specks[i] = r; _speckSpeed[i] = Random.Range(500f, 900f); _speckPhase[i] = Random.value;
            }

            // Vignette: four dark edge gradients drawn with the same disc, inverted via a big black ring texture.
            var vig = new GameObject("Vignette", typeof(RectTransform)).AddComponent<RawImage>();
            vig.transform.SetParent(rootRt, false); Stretch(vig.rectTransform);
            vig.texture = VignetteTexture(); vig.raycastTarget = false;

            // Title block.
            _title = MakeText(rootRt, "Title", font, 92, new Color(0.93f, 0.91f, 0.86f, 0.92f), TextAnchor.MiddleCenter,
                new Vector2(0, 90), new Vector2(1500, 140), new Vector2(0.5f, 0.5f));
            _title.text = "T H E   W A Y   O U T";
            var sub = MakeText(rootRt, "Subtitle", font, 28, new Color(0.62f, 0.66f, 0.68f, 0.85f), TextAnchor.MiddleCenter,
                new Vector2(0, 0), new Vector2(1500, 50), new Vector2(0.5f, 0.5f));
            sub.text = "C H A P T E R   O N E   -   T H E   D I S A P P E A R A N C E";
            var line = Rect("Rule", rootRt);
            line.anchorMin = line.anchorMax = new Vector2(0.5f, 0.5f);
            line.anchoredPosition = new Vector2(0, 40); line.sizeDelta = new Vector2(240, 1.5f);
            line.gameObject.AddComponent<Image>().color = new Color(0.8f, 0.7f, 0.5f, 0.55f);

            // Hint.
            _hint = MakeText(rootRt, "Hint", font, 26, new Color(0.72f, 0.74f, 0.74f, 0.8f), TextAnchor.MiddleCenter,
                new Vector2(0, -150), new Vector2(1200, 90), new Vector2(0.5f, 0.5f));

            // Progress bar at the bottom.
            var track = Rect("BarTrack", rootRt);
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 0f);
            track.pivot = new Vector2(0f, 0.5f);
            track.anchoredPosition = new Vector2(-550f, 110f); track.sizeDelta = new Vector2(1100f, 4f);
            track.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.10f);
            var fill = Rect("Fill", track);
            fill.anchorMin = new Vector2(0, 0); fill.anchorMax = new Vector2(0, 1); fill.pivot = new Vector2(0, 0.5f);
            fill.anchoredPosition = Vector2.zero; fill.sizeDelta = new Vector2(0, 0);
            fill.gameObject.AddComponent<Image>().color = new Color(0.90f, 0.80f, 0.60f, 0.95f);
            _barFill = fill;
            var glow = Rect("Glow", track);
            glow.anchorMin = glow.anchorMax = new Vector2(0, 0.5f); glow.pivot = new Vector2(0.5f, 0.5f);
            glow.sizeDelta = new Vector2(90, 40);
            var gi = glow.gameObject.AddComponent<Image>();
            gi.sprite = Sprite.Create(disc, new UnityEngine.Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f));
            gi.raycastTarget = false;
            _barGlow = glow;

            _status = MakeText(rootRt, "Status", font, 22, new Color(0.65f, 0.68f, 0.7f, 0.9f), TextAnchor.MiddleLeft,
                new Vector2(-550f + 0f, 140f), new Vector2(700, 30), new Vector2(0.5f, 0f));
            _status.rectTransform.pivot = new Vector2(0f, 0.5f);
            _percent = MakeText(rootRt, "Percent", font, 22, new Color(0.9f, 0.85f, 0.72f, 0.95f), TextAnchor.MiddleRight,
                new Vector2(550f, 140f), new Vector2(200, 30), new Vector2(0.5f, 0f));
            _percent.rectTransform.pivot = new Vector2(1f, 0.5f);

            canvasGo.SetActive(true);
            _root.alpha = 0f;
            _root.blocksRaycasts = false;
            _root.gameObject.SetActive(false);
        }

        private static RawImage FogLayer(Transform parent, string name, Texture2D tex, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
            img.transform.SetParent(parent, false); Stretch(img.rectTransform);
            img.texture = tex; img.color = color; img.raycastTarget = false;
            return img;
        }

        private static Texture2D VignetteTexture()
        {
            const int w = 128, h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x / (w - 1f) - 0.5f) * 2f, dy = (y / (h - 1f) - 0.5f) * 2f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                    float a = Mathf.SmoothStep(0.35f, 1.35f, d);
                    px[y * w + x] = new Color32(0, 0, 0, (byte)(a * 235f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }
    }
}
