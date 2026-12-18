using UnityEngine;
using UnityEngine.UI;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// The game's intro titles: a black screen with slow, understated credit cards (studio, developers, game title,
    /// chapter line), a few drifting specks of dust catching a faint light, and a quiet drone underneath. It plays
    /// over the second news report (scene 06): the picture is black and only the news audio is heard underneath.
    /// Everything is UI (no shaders), so it works in URP and in the Timeline editor preview.
    /// <para>
    /// <see cref="Evaluate"/> is a pure function of time: the same time always gives the same picture, so scrubbing
    /// in the Timeline window and playing in the game look identical. Drive it with a <see cref="TitleSequenceTrack"/>.
    /// All times are Timeline seconds; <see cref="introStart"/> is when the screen is fully black and the cards begin.
    /// The wiring and the credit text are filled in by the scene builder (change the text in
    /// <c>NewsTitleSequenceBuilder</c>, then rerun Rebuild Placeholder Prefabs and Scenes).
    /// </para>
    /// </summary>
    public class TitleSequenceOverlay : MonoBehaviour
    {
        /// <summary>The first card begins (the screen is black from time 0).</summary>
        public float introStart = 1f;

        [Header("Text")]
        [SerializeField] private string studioName = "EM GAME PRODUCTIONS";
        [SerializeField] private string creditHeader = "A GAME BY";
        [SerializeField, TextArea(2, 6)] private string creditNames = "LEAFZE\nFAKETAXI";
        [SerializeField] private string titleName = "THE WAY OUT";
        [SerializeField] private string chapterLine = "CHAPTER ONE  -  THE DISAPPEARANCE";

        [Header("Wiring")]
        [SerializeField] private CanvasGroup root;
        [SerializeField] private Image black;
        [SerializeField] private Image glow;
        [SerializeField] private Image[] specks;
        [SerializeField] private Text studioText;
        [SerializeField] private Text creditHeaderText;
        [SerializeField] private Text creditNamesText;
        [SerializeField] private Text titleText;
        [SerializeField] private RectTransform titleRule;
        [SerializeField] private Text chapterText;

        // Card times, in seconds after introStart.
        private const float StudioIn = 1.5f, StudioOut = 6.5f;
        private const float CreditIn = 7.8f, CreditOut = 12.8f;
        private const float TitleIn = 14.5f, TitleOut = 27.0f;
        /// <summary>Length of the whole intro after <see cref="introStart"/>.</summary>
        public const float Length = 29f;

        private Texture2D _dot;
        private Texture2D _soft;
        private Sprite _dotSprite;
        private Sprite _softSprite;

        /// <summary>Hides everything. Called when the track is not active.</summary>
        public void Hide()
        {
            if (root != null) root.alpha = 0f;
        }

        /// <summary>Draws the titles at Timeline time <paramref name="t"/>.</summary>
        public void Evaluate(float t)
        {
            if (root == null) return;
            EnsureSprites();

            // Solid black over the news picture from the first frame; the news voices keep playing underneath.
            root.alpha = 1f;
            black.color = Color.black;

            float u = t - introStart;
            float tail = 1f - Smooth(u, Length - 1.5f, Length); // everything fades out together at the very end

            DrawCard(studioText, null, studioName, u, StudioIn, StudioOut, 1.8f, 1.5f, tail);
            creditNamesText.text = creditNames;
            DrawCard(creditHeaderText, creditNamesText, creditHeader, u, CreditIn, CreditOut, 1.6f, 1.4f, tail);
            DrawTitle(u, tail);
            DrawSpecks(t, u, tail);
        }

        private void DrawCard(Text main, Text second, string text, float u, float tin, float tout, float fadeIn, float fadeOut, float tail)
        {
            float a = Smooth(u, tin, tin + fadeIn) * (1f - Smooth(u, tout - fadeOut, tout)) * tail;
            main.text = text;
            main.color = new Color(0.86f, 0.87f, 0.86f, 0.9f * a);
            // A very slow drift so the card is never perfectly still.
            float drift = Mathf.Lerp(-6f, 6f, Mathf.Clamp01((u - tin) / (tout - tin)));
            main.rectTransform.anchoredPosition = new Vector2(0f, drift);
            if (second != null)
            {
                second.color = new Color(0.9f, 0.91f, 0.9f, 0.95f * Smooth(u, tin + 0.9f, tin + 0.9f + fadeIn) * (1f - Smooth(u, tout - fadeOut, tout)) * tail);
                second.rectTransform.anchoredPosition = new Vector2(0f, drift);
            }
        }

        private void DrawTitle(float u, float tail)
        {
            float outFade = 1f - Smooth(u, TitleOut - 1.5f, TitleOut);
            float k = Mathf.Clamp01((u - TitleIn) / (TitleOut - TitleIn));

            float titleA = Smooth(u, TitleIn, TitleIn + 3.5f) * outFade * tail;
            titleText.text = titleName;
            titleText.color = new Color(0.94f, 0.94f, 0.92f, titleA);
            float scale = Mathf.Lerp(0.965f, 1.015f, k); // slow push-in
            titleText.rectTransform.localScale = new Vector3(scale, scale, 1f);

            float rule = Smooth(u, TitleIn + 3.0f, TitleIn + 5.5f);
            titleRule.localScale = new Vector3(Mathf.Max(rule, 0.0001f), 1f, 1f);
            var ruleImage = titleRule.GetComponent<Image>();
            if (ruleImage != null) ruleImage.color = new Color(0.8f, 0.82f, 0.8f, 0.55f * rule * outFade * tail);

            chapterText.text = chapterLine;
            chapterText.color = new Color(0.78f, 0.8f, 0.78f, 0.9f * Smooth(u, TitleIn + 5f, TitleIn + 7.5f) * outFade * tail);

            // A faint, slowly breathing light behind the title.
            float breathe = 0.85f + 0.15f * Mathf.Sin(u * 0.7f);
            float glowA = 0.16f * Smooth(u, TitleIn - 1f, TitleIn + 4f) * outFade * tail * breathe;
            glow.color = new Color(0.55f, 0.62f, 0.7f, glowA);
        }

        private void DrawSpecks(float t, float u, float tail)
        {
            if (specks == null) return;
            float env = Smooth(u, 0.5f, 3.5f) * tail;
            int n = specks.Length;
            for (int i = 0; i < n; i++)
            {
                var s = specks[i];
                if (s == null) continue;
                // Each speck loops on its own long cycle, rising slowly and swaying, fading in and out of the dark.
                float period = 18f + 14f * Hash(i * 1.9f);
                float phase = Hash(i * 4.1f) * period;
                float c = Mathf.Repeat(t + phase, period) / period;
                float x = Hash(i * 7.7f) + 0.03f * Mathf.Sin(t * (0.25f + 0.2f * Hash(i * 2.3f)) + i);
                float y = Mathf.Lerp(-0.05f, 1.05f, c * (0.6f + 0.4f * Hash(i * 9.1f)) + 0.0f);
                float life = Mathf.Sin(c * Mathf.PI);
                float twinkle = 0.65f + 0.35f * Mathf.Sin(t * (0.8f + Hash(i * 3.3f)) + i * 2f);
                float size = 3f + 7f * Hash(i * 5.3f);
                var rt = s.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(Mathf.Repeat(x, 1f), Mathf.Clamp01(y));
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(size, size);
                float a = 0.45f * Hash(i * 6.1f) * life * twinkle * env + 0.05f * life * env;
                s.color = new Color(0.85f, 0.88f, 0.9f, a);
            }
        }

        private static float Smooth(float t, float a, float b)
        {
            if (b <= a) return t >= b ? 1f : 0f;
            float x = Mathf.Clamp01((t - a) / (b - a));
            return x * x * (3f - 2f * x);
        }

        /// <summary>Stable pseudo-random number in 0..1 for any input.</summary>
        private static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f + 311.7f) * 43758.5453f, 1f);

        private void EnsureSprites()
        {
            if (_dotSprite == null)
            {
                _dot = RadialTexture(32, 2.2f);
                _dotSprite = Sprite.Create(_dot, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 100f);
                _dotSprite.hideFlags = HideFlags.HideAndDontSave;
                if (specks != null)
                    foreach (var s in specks) if (s != null) s.sprite = _dotSprite;
            }
            if (_softSprite == null)
            {
                _soft = RadialTexture(128, 1.6f);
                _softSprite = Sprite.Create(_soft, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 100f);
                _softSprite.hideFlags = HideFlags.HideAndDontSave;
                if (glow != null) glow.sprite = _softSprite;
            }
        }

        private static Texture2D RadialTexture(int size, float power)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                    byte a = (byte)(255f * Mathf.Pow(1f - d, power));
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private void OnDestroy()
        {
            if (_dotSprite != null) DestroyImmediate(_dotSprite);
            if (_softSprite != null) DestroyImmediate(_softSprite);
            if (_dot != null) DestroyImmediate(_dot);
            if (_soft != null) DestroyImmediate(_soft);
        }
    }
}
