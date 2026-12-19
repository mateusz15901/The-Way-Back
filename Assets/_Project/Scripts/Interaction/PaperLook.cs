using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Gives the note reading view the look of a real sheet of paper, with no art files: a generated texture (paper grain and fibres, uneven ageing,
    /// a fold crease, a couple of faint stains, darker edges and a curled bottom corner), a soft shadow, a slight tilt, and a typewriter font
    /// for the text. Called once by <see cref="NoteView"/> when it wakes up; if the expected child objects are missing it does nothing.
    /// </summary>
    public static class PaperLook
    {
        private const int W = 384, H = 460;

        public static void Apply(Transform noteRoot)
        {
            var paper = noteRoot.Find("Paper");
            if (paper == null) return;
            var image = paper.GetComponent<Image>();
            if (image == null) return;

            var tex = MakeTexture();
            image.sprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            image.color = Color.white;
            image.type = Image.Type.Simple;
            paper.localRotation = Quaternion.Euler(0f, 0f, -1.4f);

            var shadow = paper.gameObject.GetComponent<Shadow>();
            if (shadow == null) shadow = paper.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(10f, -14f);

            var font = InteractionPromptView.LoadFont();
            var ink = new Color(0.13f, 0.11f, 0.1f, 0.95f);
            foreach (var t in paper.GetComponentsInChildren<Text>(true))
            {
                t.font = font;
                t.color = ink;
                t.fontSize = t.name == "Title" ? 32 : 26;
                t.lineSpacing = 1.12f;
                t.fontStyle = t.name == "Title" ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        private static Texture2D MakeTexture()
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[W * H];
            var rng = new System.Random(7);
            float ox = (float)rng.NextDouble() * 50f, oy = (float)rng.NextDouble() * 50f;
            // two faint stains
            Vector2 s1 = new Vector2(W * 0.72f, H * 0.28f), s2 = new Vector2(W * 0.25f, H * 0.78f);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1), v = y / (float)(H - 1);
                    float grain = Mathf.PerlinNoise(x * 0.9f + ox, y * 0.9f + oy);
                    float cloud = Mathf.PerlinNoise(x * 0.018f + oy, y * 0.018f + ox);
                    float fibre = Mathf.PerlinNoise(x * 0.04f + 3f, y * 1.6f + 9f);
                    float c = 0.86f + (grain - 0.5f) * 0.05f + (cloud - 0.5f) * 0.12f + (fibre - 0.5f) * 0.03f;

                    // ageing darker towards the edges, uneven
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u) * 1.3f, Mathf.Min(v, 1f - v));
                    c *= Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0f, 0.16f, edge + (cloud - 0.5f) * 0.05f));

                    // fold crease across the middle (a light line with a shadow beside it)
                    float fold = Mathf.Abs(v - 0.5f);
                    if (fold < 0.012f) c *= 0.93f + fold * 6f;
                    else if (fold < 0.05f) c *= 1f - (0.05f - fold) * 0.5f;

                    // stains
                    c *= 1f - 0.12f * Mathf.Exp(-((x - s1.x) * (x - s1.x) + (y - s1.y) * (y - s1.y)) / 1800f);
                    c *= 1f - 0.09f * Mathf.Exp(-((x - s2.x) * (x - s2.x) + (y - s2.y) * (y - s2.y)) / 2600f);

                    // curled bottom-right corner: darker shaded band, then a lighter lifted tip
                    float corner = (1f - u) + v;                 // 0 at the bottom-right corner
                    if (corner < 0.13f) c *= 0.82f + corner * 1.4f;

                    float r = c, g = c * 0.965f, b = c * 0.86f;   // warm, slightly yellowed
                    px[y * W + x] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
