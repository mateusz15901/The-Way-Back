using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Interaction;
using TheWayBack.Player;

namespace TheWayOut.Jack.Barks
{
    /// <summary>
    /// Makes Jack react with a <see cref="JackBarkSet"/> when <see cref="Say"/> is called. Wire <see cref="Say"/> to any
    /// UnityEvent: an interactable's On Interact, a Drawer's events, a PlayerTriggerVolume's On Player Enter.
    /// Optional conditions keep the line truthful (only after a locked door stayed locked, only when it's dark).
    /// </summary>
    public class JackBark : MonoBehaviour
    {
        /// <summary>Door state a door line needs, checked after the door has handled the interaction.</summary>
        public enum DoorCondition { Any, StillLocked, Unlocked }

        [SerializeField] private JackBarkSet set;
        [SerializeField, Min(0f), Tooltip("Small pause before he speaks, so the line lands after the sound of the action.")]
        private float delaySeconds = 0.25f;

        [Header("Conditions (optional)")]
        [SerializeField] private Door door;
        [SerializeField] private DoorCondition doorCondition;
        [SerializeField, Tooltip("Only when Jack has no torch, or it's switched off.")]
        private bool onlyInTheDark;
        [SerializeField, Tooltip("Only while this story flag is set.")] private string requiredFlag;
        [SerializeField, Tooltip("Never once this story flag is set.")] private string blockedByFlag;

        private Flashlight _flashlight;

        public JackBarkSet Set => set;

        /// <summary>Asks Jack to react, if the conditions hold.</summary>
        public void Say()
        {
            if (!ConditionsHold()) return;
            if (delaySeconds > 0f) { CancelInvoke(nameof(SayNow)); Invoke(nameof(SayNow), delaySeconds); }
            else SayNow();
        }

        private void SayNow()
        {
            if (ConditionsHold()) Services.Get<JackBarkPlayer>()?.Say(set);
        }

        private bool ConditionsHold()
        {
            if (door != null)
            {
                if (doorCondition == DoorCondition.StillLocked && !door.IsLocked) return false;
                if (doorCondition == DoorCondition.Unlocked && door.IsLocked) return false;
            }

            if (onlyInTheDark)
            {
                if (_flashlight == null) _flashlight = FindFirstObjectByType<Flashlight>();
                if (_flashlight != null && _flashlight.IsOn) return false;
            }

            var story = Services.Get<StoryState>();
            if (!string.IsNullOrEmpty(requiredFlag) && (story == null || !story.HasFlag(requiredFlag))) return false;
            if (!string.IsNullOrEmpty(blockedByFlag) && story != null && story.HasFlag(blockedByFlag)) return false;
            return true;
        }
    }
}
