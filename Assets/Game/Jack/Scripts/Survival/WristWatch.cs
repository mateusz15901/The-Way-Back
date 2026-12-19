using UnityEngine;
using UnityEngine.InputSystem;
using TheWayBack.Core;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's wrist watch, like Green Hell: hold B and he raises his right forearm and looks at the watch face, which shows
    /// health, food and water as three bars. Nothing is drawn on screen; the watch is a small 3D object parented to the camera.
    /// Release B and the arm drops. Does not stop movement or the survival clock.
    /// </summary>
    public class WristWatch : MonoBehaviour
    {
        private const int Tex = 128;
        private static readonly Color Skin = new Color(0.55f, 0.4f, 0.32f), Sleeve = new Color(0.16f, 0.17f, 0.15f);

        private static readonly Vector3 HiddenPos = new Vector3(0.16f, -0.62f, 0.32f);
        private static readonly Vector3 RaisedPos = new Vector3(0.07f, -0.17f, 0.36f);
        private static readonly Vector3 HiddenRot = new Vector3(30f, -20f, 0f);
        private static readonly Vector3 RaisedRot = new Vector3(-62f, -12f, -8f);

        private InputAction _hold;
        private Transform _root;
        private Texture2D _face;
        private Material _faceMat;
        private Light _glow;
        private float _t;
        private float _nextDraw;
        private bool _inCinematic;
        private Camera _cam;

        private void Awake()
        {
            _hold = new InputAction("Watch", InputActionType.Button);
            _hold.AddBinding("<Keyboard>/b");
            _hold.AddBinding("<Gamepad>/dpad/up");
        }

        private void OnEnable()
        {
            _hold.Enable();
            EventBus<CinematicStateChanged>.Subscribe(OnCinematic);
        }

        private void OnDisable()
        {
            _hold.Disable();
            EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic);
        }

        private void OnDestroy()
        {
            _hold?.Dispose();
            if (_root != null) Destroy(_root.gameObject);
            if (_face != null) Destroy(_face);
        }

        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void Update()
        {
            bool want = _hold.IsPressed() && !ControlLocks.IsLocked && !PauseState.IsPaused && !_inCinematic
                        && SurvivalStats.Instance != null;
            _t = Mathf.MoveTowards(_t, want ? 1f : 0f, Time.unscaledDeltaTime / 0.45f);

            if (_t <= 0f)
            {
                if (_root != null) _root.gameObject.SetActive(false);
                return;
            }
            if (!EnsureBuilt()) return;

            _root.gameObject.SetActive(true);
            float e = _t * _t * (3f - 2f * _t);
            _root.localPosition = Vector3.Lerp(HiddenPos, RaisedPos, e);
            _root.localRotation = Quaternion.Euler(Vector3.Lerp(HiddenRot, RaisedRot, e));
            // A tiny sway so the arm isn't dead still.
            _root.localPosition += new Vector3(Mathf.Sin(Time.time * 1.3f), Mathf.Cos(Time.time * 1.7f), 0f) * 0.002f * e;

            if (_t > 0.6f && Time.unscaledTime >= _nextDraw)
            {
                _nextDraw = Time.unscaledTime + 0.2f;
                Redraw();
            }
        }

        private bool EnsureBuilt()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_root != null && _cam == cam) return true;
            if (_root != null) Destroy(_root.gameObject);
            _cam = cam;

            _root = new GameObject("Wrist Watch").transform;
            _root.SetParent(cam.transform, false);

            // Right forearm coming up from the lower right, pointing away from the camera, sleeve then wrist.
            var sleeve = SurvivalUi.Mat(Sleeve, false);
            var skin = SurvivalUi.Mat(Skin, false);
            SurvivalUi.Box(_root, "Sleeve", new Vector3(0f, 0f, -0.2f), new Vector3(0.085f, 0.075f, 0.26f), sleeve);
            SurvivalUi.Box(_root, "Wrist", new Vector3(0f, 0f, 0.02f), new Vector3(0.062f, 0.05f, 0.1f), skin);
            SurvivalUi.Box(_root, "Hand", new Vector3(0f, -0.004f, 0.11f), new Vector3(0.082f, 0.035f, 0.1f), skin);
            SurvivalUi.Box(_root, "Strap", new Vector3(0f, 0f, -0.005f), new Vector3(0.07f, 0.058f, 0.03f), SurvivalUi.Mat(new Color(0.06f, 0.06f, 0.06f), false));
            SurvivalUi.Box(_root, "Case", new Vector3(0f, 0.027f, 0.005f), new Vector3(0.062f, 0.01f, 0.062f), SurvivalUi.Mat(new Color(0.12f, 0.12f, 0.13f), false));

            _face = new Texture2D(Tex, Tex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _faceMat = SurvivalUi.Mat(Color.white, true);
            if (_faceMat.HasProperty("_BaseMap")) _faceMat.SetTexture("_BaseMap", _face);
            _faceMat.mainTexture = _face;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Face";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(_root, false);
            quad.transform.localPosition = new Vector3(0f, 0.0325f, 0.005f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = Vector3.one * 0.052f;
            var qr = quad.GetComponent<Renderer>();
            qr.sharedMaterial = _faceMat;
            qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Faint light so the arm is readable in the dark, like the watch's backlight.
            var lightGo = new GameObject("Backlight");
            lightGo.transform.SetParent(_root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            _glow = lightGo.AddComponent<Light>();
            _glow.type = LightType.Point; _glow.range = 0.7f; _glow.intensity = 0.35f;
            _glow.color = new Color(0.7f, 0.95f, 0.8f); _glow.shadows = LightShadows.None;

            Redraw();
            return true;
        }

        private void Redraw()
        {
            var s = SurvivalStats.Instance;
            if (s == null || _face == null) return;
            var px = new Color32[Tex * Tex];
            var bg = new Color32(8, 20, 14, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;

            Bar(px, 0, s.Health, new Color32(200, 45, 40, 255));
            Bar(px, 1, s.Food, new Color32(215, 150, 55, 255));
            Bar(px, 2, s.Water, new Color32(75, 160, 220, 255));
            _face.SetPixels32(px);
            _face.Apply(false);
        }

        // Three horizontal bars, top to bottom: health, food, water. Pulses red-dark when under 20.
        private static void Bar(Color32[] px, int row, float value, Color32 colour)
        {
            const int x0 = 14, x1 = Tex - 14, h = 22;
            int y0 = Tex - 28 - row * 36 - h;
            int fillTo = x0 + Mathf.RoundToInt((x1 - x0) * Mathf.Clamp01(value / 100f));
            bool low = value < 20f;
            if (low && Mathf.Sin(Time.unscaledTime * 6f) > 0f) colour = new Color32(120, 25, 20, 255);
            for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x1; x++)
            {
                bool border = y == y0 || y == y0 + h - 1 || x == x0 || x == x1 - 1;
                px[y * Tex + x] = border ? new Color32(70, 110, 85, 255) : x < fillTo ? colour : new Color32(18, 36, 28, 255);
            }
        }
    }
}
