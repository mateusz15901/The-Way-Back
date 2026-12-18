using System.Collections;
using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// The house runs off a petrol generator behind it. <see cref="Fail"/> (once) plays it running out of fuel: the engine
    /// surges and misfires while the lights dip and flicker with it, then it stops and every light in the house goes out
    /// and stays out. Jack is left with his torch. Nothing supernatural: it is the generator, and you hear it die.
    /// </summary>
    public class GeneratorFailure : MonoBehaviour
    {
        [Tooltip("Looping engine sound at the generator; plays from the start of the scene.")]
        [SerializeField] private AudioSource engine;
        [SerializeField] private AudioClip diesClip;
        [Tooltip("Seconds into the dying clip when the engine finally stops (lights go out here).")]
        [SerializeField] private float stopsAt = 5.4f;
        [Tooltip("Seconds into the dying clip when the surging and misfiring starts.")]
        [SerializeField] private float strugglesFrom = 1.0f;
        [SerializeField] private Light[] lights = new Light[0];
        [Tooltip("Glowing bulb renderers; they get the 'off' material when the power goes.")]
        [SerializeField] private Renderer[] bulbs = new Renderer[0];
        [SerializeField] private Material bulbOff;
        [Tooltip("Filaments and other small glowing parts, hidden when the power goes.")]
        [SerializeField] private GameObject[] glow = new GameObject[0];

        private bool _done;
        private float[] _full;

        /// <summary>Starts the failure (only once).</summary>
        public void Fail()
        {
            if (_done) return;
            _done = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _full = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) _full[i] = lights[i] != null ? lights[i].intensity : 0f;

            if (engine != null && diesClip != null)
            {
                engine.loop = false;
                engine.clip = diesClip;
                engine.Play();
            }

            // Steady, then the voltage sags and surges with the engine.
            float t = 0f;
            while (t < stopsAt)
            {
                t += Time.deltaTime;
                float level = 1f;
                if (t > strugglesFrom)
                {
                    float s = (t - strugglesFrom) / Mathf.Max(0.1f, stopsAt - strugglesFrom);
                    level = 0.75f + 0.2f * Mathf.Sin(t * 10f) - 0.45f * s;
                    if (Random.value < 0.04f + 0.1f * s) level *= 0.2f;   // a misfire: the bulbs nearly drop out
                }
                SetLevel(Mathf.Clamp01(level));
                yield return null;
            }
            SetLevel(0f);
            // Flicker scripts on some bulbs would keep driving them; the power is gone, so they stop too.
            foreach (var l in lights)
                if (l != null) foreach (var mb in l.GetComponents<MonoBehaviour>()) mb.enabled = false;
            foreach (var b in bulbs) if (b != null && bulbOff != null) b.sharedMaterial = bulbOff;
            foreach (var g in glow) if (g != null) g.SetActive(false);
            foreach (var l in lights) if (l != null) l.enabled = false;
        }

        private void SetLevel(float level)
        {
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] != null) lights[i].intensity = _full[i] * level;
        }
    }
}
