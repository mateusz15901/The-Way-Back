using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Timeline track that plays the intro titles on a <see cref="TitleSequenceOverlay"/> (bind it to the overlay).
    /// Put one <see cref="TitleSequenceClip"/> on it that starts at 0:00 and covers all the titles: the overlay's own
    /// times are Timeline seconds, so the clip must start at zero.
    /// </summary>
    [TrackColor(0.9f, 0.75f, 0.2f)]
    [TrackClipType(typeof(TitleSequenceClip))]
    [TrackBindingType(typeof(TitleSequenceOverlay))]
    public class TitleSequenceTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<TitleSequenceMixer>.Create(graph, inputCount);
    }

    /// <summary>Marks the stretch of the Timeline during which the titles are drawn. Has no settings.</summary>
    [Serializable]
    public class TitleSequenceClip : PlayableAsset, ITimelineClipAsset
    {
        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) =>
            Playable.Create(graph);
    }

    /// <summary>Feeds the Timeline time to the overlay while the clip is active, and hides it otherwise.</summary>
    public class TitleSequenceMixer : PlayableBehaviour
    {
        private TitleSequenceOverlay _overlay;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var overlay = playerData as TitleSequenceOverlay;
            if (overlay == null) return;
            _overlay = overlay;

            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                if (playable.GetInputWeight(i) <= 0f) continue;
                overlay.Evaluate((float)playable.GetInput(i).GetTime());
                return;
            }
            overlay.Hide();
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (_overlay != null) _overlay.Hide();
        }
    }
}
