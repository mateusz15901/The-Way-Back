using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TheWayOut.Blake.Cinematics
{
    // Must live in a file named after the class: Unity finds a ScriptableObject's script (and so can load the clip
    // saved inside the Timeline asset) by file name. In TitleSequenceTrack.cs the clip came back "missing" on reload.
    /// <summary>Marks the stretch of the Timeline during which the titles are drawn. Has no settings.</summary>
    [Serializable]
    public class TitleSequenceClip : PlayableAsset, ITimelineClipAsset
    {
        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) =>
            Playable.Create(graph);
    }
}
