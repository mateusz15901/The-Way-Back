using UnityEngine;
using TheWayBack.Audio;

namespace TheWayOut.Jack.Barks
{
    /// <summary>
    /// Jack reacts when a <see cref="RandomSoundEmitter"/> plays (the creaks and thuds from the floor above).
    /// Put it next to the emitter and give it a <see cref="JackBark"/> to speak through (for its conditions).
    /// </summary>
    [RequireComponent(typeof(JackBark))]
    public class JackBarkOnSound : MonoBehaviour
    {
        [SerializeField] private RandomSoundEmitter emitter;

        private JackBark _bark;

        private void Awake()
        {
            _bark = GetComponent<JackBark>();
            if (emitter == null) emitter = GetComponent<RandomSoundEmitter>();
        }

        private void OnEnable() { if (emitter != null) emitter.Played += OnPlayed; }
        private void OnDisable() { if (emitter != null) emitter.Played -= OnPlayed; }

        private void OnPlayed(AudioClip clip, Vector3 position) => _bark.Say();
    }
}
