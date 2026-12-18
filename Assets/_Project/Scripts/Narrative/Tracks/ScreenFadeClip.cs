using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    [Serializable]
    public class ScreenFadeClip : PlayableAsset, ITimelineClipAsset
    {
        [Range(0f, 1f)] public float fromAlpha = 0f;
        [Range(0f, 1f)] public float toAlpha = 1f;
        public AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<ScreenFadeBehaviour>.Create(graph);
            var b = playable.GetBehaviour();
            b.fromAlpha = fromAlpha;
            b.toAlpha = toAlpha;
            b.curve = curve;
            return playable;
        }
    }
}
