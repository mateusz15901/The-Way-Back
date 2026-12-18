using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// The game's intro titles, drawn over the second news report (scene 06) while the anchor and reporter keep talking.
    /// The picture "loses signal": TV static swells, the studio name decodes out of the noise, the signal settles, then
    /// the game title slams in with a glitch and a chapter line types itself under it. Everything is UI (no shaders),
    /// so it works in URP and in the Timeline editor preview.
    /// <para>
    /// <see cref="Evaluate"/> is a pure function of time: the same time always gives the same picture, so scrubbing
    /// in the Timeline window and playing in the game look identical. Drive it with a <see cref="TitleSequenceTrack"/>.
    /// All times are Timeline seconds. The wiring below is filled in by the scene builder.
    /// </para>
    /// </summary>
    public class TitleSequenceOverlay : MonoBehaviour
    {
        /// <summary>Studio card: the signal starts to break up.</summary>
        public float studioStart = 4f;
        /// <summary>Studio card: gone again (static cleared a little later).</summary>
        public float studioEnd = 11.5f;
        /// <summary>Game title: slams in.</summary>
        public float titleStart = 16.5f;
        /// <summary>Game title: gone.</summary>
        public float titleEnd = 31f;

        [SerializeField] private string studioName = "EM GAME PRODUCTIONS";
        [SerializeField] private string chapterLine = "CHAPTER ONE  -  THE DISAPPEARANCE";

        [Header("Wiring")]
        [SerializeField] private CanvasGroup root;
        [SerializeField] private RawImage staticImage;
        [SerializeField] private RawImage scanlines;
        [SerializeField] private RawImage rollBar;
        [SerializeField] private Image dimmer;
        [SerializeField] private Image flash;
        [SerializeField] private Text studioText;
        [SerializeField] private RectTransform studioRule;
        [SerializeField] private RectTransform titleGroup;
        [SerializeField] private Text titleMain;
        [SerializeField] private Text titleRed;
        [SerializeField] private Text titleCyan;
        [SerializeField] private Text chapterText;

        private const string Glyphs = "#%&@$0123456789/<>=+*";
        private static readonly Color StaticTint = new Color(0.78f, 0.88f, 1f);

        private Texture2D _noise;
        private Texture2D _scan;
        private Texture2D _band;
        private readonly StringBuilder _sb = new StringBuilder(48);

        /// <summary>Hides everything. Called when the track is not active.</summary>
        public void Hide()
        {
            if (root != null) root.alpha = 0f;
        }

        /// <summary>Draws the titles at Timeline time <paramref name="t"/>.</summary>
        public void Evaluate(float t)
        {
            if (root == null) return;
            EnsureTextures();
            root.alpha = 1f;

            int frame = Mathf.FloorToInt(t * 24f);

            // ---- envelopes
            float studioEnv = Smooth(t, studioStart + 0.5f, studioStart + 0.9f) * (1f - Smooth(t, studioEnd - 0.6f, studioEnd));
            bool titleOn = t >= titleStart && t < titleEnd;
            float u = t - titleStart;
            float titleEnv = titleOn ? 1f - Smooth(t, titleEnd - 0.3f, titleEnd) : 0f;

            // ---- static: breaks in with the studio card, settles to grain, bursts again on the way out, then the title burst
            float burstIn = Smooth(t, studioStart - 0.15f, studioStart + 0.5f);
            float settle = Smooth(t, studioStart + 0.6f, studioStart + 2.0f);
            float burstOut = Smooth(t, studioEnd - 1.0f, studioEnd - 0.3f);
            float studioFade = 1f - Smooth(t, studioEnd - 0.3f, studioEnd + 0.8f);
            float studioStatic = Mathf.Max(burstIn * Mathf.Lerp(0.9f, 0.16f, settle), 0.75f * burstOut) * studioFade;

            float titleStatic = 0f;
            if (t >= titleStart - 0.05f)
            {
                float baseStatic = Mathf.Lerp(1f, 0.1f, Smooth(t, titleStart, titleStart + 0.9f));
                float outBurst = Smooth(t, titleEnd - 1.0f, titleEnd - 0.4f);
                titleStatic = Mathf.Max(baseStatic, 0.7f * outBurst) * (1f - Smooth(t, titleEnd - 0.4f, titleEnd + 0.8f));
            }
            float staticAlpha = Mathf.Max(studioStatic, titleStatic);

            staticImage.color = new Color(StaticTint.r, StaticTint.g, StaticTint.b, staticAlpha);
            staticImage.uvRect = new Rect(Hash(frame * 1.31f), Hash(frame * 2.17f + 4f), 1f, 1f);

            float scanAlpha = 0.55f * Mathf.Max(studioEnv, titleOn ? titleEnv : 0f);
            scanlines.color = new Color(1f, 1f, 1f, scanAlpha);

            // rolling bright band, like a TV losing vertical hold
            float roll = Mathf.Repeat(t * 0.33f, 1.4f) - 0.2f;
            var rr = rollBar.rectTransform;
            rr.anchorMin = new Vector2(0f, roll);
            rr.anchorMax = new Vector2(1f, roll + 0.18f);
            rr.offsetMin = Vector2.zero;
            rr.offsetMax = Vector2.zero;
            rollBar.color = new Color(1f, 1f, 1f, 0.12f * staticAlpha);

            float dim = Mathf.Max(0.62f * studioEnv, titleOn ? 0.74f * Smooth(t, titleStart, titleStart + 0.3f) * titleEnv : 0f);
            dimmer.color = new Color(0f, 0.01f, 0.02f, dim);

            float flashAlpha = t >= titleStart ? 0.9f * (1f - Smooth(t, titleStart, titleStart + 0.28f)) : 0f;
            flash.color = new Color(0.92f, 0.96f, 1f, flashAlpha);

            // ---- studio name decodes out of the static
            DrawStudio(t, studioEnv, frame);

            // ---- game title
            DrawTitle(t, u, titleOn, titleEnv, frame);
        }

        private void DrawStudio(float t, float env, int frame)
        {
            if (env <= 0.001f && t < studioStart + 0.5f || t > studioEnd)
            {
                studioText.color = new Color(1f, 1f, 1f, 0f);
                var rule0 = studioRule.GetComponent<Image>();
                if (rule0 != null) rule0.color = new Color(1f, 1f, 1f, 0f);
                return;
            }

            string full = studioName;
            int n = full.Length;
            float decodeStart = studioStart + 0.8f;
            const float decodeDur = 1.5f;
            _sb.Length = 0;
            for (int i = 0; i < n; i++)
            {
                char c = full[i];
                if (c == ' ') { _sb.Append(' '); continue; }
                float resolveAt = decodeStart + decodeDur * i / Mathf.Max(1, n - 1);
                // scrambles again on the way out, in a different order for every letter
                float scrambleAt = studioEnd - 0.9f + 0.6f * Hash(i * 5.7f);
                bool noise = t < resolveAt || t >= scrambleAt;
                if (!noise) { _sb.Append(c); continue; }
                bool started = t > resolveAt - 0.5f || t >= scrambleAt;
                if (started && Hash(i * 7.3f + frame * 1.9f) > 0.3f)
                    _sb.Append(Glyphs[Mathf.Min(Glyphs.Length - 1, (int)(Hash(i * 3.1f + frame * 0.7f) * Glyphs.Length))]);
                else
                    _sb.Append(' ');
            }
            studioText.text = _sb.ToString();
            studioText.color = new Color(0.93f, 0.96f, 1f, Mathf.Max(env, 0.0001f));

            bool glitching = t < decodeStart + decodeDur || t > studioEnd - 0.9f;
            float jitter = glitching ? (Hash(frame * 4.3f) - 0.5f) * 14f : 0f;
            studioText.rectTransform.anchoredPosition = new Vector2(jitter, 0f);

            float rule = Smooth(t, decodeStart + 1.0f, decodeStart + 2.0f) * (1f - Smooth(t, studioEnd - 1.0f, studioEnd - 0.5f));
            studioRule.localScale = new Vector3(Mathf.Max(rule, 0.0001f), 1f, 1f);
            var ruleImage = studioRule.GetComponent<Image>();
            if (ruleImage != null) ruleImage.color = new Color(0.93f, 0.96f, 1f, 0.8f * rule);
        }

        private void DrawTitle(float t, float u, bool titleOn, float env, int frame)
        {
            if (!titleOn)
            {
                titleMain.color = Clear(titleMain.color);
                titleRed.color = Clear(titleRed.color);
                titleCyan.color = Clear(titleCyan.color);
                chapterText.color = Clear(chapterText.color);
                return;
            }

            // glitch amplitude: violent when it lands, calm in the middle, violent again as it leaves
            float amp = 22f * (1f - Smooth(u, 0f, 1.0f)) + 26f * Smooth(t, titleEnd - 0.9f, titleEnd);
            float jx = (Hash(frame * 1.7f) - 0.5f) * 2f * amp;
            float jy = (Hash(frame * 3.1f + 9f) - 0.5f) * 2f * amp * 0.15f;
            float chroma = 2.5f + amp * 0.6f;

            bool unstable = u < 0.7f || t > titleEnd - 0.8f;
            float flicker = unstable && Hash(frame * 5.3f) < 0.4f ? 0.15f : 1f;

            titleMain.rectTransform.anchoredPosition = new Vector2(jx * 0.3f, jy);
            titleRed.rectTransform.anchoredPosition = new Vector2(-chroma + jx, jy);
            titleCyan.rectTransform.anchoredPosition = new Vector2(chroma + jx, -jy);
            titleMain.color = new Color(0.97f, 0.97f, 0.95f, env * flicker);
            titleRed.color = new Color(1f, 0.1f, 0.15f, 0.55f * env * flicker);
            titleCyan.color = new Color(0.1f, 0.85f, 1f, 0.55f * env * flicker);

            // slow push-in while it holds
            float scale = 1f + 0.045f * Smooth(u, 0f, titleEnd - titleStart);
            titleGroup.localScale = new Vector3(scale, scale, 1f);

            // chapter line types itself, with a blinking cursor until it is done
            int shown = Mathf.Clamp(Mathf.FloorToInt((u - 1.6f) * 20f), 0, chapterLine.Length);
            bool done = shown >= chapterLine.Length;
            bool cursor = !done && shown > 0 || done && Mathf.FloorToInt(t * 2f) % 2 == 0 && t < titleEnd - 1f;
            chapterText.text = chapterLine.Substring(0, shown) + (cursor ? "_" : "");
            chapterText.color = new Color(0.85f, 0.88f, 0.9f, shown > 0 ? 1f - Smooth(t, titleEnd - 0.8f, titleEnd - 0.2f) : 0f);
        }

        private static Color Clear(Color c) => new Color(c.r, c.g, c.b, 0f);

        private static float Smooth(float t, float a, float b)
        {
            if (b <= a) return t >= b ? 1f : 0f;
            float x = Mathf.Clamp01((t - a) / (b - a));
            return x * x * (3f - 2f * x);
        }

        /// <summary>Stable pseudo-random number in 0..1 for any input.</summary>
        private static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f + 311.7f) * 43758.5453f, 1f);

        private void EnsureTextures()
        {
            if (_noise == null)
            {
                _noise = new Texture2D(192, 108, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Repeat,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var random = new System.Random(12345);
                var pixels = new Color32[192 * 108];
                for (int i = 0; i < pixels.Length; i++)
                {
                    byte v = (byte)(random.Next(0, 256) * random.Next(0, 256) / 255 * 0.9f + 20f);
                    pixels[i] = new Color32(v, v, v, 255);
                }
                _noise.SetPixels32(pixels);
                _noise.Apply(false, true);
            }
            if (_scan == null)
            {
                _scan = new Texture2D(1, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Repeat,
                    hideFlags = HideFlags.HideAndDontSave
                };
                _scan.SetPixels32(new[] { new Color32(0, 0, 0, 90), new Color32(0, 0, 0, 0) });
                _scan.Apply(false, true);
            }
            if (_band == null)
            {
                _band = new Texture2D(1, 32, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var px = new Color32[32];
                for (int i = 0; i < 32; i++)
                {
                    byte a = (byte)(255f * Mathf.Sin(i / 31f * Mathf.PI));
                    px[i] = new Color32(255, 255, 255, a);
                }
                _band.SetPixels32(px);
                _band.Apply(false, true);
            }
            if (staticImage.texture != _noise) staticImage.texture = _noise;
            if (scanlines.texture != _scan)
            {
                scanlines.texture = _scan;
                scanlines.uvRect = new Rect(0f, 0f, 1f, 540f); // two rows per pair: 2 px lines at 1080p
            }
            if (rollBar.texture != _band) rollBar.texture = _band;
        }

        private void OnDestroy()
        {
            if (_noise != null) DestroyImmediate(_noise);
            if (_scan != null) DestroyImmediate(_scan);
            if (_band != null) DestroyImmediate(_band);
        }
    }
}
