using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Props
{
    /// <summary>
    /// A drawer that slides out and back. It can be stuck (won't open). Fires events for the first time it opens and
    /// each time Jack tries a stuck one, so reactions and clues can hang off it. State is saved.
    /// Put it on the drawer's root; "slide" is the part that moves (along its local -Z, towards the player).
    /// </summary>
    public class Drawer : Interactable
    {
        [Header("Drawer")]
        [SerializeField] private Transform slide;
        [SerializeField] private float openDistance = 0.28f;
        [SerializeField] private float openSeconds = 0.35f;
        [SerializeField] private bool stuck;

        [Header("Lock")]
        [SerializeField, Tooltip("Optional: while locked, the drawer opens only if Jack carries this item (see PickupItem).")] private string keyItemId;
        [SerializeField] private bool locked;
        [SerializeField] private string lockedHint = "Locked.";
        [SerializeField] private string unlockedHint = "The key turns.";

        [Header("Audio")]
        [SerializeField] private AudioClip openSound;
        [SerializeField] private AudioClip closeSound;
        [SerializeField] private AudioClip stuckSound;

        [Header("Events")]
        [SerializeField] private UnityEvent onFirstOpened = new UnityEvent();
        [SerializeField] private UnityEvent onTriedStuck = new UnityEvent();

        private bool _open;
        private bool _openedBefore;
        private Vector3 _closedPosition;
        private Coroutine _motion;

        public bool IsOpen => _open;
        public bool IsStuck => stuck;
        public bool IsLocked => locked;

        private void Awake()
        {
            if (slide == null) slide = transform;
            _closedPosition = slide.localPosition;
        }

        public override string GetPrompt(Interactor interactor) => _open ? "Close" : "Open";

        protected override void OnInteract(Interactor interactor)
        {
            if (locked)
            {
                if (!string.IsNullOrEmpty(keyItemId) && Inventory.Has(keyItemId))
                {
                    locked = false;
                    EventBus<HintRequested>.Raise(new HintRequested(unlockedHint));
                }
                else
                {
                    Play(stuckSound);
                    EventBus<HintRequested>.Raise(new HintRequested(lockedHint));
                    onTriedStuck.Invoke();
                    return;
                }
            }
            if (stuck)
            {
                Play(stuckSound);
                onTriedStuck.Invoke();
                return;
            }
            SetOpen(!_open, instant: false);
            if (_open && !_openedBefore)
            {
                _openedBefore = true;
                onFirstOpened.Invoke();
            }
        }

        /// <summary>Frees (or jams) the drawer from a script.</summary>
        public void SetStuck(bool value) => stuck = value;

        public void SetOpen(bool open, bool instant)
        {
            _open = open;
            Vector3 target = open ? _closedPosition + slide.localRotation * Vector3.back * openDistance : _closedPosition;
            if (_motion != null) StopCoroutine(_motion);
            if (instant || !isActiveAndEnabled) { slide.localPosition = target; return; }
            Play(open ? openSound : closeSound);
            _motion = StartCoroutine(Move(target));
        }

        private IEnumerator Move(Vector3 target)
        {
            Vector3 start = slide.localPosition;
            for (float t = 0f; t < openSeconds; t += Time.deltaTime)
            {
                slide.localPosition = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / openSeconds));
                yield return null;
            }
            slide.localPosition = target;
            _motion = null;
        }

        private void Play(AudioClip clip)
        {
            if (clip != null) Services.Get<AudioManager>()?.PlayAt(clip, transform.position, 0.7f, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        [Serializable] private struct State { public bool open; public bool openedBefore; public bool stuck; public bool locked; public bool used; }

        public override string CaptureState() =>
            JsonUtility.ToJson(new State { open = _open, openedBefore = _openedBefore, stuck = stuck, locked = locked, used = HasBeenUsed });

        public override void RestoreState(string json)
        {
            var state = JsonUtility.FromJson<State>(json);
            _openedBefore = state.openedBefore;
            stuck = state.stuck;
            locked = state.locked;
            HasBeenUsed = state.used;
            SetOpen(state.open, instant: true);
        }
    }
}
