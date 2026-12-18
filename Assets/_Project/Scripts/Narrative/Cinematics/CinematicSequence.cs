using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using TheWayBack.Core;
using TheWayBack.Core.Flow;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Wraps a Timeline PlayableDirector as a story beat: locks player control while it plays, raises
    /// CinematicStateChanged, supports hold-to-skip, and can finish the segment when it ends.
    /// Set the director's "Play On Awake" OFF and "Wrap Mode" to None; this component starts it.
    /// </summary>
    [RequireComponent(typeof(PlayableDirector))]
    public class CinematicSequence : MonoBehaviour
    {
        public enum StartMode { Manual, OnSegmentStart }

        [SerializeField] private StartMode startMode = StartMode.OnSegmentStart;
        [SerializeField] private bool lockPlayerControl = true;
        [SerializeField, Tooltip("Advance to the next chapter segment when the timeline ends.")]
        private bool completeSegmentOnFinish = true;
        [SerializeField] private bool skippable = true;
        [SerializeField] private InputAction skipAction =
            new InputAction("SkipCinematic", InputActionType.Button, "<Keyboard>/space", "hold(duration=1)");
        [SerializeField] private UnityEvent onFinished = new UnityEvent();

        private PlayableDirector _director;
        private bool _playing;

        public bool IsPlaying => _playing;

        private void Awake()
        {
            _director = GetComponent<PlayableDirector>();
            _director.playOnAwake = false;
            if (skipAction.bindings.Count < 2) skipAction.AddBinding("<Gamepad>/start").WithInteraction("hold(duration=1)");
        }

        private void OnEnable()
        {
            EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
            _director.stopped += OnDirectorStopped;
            skipAction.performed += OnSkip;
        }

        private void OnDisable()
        {
            EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);
            _director.stopped -= OnDirectorStopped;
            skipAction.performed -= OnSkip;
            skipAction.Disable();
            if (_playing) EndCinematicState();
        }

        private void OnSegmentStarted(SegmentStarted evt)
        {
            if (startMode == StartMode.OnSegmentStart) Play();
        }

        public void Play()
        {
            if (_playing) return;
            _playing = true;
            if (lockPlayerControl) ControlLocks.Add(this);
            if (skippable) skipAction.Enable();
            EventBus<CinematicStateChanged>.Raise(new CinematicStateChanged(true));
            _director.time = 0;
            _director.Play();
        }

        /// <summary>Jumps to the end, evaluating the final frame so fades/flags at the end still apply.</summary>
        public void Skip()
        {
            if (!_playing) return;
            _director.time = _director.duration;
            _director.Evaluate();
            _director.Stop();
        }

        private void OnSkip(InputAction.CallbackContext _) => Skip();

        private void OnDirectorStopped(PlayableDirector director)
        {
            if (!_playing) return;
            EndCinematicState();
            onFinished.Invoke();

            if (completeSegmentOnFinish)
            {
                var segment = FindFirstObjectByType<SegmentController>();
                if (segment != null) segment.Complete();
                else Services.Get<GameFlowManager>()?.CompleteCurrentSegment();
            }
        }

        private void EndCinematicState()
        {
            _playing = false;
            skipAction.Disable();
            if (lockPlayerControl) ControlLocks.Remove(this);
            Services.Get<ISubtitleDisplay>()?.Hide();
            EventBus<CinematicStateChanged>.Raise(new CinematicStateChanged(false));
        }
    }
}
