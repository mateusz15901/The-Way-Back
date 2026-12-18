using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    [Serializable]
    public class VisionClip : PlayableAsset, ITimelineClipAsset
    {
        [Range(0f, 1f)] public float eyelidsFrom = 0f;
        [Range(0f, 1f)] public float eyelidsTo = 1f;
        [Range(0f, 1f)] public float blurFrom = 1f;
        [Range(0f, 1f)] public float blurTo = 0.3f;
        [Range(0f, 1f)] public float vignetteFrom = 0.8f;
        [Range(0f, 1f)] public float vignetteTo = 0.4f;
        [Range(0f, 1f), Tooltip("Random heavy-eyelid drooping on top of the curve.")]
        public float flutter = 0f;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<VisionBehaviour>.Create(graph);
            var b = playable.GetBehaviour();
            b.clip = this;
            return playable;
        }
    }
}
