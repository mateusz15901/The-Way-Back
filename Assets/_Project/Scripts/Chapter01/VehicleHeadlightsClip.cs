using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayBack.Chapter01
{
    /// <summary>One change of headlight state over the clip's duration.</summary>
    [Serializable]
    public class VehicleHeadlightsClip : PlayableAsset, ITimelineClipAsset
    {
        [Range(0f, 1f)] public float presenceFrom = 1f;
        [Range(0f, 1f)] public float presenceTo = 1f;
        [Range(0f, 1f), Tooltip("0 = dipped, 1 = full beam.")] public float highBeamFrom;
        [Range(0f, 1f)] public float highBeamTo;
        [Min(0f), Tooltip("Metres behind the follow target.")] public float distanceFrom = 10f;
        [Min(0f)] public float distanceTo = 10f;
        public AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<VehicleHeadlightsBehaviour>.Create(graph);
            playable.GetBehaviour().clip = this;
            return playable;
        }
    }
}
