using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    [Serializable]
    public class CameraShakeClip : PlayableAsset, ITimelineClipAsset
    {
        [Range(0f, 1f)] public float intensity = 0.6f;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CameraShakeBehaviour>.Create(graph);
            playable.GetBehaviour().intensity = intensity;
            return playable;
        }
    }
}
