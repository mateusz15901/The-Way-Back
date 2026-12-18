using System;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Core;
using TheWayBack.Core.Save;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// General-purpose interactable: shows a prompt, fires a UnityEvent, optionally sets a story flag
    /// and can be single-use. Subclass it for specific behaviour (Door, PickupItem, ReadableNote).
    /// Requires a Collider on this object or a child.
    /// </summary>
    public class Interactable : MonoBehaviour, IInteractable, ISaveable
    {
        [SerializeField] protected string prompt = "Examine";
        [SerializeField] protected bool singleUse;
        [SerializeField, Tooltip("Optional: only interactable while this story flag is set.")]
        protected string requiredFlag;
        [SerializeField, Tooltip("Optional: story flag set when used.")]
        protected string setFlagOnUse;
        [SerializeField, Tooltip("Optional: hint text shown when used, e.g. a thought: \"The window's been boarded from outside.\"")]
        [TextArea] protected string hintOnUse;
        [SerializeField] protected UnityEvent onInteract = new UnityEvent();

        protected bool HasBeenUsed { get; set; }

        public virtual string GetPrompt(Interactor interactor) => prompt;

        public virtual bool CanInteract(Interactor interactor)
        {
            if (!isActiveAndEnabled) return false;
            if (singleUse && HasBeenUsed) return false;
            if (string.IsNullOrEmpty(requiredFlag)) return true;
            var story = Services.Get<StoryState>();
            return story != null && story.HasFlag(requiredFlag);
        }

        public void Interact(Interactor interactor)
        {
            HasBeenUsed = true;
            if (!string.IsNullOrEmpty(setFlagOnUse)) Services.Get<StoryState>()?.SetFlag(setFlagOnUse);
            if (!string.IsNullOrEmpty(hintOnUse)) EventBus<HintRequested>.Raise(new HintRequested(hintOnUse, 4f));
            OnInteract(interactor);
            onInteract.Invoke();
        }

        protected virtual void OnInteract(Interactor interactor) { }

        // ------------------------------------------------------------ saving

        [Serializable] private struct BaseState { public bool used; }

        public virtual string CaptureState() => JsonUtility.ToJson(new BaseState { used = HasBeenUsed });
        public virtual void RestoreState(string json) => HasBeenUsed = JsonUtility.FromJson<BaseState>(json).used;
    }
}
