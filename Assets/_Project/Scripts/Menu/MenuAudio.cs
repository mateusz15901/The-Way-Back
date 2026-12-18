using UnityEngine;
using TheWayBack.Settings;

namespace TheWayBack.Menu
{
    /// <summary>
    /// Menu sound: a looping drone (music) and rain bed, both faded in, plus UI one-shots.
    /// Volumes follow the Music and SFX sliders live. Lives in the menu scene only.
    /// </summary>
    public class MenuAudio : MonoBehaviour
    {
        public static MenuAudio Instance { get; private set; }

        [SerializeField] private AudioClip music;
        [SerializeField] private AudioClip rain;
        [SerializeField] private AudioClip hover;
        [SerializeField] private AudioClip click;
        [SerializeField] private AudioClip back;
        [SerializeField, Range(0f, 1f)] private float musicLevel = 0.7f;
        [SerializeField, Range(0f, 1f)] private float rainLevel = 0.35f;
        [SerializeField] private float fadeInSeconds = 6f;

        private AudioSource _music, _rain, _ui;
        private float _fade;

        private void Awake()
        {
            Instance = this;
            _music = CreateLoop("Music", music);
            _rain = CreateLoop("Rain", rain);
            _ui = new GameObject("UI").AddComponent<AudioSource>();
            _ui.transform.SetParent(transform, false);
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private AudioSource CreateLoop(string sourceName, AudioClip clip)
        {
            var source = new GameObject(sourceName).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.playOnAwake = false;
            if (clip != null) source.Play();
            return source;
        }

        private void Update()
        {
            _fade = Mathf.Clamp01(_fade + Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeInSeconds));
            float ease = Mathf.SmoothStep(0f, 1f, _fade);
            _music.volume = musicLevel * GameSettings.MusicVolume * ease;
            _rain.volume = rainLevel * GameSettings.SfxVolume * ease;
        }

        public static void PlayHover() => Instance?.Play(Instance.hover, 0.35f);
        public static void PlayClick() => Instance?.Play(Instance.click, 0.7f);
        public static void PlayBack() => Instance?.Play(Instance.back, 0.6f);

        private void Play(AudioClip clip, float volume)
        {
            if (clip != null) _ui.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }
    }
}
