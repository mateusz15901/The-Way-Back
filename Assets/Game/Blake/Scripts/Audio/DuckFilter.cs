using UnityEngine;

namespace TheWayOut.Blake.Audio
{
    /// <summary>
    /// Added at runtime by <see cref="VoiceMix"/> to every non-voice AudioSource. Scales that source's output by the
    /// shared duck level, smoothly, without touching AudioSource.volume (so fades written by other code keep working).
    /// </summary>
    public class DuckFilter : MonoBehaviour
    {
        private static volatile float _target = 1f;
        private static volatile float _attack = 0.0005f;
        private static volatile float _release = 0.00005f;

        /// <summary>True while this source must not be ducked (it is playing a voice clip, or is an exempt one-shot).</summary>
        [System.NonSerialized] public volatile bool bypass;

        private float _current = 1f;

        public static void SetTarget(float level, float attackSeconds, float releaseSeconds, int sampleRate)
        {
            _target = Mathf.Clamp01(level);
            _attack = 1f - Mathf.Exp(-1f / (Mathf.Max(0.01f, attackSeconds) * sampleRate));
            _release = 1f - Mathf.Exp(-1f / (Mathf.Max(0.01f, releaseSeconds) * sampleRate));
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float target = bypass ? 1f : _target;
            float attack = _attack, release = _release;
            float current = _current;
            for (int i = 0; i < data.Length; i += channels)
            {
                current += (target - current) * (target < current ? attack : release);
                for (int c = 0; c < channels; c++) data[i + c] *= current;
            }
            _current = current;
        }
    }
}
