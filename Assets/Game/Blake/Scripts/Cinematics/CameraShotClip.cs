using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>How a shot moves from its start pose to its end pose.</summary>
    public enum ShotEase { Linear, EaseInOut, EaseOut }

    /// <summary>
    /// One camera shot on a <see cref="CameraShotTrack"/>: the bound camera moves from a start pose to an end pose
    /// over the clip, with an optional slow handheld drift. Back-to-back clips are hard cuts; overlapping clips blend.
    /// Poses are in the camera's parent space (world space when the camera has no parent).
    /// </summary>
    [Serializable]
    public class CameraShotClip : PlayableAsset, ITimelineClipAsset
    {
        /// <summary>Camera position at the start of the clip.</summary>
        public Vector3 fromPosition;
        /// <summary>Camera rotation (Euler degrees) at the start of the clip.</summary>
        public Vector3 fromRotation;
        /// <summary>Camera position at the end of the clip.</summary>
        public Vector3 toPosition;
        /// <summary>Camera rotation (Euler degrees) at the end of the clip.</summary>
        public Vector3 toRotation;
        /// <summary>Vertical field of view at the start of the clip.</summary>
        [Range(5f, 120f)] public float fromFov = 40f;
        /// <summary>Vertical field of view at the end of the clip.</summary>
        [Range(5f, 120f)] public float toFov = 40f;
        /// <summary>Easing of the move.</summary>
        public ShotEase ease = ShotEase.EaseInOut;
        /// <summary>Slow handheld sway, in degrees. 0 = locked off.</summary>
        [Range(0f, 3f)] public float handheld = 0.25f;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<CameraShotBehaviour>.Create(graph);
            playable.GetBehaviour().shot = this;
            return playable;
        }

        /// <summary>Pose of the camera at normalized progress <paramref name="t"/> (0..1) and clip time <paramref name="seconds"/>.</summary>
        public void Evaluate(float t, float seconds, out Vector3 position, out Quaternion rotation, out float fov)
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
            fov = Mathf.Lerp(fromFov, toFov, k);

            if (handheld > 0f)
            {
                float s = seconds * 0.35f;
                rotation *= Quaternion.Euler(
                    (Mathf.PerlinNoise(s, 1.7f) - 0.5f) * 2f * handheld,
                    (Mathf.PerlinNoise(4.1f, s) - 0.5f) * 2f * handheld,
                    (Mathf.PerlinNoise(s, 8.3f) - 0.5f) * handheld);
            }
        }
    }

    /// <summary>Runtime data of a <see cref="CameraShotClip"/>.</summary>
    public class CameraShotBehaviour : PlayableBehaviour
    {
        /// <summary>The clip asset this behaviour plays.</summary>
        public CameraShotClip shot;
    }
}
