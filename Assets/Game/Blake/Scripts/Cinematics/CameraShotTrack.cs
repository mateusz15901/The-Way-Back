using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Timeline track that places a Camera shot by shot (<see cref="CameraShotClip"/>). Bind it to the camera it moves.
    /// Works while scrubbing in the Timeline window; the camera is restored when the preview ends.
    /// </summary>
    [TrackColor(0.25f, 0.55f, 0.85f)]
    [TrackClipType(typeof(CameraShotClip))]
    [TrackBindingType(typeof(Camera))]
    public class CameraShotTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<CameraShotMixer>.Create(graph, inputCount);

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            var camera = director.GetGenericBinding(this) as Camera;
            if (camera != null)
            {
                driver.AddFromName<Transform>(camera.gameObject, "m_LocalPosition");
                driver.AddFromName<Transform>(camera.gameObject, "m_LocalRotation");
                driver.AddFromName<Camera>(camera.gameObject, "field of view");
            }
            base.GatherProperties(director, driver);
        }
    }

    /// <summary>Blends the active shots of a <see cref="CameraShotTrack"/> and applies the result to the bound camera.</summary>
    public class CameraShotMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var camera = playerData as Camera;
            if (camera == null) return;

            float total = 0f, fov = 0f;
            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;

            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<CameraShotBehaviour>)playable.GetInput(i);
                var shot = input.GetBehaviour()?.shot;
                if (shot == null) continue;

                double duration = input.GetDuration();
                double time = input.GetTime();
                float t = duration > 0.0 ? (float)(time / duration) : 0f;
                shot.Evaluate(t, (float)time, out var p, out var r, out float f);

                total += weight;
                position += p * weight;
                fov += f * weight;
                rotation = total <= weight ? r : Quaternion.Slerp(rotation, r, weight / total);
            }

            if (total <= 0f) return;
            camera.transform.SetLocalPositionAndRotation(position / total, rotation);
            camera.fieldOfView = fov / total;
        }
    }
}
