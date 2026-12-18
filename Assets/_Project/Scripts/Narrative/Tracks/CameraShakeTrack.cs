using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    /// <summary>
    /// Shakes the active CameraShake while a clip is playing. Use clip ease-in/out for build-up and decay.
    /// Short, intense clip = impact; long, low clip = rough road / engine vibration.
    /// </summary>
    [TrackColor(0.8f, 0.45f, 0.1f)]
    [TrackClipType(typeof(CameraShakeClip))]
    public class CameraShakeTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<CameraShakeMixer>.Create(graph, inputCount);
    }

    public class CameraShakeBehaviour : PlayableBehaviour
    {
        public float intensity;
    }

    public class CameraShakeMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (!Application.isPlaying) return;
            float level = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<CameraShakeBehaviour>)playable.GetInput(i);
                level = Mathf.Max(level, input.GetBehaviour().intensity * weight);
            }
            if (level > 0f) Services.Get<CameraShake>()?.SetSustained(level);
        }
    }
}
