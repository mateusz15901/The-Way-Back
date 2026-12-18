using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using TheWayBack.Core;

namespace TheWayBack.Narrative.Tracks
{
    [Serializable]
    public class SubtitleClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("Optional: takes name and colour from the character profile.")]
        public CharacterProfile speaker;
        [Tooltip("Used when no profile is set, e.g. 'Radio'.")]
        public string speakerNameOverride;
        [TextArea(2, 5)] public string text;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<SubtitleBehaviour>.Create(graph);
            var behaviour = playable.GetBehaviour();
            behaviour.text = text;
            if (!string.IsNullOrEmpty(speakerNameOverride)) behaviour.speaker = speakerNameOverride;
            else if (speaker != null && !speaker.hideNameInSubtitles) behaviour.speaker = speaker.displayName;
            behaviour.color = speaker != null ? speaker.subtitleColor : Color.white;
            return playable;
        }
    }
}
