using UnityEngine;
using TheWayBack.Player;
using TheWayOut.Jack.Barks;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Jack after the shot in the leg (the wound is already dressed). Gives him a limp (slower, dip and sway with each step),
    /// strained breathing and grunts of pain (synthesised at runtime), a duller, rougher voice for his spoken reactions, and
    /// a pair of legs the player sees when looking down. Created by <see cref="ChapterEscape"/>; <see cref="SetFree"/> is
    /// called when he is out of the chair.
    /// </summary>
    public class WoundedJack : MonoBehaviour
    {
        /// <summary>The active instance, if Jack has been shot.</summary>
        public static WoundedJack Instance { get; private set; }

        private const float LimpSpeedScale = 0.5f;
        private FirstPersonController _fpc;
        private Camera _cam;
        private bool _free;
        private AudioSource _src;
        private AudioClip[] _breaths, _grunts;
        private float _nextBreath, _phase, _walkAmount, _restY;
        private bool _haveRest, _lastStepBad;
        private Transform _legs, _legL, _legR;

        /// <summary>Creates (once) and returns the wounded state for this player.</summary>
        public static WoundedJack Ensure(FirstPersonController fpc)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Wounded Jack");
            Instance = go.AddComponent<WoundedJack>();
            Instance.Init(fpc);
            return Instance;
        }

        private void Init(FirstPersonController fpc)
        {
            _fpc = fpc;
            _cam = Camera.main;
            _src = gameObject.AddComponent<AudioSource>(); _src.spatialBlend = 0f; _src.playOnAwake = false;
            _breaths = new[] { Breath(1.5f, 0.55f, 11), Breath(1.2f, 0.7f, 12), Breath(1.8f, 0.45f, 13), Hiss(0.9f, 14) };
            _grunts = new[] { Grunt(0.45f, 130f, 21), Grunt(0.35f, 115f, 22), Grunt(0.6f, 105f, 23) };
            _nextBreath = Time.time + 1.5f;
            RoughVoice();
        }

        /// <summary>He is out of the chair: legs appear, the limp starts.</summary>
        public void SetFree()
        {
            _free = true;
            if (_fpc != null) _fpc.SpeedScale = LimpSpeedScale;
            if (_legs == null && _fpc != null) BuildLegs();
        }

        /// <summary>A grunt of effort/pain, for example while struggling against the rope.</summary>
        public void Strain(float volume = 0.7f)
        {
            if (_grunts == null) return;
            Play(_grunts[Random.Range(0, _grunts.Length)], volume, Random.Range(0.92f, 1.05f));
        }

        private void OnDestroy()
        {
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

        private void Update()
        {
            if (_src == null) return;
            float speed = _fpc != null ? _fpc.HorizontalVelocity.magnitude : 0f;
            _walkAmount = Mathf.MoveTowards(_walkAmount, Mathf.Clamp01(speed / 1.0f), Time.deltaTime * 4f);

            if (Time.time >= _nextBreath)
            {
                bool moving = _free && speed > 0.3f;
                Play(_breaths[Random.Range(0, _breaths.Length)], moving ? 0.6f : 0.4f, Random.Range(0.92f, 1.04f));
                _nextBreath = Time.time + (moving ? Random.Range(1.5f, 2.6f) : Random.Range(3.2f, 5.5f));
            }

            if (_free && speed > 0.3f)
            {
                float before = _phase;
                _phase += Time.deltaTime * speed * 2.6f;
                // Every step on the bad leg: a hiss or a grunt.
                if (Mathf.Floor(_phase / Mathf.PI) > Mathf.Floor(before / Mathf.PI))
                {
                    _lastStepBad = !_lastStepBad;
                    if (_lastStepBad && Random.value < 0.5f) Strain(0.5f);
                }
            }
        }

        private void LateUpdate()
        {
            if (!_free || _cam == null) return;
            var t = _cam.transform;
            if (!_haveRest) { _restY = t.localPosition.y; _haveRest = true; }
            // Limp: weight drops onto the good leg, the head dips and rolls towards the bad side with each double step.
            float s = Mathf.Sin(_phase);
            float dip = (s > 0f ? s * 0.07f : s * 0.02f) * _walkAmount;
            float roll = s * 2.2f * _walkAmount;
            var lp = t.localPosition; lp.y = _restY - Mathf.Abs(dip); t.localPosition = lp;
            t.localRotation = Quaternion.Euler(0f, 0f, roll);

            if (_legL != null)
            {
                _legL.localRotation = Quaternion.Euler(Mathf.Sin(_phase) * 14f * _walkAmount, 0f, 0f);    // bad leg: short swing
                _legR.localRotation = Quaternion.Euler(-Mathf.Sin(_phase) * 30f * _walkAmount, 0f, 0f);
            }
        }

        // ------------------------------------------------------------------ the legs the player sees when looking down

        private void BuildLegs()
        {
            var jeans = Mat(new Color(0.12f, 0.15f, 0.22f));
            var shoe = Mat(new Color(0.09f, 0.07f, 0.06f));
            var dressing = Mat(new Color(0.8f, 0.78f, 0.72f));
            var stain = Mat(new Color(0.35f, 0.04f, 0.04f));
            _legs = new GameObject("Jack Legs").transform;
            _legs.SetParent(_fpc.transform, false);
            _legs.localPosition = new Vector3(0f, 0f, 0.1f);
            _legL = Leg("Leg L", -0.11f, jeans, shoe, dressing, stain, true);
            _legR = Leg("Leg R", 0.11f, jeans, shoe, dressing, stain, false);
            Part("Hips", _legs, PrimitiveType.Cube, new Vector3(0f, 0.93f, -0.02f), new Vector3(0.36f, 0.22f, 0.24f), jeans);
        }

        private Transform Leg(string name, float x, Material jeans, Material shoe, Material dressing, Material stain, bool hurt)
        {
            var hip = new GameObject(name).transform;      // pivots at the hip
            hip.SetParent(_legs, false);
            hip.localPosition = new Vector3(x, 0.9f, 0f);
            Part("Thigh", hip, PrimitiveType.Cylinder, new Vector3(0f, -0.2f, 0f), new Vector3(0.17f, 0.22f, 0.17f), jeans);
            Part("Shin", hip, PrimitiveType.Cylinder, new Vector3(0f, -0.62f, 0f), new Vector3(0.13f, 0.22f, 0.13f), jeans);
            Part("Shoe", hip, PrimitiveType.Cube, new Vector3(0f, -0.86f, 0.06f), new Vector3(0.12f, 0.08f, 0.3f), shoe);
            if (hurt)
            {
                Part("Dressing", hip, PrimitiveType.Cylinder, new Vector3(0f, -0.24f, 0f), new Vector3(0.185f, 0.09f, 0.185f), dressing);
                Part("Stain", hip, PrimitiveType.Cube, new Vector3(0.03f, -0.24f, 0.09f), new Vector3(0.05f, 0.06f, 0.012f), stain);
            }
            return hip;
        }

        private static void Part(string name, Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material Mat(Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            return m;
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
