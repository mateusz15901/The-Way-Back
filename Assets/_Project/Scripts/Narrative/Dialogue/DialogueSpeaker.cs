using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Marks where a character's voice comes from in the scene (put it on the character's head bone or placeholder).
    /// The DialogueRunner plays that character's voice clips through this AudioSource, so lines are positional.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class DialogueSpeaker : MonoBehaviour
    {
        [SerializeField] private CharacterProfile character;

        private static readonly Dictionary<CharacterProfile, DialogueSpeaker> Speakers = new Dictionary<CharacterProfile, DialogueSpeaker>();

        public AudioSource Source { get; private set; }
        public CharacterProfile Character => character;

        private void Awake() => Source = GetComponent<AudioSource>();

        private void OnEnable()
        {
            if (character != null) Speakers[character] = this;
        }

        private void OnDisable()
        {
            if (character != null && Speakers.TryGetValue(character, out var s) && s == this) Speakers.Remove(character);
        }

        public static DialogueSpeaker Find(CharacterProfile profile)
        {
            if (profile == null) return null;
            return Speakers.TryGetValue(profile, out var speaker) && speaker != null ? speaker : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Speakers.Clear();
    }
}
