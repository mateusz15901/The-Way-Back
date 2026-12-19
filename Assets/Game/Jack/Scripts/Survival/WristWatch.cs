using UnityEngine;
using UnityEngine.InputSystem;
using TheWayBack.Core;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's wrist watch, like Green Hell. Tap B (or hold it) and his right forearm comes up across the view and he reads
    /// the watch: health, food and water as three bars on its display. Tap B again, press Escape, or let go after a hold to
    /// lower it. Nothing is drawn on screen; the arm, hand and watch are real 3D models parented to the camera
    /// (see <see cref="ArmAssets"/>). The arm drops by itself when a menu, the backpack, the book or a cutscene takes over.
    /// </summary>
    public class WristWatch : MonoBehaviour
    {
        private const int TexW = 128, TexH = 96;
        private const float HoldTime = 0.4f;

        // Camera space (x right, y up, z forward). Right forearm enters from the lower right, hand pointing up and left,
        // back of the wrist turned to the player, like the Green Hell picture mirrored.
        private static readonly Vector3 RaisedWrist = new Vector3(-0.015f, -0.06f, 0.31f);
        private static readonly Vector3 HiddenWrist = new Vector3(0.2f, -0.45f, 0.2f);
        private static readonly Vector3 Forward = new Vector3(-0.85f, 0.38f, 0.37f);
        private static readonly Vector3 Up = new Vector3(0.1f, 0.35f, -0.93f);

        private InputAction _key;
        private GameObject _arm;
        private Texture2D _face;
        private Camera _cam;
        private bool _raised;
        private float _t;
        private float _pressedAt;
        private bool _thisPressRaised;
        private float _nextDraw;
        private bool _inCinematic;

        private void Awake()
        {
            _key = new InputAction("Watch", InputActionType.Button);
            _key.AddBinding("<Keyboard>/b");
            _key.AddBinding("<Gamepad>/dpad/up");
        }

        private void OnEnable()
        {
            _key.Enable();
            EventBus<CinematicStateChanged>.Subscribe(OnCinematic);
        }

        private void OnDisable()
        {
            _key.Disable();
            EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic);
        }

        private void OnDestroy()
        {
            _key?.Dispose();
            if (_arm != null) Destroy(_arm);
            if (_face != null) Destroy(_face);
        }

        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void Update()
        {
            bool blocked = ControlLocks.IsLocked || PauseState.IsPaused || _inCinematic || SurvivalStats.Instance == null;
            if (blocked) _raised = false;

            var kb = Keyboard.current;
            if (!blocked)
            {
                if (_key.WasPressedThisFrame())
                {
                    _raised = !_raised;
                    _thisPressRaised = _raised;
                    _pressedAt = Time.unscaledTime;
                }
                else if (_key.WasReleasedThisFrame() && _thisPressRaised && _raised && Time.unscaledTime - _pressedAt > HoldTime)
                {
                    _raised = false;   // held to look, so let go to lower
                }
                if (_raised && kb != null && kb.escapeKey.wasPressedThisFrame) _raised = false;
            }

            _t = Mathf.MoveTowards(_t, _raised ? 1f : 0f, Time.unscaledDeltaTime / 0.5f);
            if (_t <= 0f)
            {
                if (_arm != null) _arm.SetActive(false);
                return;
            }
            if (!EnsureBuilt()) return;

            _arm.SetActive(true);
            float e = _t * _t * (3f - 2f * _t);
            Vector3 wrist = Vector3.Lerp(HiddenWrist, RaisedWrist, e);
            wrist += new Vector3(Mathf.Sin(Time.time * 1.1f), Mathf.Cos(Time.time * 1.5f), 0f) * 0.0015f * e;
            ArmAssets.PlaceArm(_arm, wrist, Forward, Up);

            if (_t > 0.5f && Time.unscaledTime >= _nextDraw)
            {
                _nextDraw = Time.unscaledTime + 0.2f;
                Redraw();
            }
        }

        private bool EnsureBuilt()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_arm != null && _cam == cam) return true;
            if (_arm != null) Destroy(_arm);
            _cam = cam;

            _arm = ArmAssets.Spawn("arm_right_watch", cam.transform);
            if (_arm == null) return false;

            // Live display laid over the watch's LCD: health, food, water.
            Transform c = ArmAssets.Anchor(_arm, "FaceCenter"), u = ArmAssets.Anchor(_arm, "FaceUp"), o = ArmAssets.Anchor(_arm, "FaceOut");
            if (c != null && u != null && o != null)
            {
                _face = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var mat = SurvivalUi.Mat(Color.white, true);
                mat.mainTexture = _face;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _face);
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Watch Display";
                Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(_arm.transform, true);
                quad.transform.position = c.position + (o.position - c.position).normalized * 0.0003f;
                quad.transform.rotation = Quaternion.LookRotation(-(o.position - c.position), u.position - c.position);
                float s = _arm.transform.lossyScale.x;
                quad.transform.localScale = new Vector3(0.026f / s, 0.02f / s, 1f);
                var r = quad.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Faint backlight so the arm reads in the dark, like the watch's light.
            var lightGo = new GameObject("Watch Backlight");
            lightGo.transform.SetParent(_arm.transform, true);
            lightGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 0.8f; l.intensity = 0.4f; l.color = new Color(0.75f, 0.95f, 0.85f); l.shadows = LightShadows.None;
            if (c != null) lightGo.transform.position = c.position + (o != null ? (o.position - c.position).normalized * 0.12f : Vector3.up * 0.1f);

            Redraw();
            return true;
        }

        private void Redraw()
        {
            var s = SurvivalStats.Instance;
            if (s == null || _face == null) return;
            var px = new Color32[TexW * TexH];
            var bg = new Color32(6, 16, 12, 255);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            Bar(px, 0, s.Health, new Color32(215, 50, 45, 255));
            Bar(px, 1, s.Food, new Color32(225, 160, 60, 255));
            Bar(px, 2, s.Water, new Color32(80, 170, 235, 255));
            _face.SetPixels32(px);
            _face.Apply(false);
        }

        // Three bars, top to bottom: health, food, water. The bar blinks dark when under 20. A coloured block at the
        // reading start tells them apart.
        private static void Bar(Color32[] px, int row, float value, Color32 colour)
        {
            const int x0 = 8, x1 = TexW - 8, h = 18, cap = 14;
            int y0 = TexH - 10 - (row + 1) * 28;
            int fillTo = x0 + cap + 4 + Mathf.RoundToInt((x1 - x0 - cap - 4) * Mathf.Clamp01(value / 100f));
            bool low = value < 20f;
            if (low && Mathf.Sin(Time.unscaledTime * 6f) > 0f) colour = new Color32(110, 25, 20, 255);
            for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x1; x++)
            {
                Color32 c;
                if (x < x0 + cap) c = colour;
                else if (x < x0 + cap + 4) c = new Color32(6, 16, 12, 255);
                else if (y == y0 || y == y0 + h - 1 || x == x1 - 1) c = new Color32(60, 100, 78, 255);
                else c = x < fillTo ? colour : new Color32(14, 32, 24, 255);
                px[y * TexW + x] = c;
            }
        }
    }
}
