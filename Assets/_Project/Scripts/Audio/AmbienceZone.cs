using UnityEngine;
using TheWayBack.Core;

namespace TheWayBack.Audio
{
    /// <summary>
    /// Sets the ambience bed when the scene starts and/or when the player enters this trigger.
    /// Use one with "applyOnStart" per scene for the base ambience, and trigger zones for rooms.
    /// </summary>
    public class AmbienceZone : MonoBehaviour
    {
        [SerializeField] private AudioClip ambience;
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [SerializeField, Min(0f)] private float fadeSeconds = 2f;
        [SerializeField] private bool applyOnStart;

        private void Start()
        {
            if (applyOnStart) Apply();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player")) Apply();
        }

        public void Apply() => Services.Get<AudioManager>()?.SetAmbience(ambience, volume, fadeSeconds);
    }
}
