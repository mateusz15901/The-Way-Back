using UnityEngine;
using UnityEngine.InputSystem;
using TheWayBack.Core;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's smartwatch, like Green Hell's watch. Tap B (or hold it) and his right forearm comes up across the view and he reads
    /// the display: health, food and water as three glowing activity rings with the numbers underneath. Tap B again, press Escape, or let go after a hold to
    /// lower it. Nothing is drawn on screen; the arm, hand and watch are real 3D models parented to the camera
    /// (see <see cref="ArmAssets"/>). The arm drops by itself when a menu, the backpack, the book or a cutscene takes over.
    /// </summary>
    public class WristWatch : MonoBehaviour
    {
        private const int TexW = 256, TexH = 306;
        private const float HoldTime = 0.4f;

        // Camera space (x right, y up, z forward). Right forearm enters from the lower right, hand pointing up and left,
        // back of the wrist turned to the player, like the Green Hell picture mirrored.
        private static readonly Vector3 RaisedWrist = new Vector3(-0.015f, -0.06f, 0.31f);
        private static readonly Vector3 HiddenWrist = new Vector3(0.2f, -0.45f, 0.2f);
        private static readonly Vector3 Forward = new Vector3(-0.85f, 0.38f, 0.37f);
        private static readonly Vector3 Up = new Vector3(0.1f, 0.35f, -0.93f);

        private InputAction _key;
        private GameObject _arm;
        private HandRig _rig;
        private Texture2D _face;
        private Camera _cam;
        private bool _raised;

        /// <summary>True while the watch arm is up (or coming up), so the held torch can lower.</summary>
        public bool IsRaised => _raised || _t > 0.001f;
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

        private void LateUpdate() { if (_arm != null && _arm.activeSelf) FirstPersonArms.Mark(); }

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
            _rig = HandRig.Attach(_arm, "r");   // relaxed, natural fingers (hand_poses.json -> "relaxed")
            _rig?.SetPose("relaxed", true);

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
                quad.transform.localScale = new Vector3(0.0325f / s, 0.0385f / s, 1f);
                var r = quad.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Faint backlight so the arm reads in the dark, like the watch's light.
            var lightGo = new GameObject("Watch Backlight");
            lightGo.transform.SetParent(_arm.transform, true);
            lightGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 0.45f; l.intensity = 0.05f; l.color = new Color(0.75f, 0.95f, 0.85f); l.shadows = LightShadows.None;
            if (c != null) lightGo.transform.position = c.position + (o != null ? (o.position - c.position).normalized * 0.12f : Vector3.up * 0.1f);

            Redraw();
            return true;
        }

        private static readonly Color32 Black = new Color32(2, 3, 4, 255);

        private void Redraw()
        {
            var st = SurvivalStats.Instance;
            if (st == null || _face == null) return;
            var px = new Color32[TexW * TexH];
            for (int i = 0; i < px.Length; i++) px[i] = Black;

            // Three concentric activity rings (outer to inner: health, food, water), starting at 12 o'clock, clockwise.
            Ring(px, 128, 196, 100f, 16f, st.Health, new Color(1f, 0.25f, 0.33f));
            Ring(px, 128, 196, 77f, 16f, st.Food, new Color(1f, 0.72f, 0.2f));
            Ring(px, 128, 196, 54f, 16f, st.Water, new Color(0.25f, 0.75f, 1f));

            // Numbers underneath, one column per ring, drawn as seven-segment digits.
            Number(px, 46, 52, Mathf.RoundToInt(st.Health), new Color(1f, 0.35f, 0.42f), st.Health < 20f);
            Number(px, 128, 52, Mathf.RoundToInt(st.Food), new Color(1f, 0.78f, 0.3f), st.Food < 20f);
            Number(px, 210, 52, Mathf.RoundToInt(st.Water), new Color(0.35f, 0.8f, 1f), st.Water < 20f);

            _face.SetPixels32(px);
            _face.Apply(false);
        }

        private static void Ring(Color32[] px, int cx, int cy, float radius, float width, float value, Color colour)
        {
            float amount = Mathf.Clamp01(value / 100f);
            bool low = value < 20f;
            float pulse = low ? 0.55f + 0.45f * (Mathf.Sin(Time.unscaledTime * 6f) * 0.5f + 0.5f) : 1f;
            int r = Mathf.CeilToInt(radius + width);
            for (int y = Mathf.Max(0, cy - r); y < Mathf.Min(TexH, cy + r); y++)
            for (int x = Mathf.Max(0, cx - r); x < Mathf.Min(TexW, cx + r); x++)
            {
                float dx = x - cx, dy = y - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = Mathf.Clamp01(width * 0.5f + 1f - Mathf.Abs(d - radius));
                if (edge <= 0f) continue;
                float ang = Mathf.Atan2(dx, dy);                       // 0 at the top, clockwise positive
                if (ang < 0f) ang += Mathf.PI * 2f;
                bool filled = ang / (Mathf.PI * 2f) <= amount;
                Color c = filled ? colour * pulse : colour * 0.16f;
                // round cap at the start of the arc
                Color32 old = px[y * TexW + x];
                px[y * TexW + x] = Color32.Lerp(old, (Color32)new Color(c.r, c.g, c.b, 1f), edge);
            }
            // round cap at the arc's start and end
            Cap(px, cx, cy + radius, width * 0.5f, colour * pulse);
            if (amount > 0.01f)
            {
                float a = amount * Mathf.PI * 2f;
                Cap(px, cx + Mathf.Sin(a) * radius, cy + Mathf.Cos(a) * radius, width * 0.5f, colour * pulse);
            }
        }

        private static void Cap(Color32[] px, float cx, float cy, float r, Color c)
        {
            for (int y = Mathf.Max(0, (int)(cy - r - 1)); y < Mathf.Min(TexH, (int)(cy + r + 2)); y++)
            for (int x = Mathf.Max(0, (int)(cx - r - 1)); x < Mathf.Min(TexW, (int)(cx + r + 2)); x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                float a = Mathf.Clamp01(r + 0.7f - d);
                if (a > 0f) px[y * TexW + x] = Color32.Lerp(px[y * TexW + x], (Color32)new Color(c.r, c.g, c.b, 1f), a);
            }
        }

        // Seven-segment digits: bit order a (top), b (top right), c (bottom right), d (bottom), e (bottom left), f (top left), g (middle).
        private static readonly byte[] Segs = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

        private static void Number(Color32[] px, int cx, int baseY, int value, Color colour, bool low)
        {
            value = Mathf.Clamp(value, 0, 100);
            string text = value.ToString();
            const int w = 22, h = 42, gap = 7, t = 5;
            int total = text.Length * w + (text.Length - 1) * gap;
            int x0 = cx - total / 2;
            float pulse = low ? 0.5f + 0.5f * (Mathf.Sin(Time.unscaledTime * 6f) * 0.5f + 0.5f) : 1f;
            var c = (Color32)(colour * pulse);
            for (int i = 0; i < text.Length; i++)
            {
                int mask = Segs[text[i] - '0'];
                int x = x0 + i * (w + gap), y = baseY;
                if ((mask & 1) != 0) Rect(px, x + 2, y + h - t, w - 4, t, c);
                if ((mask & 2) != 0) Rect(px, x + w - t, y + h / 2 + 1, t, h / 2 - 2, c);
                if ((mask & 4) != 0) Rect(px, x + w - t, y + 2, t, h / 2 - 2, c);
                if ((mask & 8) != 0) Rect(px, x + 2, y, w - 4, t, c);
                if ((mask & 16) != 0) Rect(px, x, y + 2, t, h / 2 - 2, c);
                if ((mask & 32) != 0) Rect(px, x, y + h / 2 + 1, t, h / 2 - 2, c);
                if ((mask & 64) != 0) Rect(px, x + 2, y + h / 2 - t / 2, w - 4, t, c);
            }
        }

        private static void Rect(Color32[] px, int x, int y, int w, int h, Color32 c)
        {
            for (int j = Mathf.Max(0, y); j < Mathf.Min(TexH, y + h); j++)
            for (int i = Mathf.Max(0, x); i < Mathf.Min(TexW, x + w); i++) px[j * TexW + i] = c;
        }
    }
}
