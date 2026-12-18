using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// A stretch of the drive: the car travels from one distance to another over the clip, with optional
    /// scripted slide curves (all keyed on 0..1 of the clip). Cruise clips leave the curves flat; the crash
    /// clip uses them for the slide off the road.
    /// </summary>
    [Serializable]
    public class CarRouteClip : PlayableAsset, ITimelineClipAsset
    {
        [Min(0f), Tooltip("Metres along the road at the start of the clip.")] public float distanceFrom;
        [Min(0f), Tooltip("Metres along the road at the end of the clip.")] public float distanceTo = 100f;
        [Tooltip("0..1 progress from distanceFrom to distanceTo over the clip. Linear = constant speed.")]
        public AnimationCurve progress = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Slide (flat = stay in lane)")]
        [Tooltip("Metres right of the lane.")] public AnimationCurve lateral = Flat();
        [Tooltip("Degrees, nose right.")] public AnimationCurve yaw = Flat();
        [Tooltip("Degrees, positive lifts the right side.")] public AnimationCurve roll = Flat();
        [Tooltip("Degrees, positive nose down.")] public AnimationCurve pitch = Flat();
        [Tooltip("Metres up.")] public AnimationCurve heave = Flat();
        [Tooltip("Extra steering wheel degrees, positive right (counter-steering).")] public AnimationCurve steer = Flat();

        [Range(0.01f, 1f), Tooltip("How much of the authored motion the clip plays: 1 = all of it over the clip, 0.5 = the first half " +
                                    "(at the same pace, so the clip can be cut short without squashing the motion).")]
        public float playedFraction = 1f;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public static AnimationCurve Flat() => AnimationCurve.Constant(0f, 1f, 0f);

        /// <summary>State at 't' (0..1 of the authored motion, not of the clip).</summary>
        public CarOnRoad.State Evaluate(float t)
        {
            t = Mathf.Clamp01(t);
            float k = progress != null && progress.length > 0 ? progress.Evaluate(t) : t;
            return new CarOnRoad.State
            {
                distance = Mathf.LerpUnclamped(distanceFrom, distanceTo, k),
                lateral = Sample(lateral, t),
                yaw = Sample(yaw, t),
                roll = Sample(roll, t),
                pitch = Sample(pitch, t),
                heave = Sample(heave, t),
                extraSteer = Sample(steer, t),
            };
        }

        private static float Sample(AnimationCurve curve, float t) => curve != null && curve.length > 0 ? curve.Evaluate(t) : 0f;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CarRouteBehaviour>.Create(graph);
            playable.GetBehaviour().clip = this;
            return playable;
        }
    }
}
