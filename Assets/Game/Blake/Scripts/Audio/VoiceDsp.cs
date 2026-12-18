using System;
using UnityEngine;

namespace TheWayOut.Blake.Audio
{
    /// <summary>
    /// Voice processing on the voice AudioSources made by <see cref="VoiceMix"/>: makeup gain with a soft limiter,
    /// optional broadcast-style compression, and optional hum and static that sit under the speech while it plays.
    /// </summary>
    public class VoiceDsp : MonoBehaviour
    {
        [NonSerialized] public volatile float gain = 1f;
        [NonSerialized] public volatile float compression;
        [NonSerialized] public volatile float hum;
        [NonSerialized] public volatile float noise;

        private int _sampleRate = 48000;
        private double _humPhase;
        private float _presence;
        private readonly System.Random _random = new System.Random();

        private void Awake() => _sampleRate = AudioSettings.outputSampleRate;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float g = gain, comp = compression, h = hum, n = noise;
            float drive = 1f + comp;
            float norm = comp > 0f ? (float)Math.Tanh(drive) : 1f; // no compression: unity gain for quiet parts

            // Hum/static fade in while there is signal, like a TV that is on, and fade out after.
            float peak = 0f;
            for (int i = 0; i < data.Length; i++) peak = Math.Max(peak, Math.Abs(data[i]));
            float presenceTarget = peak > 0.002f ? 1f : 0f;
            double humStep = 2.0 * Math.PI * 50.0 / _sampleRate;

            for (int i = 0; i < data.Length; i += channels)
            {
                _presence += (presenceTarget - _presence) * 0.0002f;
                float bed = 0f;
                if (h > 0f) bed += (float)(Math.Sin(_humPhase) + 0.35 * Math.Sin(3.0 * _humPhase)) * h;
                if (n > 0f) bed += ((float)_random.NextDouble() * 2f - 1f) * n;
                bed *= _presence;
                _humPhase += humStep;
                if (_humPhase > 2.0 * Math.PI) _humPhase -= 2.0 * Math.PI;

                for (int c = 0; c < channels; c++)
                {
                    float x = data[i + c] * g;
                    x = (float)Math.Tanh(x * drive) / norm; // soft limit; more drive = more compression
                    data[i + c] = x + bed;
                }
            }
        }
    }
}
