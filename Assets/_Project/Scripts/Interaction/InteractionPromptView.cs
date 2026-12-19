using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// The interaction prompt, in the style of the story cards: a short word or two in the typewriter font, typed out letter by letter with
    /// a faint shadow, under the crosshair. No plate and no key-cap; the thing you can use gets a faint outline instead (see
    /// <see cref="InteractOutline"/>, set by the Interactor). Built entirely in code under the HUD, so it needs no prefab changes.
    /// </summary>
    public class InteractionPromptView : MonoBehaviour
    {
        private const float CharsPerSecond = 38f;

        private CanvasGroup _group;
        private Text _label;
        private bool _wanted;
        private float _alpha, _typedAt;
        private string _currentText = string.Empty;
        private int _shown;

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
                _currentText = prompt;
                _typedAt = Time.unscaledTime;
                _shown = 0;
                _label.text = string.Empty;
            }
            _wanted = has;
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(700f, 50f);
            rt.anchoredPosition = new Vector2(0f, -70f);
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _label = MakeText(rt, "Label", LoadFont(), 26, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.93f, 0.9f, 0.82f, 0.85f));
            Stretch((RectTransform)_label.transform);
            _label.horizontalOverflow = HorizontalWrapMode.Overflow;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = _label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private void Update()
        {
            if (_group == null) return;
            _alpha = Mathf.MoveTowards(_alpha, _wanted ? 1f : 0f, Time.unscaledDeltaTime * (_wanted ? 10f : 6f));
            _group.alpha = _alpha;
            if (!_wanted) return;
            int count = Mathf.Min(_currentText.Length, Mathf.FloorToInt((Time.unscaledTime - _typedAt) * CharsPerSecond) + 1);
            if (count != _shown)
            {
                _shown = count;
                _label.text = _currentText.Substring(0, count);
            }
        }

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
