using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    /// <summary>
    /// Timeline track that shows subtitles for the duration of each clip.
    /// Pair it with an Audio Track holding the voice clips (or leave voice empty while blocking out scenes).
    /// </summary>
    [TrackColor(0.95f, 0.85f, 0.3f)]
    [TrackClipType(typeof(SubtitleClip))]
    public class SubtitleTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<SubtitleMixer>.Create(graph, inputCount);
    }

    public class SubtitleBehaviour : PlayableBehaviour
    {
        public string speaker;
        public string text;
        public Color color = Color.white;
    }

    public class SubtitleMixer : PlayableBehaviour
    {
        private SubtitleBehaviour _shown;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            SubtitleBehaviour active = null;
            float bestWeight = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= bestWeight) continue;
                bestWeight = weight;
                active = ((ScriptPlayable<SubtitleBehaviour>)playable.GetInput(i)).GetBehaviour();
            }

            if (active == _shown) return;
            var display = Services.Get<ISubtitleDisplay>();
            if (display == null) return;

            if (active != null) display.Show(active.speaker, active.text, active.color);
            else display.Hide();
            _shown = active;
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (_shown != null) Services.Get<ISubtitleDisplay>()?.Hide();
            _shown = null;
        }
    }
}
