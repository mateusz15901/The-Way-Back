using UnityEngine;
using TheWayBack.Player;
using TheWayOut.Jack.Barks;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Jack after the shot in the leg (the wound is already dressed). Gives him a limp (slower, dip and sway with each step),
    /// strained breathing and grunts of pain (synthesised at runtime), a duller, rougher voice for his spoken reactions, and
    /// a body the player sees when looking down (animated by <see cref="JackBodyAnimator"/>). Created by <see cref="ChapterEscape"/>; <see cref="SetFree"/> is
    /// called when he is out of the chair.
    /// </summary>
    public class WoundedJack : MonoBehaviour
    {
        /// <summary>The active instance, if Jack has been shot.</summary>
        public static WoundedJack Instance { get; private set; }

        private const float LimpSpeedScale = 0.5f;
        private const float CrouchBodyBack = 0.5f;   // crouched, the camera is far below standing eye height: the body stands further back so its chest is not in the picture
        private float _crouchBlend;
        private float _headDrop = 0.12f;      // how far the head bone is below the camera when standing still (measured at idle)
        private bool _dropMeasured;
        private const float BodyBack = 0.28f;   // fallback when the head bone is not found
        private const float HeadBack = 0.14f;   // the head bone sits this far behind the camera   // body stands a little behind the camera so the chest never touches the lens
        private FirstPersonController _fpc;
        private Camera _cam;
        private bool _wounded, _free, _bodyOn;
        private AudioSource _src;
        private AudioClip[] _breaths, _grunts;
        private float _nextBreath = float.MaxValue, _phase, _walkAmount, _restY;
        private bool _haveRest, _lastStepBad;
        private GameObject _bodyPrefab;
        private Material[] _bodyMats;
        private JackBodyAnimator _anim;      // Mixamo walk / run / sneak / injured clips; null = the code-driven legs below
        private Transform _legs, _thighL, _thighR, _calfL, _calfR;
        private Quaternion _thighLRest, _thighRRest, _calfLRest, _calfRRest;

        /// <summary>
        /// Creates (once) the player's body and the wounded state. The body is Jack's own character model, drawn in first
        /// person: looking down shows chest, belly, legs and shoes (neck and head are hidden). It walks with the player.
        /// </summary>
        public static WoundedJack Ensure(FirstPersonController fpc, GameObject bodyPrefab = null, Material[] bodyMaterials = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Wounded Jack");
            Instance = go.AddComponent<WoundedJack>();
            Instance.Init(fpc, bodyPrefab, bodyMaterials);
            return Instance;
        }

        private void Init(FirstPersonController fpc, GameObject bodyPrefab, Material[] bodyMaterials)
        {
            _fpc = fpc;
            _bodyPrefab = bodyPrefab; _bodyMats = bodyMaterials;
            _cam = Camera.main;
            _src = gameObject.AddComponent<AudioSource>(); _src.spatialBlend = 0f; _src.playOnAwake = false;
            _breaths = new[] { Breath(1.5f, 0.55f, 11), Breath(1.2f, 0.7f, 12), Breath(1.8f, 0.45f, 13), Hiss(0.9f, 14) };
            _grunts = new[] { Grunt(0.45f, 130f, 21), Grunt(0.35f, 115f, 22), Grunt(0.6f, 105f, 23) };
            if (_bodyPrefab != null) BuildLegs();
        }

        private Transform _seat;
        private Vector3 _seatLocal;

        /// <summary>
        /// Seats the body on <paramref name="chair"/> (sitting idle, arms behind his back). <paramref name="rootLocal"/> is where the body's root
        /// (the pelvis projected on the floor) is in the chair's space; the body then follows the chair, also when it tips over.
        /// </summary>
        public void Sit(Transform chair, Vector3 rootLocal)
        {
            _seat = chair; _seatLocal = rootLocal;
            ShowBody(_anim != null);      // the code-driven fallback has no sitting pose: no body rather than a standing one in the chair
            _anim?.SetSeated(true);
        }

        /// <summary>Back to standing (breathing idle and walking).</summary>
        public void Stand()
        {
            _seat = null;
            _anim?.SetSeated(false);
            if (_legs != null) ShowBody(true);
        }

        /// <summary>Shows or hides the body (hidden while he is tied to the chair).</summary>
        public void ShowBody(bool on)
        {
            _bodyOn = on;
            if (_legs != null) _legs.gameObject.SetActive(on);
        }

        /// <summary>The leg is hit: pain breathing, a rougher voice, and from now on a limp (once he is free).</summary>
        public void Wound()
        {
            if (_wounded) return;
            _wounded = true;
            _nextBreath = Time.time + 1.5f;
            RoughVoice();
        }

        /// <summary>He is out of the chair: the body is back and the limp starts.</summary>
        public void SetFree()
        {
            _free = true;
            Stand();
            if (_fpc != null) _fpc.SpeedScale = LimpSpeedScale;
            ShowBody(true);
        }

        /// <summary>A grunt of effort/pain, for example while struggling against the rope.</summary>
        public void Strain(float volume = 0.7f)
        {
            if (_grunts == null) return;
            Play(_grunts[Random.Range(0, _grunts.Length)], volume, Random.Range(0.92f, 1.05f));
        }

        private void OnDestroy()
        {
            if (_legs != null) Destroy(_legs.gameObject);
            if (Instance == this) Instance = null;
            if (_fpc != null) _fpc.SpeedScale = 1f;
        }

        private void Play(AudioClip c, float vol, float pitch)
        {
            if (c == null || _src == null) return;
            _src.pitch = pitch;
            _src.PlayOneShot(c, vol * TheWayBack.Settings.GameSettings.VoiceVolume);
        }

        /// <summary>His spoken reactions get a lower, duller, strained voice.</summary>
        private void RoughVoice()
        {
            var bark = FindFirstObjectByType<JackBarkPlayer>();
            if (bark == null) return;
            foreach (var a in bark.GetComponentsInChildren<AudioSource>(true)) a.pitch = 0.88f;
            foreach (var f in bark.GetComponentsInChildren<AudioLowPassFilter>(true)) f.cutoffFrequency = 4500f;
        }

        private bool Limping => _wounded && _free;

        private void Update()
        {
            if (_src == null || _fpc == null) return;
            float speed = _fpc.HorizontalVelocity.magnitude;
            _walkAmount = Mathf.MoveTowards(_walkAmount, Mathf.Clamp01(speed / (Limping ? 1.0f : 1.9f)), Time.deltaTime * 4f);

            float before = _phase;
            if (speed > 0.1f) _phase += Time.deltaTime * speed * 4.0f;   // one full cycle = two steps
            if (!_wounded) return;

            if (Time.time >= _nextBreath)
            {
                bool moving = _free && speed > 0.3f;
                Play(_breaths[Random.Range(0, _breaths.Length)], moving ? 0.6f : 0.4f, Random.Range(0.92f, 1.04f));
                _nextBreath = Time.time + (moving ? Random.Range(1.5f, 2.6f) : Random.Range(3.2f, 5.5f));
            }
            // Every step on the bad leg: sometimes a grunt.
            if (_free && speed > 0.3f && Mathf.Floor(_phase / Mathf.PI) > Mathf.Floor(before / Mathf.PI))
            {
                _lastStepBad = !_lastStepBad;
                if (_lastStepBad && Random.value < 0.5f) Strain(0.5f);
            }
        }

        private void LateUpdate()
        {
            if (_fpc == null) return;
            if (_legs != null && _bodyOn && _seat != null)
            {
                _legs.rotation = _seat.rotation;
                _legs.position = _seat.TransformPoint(_seatLocal);
            }
            else if (_legs != null && _bodyOn)
            {
                _legs.rotation = Quaternion.Euler(0f, _fpc.transform.eulerAngles.y, 0f);
                _crouchBlend = Mathf.MoveTowards(_crouchBlend, _fpc.IsCrouching ? 1f : 0f, 4f * Time.deltaTime);
                float back = Mathf.Lerp(BodyBack, CrouchBodyBack, _crouchBlend);
                _legs.position = _fpc.transform.position - _fpc.transform.forward * back;
                // Line the body up by its head: the head bone sits a little behind the camera (more when crouched), whatever the clip does with the
                // torso, so the camera is on the head and the chest never fills the view.
                var head = _anim != null ? _anim.Head : null;
                if (head != null && _cam != null)
                {
                    Vector3 off = head.position - _cam.transform.position; off.y = 0f;
                    Vector3 want = -_fpc.transform.forward * Mathf.Lerp(HeadBack, CrouchBodyBack * 0.8f, _crouchBlend);
                    _legs.position -= off - want;
                    // Height: the same head-to-camera distance in idle and while walking. The walk clips crouch the hips, so without this the whole
                    // body (and the neck stump) sank towards the camera as soon as he moved. Not while crouched: there the camera is far lower.
                    float stand = 1f - _crouchBlend;
                    if (stand > 0.01f)
                    {
                        float drop = _cam.transform.position.y - head.position.y;
                        if (!_dropMeasured && !_fpc.IsCrouching && _walkAmount < 0.02f && _anim.IsIdle) { _headDrop = drop; _dropMeasured = true; }
                        _legs.position += Vector3.up * ((drop - _headDrop) * stand);
                    }
                }
                if (_anim == null) AnimateLegs();
            }
            if (!Limping || _cam == null) return;
            var t = _cam.transform;
            if (TheWayOut.Jack.Survival.FirstPersonArms.CameraFrozen)   // the book is open: the camera does not move at all
            {
                if (_haveRest) { var fp = t.localPosition; fp.y = _restY; t.localPosition = fp; }
                t.localRotation = Quaternion.identity;
                return;
            }
            if (!_haveRest) { _restY = t.localPosition.y; _haveRest = true; }
            // Limp: weight drops onto the good leg, the head dips and rolls towards the bad side with each double step.
            float s = Mathf.Sin(_phase);
            float dip = (s > 0f ? s * 0.03f : s * 0.01f) * _walkAmount;
            float roll = s * 0.9f * _walkAmount;
            var lp = t.localPosition; lp.y = _restY - Mathf.Abs(dip); t.localPosition = lp;
            t.localRotation = Quaternion.Euler(0f, 0f, roll);
        }

        // ------------------------------------------------------------------ code-driven legs (fallback when the animation clips are missing)

        private const float StanceForward = -30f;   // thighs a little forward so the shoes appear ahead of the camera when looking down

        private void AnimateLegs()
        {
            float w = _walkAmount;
            float sL = Mathf.Sin(_phase), sR = Mathf.Sin(_phase + Mathf.PI);   // legs in opposite phase
            bool limp = Limping;
            // Left leg is the wounded one: short, stiff steps and a knee that stays bent.
            float ampL = (limp ? 11f : 28f) * w, ampR = 28f * w;
            float thighL = StanceForward + sL * ampL;
            float thighR = StanceForward + sR * ampR;
            // Knee bends while the leg swings forward (negative swing = forward): lifts the foot.
            float kneeL = 6f + Mathf.Max(0f, -sL) * (limp ? 18f : 42f) * w + (limp ? 20f : 0f);
            float kneeR = 6f + Mathf.Max(0f, -sR) * 42f * w;
            Pose(_thighL, _thighLRest, thighL, _calfL, _calfLRest, kneeL);
            Pose(_thighR, _thighRRest, thighR, _calfR, _calfRRest, kneeR);
        }

        private void Pose(Transform thigh, Quaternion thighRest, float thighDeg, Transform calf, Quaternion calfRest, float kneeDeg)
        {
            if (thigh == null) return;
            thigh.localRotation = thighRest;
            thigh.rotation = Quaternion.AngleAxis(thighDeg, _legs.right) * thigh.rotation;   // positive = foot goes back
            if (calf == null) return;
            calf.localRotation = calfRest;
            calf.rotation = Quaternion.AngleAxis(kneeDeg, _legs.right) * calf.rotation;       // positive = knee bends, foot back
        }

        // ------------------------------------------------------------------ Jack's own body, from his character model

        private void BuildLegs()
        {
            var go = Instantiate(_bodyPrefab);
            go.name = "Jack Body (first person)";
            _legs = go.transform;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                var m = MirrorBody.PickMaterial(r.name.ToLowerInvariant(), _bodyMats);
                if (m == null) continue;
                int n = r is SkinnedMeshRenderer s2 && s2.sharedMesh != null ? s2.sharedMesh.subMeshCount : 1;
                var arr = new Material[Mathf.Max(1, n)];
                for (int i = 0; i < arr.Length; i++) arr[i] = m;
                r.sharedMaterials = arr;
            }
            // The whole body stays (chest, belly, legs, feet, so looking down never shows a hole); only the neck and head are
            // scaled to nothing so the camera never ends up inside the head.
            Transform neck = null, head = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (neck == null && n.StartsWith("neck")) neck = t;
                else if (head == null && n == "head") head = t;
                else if (n == "thigh_l") _thighL = t;
                else if (n == "thigh_r") _thighR = t;
                else if (n == "calf_l" || n == "lowerleg_l" || n == "shin_l") _calfL = t;
                else if (n == "calf_r" || n == "lowerleg_r" || n == "shin_r") _calfR = t;
            }
            var cut = neck != null ? neck : head;
            if (cut != null) cut.localScale = Vector3.zero;
            else Debug.LogWarning("[WoundedJack] no neck/head bone found in the body model; the head will show.");
            if (_thighL == null || _thighR == null) Debug.LogWarning("[WoundedJack] thigh bones not found; legs will not animate.");
            if (_thighL != null) _thighLRest = _thighL.localRotation;
            if (_thighR != null) _thighRRest = _thighR.localRotation;
            if (_calfL != null) _calfLRest = _calfL.localRotation;
            if (_calfR != null) _calfRRest = _calfR.localRotation;
            float eye = _fpc.StandingHeight - 0.12f;
            go.transform.localScale = Vector3.one * Mathf.Clamp(eye / 1.64f, 0.6f, 1.15f);
            _anim = JackBodyAnimator.Attach(go, _fpc, () => Limping, cut);
            _bodyOn = true;
        }

        // ------------------------------------------------------------------ synthesised pain sounds

        private const int Rate = 22050;

        /// <summary>A laboured breath: in through the nose then out, rough and uneven.</summary>
        private static AudioClip Breath(float seconds, float roughness, int seed)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                // in (first 45%) then out (rest): bell-shaped envelopes
                float env = t < 0.45f ? Mathf.Sin(t / 0.45f * Mathf.PI) * 0.7f : Mathf.Sin((t - 0.45f) / 0.55f * Mathf.PI) * 1f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.35f;           // roll off the highs
                lp2 += (lp - lp2) * 0.5f;
                float tremor = 1f + roughness * 0.5f * Mathf.Sin(i / (float)Rate * 2f * Mathf.PI * 22f);
                d[i] = lp2 * env * tremor * 0.9f;
            }
            return Make("jack_breath", d);
        }

        /// <summary>A sharp breath in through the teeth.</summary>
        private static AudioClip Hiss(float seconds, int seed)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            float prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float env = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI), 0.7f) * (1f - t * 0.5f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = noise - prev; prev = noise;   // high-pass: "ssss"
                d[i] = hp * env * 0.35f;
            }
            return Make("jack_hiss", d);
        }

        /// <summary>A short low voiced grunt, pitch falling, with some breath in it.</summary>
        private static AudioClip Grunt(float seconds, float freq, int seed)
        {
            int n = (int)(seconds * Rate);
            var d = new float[n];
            var rng = new System.Random(seed);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = freq * (1.15f - 0.35f * t);
                phase += f / Rate;
                float saw = (phase % 1f) * 2f - 1f;
                lp += (saw - lp) * 0.12f;                   // dull buzzing "hnnh"
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f;
                float env = Mathf.Min(1f, t * 14f) * Mathf.Pow(1f - t, 1.4f);
                d[i] = (lp * 1.6f + noise * 0.3f) * env * 0.6f;
            }
            return Make("jack_grunt", d);
        }

        private static AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
