using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Timeline track that moves a Transform pose by pose (<see cref="TransformPoseClip"/>). Bind it to the Transform
    /// it moves. Between clips the Transform keeps its last pose. Works while scrubbing in the Timeline window; the
    /// Transform is restored when the preview ends.
    /// </summary>
    [TrackColor(0.55f, 0.7f, 0.3f)]
    [TrackClipType(typeof(TransformPoseClip))]
    [TrackBindingType(typeof(Transform))]
    public class TransformPoseTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<TransformPoseMixer>.Create(graph, inputCount);

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            var target = director.GetGenericBinding(this) as Transform;
            if (target != null)
            {
                driver.AddFromName<Transform>(target.gameObject, "m_LocalPosition");
                driver.AddFromName<Transform>(target.gameObject, "m_LocalRotation");
            }
            base.GatherProperties(director, driver);
        }
    }

    /// <summary>Blends the active clips of a <see cref="TransformPoseTrack"/> and applies the pose to the bound Transform.</summary>
    public class TransformPoseMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var target = playerData as Transform;
            if (target == null) return;

            float total = 0f;
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<TransformPoseBehaviour>)playable.GetInput(i);
                var clip = input.GetBehaviour()?.clip;
                if (clip == null) continue;

                double duration = input.GetDuration();
                float t = duration > 0.0 ? (float)(input.GetTime() / duration) : 1f;
                clip.Evaluate(t, out var p, out var r);
                total += weight;
                position += p * weight;
                rotation = total <= weight ? r : Quaternion.Slerp(rotation, r, weight / total);
            }

            if (total <= 0f) return;
            target.SetLocalPositionAndRotation(position / total, rotation);
        }
    }
}
