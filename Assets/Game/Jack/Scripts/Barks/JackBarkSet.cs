using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Narrative;

namespace TheWayOut.Jack.Barks
{
    /// <summary>
    /// A group of short spoken reactions from Jack for one situation (a locked door, a noise upstairs, his ribs hurting).
    /// Each play picks one line. Lines reuse <see cref="DialogueLine"/>, so a line without a voice clip is subtitles only.
    /// Played by <see cref="JackBarkPlayer"/>, which applies the cooldown and play limit kept here.
    /// </summary>
    [CreateAssetMenu(menuName = "The Way Out/Jack/Bark Set", fileName = "BARK_")]
    public class JackBarkSet : ScriptableObject
    {
        /// <summary>How the next line is chosen.</summary>
        public enum Order
        {
            /// <summary>Random, never the same line twice in a row.</summary>
            Shuffle,
            /// <summary>First to last, then holds on the last line. For reactions that escalate.</summary>
            InOrder,
        }

        [TextArea(2, 4)] public string directorNotes;
        public Order order = Order.Shuffle;

        [Min(0f), Tooltip("Seconds before this set can play again.")]
        public float cooldownSeconds = 8f;

        [Min(0), Tooltip("Most times this set plays in a playthrough (saved). 0 = no limit.")]
        public int maxPlays;

        [Range(0f, 1f), Tooltip("Chance it plays when triggered. Below 1 keeps frequent triggers from feeling mechanical.")]
        public float chance = 1f;

        [Min(0f), Tooltip("If Jack can't speak right now (a cinematic, a note on screen, another line), keep it waiting this long. 0 = drop it.")]
        public float waitIfBusySeconds;

        public List<DialogueLine> lines = new List<DialogueLine>();
    }
}
