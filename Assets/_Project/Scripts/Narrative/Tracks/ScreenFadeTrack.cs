using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    /// <summary>
    /// Fades the global black overlay (ScreenFader) inside a cinematic, e.g. the cut to black at the crash.
    /// Outside clips the fader keeps its last value, so a cinematic can end on black and the next scene fades in.
    /// </summary>
    [TrackColor(0.1f, 0.1f, 0.1f)]
    [TrackClipType(typeof(ScreenFadeClip))]
    public class ScreenFadeTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<ScreenFadeMixer>.Create(graph, inputCount);
    }

    public class ScreenFadeBehaviour : PlayableBehaviour
    {
        public float fromAlpha;
        public float toAlpha;
        public AnimationCurve curve;

        public float Evaluate(Playable self)
        {
            double duration = self.GetDuration();
            float t = duration > 0 ? (float)(self.GetTime() / duration) : 1f;
            float k = curve != null ? curve.Evaluate(Mathf.Clamp01(t)) : t;
            return Mathf.Lerp(fromAlpha, toAlpha, k);
        }
    }

    public class ScreenFadeMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            float alpha = 0f, totalWeight = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<ScreenFadeBehaviour>)playable.GetInput(i);
                alpha += input.GetBehaviour().Evaluate(input) * weight;
                totalWeight += weight;
            }
            if (totalWeight <= 0f) return; // hold last value between clips

            var fader = Services.Get<ScreenFader>();
            if (fader != null) fader.SetAlpha(alpha / totalWeight);
        }
    }
}
