using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Narrative;
using TheWayBack.Player;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Jack wakes tied to a wooden chair in the cellar (arms and legs bound). The player mashes E to struggle; the chair
    /// strains, and when the struggle is enough it tips over and breaks. Jack's arms and legs are free of the chair, but
    /// the rope stays on his wrists and ankles. Built from primitives at runtime (greybox); clips load from
    /// <c>Resources/TheWayOut/Escape</c>. Created by <see cref="ChapterEscape"/>.
    /// </summary>
    public class ChairCaptive : MonoBehaviour
    {
        private const string Res = "TheWayOut/Escape/";
        private const float SeatBodyZ = -0.27f;   // body root (under the pelvis) in chair space: just behind the eyes, over the seat
        private const float EyeBack = 0.17f;      // camera set back from the chair origin so the view is from his head, not over his knees
        private const float PressGain = 0.065f, Decay = 0.12f, ToppleAt = 1f;

        private FirstPersonController _fpc;
        private Camera _cam;
        private Transform _chair;
        private readonly System.Collections.Generic.List<Transform> _parts = new System.Collections.Generic.List<Transform>();
        private readonly System.Collections.Generic.List<Transform> _ropes = new System.Collections.Generic.List<Transform>();
        private Material _wood, _rope;
        private AudioSource _sfx;
        private float _progress, _shake, _nextSound;
        private bool _active, _broken;
        private Light _glow;
        private bool _pivActive;
        private Transform _piv;
        private Vector3 _pivPos, _eyeRest;
        private Quaternion _pivRot = Quaternion.identity;
        private CanvasGroup _hud;
        private Image _bar;

        /// <summary>Builds the chair at the spot where Jack woke the first time and puts him in it.</summary>
        public void Setup(Vector3 pos, float yaw, FirstPersonController fpc)
        {
            _fpc = fpc;
            // Chair stands on the floor under the wake spot (not on the mattress or box he happened to wake on top of).
            var self = fpc != null ? fpc.transform : null;
            float floorY = pos.y;
            foreach (var h in Physics.RaycastAll(pos + Vector3.up * 0.6f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                if ((self == null || !h.collider.transform.IsChildOf(self)) && h.point.y <= pos.y + 0.7f) { floorY = Mathf.Min(floorY, h.point.y); }
            pos.y = Mathf.Min(pos.y, floorY) ;
            // Face the room: keep the original direction unless a wall is right in front, then turn to the most open direction.
            yaw = OpenYaw(pos, yaw, self);
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var s = new GameObject("Sfx"); s.transform.SetParent(transform, false);
            _sfx = s.AddComponent<AudioSource>(); _sfx.spatialBlend = 0f; _sfx.playOnAwake = false;
            BuildChair();
            // His own body sits in the chair: sitting idle, hands tied behind the seat back. The camera is at his eyes, looking out over his lap.
            WoundedJack.Instance?.Sit(_chair, new Vector3(0f, 0f, SeatBodyZ));
            // A little light so the cellar is not pitch black.
            var lg = new GameObject("Cellar Glow");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0.3f, 2.1f, 1.2f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.range = 7f; l.intensity = 1.6f; l.color = new Color(1f, 0.82f, 0.6f); l.shadows = LightShadows.None;
            _glow = l;
            if (_fpc != null)
            {
                // Jack sits ON the seat, facing the chair's forward direction (+Z); the back of the chair is behind him (-Z).
                // Eyes sit just in front of the pelvis, not out over the knees: pull the camera back from the chair centre.
                _fpc.Teleport(pos - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * EyeBack, yaw, 12f);
                _fpc.SetCrouched(true);
                _fpc.SetMovementEnabled(false);
                _fpc.SetYawLimit(65f);
            }
            _cam = Camera.main;
            if (_cam != null)
            {
                Vector3 local = transform.InverseTransformPoint(_cam.transform.position);
                Vector3 fwd = transform.InverseTransformDirection(_cam.transform.forward);
                Debug.Log($"[ChairCaptive] chair at {pos} yaw {yaw:0}; eye in chair space {local}, looking {fwd} (z should be > 0 for the eye in front of the chair back, forward z should be > 0)");
            }
        }

        private static float OpenYaw(Vector3 pos, float yaw, Transform ignore)
        {
            // Obstacles = colliders AND renderer bounds (some props, like the big dark slab next to the bed, have no collider).
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            Vector3 eye = pos + Vector3.up * 1.0f;
            float Free(float y)
            {
                var dir = Quaternion.Euler(0f, y, 0f) * Vector3.forward;
                var ray = new Ray(eye, dir);
                float best = 8f;
                foreach (var h in Physics.RaycastAll(ray, 8f, ~0, QueryTriggerInteraction.Ignore))
                    if (ignore == null || !h.collider.transform.IsChildOf(ignore)) best = Mathf.Min(best, h.distance);
                // a wider probe too: the player is not a thin line
                foreach (float side in new[] { -0.35f, 0.35f })
                {
                    var r2 = new Ray(eye + Quaternion.Euler(0f, y, 0f) * Vector3.right * side, dir);
                    foreach (var h in Physics.RaycastAll(r2, 8f, ~0, QueryTriggerInteraction.Ignore))
                        if (ignore == null || !h.collider.transform.IsChildOf(ignore)) best = Mathf.Min(best, h.distance);
                }
                foreach (var r in renderers)
                {
                    if (r == null || !r.enabled || r is ParticleSystemRenderer || r is LineRenderer) continue;
                    if (ignore != null && r.transform.IsChildOf(ignore)) continue;
                    var bnd = r.bounds;
                    if (bnd.Contains(eye)) continue;                          // room shell / floor around us: not an obstacle in front
                    if (bnd.size.y < 0.4f) continue;                          // flat things on the floor
                    if (bnd.IntersectRay(ray, out float d) && d < best) best = d;
                }
                return best;
            }
            float here = Free(yaw);
            float bestYaw = yaw, bestD = here;
            for (int i = 1; i < 16; i++)
            {
                float y = yaw + i * 22.5f, d = Free(y);
                if (d > bestD + 0.3f) { bestD = d; bestYaw = y; }
            }
            Debug.Log($"[ChairCaptive] free distance ahead: original {here:0.0} m, chosen {bestD:0.0} m (yaw {bestYaw:0})");
            return here >= 3f ? yaw : bestYaw;
        }

        /// <summary>The player can start struggling.</summary>
        public void Begin()
        {
            _active = true;
            BuildHud();
            var subs = Services.Get<ISubtitleDisplay>();
            if (subs != null) { subs.Show("Jack", "My leg... I can't move my arms. They've tied me down.", Color.white); StartCoroutine(HideLater(5f)); }
        }

        private IEnumerator HideLater(float s) { yield return new WaitForSeconds(s); Services.Get<ISubtitleDisplay>()?.Hide(); }

        private void Update()
        {
            if (!_active || _broken) return;
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                _progress = Mathf.Min(1f, _progress + PressGain);
                _shake = 1f;
                if (Time.time >= _nextSound)
                {
                    _nextSound = Time.time + 0.22f;
                    Play(Random.value < 0.5f ? "sfx_rope_rustle" : "sfx_chair_strain_0" + Random.Range(1, 4), 0.55f);
                    if (Random.value < 0.35f) WoundedJack.Instance?.Strain(0.7f);
                }
            }
            else _progress = Mathf.Max(0f, _progress - Decay * Time.deltaTime);

            if (_bar != null) _bar.fillAmount = _progress;
            if (_progress >= ToppleAt) { _broken = true; StartCoroutine(Topple()); }
        }

        private void LateUpdate()
        {
            if (!_active || _cam == null) return;
            if (_pivActive) { _piv.localPosition = _pivPos; _piv.localRotation = _pivRot; return; }   // the fall / getting up
            if (_fpc != null && !_broken) _fpc.SetCrouched(true);   // keep eyes at seated height
            if (_broken) return;
            _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 4f);
            float k = 0.5f + _progress * 3f;
            float roll = Mathf.Sin(Time.time * 38f) * _shake * k;
            _cam.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
            if (_chair != null) _chair.localRotation = Quaternion.Euler(0f, 0f, roll * 0.8f);
        }

        // ------------------------------------------------------------------ the fall

        private static readonly Vector3 TipAxis = new Vector3(-0.25f, 0f, 0f);   // the chair tips over its left feet

        private void PoseFall(Quaternion r, float pitch)
        {
            // Chair and eyes rotate together about the same edge, so the camera really goes down with the chair.
            if (_chair != null) { _chair.localPosition = TipAxis - r * TipAxis; _chair.localRotation = r; }
            // The player stands EyeBack behind the chair origin, so work in chair space and convert back.
            var off = new Vector3(0f, 0f, -EyeBack);
            _pivPos = TipAxis + r * ((_eyeRest + off) - TipAxis) - off;
            _pivRot = r * Quaternion.Euler(pitch, 0f, 0f);
        }

        private IEnumerator Topple()
        {
            if (_hud != null) Destroy(_hud.gameObject);
            ControlLocks.Add(this);
            _piv = _cam.transform;
            while (_piv.parent != null && _piv.parent != _fpc.transform) _piv = _piv.parent;
            _eyeRest = _piv.localPosition;
            float pitch = _fpc.Pitch;
            _cam.transform.localRotation = Quaternion.identity;
            _pivActive = true;
            Play("sfx_chair_strain_02", 0.7f);
            WoundedJack.Instance?.Strain(0.9f);
            // Over she goes: camera rides the chair down onto its side.
            const float fallTime = 0.55f, end = 90f;
            for (float t = 0f; t < fallTime; t += Time.deltaTime)
            {
                float k = t / fallTime; k *= k;
                PoseFall(Quaternion.Euler(0f, 0f, end * k), pitch);
                yield return null;
            }
            PoseFall(Quaternion.Euler(0f, 0f, end), pitch);
            Play("sfx_chair_break", 1f);
            Play("sfx_body_fall", 0.8f);
            BreakChair();
            yield return new WaitForSeconds(1.4f);

            // On the floor: works the rope off his wrists.
            var subs = Services.Get<ISubtitleDisplay>();
            if (subs != null) { subs.Show("Jack", "Come on... get it off.", Color.white); StartCoroutine(HideLater(3.5f)); }
            for (int i = 0; i < 4; i++)
            {
                Play("sfx_rope_rustle", 0.6f);
                if (i % 2 == 1) WoundedJack.Instance?.Strain(0.6f);
                yield return new WaitForSeconds(0.55f);
            }
            foreach (var r in _ropes) if (r != null) Destroy(r.gameObject);   // the rope comes off and is gone
            _ropes.Clear();
            yield return new WaitForSeconds(0.5f);

            // Up again, slowly: the leg takes his weight last.
            Vector3 fromPos = _pivPos; Quaternion fromRot = _pivRot;
            Quaternion toRot = Quaternion.Euler(pitch, 0f, 0f);
            WoundedJack.Instance?.Strain(0.8f);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                _pivPos = Vector3.Lerp(fromPos, _eyeRest + Vector3.up * (1.63f - _eyeRest.y), k);
                _pivRot = Quaternion.Slerp(fromRot, toRot, k);
                yield return null;
            }
            _pivActive = false;
            if (_glow != null) Destroy(_glow.gameObject);
            _fpc.SetYawLimit(0f);
            _fpc.Teleport(_fpc.transform.position, _fpc.Yaw, pitch);   // clears the pivot rotation
            _fpc.SetCrouched(false);
            _fpc.SetMovementEnabled(true);
            ControlLocks.Remove(this);
            WoundedJack.Ensure(_fpc).SetFree();   // limp + legs
            var story = Services.Get<StoryState>();
            story?.SetFlag("ch01.freedFromChair");
            if (subs != null) { subs.Show("Jack", "Right. The leg... I have to keep going.", Color.white); StartCoroutine(HideLater(4.5f)); }
        }

        private void BreakChair()
        {
            foreach (var p in _parts)
            {
                if (p == null) continue;
                p.SetParent(null, true);
                var rb = p.gameObject.AddComponent<Rigidbody>();
                rb.mass = 1.5f;
                rb.AddExplosionForce(2.2f, transform.position + Vector3.up * 0.3f, 1.5f, 0.4f, ForceMode.Impulse);
                Destroy(p.gameObject, 45f);
            }
            _parts.Clear();
        }

        private void Play(string clip, float vol)
        {
            var c = Resources.Load<AudioClip>(Res + clip);
            if (c != null && _sfx != null) _sfx.PlayOneShot(c, vol * TheWayBack.Settings.GameSettings.SfxVolume);
        }

        // ------------------------------------------------------------------ the chair (greybox)

        private Transform Box(string name, Vector3 local, Vector3 size, Material m, bool part = true, PrimitiveType type = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            if (part) go.AddComponent<BoxCollider>();
            var t = go.transform;
            t.SetParent(_chair, false);
            t.localPosition = local; t.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (part) _parts.Add(t); else _ropes.Add(t);
            return t;
        }

        private Material Mat(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            return m;
        }

        private void BuildChair()
        {
            _wood = Mat(new Color(0.22f, 0.15f, 0.09f));
            _rope = Mat(new Color(0.42f, 0.33f, 0.2f));
            _chair = new GameObject("Chair").transform;
            _chair.SetParent(transform, false);
            _chair.localPosition = Vector3.zero;

            // Seat under Jack; he faces +Z in chair space, so the back of the chair is behind him at -Z. Seat 0.45 m high, no arm rests:
            // his hands are tied behind the back post.
            const float sz = SeatBodyZ - 0.02f;                        // seat centre, under the pelvis
            Box("Seat", new Vector3(0f, 0.45f, sz), new Vector3(0.46f, 0.05f, 0.46f), _wood);
            Box("Back", new Vector3(0f, 0.85f, sz - 0.25f), new Vector3(0.46f, 0.7f, 0.04f), _wood);
            foreach (var (x, z) in new[] { (-0.2f, sz - 0.2f), (0.2f, sz - 0.2f), (-0.2f, sz + 0.2f), (0.2f, sz + 0.2f) })
                Box("Leg", new Vector3(x, 0.22f, z), new Vector3(0.05f, 0.44f, 0.05f), _wood);

            // Rope round the wrists behind the back post and round each ankle (flat rings, not parts of the chair).
            Box("Wrist rope", new Vector3(0f, 0.58f, sz - 0.31f), new Vector3(0.22f, 0.05f, 0.08f), _rope, false);
            foreach (var x in new[] { -0.2f, 0.2f })
                Box("Ankle rope", new Vector3(x, 0.14f, sz + 0.2f), new Vector3(0.09f, 0.04f, 0.09f), _rope, false, PrimitiveType.Cylinder);
            // Rope across the lap.
            Box("Lap rope", new Vector3(0f, 0.5f, SeatBodyZ + 0.12f), new Vector3(0.5f, 0.025f, 0.05f), _rope, false);
        }

        // ------------------------------------------------------------------ prompt

        private void BuildHud()
        {
            var go = new GameObject("Struggle HUD", typeof(Canvas), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _hud = go.GetComponent<CanvasGroup>();
            _hud.blocksRaycasts = false;

            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(go.transform, false);
            var lr = (RectTransform)label.transform;
            lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.18f); lr.sizeDelta = new Vector2(700f, 50f);
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = "Mash  [E]  to struggle";
            text.fontSize = 30; text.alignment = TextAnchor.MiddleCenter; text.color = new Color(0.9f, 0.9f, 0.88f);

            var back = new GameObject("Bar Back", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(go.transform, false);
            var br = (RectTransform)back.transform;
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 0.13f); br.sizeDelta = new Vector2(360f, 8f);
            back.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            var fill = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(back.transform, false);
            var fr = (RectTransform)fill.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            _bar = fill.GetComponent<Image>();
            _bar.color = new Color(0.8f, 0.78f, 0.7f);
            _bar.type = Image.Type.Filled; _bar.fillMethod = Image.FillMethod.Horizontal; _bar.fillAmount = 0f;
            // A filled Image needs a sprite to fill; use a white 1x1.
            var tex = Texture2D.whiteTexture;
            _bar.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
    }
}
