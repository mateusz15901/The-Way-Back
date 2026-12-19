using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;
using TheWayBack.Narrative;
using TheWayBack.Narrative.Tracks;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Fluent helper that writes Timeline assets from code: subtitles from DialogueAssets, fades,
    /// vision effects, camera shake and audio. The generated timelines are a timing draft;
    /// open them in the Timeline window to refine by hand.
    /// </summary>
    public class TimelineBuilder
    {
        private readonly TimelineAsset _timeline;
        private SubtitleTrack _subtitles;
        private ScreenFadeTrack _fade;
        private VisionTrack _vision;
        private CameraShakeTrack _shake;
        private readonly Dictionary<string, AudioTrack> _audio = new Dictionary<string, AudioTrack>();

        public TimelineAsset Asset => _timeline;

        private TimelineBuilder(TimelineAsset timeline) { _timeline = timeline; }

        public static TimelineBuilder Create(string name)
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Timelines);
            string path = $"{ProjectPaths.Timelines}/{name}.playable";
            AssetDatabase.DeleteAsset(path); // timelines are regenerated with their scene
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, path);
            return new TimelineBuilder(timeline);
        }

        /// <summary>Adds subtitle clips for lines [from, from+count) starting at 'start'. Returns the end time.</summary>
        public double Lines(DialogueAsset dialogue, double start, int from = 0, int count = int.MaxValue)
        {
            if (dialogue == null) return start;
            _subtitles ??= _timeline.CreateTrack<SubtitleTrack>(null, "Subtitles");
            double t = start;
            for (int i = from; i < dialogue.lines.Count && i < from + count; i++)
            {
                var line = dialogue.lines[i];
                var clip = _subtitles.CreateClip<SubtitleClip>();
                clip.start = t;
                clip.duration = line.GetDuration();
                clip.displayName = line.text.Length > 24 ? line.text.Substring(0, 24) + "..." : line.text;
                var asset = (SubtitleClip)clip.asset;
                asset.speaker = line.speaker;
                asset.text = line.text;
                if (line.voiceClip != null) Audio("Voice", line.voiceClip, t, line.voiceVolume);
                t += clip.duration + line.pauseAfter;
            }
            return t;
        }

        /// <summary>
        /// When line 'index' starts if the dialogue's lines are laid out from 'start' by <see cref="Lines"/>.
        /// Use it to sync other tracks to a specific line.
        /// </summary>
        public static double LineStart(DialogueAsset dialogue, double start, int index)
        {
            double t = start;
            if (dialogue == null) return t;
            for (int i = 0; i < index && i < dialogue.lines.Count; i++)
                t += dialogue.lines[i].GetDuration() + dialogue.lines[i].pauseAfter;
            return t;
        }

        public TimelineBuilder Fade(double start, double duration, float from, float to)
        {
            _fade ??= _timeline.CreateTrack<ScreenFadeTrack>(null, "Screen Fade");
            var clip = _fade.CreateClip<ScreenFadeClip>();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = to > from ? "To black" : "From black";
            var asset = (ScreenFadeClip)clip.asset;
            asset.fromAlpha = from;
            asset.toAlpha = to;
            return this;
        }

        public TimelineBuilder Vision(double start, double duration, float eyelidsFrom, float eyelidsTo,
            float blurFrom, float blurTo, float vignetteFrom, float vignetteTo, float flutter = 0f)
        {
            _vision ??= _timeline.CreateTrack<VisionTrack>(null, "Vision");
            var clip = _vision.CreateClip<VisionClip>();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = $"Eyes {eyelidsFrom:0.#}>{eyelidsTo:0.#}";
            var asset = (VisionClip)clip.asset;
            asset.eyelidsFrom = eyelidsFrom;
            asset.eyelidsTo = eyelidsTo;
            asset.blurFrom = blurFrom;
            asset.blurTo = blurTo;
            asset.vignetteFrom = vignetteFrom;
            asset.vignetteTo = vignetteTo;
            asset.flutter = flutter;
            return this;
        }

        public TimelineBuilder Shake(double start, double duration, float intensity, double easeIn = 0.02, double easeOut = 0.5)
        {
            _shake ??= _timeline.CreateTrack<CameraShakeTrack>(null, "Camera Shake");
            var clip = _shake.CreateClip<CameraShakeClip>();
            clip.start = start;
            clip.duration = duration;
            clip.easeInDuration = easeIn;
            clip.easeOutDuration = easeOut;
            ((CameraShakeClip)clip.asset).intensity = intensity;
            return this;
        }

        public TimelineBuilder Audio(string trackName, AudioClip audioClip, double start, float volume = 1f,
            double duration = 0, bool loop = false)
        {
            if (audioClip == null) return this;
            if (!_audio.TryGetValue(trackName, out var track))
            {
                track = _timeline.CreateTrack<AudioTrack>(null, trackName);
                _audio[trackName] = track;
            }
            var clip = track.CreateClip(audioClip);
            clip.start = start;
            if (duration > 0) clip.duration = duration;
            // AudioPlayableAsset keeps volume/loop in private serialized fields, so set them via SerializedObject.
            var so = new SerializedObject(clip.asset);
            var volumeProp = so.FindProperty("m_ClipProperties.volume");
            if (volumeProp != null) volumeProp.floatValue = volume;
            var loopProp = so.FindProperty("m_Loop");
            if (loopProp != null) loopProp.boolValue = loop;
            so.ApplyModifiedPropertiesWithoutUndo();
            return this;
        }

        /// <summary>Fixes the timeline length (so trailing silence/black is kept) and saves it.</summary>
        public TimelineAsset Finish(double length)
        {
            _timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            _timeline.fixedDuration = length;
            EditorUtility.SetDirty(_timeline);
            AssetDatabase.SaveAssets();
            return _timeline;
        }
    }
}
