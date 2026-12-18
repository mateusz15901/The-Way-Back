using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Core;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Plays a dialogue from a UnityEvent (trigger volume, interactable, Timeline signal) or when the segment starts.
    /// </summary>
    public class DialogueTrigger : MonoBehaviour
    {
        [SerializeField] private DialogueAsset dialogue;
        [SerializeField] private bool playOnSegmentStart;
        [SerializeField, Min(0f)] private float delaySeconds;
        [SerializeField] private bool lockPlayerControl;
        [SerializeField] private bool playOnce = true;
        [SerializeField] private UnityEvent onFinished = new UnityEvent();

        private bool _played;

        private void OnEnable() => EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        private void OnDisable() => EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);

        private void OnSegmentStarted(SegmentStarted evt)
        {
            if (playOnSegmentStart) Play();
        }

        public void Play()
        {
            if (playOnce && _played) return;
            _played = true;
            if (delaySeconds > 0f) Invoke(nameof(PlayNow), delaySeconds);
            else PlayNow();
        }

        private void PlayNow()
        {
            var runner = Services.Get<DialogueRunner>();
            if (runner == null) return;
            runner.Play(dialogue, () => onFinished.Invoke(), lockPlayerControl);
        }
    }
}
