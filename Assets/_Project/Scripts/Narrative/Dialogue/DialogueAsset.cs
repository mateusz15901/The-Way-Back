using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// A linear exchange of lines (a conversation, a broadcast, radio chatter).
    /// Voice clips are optional: without one, the line's on-screen time is estimated from its length,
    /// so scenes can be blocked out and timed before any recording session.
    /// </summary>
    [CreateAssetMenu(menuName = "The Way Back/Narrative/Dialogue", fileName = "DLG_")]
    public class DialogueAsset : ScriptableObject
    {
        public string dialogueId;
        [TextArea(2, 4)] public string directorNotes;
        public List<DialogueLine> lines = new List<DialogueLine>();

        public float EstimateTotalSeconds()
        {
            float total = 0f;
            foreach (var line in lines) total += line.GetDuration() + line.pauseAfter;
            return total;
        }
    }

    [Serializable]
    public class DialogueLine
    {
        public CharacterProfile speaker;
        [TextArea(2, 5)] public string text;
        public AudioClip voiceClip;

        [Min(0f), Tooltip("0 = use the voice clip length, or estimate from the text.")]
        public float durationOverride;

        [Min(0f)] public float pauseAfter = 0.35f;

        [Range(0f, 1f), Tooltip("Playback volume of the voice clip on cinematic timelines (1 = as recorded). Lower for a weak, hoarse line recorded loud.")]
        public float voiceVolume = 1f;

        [Tooltip("Optional story flag set when this line starts.")]
        public string setFlag;

        public float GetDuration()
        {
            if (durationOverride > 0f) return durationOverride;
            if (voiceClip != null) return voiceClip.length;
            return EstimateReadingSeconds(text);
        }

        /// <summary>Comfortable subtitle reading time: ~2.7 words per second plus a short lead, minimum 1.4s.</summary>
        public static float EstimateReadingSeconds(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 1f;
            int words = text.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            return Mathf.Max(1.4f, 0.6f + words / 2.7f);
        }
    }
}
