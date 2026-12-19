using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Player;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// The "[E] Pick up bottle of water" prompt: a small key-cap with a raised lip and a soft idle pulse,
    /// a dim verb and a brighter object name, on a dark rounded plate. Fades and rises in when something
    /// can be used, and the key-cap presses down when the interact button is pressed.
    /// Built entirely in code under the HUD, so it needs no prefab changes.
    /// </summary>
    public class InteractionPromptView : MonoBehaviour
    {
        private static readonly string[] Verbs =
        {
            "Pick up", "Look out", "Take", "Open", "Close", "Read", "Look", "Use", "Examine", "Inspect", "Listen", "Answer", "Turn on", "Turn off"
        };

        private const float KeyWidth = 46f, KeyHeight = 44f, Lip = 5f;

        private CanvasGroup _group;
        private RectTransform _plate;
        private RectTransform _keyTop;
        private Text _keyText, _label;
        private PlayerInputReader _input;
        private float _shownAt = -10f, _pressedAt = -10f;
        private bool _wanted;
        private float _alpha;
        private string _currentText = string.Empty;

        /// <summary>Creates the view as a child of <paramref name="hud"/>.</summary>
        public static InteractionPromptView Create(RectTransform hud)
        {
            var go = new GameObject("Interaction Prompt", typeof(RectTransform));
            go.transform.SetParent(hud, false);
            var view = go.AddComponent<InteractionPromptView>();
            view.Build();
            return view;
        }

        /// <summary>Show the prompt for something just focused, or hide it with null/empty.</summary>
        public void Show(string prompt)
        {
            bool has = !string.IsNullOrEmpty(prompt);
            if (has && (!_wanted || prompt != _currentText))
            {
                if (!_wanted) _shownAt = Time.unscaledTime;
                _currentText = prompt;
                ApplyText(prompt);
                RefreshKey();
            }
            _wanted = has;
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(600f, 70f);
            rt.anchoredPosition = new Vector2(0f, -78f);
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var font = LoadFont();
            var round = UiSprites.RoundedRect();

            // Plate: dark, rounded, sized to its contents.
            var plateGo = new GameObject("Plate", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            _plate = (RectTransform)plateGo.transform;
            _plate.SetParent(rt, false);
            _plate.anchorMin = _plate.anchorMax = new Vector2(0.5f, 0.5f);
            _plate.pivot = new Vector2(0.5f, 0.5f);
            var plateImage = plateGo.GetComponent<Image>();
            plateImage.sprite = round;
            plateImage.type = Image.Type.Sliced;
            plateImage.color = new Color(0.03f, 0.03f, 0.035f, 0.62f);
            plateImage.raycastTarget = false;
            var layout = plateGo.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 26, 9, 9 + (int)Lip);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fitter = plateGo.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Key-cap: a darker base showing as the lip, a lighter top face that moves down when pressed.
            var keyHolder = new GameObject("Key", typeof(RectTransform), typeof(LayoutElement));
            var keyRt = (RectTransform)keyHolder.transform;
            keyRt.SetParent(_plate, false);
            keyRt.sizeDelta = new Vector2(KeyWidth, KeyHeight + Lip);
            var le = keyHolder.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = KeyWidth;
            le.minHeight = le.preferredHeight = KeyHeight + Lip;

            var baseGo = new GameObject("Lip", typeof(RectTransform), typeof(Image));
            var baseRt = (RectTransform)baseGo.transform;
            baseRt.SetParent(keyRt, false);
            baseRt.anchorMin = baseRt.anchorMax = new Vector2(0.5f, 0f);
            baseRt.pivot = new Vector2(0.5f, 0f);
            baseRt.sizeDelta = new Vector2(KeyWidth, KeyHeight);
            var baseImage = baseGo.GetComponent<Image>();
            baseImage.sprite = round; baseImage.type = Image.Type.Sliced; baseImage.raycastTarget = false;
            baseImage.color = new Color(0.46f, 0.44f, 0.4f, 1f);

            var topGo = new GameObject("Top", typeof(RectTransform), typeof(Image));
            _keyTop = (RectTransform)topGo.transform;
            _keyTop.SetParent(keyRt, false);
            _keyTop.anchorMin = _keyTop.anchorMax = new Vector2(0.5f, 0f);
            _keyTop.pivot = new Vector2(0.5f, 0f);
            _keyTop.sizeDelta = new Vector2(KeyWidth, KeyHeight);
            _keyTop.anchoredPosition = new Vector2(0f, Lip);
            var topImage = topGo.GetComponent<Image>();
            topImage.sprite = round; topImage.type = Image.Type.Sliced; topImage.raycastTarget = false;
            topImage.color = new Color(0.9f, 0.88f, 0.82f, 1f);

            _keyText = MakeText(_keyTop, "Letter", font, 25, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.1f, 0.09f, 0.08f));
            Stretch((RectTransform)_keyText.transform);
            _keyText.text = "E";

            // Label.
            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            labelGo.transform.SetParent(_plate, false);
            _label = labelGo.GetComponent<Text>();
            _label.font = font;
            _label.fontSize = 24;
            _label.alignment = TextAnchor.MiddleLeft;
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            _label.supportRichText = true;
            _label.raycastTarget = false;
            _label.color = new Color(0.96f, 0.95f, 0.9f, 1f);
            var shadow = labelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            var labelLe = labelGo.GetComponent<LayoutElement>();
            labelLe.minHeight = labelLe.preferredHeight = KeyHeight;
        }

        private void OnEnable()
        {
            _input = FindFirstObjectByType<PlayerInputReader>();
            if (_input != null) _input.InteractPressed += OnPressed;
        }

        private void OnDisable()
        {
            if (_input != null) _input.InteractPressed -= OnPressed;
            _input = null;
        }

        private void OnPressed() => _pressedAt = Time.unscaledTime;

        private void Update()
        {
            if (_group == null) return;
            if (_input == null)
            {
                _input = FindFirstObjectByType<PlayerInputReader>();
                if (_input != null) _input.InteractPressed += OnPressed;
            }

            _alpha = Mathf.MoveTowards(_alpha, _wanted ? 1f : 0f, Time.unscaledDeltaTime * (_wanted ? 8f : 6f));
            _group.alpha = _alpha;

            // Rise and settle on appearance, with a tiny overshoot so it reads as "available".
            float t = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 0.22f);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float rise = (1f - ease) * 10f;
            float scale = 0.94f + 0.06f * ease + Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.025f;
            _plate.anchoredPosition = new Vector2(0f, -rise);
            _plate.localScale = new Vector3(scale, scale, 1f);

            // Idle: the key-cap breathes very slightly. Press: it sinks into its lip.
            float press = 1f - Mathf.Clamp01((Time.unscaledTime - _pressedAt) / 0.14f);
            float breathe = (Mathf.Sin(Time.unscaledTime * 2.6f) * 0.5f + 0.5f) * 1.6f;
            _keyTop.anchoredPosition = new Vector2(0f, Lip + breathe * (1f - press) - Lip * 0.85f * press);
        }

        private void RefreshKey()
        {
            if (_keyText == null) return;
            string key = _input != null ? _input.InteractKeyLabel : "E";
            _keyText.text = key.ToUpperInvariant();
            _keyText.fontSize = key.Length > 2 ? 15 : 25;
        }

        private void ApplyText(string prompt)
        {
            foreach (var verb in Verbs)
            {
                if (prompt.Length > verb.Length && prompt.StartsWith(verb + " ", System.StringComparison.OrdinalIgnoreCase))
                {
                    string rest = prompt.Substring(verb.Length + 1);
                    _label.text = $"<color=#b9b5a8>{prompt.Substring(0, verb.Length)}</color>  <b>{Capitalise(rest)}</b>";
                    return;
                }
            }
            _label.text = prompt;
        }

        private static string Capitalise(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ---------------------------------------------------------------- small UI helpers

        public static Font LoadFont()
        {
            var f = Resources.Load<Font>("TheWayOut/Fonts/CourierPrime-Regular");
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private static Text MakeText(Transform parent, string name, Font font, int size, FontStyle style, TextAnchor anchor, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = style; t.alignment = anchor; t.color = color; t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Procedural sprites for runtime-built UI (no art files needed).</summary>
    public static class UiSprites
    {
        private static Sprite _rounded;

        /// <summary>A white 9-sliced rounded rectangle. Tint it with Image.color.</summary>
        public static Sprite RoundedRect()
        {
            if (_rounded != null) return _rounded;
            const int size = 48;
            const float radius = 14f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            _rounded.hideFlags = HideFlags.HideAndDontSave;
            return _rounded;
        }
    }
}
