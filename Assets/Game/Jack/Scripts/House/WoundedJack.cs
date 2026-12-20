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
        private const float BodyBack = 0.14f;   // body stands a little behind the camera so the chest never touches the lens
        private FirstPersonController _fpc;
        private Camera _cam;
        private bool _free;
        private AudioSource _src;
        private AudioClip[] _breaths, _grunts;
        private float _nextBreath, _phase, _walkAmount, _restY;
        private bool _haveRest, _lastStepBad;
        private GameObject _bodyPrefab;
        private Material[] _bodyMats;
        private Transform _legs, _legL, _legR;
        private Quaternion _legLRest, _legRRest;

        /// <summary>Creates (once) and returns the wounded state for this player.</summary>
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
            _nextBreath = Time.time + 1.5f;
            RoughVoice();
        }

        /// <summary>He is out of the chair: legs appear, the limp starts.</summary>
        public void SetFree()
        {
            _free = true;
            if (_fpc != null) _fpc.SpeedScale = LimpSpeedScale;
            if (_legs == null && _fpc != null && _bodyPrefab != null) BuildLegs();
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

            if (_legs != null)
            {
                Vector3 fwd = _fpc.transform.forward;
                _legs.rotation = Quaternion.Euler(0f, _fpc.transform.eulerAngles.y, 0f);
                _legs.position = _fpc.transform.position - fwd * BodyBack;
                // The bad leg swings short, the good one normally.
                Swing(_legL, _legLRest, Mathf.Sin(_phase) * 14f * _walkAmount);
                Swing(_legR, _legRRest, -Mathf.Sin(_phase) * 30f * _walkAmount);
            }
        }

        private void Swing(Transform bone, Quaternion rest, float degrees)
        {
            if (bone == null) return;
            bone.localRotation = rest;
            bone.rotation = Quaternion.AngleAxis(degrees, _legs.right) * bone.rotation;
        }

        // ------------------------------------------------------------------ Jack's own legs, from his character model

        private void BuildLegs()
        {
            var go = Instantiate(_bodyPrefab);
            go.name = "Jack Legs (model)";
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
                else if (n == "thigh_l") _legL = t;
                else if (n == "thigh_r") _legR = t;
            }
            var cut = neck != null ? neck : head;
            if (cut != null) cut.localScale = Vector3.zero;
            else Debug.LogWarning("[WoundedJack] no neck/head bone found in the body model; the head will show.");
            if (_legL != null) _legLRest = _legL.localRotation;
            if (_legR != null) _legRRest = _legR.localRotation;
            float standing = _fpc.StandingHeight - 0.12f;   // eye height
            go.transform.localScale = Vector3.one * Mathf.Clamp(standing / 1.64f, 0.6f, 1.15f);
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
