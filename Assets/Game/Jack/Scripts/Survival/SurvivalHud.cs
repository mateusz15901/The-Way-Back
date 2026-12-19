using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Three round meters bottom right (health, food, water) in the style of The Forest's HUD: a dim ring, a coloured
    /// ring that drains, and a small icon in the middle. Rings pulse when low. Hidden during cinematics and dialogue.
    /// Built in code, so it needs no prefab changes.
    /// </summary>
    public class SurvivalHud : MonoBehaviour
    {
        private struct Meter
        {
            public Image Fill, Icon, Track;
            public RectTransform Root;
            public Color Colour;
        }

        private const float Size = 66f;

        private Meter _health, _food, _water;
        private CanvasGroup _group;
        private float _shown;
        private bool _inCinematic;

        private void Awake()
        {
            var canvasGo = new GameObject("Survival HUD", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = canvasGo.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var row = new GameObject("Meters", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var rowRt = (RectTransform)row.transform;
            rowRt.SetParent(canvasGo.transform, false);
            rowRt.anchorMin = rowRt.anchorMax = rowRt.pivot = new Vector2(1f, 0f);
            rowRt.anchoredPosition = new Vector2(-56f, 48f);
            rowRt.sizeDelta = new Vector2(Size * 3f + 28f, Size);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.LowerRight;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            _health = MakeMeter(rowRt, "Health", "heart", new Color(0.78f, 0.16f, 0.14f));
            _food = MakeMeter(rowRt, "Food", "food", new Color(0.84f, 0.58f, 0.22f));
            _water = MakeMeter(rowRt, "Water", "drop", new Color(0.3f, 0.62f, 0.86f));
        }

        private static Meter MakeMeter(Transform parent, string name, string icon, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(Size, Size);

            var track = Child(rt, "Track", SurvivalIcons.Get("ring"), new Color(0f, 0f, 0f, 0.45f), Size);
            var fill = Child(rt, "Fill", SurvivalIcons.Get("ring"), colour, Size);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = false;
            fill.fillAmount = 1f;
            // Soft dark disc behind the icon so it reads on bright frames.
            var disc = Child(rt, "Disc", UiSpritesDisc(), new Color(0f, 0f, 0f, 0.35f), Size * 0.78f);
            disc.raycastTarget = false;
            var ic = Child(rt, "Icon", SurvivalIcons.Get(icon), new Color(1f, 1f, 1f, 0.9f), Size * 0.46f);
            return new Meter { Fill = fill, Icon = ic, Track = track, Root = rt, Colour = colour };
        }

        private static Sprite _disc;
        private static Sprite UiSpritesDisc()
        {
            if (_disc != null) return _disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt(Mathf.Pow((x + 0.5f) / n * 2f - 1f, 2) + Mathf.Pow((y + 0.5f) / n * 2f - 1f, 2));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((1f - d) * 20f) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            _disc.hideFlags = HideFlags.HideAndDontSave;
            return _disc;
        }

        private static Image Child(RectTransform parent, string name, Sprite sprite, Color colour, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = colour; img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        private void OnEnable() => EventBus<CinematicStateChanged>.Subscribe(OnCinematic);
        private void OnDisable() => EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic);
        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void Update()
        {
            var stats = SurvivalStats.Instance;
            bool visible = stats != null && !IsHidden();
            _shown = Mathf.MoveTowards(_shown, visible ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            _group.alpha = _shown;
            if (stats == null) return;

            Apply(ref _health, stats.Health);
            Apply(ref _food, stats.Food);
            Apply(ref _water, stats.Water);
        }

        // Shown during normal play; the backpack and the pause menu are drawn above it.
        private bool IsHidden() => PauseState.IsPaused || _inCinematic;

        private static void Apply(ref Meter m, float value)
        {
            float amount = Mathf.Clamp01(value / 100f);
            m.Fill.fillAmount = Mathf.Lerp(m.Fill.fillAmount, amount, Time.unscaledDeltaTime * 8f);
            bool low = value < 20f;
            float pulse = low ? 0.55f + 0.45f * (Mathf.Sin(Time.unscaledTime * (value < 8f ? 7f : 4f)) * 0.5f + 0.5f) : 1f;
            Color c = Color.Lerp(m.Colour, new Color(0.9f, 0.2f, 0.15f), low ? 0.55f : 0f);
            c.a = pulse;
            m.Fill.color = c;
            m.Icon.color = new Color(1f, 1f, 1f, 0.55f + 0.4f * pulse);
        }
    }
}
