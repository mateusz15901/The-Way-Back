using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Shows a CanvasGroup on a <see cref="CanvasFadeTrack"/> for the length of the clip. The clip's ease-in and
    /// ease-out (set them in the Timeline inspector) are the fade in and fade out. Use it for title cards such as
    /// "Six hours later".
    /// </summary>
    [Serializable]
    public class CanvasFadeClip : PlayableAsset, ITimelineClipAsset
    {
        /// <summary>Alpha while fully shown.</summary>
        [Range(0f, 1f)] public float alpha = 1f;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CanvasFadeBehaviour>.Create(graph);
            playable.GetBehaviour().alpha = alpha;
            return playable;
        }
    }

    /// <summary>Runtime data of a <see cref="CanvasFadeClip"/>.</summary>
    public class CanvasFadeBehaviour : PlayableBehaviour
    {
        /// <summary>Alpha while fully shown.</summary>
        public float alpha = 1f;
    }
}
