using UnityEngine;

namespace TheWayOut.Blake.Acting
{
    /// <summary>Tiny synthesised one-shots for the acting layers (a finger tap on skin, a laptop key), played at a point in the world.</summary>
    public static class ActingFoley
    {
        private static AudioClip _tap;
        private static AudioClip _key;

        public static AudioClip Tap => _tap != null ? _tap : _tap = Make("Acting_FingerTap", 0.11f, 95f, 38f, 0.55f, 0.35f);
        public static AudioClip Key => _key != null ? _key : _key = Make("Acting_LaptopKey", 0.045f, 2600f, 90f, 0.2f, 0.9f);

        public static void Play(AudioClip clip, Vector3 position, float volume, float pitchJitter = 0.1f)
        {
            if (clip == null) return;
            var go = new GameObject("Foley One-shot");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.minDistance = 0.3f;
            source.maxDistance = 6f;
            source.volume = volume;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.5f, source.pitch) + 0.2f);
        }

        /// <summary>A short burst: a falling-pitch thump plus a little noise, with a fast exponential decay.</summary>
        private static AudioClip Make(string name, float seconds, float startHz, float endHz, float noise, float sharpness)
        {
            int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f;
            float lowpass = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float hz = Mathf.Lerp(startHz, endHz, Mathf.Sqrt(t));
                phase += hz / rate * Mathf.PI * 2f;
                float env = Mathf.Exp(-t * (4f + 9f * sharpness)) * Mathf.Min(1f, i / 60f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lowpass += (white - lowpass) * Mathf.Lerp(0.12f, 0.6f, sharpness);
                data[i] = (Mathf.Sin(phase) * (1f - noise) + lowpass * noise) * env * 0.8f;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
