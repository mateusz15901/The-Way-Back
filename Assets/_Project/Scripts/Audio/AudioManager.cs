using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using TheWayBack.Core;
using TheWayBack.Settings;

namespace TheWayBack.Audio
{
    /// <summary>
    /// Central audio service on the Systems prefab:
    ///  - pooled one-shot 3D/2D sound effects
    ///  - two crossfading ambience beds (rain, hospital room tone, house interior...)
    /// Route outputs through an AudioMixer by assigning the groups (create the mixer in Assets/_Project/Audio/Mixers).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Header("Mixer routing (optional)")]
        [SerializeField] private AudioMixerGroup sfxGroup;
        [SerializeField] private AudioMixerGroup ambienceGroup;

        [Header("Pool")]
        [SerializeField, Min(4)] private int poolSize = 24;

        private readonly List<AudioSource> _pool = new List<AudioSource>();
        private int _nextPoolIndex;

        private AudioSource _ambienceA;
        private AudioSource _ambienceB;
        private bool _aIsActive = true;
        private Coroutine _ambienceFade;

        private void Awake()
        {
            for (int i = 0; i < poolSize; i++)
            {
                var source = CreateChildSource($"SFX {i:00}");
                source.outputAudioMixerGroup = sfxGroup;
                _pool.Add(source);
            }

            _ambienceA = CreateChildSource("Ambience A");
            _ambienceB = CreateChildSource("Ambience B");
            foreach (var source in new[] { _ambienceA, _ambienceB })
            {
                source.loop = true;
                source.spatialBlend = 0f;
                source.outputAudioMixerGroup = ambienceGroup;
            }

            Services.Register(this);
        }

        private void OnDestroy() => Services.Unregister(this);

        private AudioSource CreateChildSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            return source;
        }

        private AudioSource NextPooledSource()
        {
            // Prefer an idle source; otherwise steal the oldest.
            for (int i = 0; i < _pool.Count; i++)
            {
                int index = (_nextPoolIndex + i) % _pool.Count;
                if (!_pool[index].isPlaying)
                {
                    _nextPoolIndex = (index + 1) % _pool.Count;
                    return _pool[index];
                }
            }
            var stolen = _pool[_nextPoolIndex];
            _nextPoolIndex = (_nextPoolIndex + 1) % _pool.Count;
            return stolen;
        }

        /// <summary>Plays a positional sound effect.</summary>
        public AudioSource PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f,
            float minDistance = 1f, float maxDistance = 25f)
        {
            if (clip == null) return null;
            var source = NextPooledSource();
            source.transform.position = position;
            source.clip = clip;
            source.volume = volume * GameSettings.SfxVolume;
            source.pitch = pitch;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.Play();
            return source;
        }

        /// <summary>Plays a non-positional sound (UI, internal sounds like heartbeat).</summary>
        public AudioSource Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return null;
            var source = NextPooledSource();
            source.clip = clip;
            source.volume = volume * GameSettings.SfxVolume;
            source.pitch = pitch;
            source.spatialBlend = 0f;
            source.Play();
            return source;
        }

        /// <summary>Crossfades the ambience bed to a new loop. Pass null to fade out.</summary>
        public void SetAmbience(AudioClip clip, float volume = 0.6f, float fadeSeconds = 2f)
        {
            var current = _aIsActive ? _ambienceA : _ambienceB;
            if (clip != null && current.clip == clip && current.isPlaying)
            {
                if (_ambienceFade != null) StopCoroutine(_ambienceFade);
                _ambienceFade = StartCoroutine(FadeSource(current, volume, fadeSeconds, stopAtEnd: false));
                return;
            }

            var next = _aIsActive ? _ambienceB : _ambienceA;
            _aIsActive = !_aIsActive;

            if (_ambienceFade != null) StopCoroutine(_ambienceFade);
            _ambienceFade = StartCoroutine(Crossfade(current, next, clip, volume, fadeSeconds));
        }

        private IEnumerator Crossfade(AudioSource from, AudioSource to, AudioClip clip, float volume, float seconds)
        {
            if (clip != null)
            {
                to.clip = clip;
                to.volume = 0f;
                // Start loops at a random point so repeated scenes don't sound identical.
                to.time = Random.Range(0f, clip.length * 0.9f);
                to.Play();
            }

            float fromStart = from.volume;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = t / seconds;
                from.volume = Mathf.Lerp(fromStart, 0f, k);
                if (clip != null) to.volume = Mathf.Lerp(0f, volume, k);
                yield return null;
            }
            from.volume = 0f;
            from.Stop();
            if (clip != null) to.volume = volume;
            _ambienceFade = null;
        }

        private IEnumerator FadeSource(AudioSource source, float target, float seconds, bool stopAtEnd)
        {
            float start = source.volume;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                source.volume = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }
            source.volume = target;
            if (stopAtEnd) source.Stop();
            _ambienceFade = null;
        }
    }
}
