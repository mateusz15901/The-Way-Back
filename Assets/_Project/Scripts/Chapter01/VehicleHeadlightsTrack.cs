using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Timeline track that drives a <see cref="VehicleHeadlights"/>: fade a vehicle in, switch to full beam, and
    /// move it closer, all synced to dialogue. Outside clips the lights keep their last state.
    /// </summary>
    [TrackColor(0.95f, 0.9f, 0.6f)]
    [TrackClipType(typeof(VehicleHeadlightsClip))]
    [TrackBindingType(typeof(VehicleHeadlights))]
    public class VehicleHeadlightsTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<VehicleHeadlightsMixer>.Create(graph, inputCount);
    }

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

    public class VehicleHeadlightsBehaviour : PlayableBehaviour
    {
        public VehicleHeadlightsClip clip;

        public void Evaluate(Playable self, out float presence, out float highBeam, out float distance)
        {
            double duration = self.GetDuration();
            float t = duration > 0 ? Mathf.Clamp01((float)(self.GetTime() / duration)) : 1f;
            float k = clip.curve != null && clip.curve.length > 0 ? clip.curve.Evaluate(t) : t;
            presence = Mathf.Lerp(clip.presenceFrom, clip.presenceTo, k);
            highBeam = Mathf.Lerp(clip.highBeamFrom, clip.highBeamTo, k);
            distance = Mathf.Lerp(clip.distanceFrom, clip.distanceTo, k);
        }
    }

    public class VehicleHeadlightsMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var headlights = playerData as VehicleHeadlights;
            if (headlights == null) return;

            float presence = 0f, highBeam = 0f, distance = 0f, totalWeight = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<VehicleHeadlightsBehaviour>)playable.GetInput(i);
                var b = input.GetBehaviour();
                if (b?.clip == null) continue;
                b.Evaluate(input, out float p, out float h, out float d);
                presence += p * weight;
                highBeam += h * weight;
                distance += d * weight;
                totalWeight += weight;
            }
            if (totalWeight <= 0f) return; // hold the last state between clips

            headlights.Apply(presence / totalWeight, highBeam / totalWeight, distance / totalWeight);
        }
    }
}
