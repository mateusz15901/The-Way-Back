using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Audio
{
    /// <summary>
    /// Keeps dialogue on top of the mix, in every scene, with no scene setup needed.
    /// <list type="bullet">
    /// <item>Timeline tracks named "Voice..." are routed to a voice AudioSource with a boost and soft limiter.
    /// Lines by TV speakers (anchor, reporter) go to a second source that sounds like a TV speaker.</item>
    /// <item>Every other sound (ambience, music, beds, the AudioManager pool) dips while a line is playing.</item>
    /// </list>
    /// Created automatically when the game starts and kept across scenes. Levels live in
    /// <see cref="VoiceMixSettings"/>.
    /// </summary>
    public class VoiceMix : MonoBehaviour
    {
        private static VoiceMix _instance;

        private VoiceMixSettings _settings;
        private AudioSource _voice;
        private AudioSource _tv;
        private VoiceDsp _voiceDsp;
        private VoiceDsp _tvDsp;
        private AudioHighPassFilter _tvHighPass;
        private AudioLowPassFilter _tvLowPass;
        private AudioDistortionFilter _tvDistortion;
        private AudioReverbFilter _tvRoom;
        private int _sampleRate;
        private float _nextScan;

        private readonly List<(PlayableDirector director, List<(double start, double end)> lines)> _voicedDirectors =
            new List<(PlayableDirector, List<(double, double)>)>();
        private readonly List<(DuckFilter filter, AudioSource source, bool exempt)> _ducked =
            new List<(DuckFilter, AudioSource, bool)>();

        public VoiceMixSettings Settings => _settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("[VoiceMix]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<VoiceMix>();
        }

        private void Awake()
        {
            _settings = VoiceMixSettings.Load();
            _sampleRate = AudioSettings.outputSampleRate;

            _voice = CreateSource(transform, "Voice");
            _voiceDsp = _voice.gameObject.AddComponent<VoiceDsp>();

            // Filter order on the GameObject is the processing order: speaker band, crunch, broadcast squash + hum, room.
            _tv = CreateSource(transform, "Voice (TV)");
            _tvHighPass = _tv.gameObject.AddComponent<AudioHighPassFilter>();
            _tvLowPass = _tv.gameObject.AddComponent<AudioLowPassFilter>();
            _tvDistortion = _tv.gameObject.AddComponent<AudioDistortionFilter>();
            _tvDsp = _tv.gameObject.AddComponent<VoiceDsp>();
            _tvRoom = _tv.gameObject.AddComponent<AudioReverbFilter>();
            _tvRoom.reverbPreset = AudioReverbPreset.User;

            ApplySettings();
            SceneManager.sceneLoaded += OnSceneLoaded;
            PrepareScene();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => PrepareScene();

        private void Update()
        {
            ApplySettings(); // cheap, and lets the settings asset be tuned live

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.5f;
                AttachDuckFilters();
            }

            bool speaking = false;
            for (int i = _voicedDirectors.Count - 1; i >= 0; i--)
            {
                var (director, lines) = _voicedDirectors[i];
                if (director == null) { _voicedDirectors.RemoveAt(i); continue; }
                if (director.state != PlayState.Playing) continue;
                double t = director.time;
                foreach (var (start, end) in lines)
                    if (t >= start && t < end) { speaking = true; break; }
            }

            for (int i = _ducked.Count - 1; i >= 0; i--)
            {
                var (filter, source, exempt) = _ducked[i];
                if (filter == null || source == null) { _ducked.RemoveAt(i); continue; }
                bool playingVoice = source.isPlaying && IsVoiceClip(source.clip);
                filter.bypass = exempt || playingVoice;
                if (playingVoice) speaking = true; // lines played by the DialogueRunner outside timelines
            }

            DuckFilter.SetTarget(speaking ? _settings.duckedLevel : 1f,
                _settings.duckAttackSeconds, _settings.duckReleaseSeconds, _sampleRate);
        }

        // ------------------------------------------------------------------ setup

        private void PrepareScene()
        {
            foreach (var director in FindObjectsByType<PlayableDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                RouteTimelineAudio(director);
            AttachDuckFilters();
        }

        private void RouteTimelineAudio(PlayableDirector director)
        {
            if (!(director.playableAsset is TimelineAsset timeline)) return;
            foreach (var entry in _voicedDirectors)
                if (entry.director == director) return; // already routed

            var lines = new List<(double, double)>();
            bool changed = false;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is AudioTrack audioTrack)) continue;
                if (director.GetGenericBinding(audioTrack) != null) continue; // someone routed it on purpose

                if (audioTrack.name.StartsWith("Voice"))
                {
                    director.SetGenericBinding(audioTrack, IsTvTrack(audioTrack) ? _tv : _voice);
                    foreach (var clip in audioTrack.GetClips()) lines.Add((clip.start, clip.end));
                }
                else
                {
                    var source = CreateSource(director.transform, $"Timeline Audio ({audioTrack.name})");
                    var filter = source.gameObject.AddComponent<DuckFilter>();
                    bool exempt = audioTrack.name.StartsWith("SFX") && !_settings.duckOneShotSfx;
                    _ducked.Add((filter, source, exempt));
                    director.SetGenericBinding(audioTrack, source);
                }
                changed = true;
            }

            if (changed && director.playableGraph.IsValid())
            {
                double time = director.time;
                director.RebuildGraph();
                director.time = time;
            }
            _voicedDirectors.Add((director, lines));
        }

        private void AttachDuckFilters()
        {
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source == _voice || source == _tv) continue;
                if (source.GetComponent<DuckFilter>() != null || source.GetComponent<VoiceDsp>() != null) continue;
                if (source.GetComponent<VoiceMixExempt>() != null) continue;
                var filter = source.gameObject.AddComponent<DuckFilter>();
                _ducked.Add((filter, source, false));
            }
        }

        private bool IsTvTrack(AudioTrack track)
        {
            foreach (var clip in track.GetClips())
            {
                var audioClip = (clip.asset as AudioPlayableAsset)?.clip;
                if (audioClip == null) continue;
                foreach (string id in _settings.tvSpeakerIds)
                    if (!string.IsNullOrEmpty(id) && audioClip.name.EndsWith("_" + id)) return true;
            }
            return false;
        }

        private static bool IsVoiceClip(AudioClip clip) => clip != null && clip.name.StartsWith("VO_");

        private static AudioSource CreateSource(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        private void ApplySettings()
        {
            var s = _settings;
            // Voice slider in Settings: scales both voice sources (timeline lines and TV speakers).
            _voice.volume = TheWayBack.Settings.GameSettings.VoiceVolume;
            _tv.volume = TheWayBack.Settings.GameSettings.VoiceVolume;
            float boost = Mathf.Pow(10f, s.voiceBoostDb / 20f);

            _voiceDsp.gain = boost;
            _voiceDsp.compression = 0f;
            _voiceDsp.hum = 0f;
            _voiceDsp.noise = 0f;

            _tvDsp.gain = boost;
            _tvDsp.compression = s.tvCompression;
            _tvDsp.hum = s.tvHum;
            _tvDsp.noise = s.tvStatic;

            _tvHighPass.cutoffFrequency = s.tvHighPassHz;
            _tvHighPass.highpassResonanceQ = 1f;
            _tvLowPass.cutoffFrequency = s.tvLowPassHz;
            _tvLowPass.lowpassResonanceQ = 1.4f; // slight boxy speaker peak
            _tvDistortion.distortionLevel = s.tvDistortion;

            // A small, close room. Levels are in millibels; -10000 is silent.
            float roomMb = s.tvRoom <= 0.001f ? -10000f : Mathf.Max(-10000f, 2000f * Mathf.Log10(s.tvRoom));
            _tvRoom.dryLevel = 0f;
            _tvRoom.room = roomMb;
            _tvRoom.roomHF = -1200f;
            _tvRoom.decayTime = 0.35f;
            _tvRoom.decayHFRatio = 0.5f;
            _tvRoom.reflectionsLevel = roomMb;
            _tvRoom.reflectionsDelay = 0.005f;
            _tvRoom.reverbLevel = roomMb;
            _tvRoom.reverbDelay = 0.01f;
            _tvRoom.diffusion = 60f;
            _tvRoom.density = 60f;
        }
    }
}
