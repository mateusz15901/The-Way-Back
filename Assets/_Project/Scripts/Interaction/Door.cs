using System;
using System.Collections;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Hinged door. Put this on the door root; assign "hinge" = the transform that rotates (pivot at the hinge edge).
    /// Can be locked, optionally openable with a key item; state is saved.
    /// Story scripts can also call Open()/Close()/SetLocked() (e.g. a door upstairs that closes by itself... because somebody closed it).
    /// </summary>
    public class Door : Interactable
    {
        [Header("Door")]
        [SerializeField] private Transform hinge;
        [SerializeField] private float openAngle = 100f;
        [SerializeField] private float openSeconds = 1.2f;
        [SerializeField] private bool startsOpen;
        [SerializeField] private bool locked;
        [SerializeField, Tooltip("Optional: item that unlocks it (consumed on use if 'consumeKey').")]
        private string keyItemId;
        [SerializeField] private bool consumeKey;
        [SerializeField] private string lockedHint = "It's locked.";
        [SerializeField] private string unlockedHint = "Unlocked.";

        [Header("Audio")]
        [SerializeField] private AudioClip openSound;
        [SerializeField] private AudioClip closeSound;
        [SerializeField] private AudioClip lockedSound;

        private bool _isOpen;
        private Quaternion _closedRotation;
        private Coroutine _motion;

        public bool IsOpen => _isOpen;
        public bool IsLocked => locked;

        private void Awake()
        {
            if (hinge == null) hinge = transform;
            _closedRotation = hinge.localRotation;
            SetOpen(startsOpen, instant: true);
        }

        public override string GetPrompt(Interactor interactor) => _isOpen ? "Close" : "Open";

        protected override void OnInteract(Interactor interactor)
        {
            if (locked)
            {
                if (!string.IsNullOrEmpty(keyItemId) && Inventory.Has(keyItemId))
                {
                    locked = false;
                    if (consumeKey) Inventory.Remove(keyItemId);
                    EventBus<HintRequested>.Raise(new HintRequested(unlockedHint));
                }
                else
                {
                    PlaySound(lockedSound);
                    EventBus<HintRequested>.Raise(new HintRequested(lockedHint));
                    return;
                }
            }
            SetOpen(!_isOpen, instant: false);
        }

        public void Open() => SetOpen(true, false);
        public void Close() => SetOpen(false, false);
        public void SetLocked(bool value) => locked = value;

        public void SetOpen(bool open, bool instant)
        {
            if (!instant && open == _isOpen) return;
            _isOpen = open;
            Quaternion target = open ? _closedRotation * Quaternion.Euler(0f, openAngle, 0f) : _closedRotation;

            if (_motion != null) StopCoroutine(_motion);
            if (instant || !isActiveAndEnabled)
            {
                hinge.localRotation = target;
                return;
            }
            PlaySound(open ? openSound : closeSound);
            _motion = StartCoroutine(Rotate(target));
        }

        private IEnumerator Rotate(Quaternion target)
        {
            Quaternion start = hinge.localRotation;
            for (float t = 0f; t < openSeconds; t += Time.deltaTime)
            {
                // Ease-in-out: doors are heavy.
                hinge.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, t / openSeconds));
                yield return null;
            }
            hinge.localRotation = target;
            _motion = null;
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null) Services.Get<AudioManager>()?.PlayAt(clip, transform.position, 0.8f, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        [Serializable] private struct State { public bool open; public bool locked; public bool used; }

        public override string CaptureState() =>
            JsonUtility.ToJson(new State { open = _isOpen, locked = locked, used = HasBeenUsed });

        public override void RestoreState(string json)
        {
            var state = JsonUtility.FromJson<State>(json);
            locked = state.locked;
            HasBeenUsed = state.used;
            SetOpen(state.open, instant: true);
        }
    }
}
