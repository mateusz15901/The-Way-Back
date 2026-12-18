using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Timeline track that drives a <see cref="CarOnRoad"/>, so the car's position on the road is tied to the
    /// dialogue and the crash lands on the same frame every time. Outside clips the car keeps its last state.
    /// </summary>
    [TrackColor(0.45f, 0.75f, 0.95f)]
    [TrackClipType(typeof(CarRouteClip))]
    [TrackBindingType(typeof(CarOnRoad))]
    public class CarRouteTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<CarRouteMixer>.Create(graph, inputCount);
    }

    public class CarRouteBehaviour : PlayableBehaviour
    {
        public CarRouteClip clip;

        public CarOnRoad.State Evaluate(Playable self)
        {
            double duration = self.GetDuration();
            float t = duration > 0 ? (float)(self.GetTime() / duration) : 1f;
            return clip.Evaluate(Mathf.Clamp01(t) * clip.playedFraction);
        }
    }

    public class CarRouteMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var car = playerData as CarOnRoad;
            if (car == null) return;

            var sum = new CarOnRoad.State();
            float total = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float w = playable.GetInputWeight(i);
                if (w <= 0f) continue;
                var input = (ScriptPlayable<CarRouteBehaviour>)playable.GetInput(i);
                var b = input.GetBehaviour();
                if (b?.clip == null) continue;
                var s = b.Evaluate(input);
                sum.distance += s.distance * w;
                sum.lateral += s.lateral * w;
                sum.yaw += s.yaw * w;
                sum.roll += s.roll * w;
                sum.pitch += s.pitch * w;
                sum.heave += s.heave * w;
                sum.extraSteer += s.extraSteer * w;
                total += w;
            }
            if (total <= 0f) return; // hold the last state between clips

            float inv = 1f / total;
            sum.distance *= inv; sum.lateral *= inv; sum.yaw *= inv; sum.roll *= inv;
            sum.pitch *= inv; sum.heave *= inv; sum.extraSteer *= inv;
            car.SetState(sum);
        }
    }
}
