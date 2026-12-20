using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayBack.Interaction;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Plays short first-person hand animations on top of the game camera: Jack reaches out, grabs a pickup, lifts it off whatever it hangs on and puts it
    /// in a pocket (<see cref="PickupItem.AnimationHook"/>); and the hinge-pin job (<see cref="KnockPin"/>): a screwdriver on the pin, a hammer tapping it out.
    /// Everything is camera-attached geometry: the real first-person arm models (<c>arm_right_hold</c>, <c>arm_left_hold</c>) with their finger rigs, a sleeve
    /// up to the shoulder, and simple tools built from primitives. Player controls are locked while an animation runs and released
    /// whatever happens. Layout numbers are in camera space (x right, y up, z forward) and are constants / locals marked below.
    /// </summary>
    public class HandStage : MonoBehaviour
    {
        private static HandStage _instance;
        private static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            PickupItem.AnimationHook = (id, visual, done) => Instance != null && Instance.StartPickup(id, visual, done);
        }

        public static HandStage Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("Hand Stage");
                    _instance = go.AddComponent<HandStage>();
                }
                return _instance;
            }
        }

        private class Hand
        {
            public GameObject Arm;
            public HandRig Rig;
            public Transform Sleeve;      // forearm sleeve (elbow to just behind the bare wrist)
            public Transform Upper;       // upper arm (shoulder to elbow)
            public Transform Elbow;       // round joint where the two meet
            public float Sign;
        }

        private Camera _cam;
        private Hand _right, _left;
        private bool _busy, _locked;

        public bool IsBusy => _busy;

        private void LateUpdate()
        {
            if ((_right != null && _right.Arm != null && _right.Arm.activeSelf) || (_left != null && _left.Arm != null && _left.Arm.activeSelf)) FirstPersonArms.Mark();
        }

        private void OnDestroy()
        {
            Unlock();
            if (_instance == this) _instance = null;
        }

        // ------------------------------------------------------------------ plumbing

        private void Lock() { if (!_locked) { ControlLocks.Add(this); _locked = true; } }
        private void Unlock() { if (_locked) { ControlLocks.Remove(this); _locked = false; } }

        private bool EnsureHands()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_right != null && _cam == cam && _right.Arm != null) return true;
            Dispose(_right); Dispose(_left);
            _cam = cam;
            _right = MakeHand("arm_right_hold", "r", 1f);
            _left = MakeHand("arm_left_hold", "l", -1f);
            return _right != null && _left != null;
        }

        private Hand MakeHand(string model, string rigSide, float sign)
        {
            var arm = ArmAssets.Spawn(model, _cam.transform);
            if (arm == null) return null;
            var h = new Hand { Arm = arm, Sign = sign };
            h.Rig = HandRig.Attach(arm, rigSide);
            h.Rig?.SetPose("relaxed", true);
            h.Sleeve = Limb("Sleeve", PrimitiveType.Cylinder);
            h.Upper = Limb("Upper Arm", PrimitiveType.Cylinder);
            h.Elbow = Limb("Elbow", PrimitiveType.Sphere);
            Show(h, false);
            return h;
        }

        private Transform Limb(string name, PrimitiveType type)
        {
            var g = GameObject.CreatePrimitive(type);
            Destroy(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(_cam.transform, false);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = ArmAssets.ClothMat(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return g.transform;
        }

        private static void Dispose(Hand h)
        {
            if (h == null) return;
            if (h.Arm != null) Destroy(h.Arm);
            if (h.Sleeve != null) Destroy(h.Sleeve.gameObject);
            if (h.Upper != null) Destroy(h.Upper.gameObject);
            if (h.Elbow != null) Destroy(h.Elbow.gameObject);
        }

        private static void Show(Hand h, bool on)
        {
            if (h == null) return;
            if (h.Arm != null) h.Arm.SetActive(on);
            if (h.Sleeve != null) h.Sleeve.gameObject.SetActive(on);
            if (h.Upper != null) h.Upper.gameObject.SetActive(on);
            if (h.Elbow != null) h.Elbow.gameObject.SetActive(on);
        }

        // The arm is a real two-bone chain with fixed lengths, hung from a shoulder that sits beside and below the eyes, a little behind them.
        // The elbow is solved so it bends down and out like a real one. Nothing stretches: a target beyond reach pulls the shoulder along (the body leans in).
        private const float UpperLen = 0.30f, ForeLen = 0.27f;       // shoulder to elbow, elbow to wrist (the bare forearm mesh is the last 0.2 m of it)
        private const float BareForearm = 0.2f;
        private static Vector3 Shoulder(float sign) => new Vector3(0.2f * sign, -0.24f, -0.1f);
        private static Vector3 RestWrist(float sign) => new Vector3(0.2f * sign, -0.5f, 0.1f);   // arm hanging at his side, below the view

        /// <summary>
        /// Puts a hand in camera space: wrist, the way the fingers point, the way the back of the hand faces. The sleeve is laid from the shoulder
        /// through a solved elbow to the wrist, so the arm always grows out of the body.
        /// </summary>
        private void Place(Hand h, Vector3 wrist, Vector3 fingers, Vector3 back)
        {
            Vector3 shoulder = Shoulder(h.Sign);
            Vector3 toW = wrist - shoulder;
            float d = toW.magnitude;
            float max = (UpperLen + ForeLen) * 0.985f;
            if (d > max) { shoulder += toW / d * (d - max); toW = wrist - shoulder; d = max; }   // out of reach: the shoulder follows, the arm keeps its length
            d = Mathf.Max(d, 0.14f);
            Vector3 dir = toW.sqrMagnitude > 1e-6f ? toW.normalized : Vector3.forward;
            float a = (UpperLen * UpperLen - ForeLen * ForeLen + d * d) / (2f * d);
            float hgt = Mathf.Sqrt(Mathf.Max(0f, UpperLen * UpperLen - a * a));
            Vector3 pole = new Vector3(0.55f * h.Sign, -1f, -0.5f);                              // elbow points down, out and back
            Vector3 perp = Vector3.ProjectOnPlane(pole, dir);
            perp = perp.sqrMagnitude > 1e-6f ? perp.normalized : Vector3.down;
            Vector3 elbow = shoulder + dir * a + perp * hgt;
            Vector3 fore = (wrist - elbow).normalized;

            ArmAssets.PlaceArm(h.Arm, wrist, Vector3.Slerp(fingers.normalized, fore, 0.5f).normalized, back);

            Segment(h.Upper, shoulder - (elbow - shoulder).normalized * 0.06f, elbow, 0.125f);
            Segment(h.Sleeve, elbow, wrist - fore * BareForearm, 0.104f);
            h.Elbow.localPosition = elbow;
            h.Elbow.localScale = Vector3.one * 0.118f;
        }

        private static void Segment(Transform t, Vector3 a, Vector3 b, float diameter)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            t.localScale = new Vector3(diameter, len * 0.5f, diameter);
        }

        private static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private static Vector3 CentreOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return go.transform.position;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b.center;
        }

        // ------------------------------------------------------------------ bending down: so a low item is reached by a body that bends, not an arm that stretches

        private Transform _pivot;
        private Vector3 _pivotHome;
        private float _pitchHome;
        private bool _dipped;

        private bool FindPivot()
        {
            var fpc = FindFirstObjectByType<FirstPersonController>();
            Transform t = _cam.transform;
            while (fpc != null && t.parent != null && t.parent != fpc.transform) t = t.parent;
            if (fpc == null || t.parent != fpc.transform) return false;
            _pivot = t;
            _pivotHome = t.localPosition;
            _pitchHome = fpc.Pitch;
            return true;
        }

        /// <summary>Crouches the camera (and tilts it down) so <paramref name="target"/> ends up about 0.85 m below the eyes, then returns.</summary>
        private IEnumerator Dip(Vector3 target, float seconds)
        {
            _dipped = false;
            if (!FindPivot()) yield break;
            float below = _cam.transform.position.y - target.y;
            float down = Mathf.Clamp(below - 0.85f, 0f, 0.8f);               // arm's reach without bending: about 0.85 m below the eyes
            if (down < 0.1f) yield break;                                    // within comfortable reach already: no crouch
            _dipped = true;
            Vector3 flat = target - _cam.transform.position; flat.y = 0f;
            float pitchGoal = Mathf.Clamp(Mathf.Atan2(below - down, Mathf.Max(0.25f, flat.magnitude)) * Mathf.Rad2Deg, _pitchHome, 60f);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Smooth(t / seconds);
                _pivot.localPosition = _pivotHome + Vector3.down * (down * k);
                _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(_pitchHome, pitchGoal, k), 0f, 0f);
                yield return null;
            }
            _pivot.localPosition = _pivotHome + Vector3.down * down;
            _pivot.localRotation = Quaternion.Euler(pitchGoal, 0f, 0f);
            _dipDown = down; _dipPitch = pitchGoal;
        }

        private float _dipDown, _dipPitch;

        private IEnumerator Rise(float seconds)
        {
            if (!_dipped || _pivot == null) yield break;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = 1f - Smooth(t / seconds);
                _pivot.localPosition = _pivotHome + Vector3.down * (_dipDown * k);
                _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(_pitchHome, _dipPitch, k), 0f, 0f);
                yield return null;
            }
            _pivot.localPosition = _pivotHome;
            _pivot.localRotation = Quaternion.Euler(_pitchHome, 0f, 0f);
            _dipped = false;
        }

        // ------------------------------------------------------------------ knocked down by the cellar door (see PinnedDoor)

        /// <summary>True if the camera rig and hands needed for the "door falls on Jack" scene are available.</summary>
        public bool CanKnockDown => !_busy && Camera.main != null && EnsureHands() && FindPivot();

        /// <summary>Jack is hit and goes down: controls lock, the camera drops to the floor and looks up at what is on top of him.</summary>
        public IEnumerator Collapse(float seconds)
        {
            _busy = true;
            Lock();
            if (!EnsureHands() || !FindPivot()) yield break;
            _dipped = true; _dipDown = 1.25f; _dipPitch = -40f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / seconds); k *= k;               // a fall: slow start, hard end
                _pivot.localPosition = _pivotHome + Vector3.down * (_dipDown * k);
                _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(_pitchHome, _dipPitch, k), 0f, 0f);
                yield return null;
            }
            // a little jolt as he lands
            for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
            {
                float a = (1f - t / 0.25f) * 0.04f;
                _pivot.localPosition = _pivotHome + Vector3.down * _dipDown + new Vector3(Mathf.Sin(t * 70f), Mathf.Cos(t * 55f), 0f) * a;
                yield return null;
            }
            _pivot.localPosition = _pivotHome + Vector3.down * _dipDown;
            _pivot.localRotation = Quaternion.Euler(_dipPitch, 0f, 0f);
        }

        /// <summary>Both hands come up and shove the door away; <paramref name="progress"/> gets 0..1 so the caller can move the door with the push.</summary>
        public IEnumerator PushHands(float seconds, Action<float> progress)
        {
            Show(_left, true); Show(_right, true);
            _left.Rig?.SetPose("relaxed", true); _right.Rig?.SetPose("relaxed", true);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / seconds);
                float lift = Smooth(k * 3f);                       // hands come up first
                float shove = Smooth((k - 0.3f) / 0.7f);           // then push
                foreach (var h in new[] { _left, _right })
                {
                    Vector3 wrist = new Vector3(0.11f * h.Sign, Mathf.Lerp(-0.4f, -0.02f, lift), Mathf.Lerp(0.1f, 0.3f, lift) + 0.12f * shove);
                    Place(h, wrist, new Vector3(0f, 0.75f, 0.65f), new Vector3(0f, 0.3f, -1f));
                }
                progress?.Invoke(shove);
                yield return null;
            }
            progress?.Invoke(1f);
            Show(_left, false); Show(_right, false);
        }

        /// <summary>He gets up: the camera comes back to where it was and the player gets the controls back.</summary>
        public IEnumerator StandUp(float seconds)
        {
            yield return Rise(seconds);
            Unlock();
            _busy = false;
        }

        // ------------------------------------------------------------------ pickup: step in, reach, grab, lift off, pocket

        /// <summary>
        /// If the item is further than an arm can reach, Jack steps up to it first (through his CharacterController, so walls still stop him)
        /// instead of the arm stretching out to it.
        /// </summary>
        private IEnumerator StepToward(Vector3 target, float seconds)
        {
            var fpc = FindFirstObjectByType<FirstPersonController>();
            var cc = fpc != null ? fpc.GetComponent<CharacterController>() : null;
            if (cc == null || !cc.enabled) yield break;
            Vector3 flat = target - _cam.transform.position; flat.y = 0f;
            const float Comfortable = 0.7f, Stop = 0.55f;
            if (flat.magnitude <= Comfortable) yield break;
            Vector3 move = flat.normalized * Mathf.Min(flat.magnitude - Stop, 1.6f);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Smooth((t + Time.unscaledDeltaTime) / seconds) - Smooth(t / seconds);
                cc.Move(move * k);
                yield return null;
            }
        }

        private bool StartPickup(string itemId, GameObject visual, Action done)
        {
            if (_busy || visual == null || !EnsureHands()) return false;
            StartCoroutine(PickupRoutine(visual, done));
            return true;
        }

        private IEnumerator PickupRoutine(GameObject visual, Action done)
        {
            _busy = true;
            Lock();
            var hand = _right;
            yield return StepToward(CentreOf(visual), 0.35f);
            yield return Dip(CentreOf(visual), 0.35f);
            Show(hand, true);
            hand.Rig?.SetPose("relaxed", true);
            Transform ct = _cam.transform;
            Vector3 centreW = CentreOf(visual);
            Vector3 offset = visual.transform.position - centreW;          // visual origin relative to its centre
            Vector3 startScale = visual.transform.localScale;
            foreach (var col in visual.GetComponentsInChildren<Collider>()) col.enabled = false;   // it is in the hand now, nothing may push on the player

            Vector3 p = ct.InverseTransformPoint(centreW);
            if (p.z < 0.3f) p.z = 0.3f;
            Vector3 shoulder = Shoulder(1f);
            Vector3 reachDir = (p - shoulder).normalized;
            const float Palm = 0.09f;                                       // wrist to the middle of the closed hand
            Vector3 upCam = ct.InverseTransformDirection(Vector3.up);
            Vector3 lifted = p + upCam * 0.06f;                              // up and off whatever it hangs or lies on
            Vector3 pulled = new Vector3(0.06f, -0.1f, 0.34f);              // brought in close
            Vector3 pocket = RestWrist(1f) + new Vector3(0f, 0.05f, 0.05f);  // back down at his side, out of the view
            Vector3 start = pocket;                                          // the hand comes up from his side, not out of thin air
            Vector3 restFingers = new Vector3(0.1f, -0.5f, 0.85f).normalized;

            const float reach = 0.45f, close = 0.15f, lift = 0.22f, pull = 0.3f, tuck = 0.4f;
            float total = reach + close + lift + pull + tuck;
            Vector3 item = p;
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                if (visual == null) break;
                float u = t;
                Vector3 hold;      // the middle of the closed hand
                if (u < reach)
                {
                    float k = Smooth(u / reach);
                    hold = Vector3.Lerp(start, p, k) + Vector3.up * (0.05f * Mathf.Sin(k * Mathf.PI));   // a slight arc, the hand rises then settles on the item
                }
                else if (u < reach + close) { hold = p; if (hand.Rig != null) hand.Rig.SetPose("grip_torch"); }
                else if (u < reach + close + lift) hold = Vector3.Lerp(p, lifted, Smooth((u - reach - close) / lift));
                else if (u < reach + close + lift + pull) hold = Vector3.Lerp(lifted, pulled, Smooth((u - reach - close - lift) / pull));
                else hold = Vector3.Lerp(pulled, pocket, Smooth((u - reach - close - lift - pull) / tuck));
                Vector3 fingers = u < reach
                    ? Vector3.Slerp(restFingers, reachDir, Smooth(u / reach))
                    : Vector3.Slerp(reachDir, new Vector3(-0.3f, 0.35f, 0.88f).normalized, Smooth((u - reach - close) / (lift + pull)));
                Place(hand, hold - fingers * Palm, fingers, Vector3.up);
                if (u >= reach + close)
                {
                    float shrink = u > total - tuck ? Mathf.Lerp(1f, 0.5f, Smooth((u - (total - tuck)) / tuck)) : 1f;
                    visual.transform.localScale = startScale * shrink;
                    visual.transform.position = ct.TransformPoint(hold) + offset * shrink;
                }
                yield return null;
            }
            if (visual != null) visual.transform.localScale = startScale;
            Show(hand, false);
            yield return Rise(0.3f);
            Unlock();
            _busy = false;
            done?.Invoke();
        }

        // ------------------------------------------------------------------ hinge pin: screwdriver on the pin, hammer taps it out

        /// <summary>Plays the pin job at <paramref name="pin"/>; <paramref name="hitSound"/> is played at each tap. <paramref name="done"/> runs at the end. False if it can not play (then do the job at once).</summary>
        public bool KnockPin(Transform pin, AudioClip hitSound, Action done)
        {
            if (_busy || pin == null || !EnsureHands()) return false;
            StartCoroutine(KnockRoutine(pin, hitSound, done));
            return true;
        }

        private static GameObject Tool(string name, params (PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color colour)[] parts)
        {
            var root = new GameObject(name);
            foreach (var p in parts)
            {
                var g = GameObject.CreatePrimitive(p.type);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = p.pos; g.transform.localScale = p.scale; g.transform.localRotation = Quaternion.Euler(p.euler);
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = SurvivalUi.Mat(p.colour, false);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            return root;
        }

        private IEnumerator KnockRoutine(Transform pin, AudioClip hitSound, Action done)
        {
            _busy = true;
            Lock();
            yield return Dip(pin.position, 0.35f);
            Transform ct = _cam.transform;
            Show(_left, true); Show(_right, true);
            _left.Rig?.SetPose("grip_torch", true); _right.Rig?.SetPose("grip_torch", true);

            // Tools: local z = along the tool. Screwdriver: tip at z=0, handle end at z=0.2. Hammer: handle along y (grip at the bottom), head on top, face towards +z.
            var driver = Tool("Screwdriver",
                (PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.05f), new Vector3(0.006f, 0.05f, 0.006f), new Vector3(90f, 0f, 0f), new Color(0.7f, 0.7f, 0.72f)),
                (PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.155f), new Vector3(0.03f, 0.045f, 0.03f), new Vector3(90f, 0f, 0f), new Color(0.75f, 0.12f, 0.08f)));
            var hammer = Tool("Hammer",
                (PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0f), new Vector3(0.026f, 0.13f, 0.026f), Vector3.zero, new Color(0.42f, 0.28f, 0.15f)),
                (PrimitiveType.Cube, new Vector3(0f, 0.27f, 0f), new Vector3(0.035f, 0.035f, 0.11f), Vector3.zero, new Color(0.35f, 0.36f, 0.38f)));
            driver.transform.SetParent(ct, false); hammer.transform.SetParent(ct, false);

            Vector3 pinW = pin.position;
            var rs = pin.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) pinW = CentreOf(pin.gameObject);
            Vector3 pinStart = pin.position;
            Vector3 P = ct.InverseTransformPoint(pinW);
            if (P.z < 0.35f) P.z = 0.35f;

            // The screwdriver stands on the pin pointing up and away from the player; its butt end is where the hammer lands.
            Vector3 axis = new Vector3(0.12f, 0.55f, 0.83f).normalized;            // tip -> handle end points back towards the player: handle = P - axis*0.2
            Vector3 butt = P - axis * 0.2f;
            Quaternion driverRot = Quaternion.LookRotation(-axis, Vector3.up);    // local +z (tip to handle end) points back to the player
            Vector3 down = new Vector3(0f, -0.35f, -0.1f);                         // where the tools wait below the view

            const float rise = 0.55f, cycle = 0.55f; const int hits = 3;
            const float settle = 0.35f, drop = 0.5f;
            float total = rise + cycle * hits + settle + drop;
            AudioManager sfx = Services.Get<AudioManager>();
            int fired = 0;
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                float rise01 = Smooth(t / rise) * (t < total - drop ? 1f : 1f - Smooth((t - (total - drop)) / drop));
                Vector3 lower = down * (1f - rise01);

                // screwdriver
                driver.transform.localRotation = driverRot;
                driver.transform.localPosition = P + lower;

                // hammer swing along the axis: 0 at contact, 0.2 pulled back
                float swing = 0f;
                float ht = t - rise;
                if (ht >= 0f && ht < cycle * hits)
                {
                    float u = (ht % cycle) / cycle;
                    swing = u < 0.6f ? Smooth(u / 0.6f) * 0.2f : (u < 0.75f ? Mathf.Lerp(0.2f, 0f, (u - 0.6f) / 0.15f) : 0f);
                    int index = Mathf.FloorToInt(ht / cycle);
                    if (u >= 0.75f && fired <= index)
                    {
                        fired = index + 1;
                        if (hitSound != null && sfx != null) sfx.PlayAt(hitSound, pinW, 0.9f, UnityEngine.Random.Range(0.92f, 1.08f));
                        pin.position = pinStart + Vector3.up * (0.012f * fired);       // the pin creeps out a little with each blow
                    }
                }
                // The blow travels along +axis (from the player's side towards the pin). The hammer's local z is the blow direction, y the handle.
                Vector3 hammerY = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                Vector3 face = butt + lower;                                          // contact point: the screwdriver's butt end
                Vector3 headCentre = face - axis * (0.055f + swing);
                hammer.transform.localRotation = Quaternion.LookRotation(axis, hammerY);
                hammer.transform.localPosition = headCentre - hammerY * 0.27f;

                // hands: left round the screwdriver handle, right round the hammer grip
                Vector3 gripL = P + lower - axis * 0.155f;
                Place(_left, gripL + new Vector3(-0.085f, -0.01f, 0f), new Vector3(0.9f, 0.2f, 0.15f), new Vector3(0f, 0.2f, -1f));
                Vector3 gripR = hammer.transform.localPosition + hammerY * 0.1f;
                Place(_right, gripR + new Vector3(0.085f, -0.01f, 0f), new Vector3(-0.9f, 0.2f, 0.15f), new Vector3(0f, 0.2f, -1f));
                yield return null;
            }
            pin.position = pinStart;
            Destroy(driver); Destroy(hammer);
            Show(_left, false); Show(_right, false);
            yield return Rise(0.35f);
            Unlock();
            _busy = false;
            done?.Invoke();
        }
    }
}
