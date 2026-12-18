using UnityEngine;
using TheWayBack.Core;

namespace TheWayOut.Jack.Barks
{
    /// <summary>
    /// Has Jack say something on his own after a while: his first words once he can move, checking his pockets,
    /// and now and then his injuries. Starts counting when the scene's segment starts.
    /// Missed attempts (he was busy) are simply retried at the next interval; the set's play limit ends it.
    /// </summary>
    public class JackBarkTimer : MonoBehaviour
    {
        [SerializeField] private JackBarkSet set;
        [SerializeField, Min(0f), Tooltip("Seconds after the segment starts before the first attempt.")]
        private float firstDelaySeconds = 10f;
        [SerializeField, Tooltip("Seconds between later attempts (random in range). (0, 0) = only once.")]
        private Vector2 repeatSeconds;
        [SerializeField, Tooltip("Optional: only while this story flag is set.")] private string requiredFlag;
        [SerializeField, Tooltip("Optional: stops once this story flag is set.")] private string stopFlag;

        private float _nextAt = float.PositiveInfinity;
        private bool _started;

        private void OnEnable() => EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        private void OnDisable() => EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);

        private void OnSegmentStarted(SegmentStarted evt) => Begin();

        /// <summary>Starts the timer by hand (for a scene played without a segment controller).</summary>
        public void Begin()
        {
            if (_started) return;
            _started = true;
            _nextAt = Time.time + firstDelaySeconds;
        }

        private void Update()
        {
            // The segment event can fire before this object is enabled; don't wait for it forever.
            if (!_started && Time.timeSinceLevelLoad > 1.5f) Begin();
            if (Time.time < _nextAt) return;

            var player = Services.Get<JackBarkPlayer>();
            var story = Services.Get<StoryState>();
            bool stopped = !string.IsNullOrEmpty(stopFlag) && story != null && story.HasFlag(stopFlag);
            if (player == null || stopped || player.IsUsedUp(set)) { enabled = false; return; }

            bool allowed = string.IsNullOrEmpty(requiredFlag) || (story != null && story.HasFlag(requiredFlag));
            if (allowed) player.Say(set);

            if (repeatSeconds.y <= 0f && player.IsUsedUp(set)) { enabled = false; return; }
            _nextAt = Time.time + (repeatSeconds.y > 0f ? Random.Range(repeatSeconds.x, repeatSeconds.y) : 3f);
        }
    }
}
