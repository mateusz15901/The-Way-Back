using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Narrative.Tracks;

namespace TheWayOut.Blake.Acting
{
    /// <summary>One subtitle clip on the scene's Timeline: when a line is spoken, by whom, and what it says.</summary>
    public struct CueWindow
    {
        public double start;
        public double end;
        public string speaker;
        public string text;
    }

    /// <summary>
    /// The scene's Timeline clock and its spoken lines. Acting is keyed to the dialogue (not to fixed seconds), so it
    /// stays in step when a voice clip changes length and the builders re-time the subtitles.
    /// </summary>
    public static class ActingClock
    {
        private static PlayableDirector _director;

        /// <summary>The scene's cinematic director, or null when there is none (the scene is being played on its own).</summary>
        public static PlayableDirector Director
        {
            get
            {
                if (_director == null) _director = Object.FindFirstObjectByType<PlayableDirector>();
                return _director;
            }
        }

        /// <summary>Seconds on the scene's Timeline (or since the scene loaded when it has none).</summary>
        public static double Now => Director != null ? Director.time : Time.timeSinceLevelLoadAsDouble;

        /// <summary>Every subtitle clip on the director's timeline, in order.</summary>
        public static List<CueWindow> AllLines()
        {
            var result = new List<CueWindow>();
            var director = Director;
            var timeline = director != null ? director.playableAsset as TimelineAsset : null;
            if (timeline == null) return result;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is SubtitleTrack)) continue;
                foreach (var clip in track.GetClips())
                {
                    var asset = clip.asset as SubtitleClip;
                    if (asset == null) continue;
                    string who = asset.speaker != null ? asset.speaker.characterId : (asset.speakerNameOverride ?? "");
                    result.Add(new CueWindow { start = clip.start, end = clip.end, speaker = who, text = asset.text ?? "" });
                }
            }
            result.Sort((a, b) => a.start.CompareTo(b.start));
            return result;
        }
    }

    /// <summary>
    /// Picks out lines of dialogue and turns them into a 0..1 weight over time: "while dc_moreno speaks", "while the nurse
    /// asks for a squeeze". With nothing set it matches every line; with <see cref="always"/> it is simply on (after the
    /// fade-in).
    /// </summary>
    [System.Serializable]
    public class CueFilter
    {
        [Tooltip("Speaker id of the line (nurse, ds_hale, ...). Empty matches any speaker.")]
        public string speaker = "";
        [Tooltip("Text the line must contain. Empty matches any text.")]
        public string textContains = "";
        [Tooltip("Seconds added to the line's start (negative begins early).")]
        public float startOffset;
        [Tooltip("Seconds added to the line's end.")]
        public float endOffset;
        public float fadeIn = 0.6f;
        public float fadeOut = 0.8f;
        [Tooltip("Ignore the dialogue: weight is 1 from the start of the scene.")]
        public bool always;

        [System.NonSerialized] private List<CueWindow> _windows;

        public CueFilter() { }

        public CueFilter(string speaker, string textContains = "", float startOffset = 0f, float endOffset = 0f,
            float fadeIn = 0.6f, float fadeOut = 0.8f)
        {
            this.speaker = speaker;
            this.textContains = textContains;
            this.startOffset = startOffset;
            this.endOffset = endOffset;
            this.fadeIn = fadeIn;
            this.fadeOut = fadeOut;
        }

        public static CueFilter Always(float fadeIn = 1f) => new CueFilter { always = true, fadeIn = fadeIn };

        private List<CueWindow> Windows()
        {
            if (_windows != null) return _windows;
            if (ActingClock.Director == null) return null;
            _windows = new List<CueWindow>();
            foreach (var line in ActingClock.AllLines())
            {
                if (!string.IsNullOrEmpty(speaker) && !string.Equals(line.speaker, speaker, System.StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(textContains) && line.text.IndexOf(textContains, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                _windows.Add(new CueWindow { start = line.start + startOffset, end = line.end + endOffset, speaker = line.speaker, text = line.text });
            }
            return _windows;
        }

        /// <summary>Strength 0..1 of the matching lines at timeline time <paramref name="t"/>.</summary>
        public float Weight(double t)
        {
            if (always) return Smooth(fadeIn <= 0f ? 1f : (float)(t / fadeIn));
            var windows = Windows();
            if (windows == null) return 0f;
            float best = 0f;
            foreach (var w in windows)
            {
                if (t < w.start - 0.001 || t > w.end + fadeOut) continue;
                float up = fadeIn <= 0f ? 1f : Mathf.Clamp01((float)((t - w.start) / fadeIn));
                float down = fadeOut <= 0f ? (t <= w.end ? 1f : 0f) : Mathf.Clamp01((float)((w.end + fadeOut - t) / fadeOut));
                best = Mathf.Max(best, Smooth(Mathf.Min(up, down)));
            }
            return best;
        }

        /// <summary>The line (with offsets applied) that is current at <paramref name="t"/>, if any.</summary>
        public bool TryGetWindow(double t, out CueWindow window)
        {
            window = default;
            var windows = Windows();
            if (windows == null) return false;
            foreach (var w in windows)
            {
                if (t >= w.start && t <= w.end + fadeOut) { window = w; return true; }
            }
            return false;
        }

        /// <summary>The first matching line (with offsets applied), whatever the time.</summary>
        public bool TryGetFirst(out CueWindow window)
        {
            window = default;
            var windows = Windows();
            if (windows == null || windows.Count == 0) return false;
            window = windows[0];
            return true;
        }

        private static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
