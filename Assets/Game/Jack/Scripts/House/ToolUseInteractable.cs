using System;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Something Jack can only deal with while carrying certain items: a rusted hinge pin that needs a hammer and a
    /// screwdriver, for example. Without them it only shows a thought; with them it plays a sound, fires
    /// <see cref="onCompleted"/> once and is done for good. The finished state is saved.
    /// <para>
    /// Don't use the base class's "Single Use" or "Set Flag On Use" here: those fire on every try, even a failed one.
    /// Use <see cref="completionFlag"/> instead.
    /// </para>
    /// </summary>
    public class ToolUseInteractable : Interactable
    {
        [Header("Tool use")]
        [SerializeField, Tooltip("Item ids (see PickupItem) Jack must be carrying.")] private string[] requiredItems = Array.Empty<string>();
        [SerializeField, TextArea] private string missingHint = "I need something to do that with.";
        [SerializeField, TextArea] private string doneHint;
        [SerializeField] private AudioClip useSound;
        [SerializeField] private AudioClip failSound;
        [SerializeField, Tooltip("Story flag set when it has been done.")] private string completionFlag;
        [SerializeField] private UnityEvent onCompleted = new UnityEvent();

        private bool _done;

        /// <summary>True once the job has been done.</summary>
        public bool IsDone => _done;

        public override bool CanInteract(Interactor interactor) => !_done && base.CanInteract(interactor);

        protected override void OnInteract(Interactor interactor)
        {
            if (_done) return;
            foreach (var item in requiredItems)
            {
                if (Inventory.Has(item)) continue;
                Play(failSound);
                if (!string.IsNullOrEmpty(missingHint)) EventBus<HintRequested>.Raise(new HintRequested(missingHint, 4f));
                return;
            }

            _done = true;
            if (!string.IsNullOrEmpty(completionFlag)) Services.Get<StoryState>()?.SetFlag(completionFlag);
            // An animated job plays its own sounds and calls Finish() when the hands are done; otherwise it all happens at once.
            if (PlayAnimation(useSound, Finish)) return;
            Play(useSound);
            Finish();
        }

        private void Finish()
        {
            if (!string.IsNullOrEmpty(doneHint)) EventBus<HintRequested>.Raise(new HintRequested(doneHint, 4f));
            Completed(restored: false);
            onCompleted.Invoke();
        }

        /// <summary>Override to play a first-person animation instead of finishing at once. Return true if it took over (and will call <paramref name="finished"/>).</summary>
        protected virtual bool PlayAnimation(AudioClip sound, Action finished) => false;

        /// <summary>Called once when the job is done, and again on load if it was done in the saved game.</summary>
        protected virtual void Completed(bool restored) { }

        protected void Play(AudioClip clip)
        {
            if (clip != null) Services.Get<AudioManager>()?.PlayAt(clip, transform.position, 0.8f, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        [Serializable] private struct State { public bool done; }

        public override string CaptureState() => JsonUtility.ToJson(new State { done = _done });

        public override void RestoreState(string json)
        {
            if (!JsonUtility.FromJson<State>(json).done) return;
            _done = true;
            Completed(restored: true);
        }
    }
}
