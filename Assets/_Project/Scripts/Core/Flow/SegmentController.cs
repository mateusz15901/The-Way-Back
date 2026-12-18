using UnityEngine;
using UnityEngine.Events;

namespace TheWayBack.Core.Flow
{
    /// <summary>
    /// One per chapter scene. The scene's "exit door": call <see cref="Complete"/> from a Timeline signal,
    /// a trigger volume, or a CinematicSequence when the segment is over, and the GameFlowManager loads the next one.
    /// </summary>
    public class SegmentController : MonoBehaviour
    {
        [SerializeField, Tooltip("Keep the screen black after loading; the scene fades in itself (e.g. eyes opening).")]
        private bool holdBlackOnStart;

        [SerializeField] private UnityEvent onSegmentStarted = new UnityEvent();
        [SerializeField] private UnityEvent onSegmentCompleting = new UnityEvent();

        private bool _completed;

        public bool HoldBlackOnStart => holdBlackOnStart;

        private void OnEnable() => EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        private void OnDisable() => EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);

        private void OnSegmentStarted(SegmentStarted evt) => onSegmentStarted.Invoke();

        public void Complete()
        {
            if (_completed) return;
            _completed = true;
            onSegmentCompleting.Invoke();

            var flow = Services.Get<GameFlowManager>();
            if (flow != null) flow.CompleteCurrentSegment();
            else Debug.LogWarning("[Segment] No GameFlowManager running; cannot advance. Is the Systems prefab generated?");
        }
    }
}
