using System;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Core.Save;

namespace TheWayBack.Core.Triggers
{
    /// <summary>
    /// Generic "player walked in here" trigger. Fires a UnityEvent and can set a story flag.
    /// Requires a Collider with "Is Trigger" ticked. The player root must be tagged "Player".
    /// Add a SaveableEntity to remember that a one-shot trigger already fired.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PlayerTriggerVolume : MonoBehaviour, ISaveable
    {
        [SerializeField] private bool fireOnce = true;
        [SerializeField, Tooltip("Optional. Only fires if this story flag is set.")]
        private string requiredFlag;
        [SerializeField, Tooltip("Optional. Story flag set when it fires.")]
        private string setFlagOnEnter;
        [SerializeField] private UnityEvent onPlayerEnter = new UnityEvent();

        private bool _hasFired;

        protected virtual void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (fireOnce && _hasFired) return;

            var story = Services.Get<StoryState>();
            if (!string.IsNullOrEmpty(requiredFlag) && (story == null || !story.HasFlag(requiredFlag))) return;

            _hasFired = true;
            if (story != null && !string.IsNullOrEmpty(setFlagOnEnter)) story.SetFlag(setFlagOnEnter);
            OnPlayerEntered();
            onPlayerEnter.Invoke();
        }

        protected virtual void OnPlayerEntered() { }

        [Serializable] private struct State { public bool fired; }

        public string CaptureState() => JsonUtility.ToJson(new State { fired = _hasFired });
        public void RestoreState(string json) => _hasFired = JsonUtility.FromJson<State>(json).fired;
    }
}
