using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Makes lights follow the colour and brightness of a <see cref="BroadcastFeed"/>, so the TV lights the room the way
    /// a real one does: brighter on a white studio, cold and flickering on footage of blue lights. Reads a tiny,
    /// downscaled copy of the picture from the GPU a few times a second.
    /// </summary>
    public class ScreenLightSpill : MonoBehaviour
    {
        [SerializeField] private BroadcastFeed feed;
        [SerializeField, Tooltip("Lights placed at the screen. Their intensity in the scene is the level for an average picture.")]
        private Light[] lights;
        [SerializeField, Range(0.5f, 6f), Tooltip("Light level for a mid-grey picture is scene intensity; this scales the swing.")]
        private float gain = 2.2f;
        [SerializeField, Range(0f, 1f)] private float minimumLevel = 0.06f;
        [SerializeField, Range(0.03f, 0.5f)] private float sampleInterval = 0.06f;
        [SerializeField, Range(1f, 40f), Tooltip("How fast the lights follow the picture. High = snappy cuts.")]
        private float response = 18f;
        [SerializeField, Tooltip("Used when the GPU can't be read back.")]
        private Color fallbackColor = new Color(0.55f, 0.65f, 0.95f);

        private RenderTexture _mid, _small;
        private float[] _baseIntensity;
        private Color _target, _current;
        private float _next;
        private bool _pending;

        private void Start()
        {
            _baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) _baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
            _mid = new RenderTexture(64, 36, 0) { name = "Screen Spill (mid)" };
            _small = new RenderTexture(8, 4, 0) { name = "Screen Spill (small)" };
            _target = _current = fallbackColor * 0.45f;
        }

        private void OnDestroy()
        {
            if (_mid != null) { _mid.Release(); Destroy(_mid); }
            if (_small != null) { _small.Release(); Destroy(_small); }
        }

        private void Update()
        {
            var source = feed != null ? feed.Texture : null;
            if (source != null && SystemInfo.supportsAsyncGPUReadback)
            {
                if (!_pending && Time.unscaledTime >= _next)
                {
                    _next = Time.unscaledTime + sampleInterval;
                    Graphics.Blit(source, _mid);
                    Graphics.Blit(_mid, _small);
                    _pending = true;
                    AsyncGPUReadback.Request(_small, 0, TextureFormat.RGBA32, OnReadback);
                }
            }
            else
            {
                float flicker = 0.35f + 0.25f * Mathf.PerlinNoise(Time.time * 3f, 0.5f);
                _target = fallbackColor * flicker;
            }

            _current = Color.Lerp(_current, _target, 1f - Mathf.Exp(-response * Time.deltaTime));
            float level = _current.maxColorComponent;
            Color hue = level > 0.001f ? _current / level : fallbackColor;
            hue.a = 1f;
            float scale = Mathf.Max(minimumLevel, level * gain);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].color = hue;
                lights[i].intensity = _baseIntensity[i] * scale;
            }
        }

        private void OnReadback(AsyncGPUReadbackRequest request)
        {
            _pending = false;
            if (this == null || request.hasError) return;
            NativeArray<Color32> pixels = request.GetData<Color32>();
            if (pixels.Length == 0) return;
            float r = 0f, g = 0f, b = 0f;
            for (int i = 0; i < pixels.Length; i++)
            {
                r += pixels[i].r;
                g += pixels[i].g;
                b += pixels[i].b;
            }
            float n = 255f * pixels.Length;
            _target = new Color(r / n, g / n, b / n, 1f);
        }
    }
}
