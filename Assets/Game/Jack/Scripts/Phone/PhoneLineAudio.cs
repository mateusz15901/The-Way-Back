using UnityEngine;

namespace TheWayOut.Jack.Phone
{
    /// <summary>
    /// What the caller hears in a landline handset: UK dial tone, keypad tones, UK ringback and the clunk of the
    /// handset being lifted or put down. Every sound is made at runtime, so no audio assets are needed.
    /// Put it on the phone with a 2D AudioSource (the sound is "in Jack's ear", not in the room).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class PhoneLineAudio : MonoBehaviour
    {
        private const int Rate = 22050;

        [SerializeField, Range(0f, 1f)] private float volume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float clunkVolume = 0.8f;

        private AudioSource _source;
        private AudioClip _digits;
        private static AudioClip _dialTone, _ringback, _clunk;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
        }

        private void OnDestroy()
        {
            if (_digits != null) Destroy(_digits);
        }

        /// <summary>Continuous UK dial tone (350 + 450 Hz) until <see cref="Silence"/>.</summary>
        public void DialTone() => PlayLoop(_dialTone != null ? _dialTone : (_dialTone = MakeDialTone()));

        /// <summary>UK ringback: two short rings, then two seconds of quiet, repeating until <see cref="Silence"/>.</summary>
        public void Ringback() => PlayLoop(_ringback != null ? _ringback : (_ringback = MakeRingback()));

        /// <summary>Plays the keypad tones for <paramref name="number"/>. A space adds a longer pause between groups.</summary>
        /// <param name="spacing">Seconds between key presses. Small for someone who knows the number, larger for someone recalling it.</param>
        /// <returns>How long the dialling takes, in seconds.</returns>
        public float Dial(string number, float spacing)
        {
            if (_digits != null) Destroy(_digits);
            _digits = MakeDigits(number, spacing);
            _source.loop = false;
            _source.clip = _digits;
            _source.volume = volume;
            _source.Play();
            return _digits.length;
        }

        public void Silence() => _source.Stop();

        /// <summary>The handset leaving or landing on its cradle.</summary>
        public void Clunk() => _source.PlayOneShot(_clunk != null ? _clunk : (_clunk = MakeClunk()), clunkVolume);

        private void PlayLoop(AudioClip clip)
        {
            _source.clip = clip;
            _source.loop = true;
            _source.volume = volume;
            _source.Play();
        }

        // ------------------------------------------------------------------ synthesis

        private static AudioClip MakeDialTone()
        {
            // One second loops cleanly: both frequencies complete whole cycles.
            var data = new float[Rate];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 350f * t) + Mathf.Sin(2f * Mathf.PI * 450f * t)) * 0.22f;
            }
            return Clip("Dial Tone", data);
        }

        private static AudioClip MakeRingback()
        {
            // 0.4 s on, 0.2 off, 0.4 on, 2.0 off.
            var data = new float[Rate * 3];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float gate = Gate(t, 0f, 0.4f) + Gate(t, 0.6f, 1.0f);
                if (gate <= 0f) continue;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 400f * t) + Mathf.Sin(2f * Mathf.PI * 450f * t)) * 0.2f * gate;
            }
            return Clip("Ringback", data);
        }

        private static AudioClip MakeDigits(string number, float spacing)
        {
            const float toneLength = 0.12f;
            var random = new System.Random(number.GetHashCode());
            var samples = new System.Collections.Generic.List<float>();

            foreach (char c in number)
            {
                if (c == ' ')
                {
                    AddSilence(samples, spacing * 2f);
                    continue;
                }
                if (!Keypad(c, out float low, out float high)) continue;

                int count = Mathf.RoundToInt(toneLength * Rate);
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)Rate;
                    float gate = Gate(t, 0f, toneLength);
                    samples.Add((Mathf.Sin(2f * Mathf.PI * low * t) + Mathf.Sin(2f * Mathf.PI * high * t)) * 0.22f * gate);
                }
                // People don't press keys at an even rate.
                AddSilence(samples, spacing * (0.7f + 0.6f * (float)random.NextDouble()));
            }
            if (samples.Count == 0) AddSilence(samples, 0.1f);
            return Clip("Keypad", samples.ToArray());
        }

        private static AudioClip MakeClunk()
        {
            var data = new float[Mathf.RoundToInt(0.2f * Rate)];
            var random = new System.Random(3);
            float noise = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                noise = Mathf.Lerp(noise, (float)random.NextDouble() * 2f - 1f, 0.35f); // softened, plasticky
                float thump = Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-t * 28f);
                data[i] = (noise * Mathf.Exp(-t * 45f) * 0.8f + thump * 0.6f) * 0.7f;
            }
            return Clip("Handset Clunk", data);
        }

        /// <summary>1 inside [start, end) with 5 ms ramps at both edges, 0 outside.</summary>
        private static float Gate(float t, float start, float end)
        {
            const float ramp = 0.005f;
            if (t < start || t >= end) return 0f;
            return Mathf.Min(1f, (t - start) / ramp, (end - t) / ramp);
        }

        private static void AddSilence(System.Collections.Generic.List<float> samples, float seconds)
        {
            int count = Mathf.RoundToInt(Mathf.Max(0f, seconds) * Rate);
            for (int i = 0; i < count; i++) samples.Add(0f);
        }

        private static bool Keypad(char c, out float low, out float high)
        {
            const string keys = "123456789*0#";
            int index = keys.IndexOf(c);
            low = high = 0f;
            if (index < 0) return false;
            low = new[] { 697f, 770f, 852f, 941f }[index / 3];
            high = new[] { 1209f, 1336f, 1477f }[index % 3];
            return true;
        }

        private static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
