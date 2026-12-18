using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Timeline track that fades a CanvasGroup in and out with <see cref="CanvasFadeClip"/>s. Bind it to the
    /// CanvasGroup. Outside the clips the group is hidden (alpha 0).
    /// </summary>
    [TrackColor(0.9f, 0.9f, 0.9f)]
    [TrackClipType(typeof(CanvasFadeClip))]
    [TrackBindingType(typeof(CanvasGroup))]
    public class CanvasFadeTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) =>
            ScriptPlayable<CanvasFadeMixer>.Create(graph, inputCount);

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            var group = director.GetGenericBinding(this) as CanvasGroup;
            if (group != null) driver.AddFromName<CanvasGroup>(group.gameObject, "m_Alpha");
            base.GatherProperties(director, driver);
        }
    }

    /// <summary>Sets the bound CanvasGroup's alpha from the weights of the active clips.</summary>
    public class CanvasFadeMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var group = playerData as CanvasGroup;
            if (group == null) return;
            float alpha = 0f;
            int count = playable.GetInputCount();
            for (int i = 0; i < count; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight <= 0f) continue;
                var input = (ScriptPlayable<CanvasFadeBehaviour>)playable.GetInput(i);
                alpha += input.GetBehaviour().alpha * weight;
            }
            group.alpha = Mathf.Clamp01(alpha);
        }
    }
}
