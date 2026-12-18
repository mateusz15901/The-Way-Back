using System.Collections;
using UnityEngine;
using TheWayBack.Core;

namespace TheWayBack.Audio
{
    /// <summary>
    /// Plays a random clip from a list at random intervals, from random points around it.
    /// Used for "somebody else is here": footsteps upstairs, a distant door, the house settling.
    /// Optionally only active while a story flag is (or isn't) set.
    /// </summary>
    public class RandomSoundEmitter : MonoBehaviour
    {
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private Vector2 intervalSeconds = new Vector2(12f, 30f);
        [SerializeField] private Vector2 volumeRange = new Vector2(0.4f, 0.8f);
        [SerializeField] private Vector2 pitchRange = new Vector2(0.92f, 1.05f);
        [SerializeField, Min(0f)] private float positionJitterRadius = 3f;
        [SerializeField] private float maxDistance = 30f;
        [SerializeField, Tooltip("Optional: only plays while this story flag is set.")]
        private string requiredFlag;
        [SerializeField, Tooltip("Optional: stops playing once this story flag is set.")]
        private string stopFlag;

        /// <summary>Raised each time a sound plays (clip, world position), e.g. so the player character can react to it.</summary>
        public event System.Action<AudioClip, Vector3> Played;

        private void OnEnable() => StartCoroutine(Loop());

        private IEnumerator Loop()
        {
            while (enabled)
            {
                yield return new WaitForSeconds(Random.Range(intervalSeconds.x, intervalSeconds.y));
                if (CanPlay()) PlayOne();
            }
        }

        private bool CanPlay()
        {
            if (clips == null || clips.Length == 0) return false;
            var story = Services.Get<StoryState>();
            if (!string.IsNullOrEmpty(requiredFlag) && (story == null || !story.HasFlag(requiredFlag))) return false;
            if (!string.IsNullOrEmpty(stopFlag) && story != null && story.HasFlag(stopFlag)) return false;
            return true;
        }

        public void PlayOne()
        {
            var audio = Services.Get<AudioManager>();
            if (audio == null) return;
            Vector2 offset = Random.insideUnitCircle * positionJitterRadius;
            Vector3 position = transform.position + new Vector3(offset.x, 0f, offset.y);
            var clip = clips[Random.Range(0, clips.Length)];
            audio.PlayAt(clip, position,
                Random.Range(volumeRange.x, volumeRange.y), Random.Range(pitchRange.x, pitchRange.y),
                minDistance: 2f, maxDistance: maxDistance);
            Played?.Invoke(clip, position);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, positionJitterRadius);
        }
    }
}
