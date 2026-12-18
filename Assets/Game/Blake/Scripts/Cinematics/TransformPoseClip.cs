using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// One move on a <see cref="TransformPoseTrack"/>: the bound Transform goes from a start pose to an end pose
    /// (local position and rotation) over the clip. Use it for set pieces that move during a cinematic, such as a
    /// corridor sliding past a camera or a door leaf swinging open. Back-to-back clips hand over without a jump
    /// when the end pose of one is the start pose of the next.
    /// </summary>
    [Serializable]
    public class TransformPoseClip : PlayableAsset, ITimelineClipAsset
    {
        /// <summary>Local position at the start of the clip.</summary>
        public Vector3 fromPosition;
        /// <summary>Local rotation (Euler degrees) at the start of the clip.</summary>
        public Vector3 fromRotation;
        /// <summary>Local position at the end of the clip.</summary>
        public Vector3 toPosition;
        /// <summary>Local rotation (Euler degrees) at the end of the clip.</summary>
        public Vector3 toRotation;
        /// <summary>Easing of the move.</summary>
        public ShotEase ease = ShotEase.Linear;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<TransformPoseBehaviour>.Create(graph);
            playable.GetBehaviour().clip = this;
            return playable;
        }

        /// <summary>Pose at normalized progress <paramref name="t"/> (0..1).</summary>
        public void Evaluate(float t, out Vector3 position, out Quaternion rotation)
        {
            t = Mathf.Clamp01(t);
            float k;
            switch (ease)
            {
                case ShotEase.Linear: k = t; break;
                case ShotEase.EaseOut: k = 1f - (1f - t) * (1f - t); break;
                default: k = t * t * (3f - 2f * t); break;
            }
            position = Vector3.Lerp(fromPosition, toPosition, k);
            rotation = Quaternion.Slerp(Quaternion.Euler(fromRotation), Quaternion.Euler(toRotation), k);
        }
    }

    /// <summary>Runtime data of a <see cref="TransformPoseClip"/>.</summary>
    public class TransformPoseBehaviour : PlayableBehaviour
    {
        /// <summary>The clip asset this behaviour plays.</summary>
        public TransformPoseClip clip;
    }
}
