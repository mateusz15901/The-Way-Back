using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    /// <summary>
    /// Drives VisionEffects from Timeline: eyelids opening/closing, blur and edge darkening.
    /// "Flutter" makes the eyelids struggle (half-conscious Blake at the crash site).
    /// </summary>
    [TrackColor(0.6f, 0.2f, 0.2f)]
    [TrackClipType(typeof(VisionClip))]
    public class VisionTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<VisionMixer>.Create(graph, inputCount);
    }

    public class VisionBehaviour : PlayableBehaviour
    {
        public VisionClip clip;
    }

    public class VisionMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            float eyelids = 0f, blur = 0f, vignette = 0f, totalWeight = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<VisionBehaviour>)playable.GetInput(i);
                var c = input.GetBehaviour().clip;
                if (c == null) continue;

                double duration = input.GetDuration();
                float time = (float)input.GetTime();
                float t = duration > 0 ? Mathf.Clamp01((float)(time / duration)) : 1f;
                float k = Mathf.SmoothStep(0f, 1f, t);

                float lids = Mathf.Lerp(c.eyelidsFrom, c.eyelidsTo, k);
                if (c.flutter > 0f)
                {
                    float droop = Mathf.PerlinNoise(time * 1.7f, 0.37f);
                    lids *= 1f - c.flutter * Mathf.SmoothStep(0.35f, 0.85f, droop);
                }

                eyelids += lids * weight;
                blur += Mathf.Lerp(c.blurFrom, c.blurTo, k) * weight;
                vignette += Mathf.Lerp(c.vignetteFrom, c.vignetteTo, k) * weight;
                totalWeight += weight;
            }
            if (totalWeight <= 0f) return;

            var effects = Services.Get<VisionEffects>();
            if (effects == null) return;
            effects.SetEyelids(eyelids / totalWeight);
            effects.SetBlur(blur / totalWeight);
            effects.SetVignette(vignette / totalWeight);
        }
    }
}
