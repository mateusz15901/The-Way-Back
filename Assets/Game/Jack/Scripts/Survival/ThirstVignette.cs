using UnityEngine;
using UnityEngine.UI;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The edges of the screen darken, slowly and unevenly, when Jack is thirsty or hungry (and when his health is low), and get stronger the worse it
    /// gets. A full-screen soft vignette, built in code on its own overlay canvas (below the pause and death screens), so no scene change is needed.
    /// </summary>
    public class ThirstVignette : MonoBehaviour
    {
        [SerializeField, Tooltip("Water percent at which the edges start to darken (full effect at zero).")] private float thirstyBelow = 35f;
        [SerializeField, Tooltip("Food percent at which the edges start to darken (full effect at zero).")] private float hungryBelow = 25f;
        [SerializeField, Tooltip("Health percent at which the edges start to darken.")] private float hurtBelow = 30f;
        [SerializeField] private float maxAlpha = 0.9f;

        private SurvivalStats _stats;
        private RawImage _image;
        private float _shown;

        private void Start()
        {
            _stats = GetComponent<SurvivalStats>();
            var go = new GameObject("Thirst Vignette", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var imgGo = new GameObject("Edges", typeof(RectTransform));
            imgGo.transform.SetParent(go.transform, false);
            var rt = (RectTransform)imgGo.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _image = imgGo.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _image.texture = MakeTexture();
            _image.color = new Color(0f, 0f, 0f, 0f);
        }

        private void Update()
        {
            if (_stats == null || _image == null) return;
            float thirst = Mathf.Clamp01(1f - _stats.Water / thirstyBelow);
            float hunger = Mathf.Clamp01(1f - _stats.Food / hungryBelow) * 0.8f;
            float hurt = Mathf.Clamp01(1f - _stats.Health / hurtBelow);
            float target = Mathf.Max(thirst, Mathf.Max(hunger, hurt));
            target = target * target * (3f - 2f * target);                       // ease: barely there at first, heavy at the end
            _shown = Mathf.MoveTowards(_shown, target, 0.25f * Time.unscaledDeltaTime);
            float breathe = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 1.3f) * _shown;   // a faint slow pulse when it is bad
            _image.color = new Color(0f, 0f, 0f, Mathf.Clamp01(_shown * maxAlpha * breathe));
        }

        private static Texture2D MakeTexture()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Vignette" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;            // 1 at the corners roughly
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 1.0f, r));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
