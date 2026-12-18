using System.Collections;
using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// A small, explainable thing that happens once in the house: a sound somewhere else in the building (a door closing,
    /// a board creaking overhead) and, optionally, some lights dying for a few seconds. Wire <see cref="Play"/> to a
    /// trigger volume's enter event.
    /// </summary>
    public class HouseScare : MonoBehaviour
    {
        [SerializeField] private float delay = 0.6f;
        [SerializeField] private AudioClip clip;
        [SerializeField, Range(0f, 1f)] private float volume = 0.9f;
        [Tooltip("Where the sound comes from (defaults to this object).")]
        [SerializeField] private Transform soundAt;
        [SerializeField] private Light[] lightsOut = new Light[0];
        [Tooltip("Glowing bulb parts of those lamps, hidden while the lights are out.")]
        [SerializeField] private GameObject[] glowOut = new GameObject[0];
        [SerializeField] private float lightsOutSeconds = 0f;

        private bool _done;

        /// <summary>Plays the scare (only once).</summary>
        public void Play()
        {
            if (_done) return;
            _done = true;
            StartCoroutine(Run());
        }

        private void SetLit(bool on)
        {
            foreach (var l in lightsOut) if (l != null) l.enabled = on;
            foreach (var g in glowOut) if (g != null) g.SetActive(on);
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(delay);
            if (clip != null)
            {
                var at = soundAt != null ? soundAt.position : transform.position;
                var go = new GameObject("Scare Sound");
                go.transform.position = at;
                var src = go.AddComponent<AudioSource>();
                src.clip = clip; src.volume = volume; src.spatialBlend = 1f; src.minDistance = 2f; src.maxDistance = 25f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.Play();
                Destroy(go, clip.length + 0.5f);
            }
            if (lightsOut.Length > 0 && lightsOutSeconds > 0f)
            {
                SetLit(false);
                yield return new WaitForSeconds(lightsOutSeconds);
                // Stutters back on before it holds.
                for (int k = 0; k < 3; k++)
                {
                    SetLit(true);
                    yield return new WaitForSeconds(0.06f);
                    SetLit(false);
                    yield return new WaitForSeconds(0.12f + 0.1f * k);
                }
                SetLit(true);
            }
        }
    }
}
