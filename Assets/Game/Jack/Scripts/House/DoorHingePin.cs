using System;
using UnityEngine;
using TheWayOut.Jack.Survival;

namespace TheWayOut.Jack.House
{
    /// <summary>One hinge pin of a <see cref="PinnedDoor"/>. Needs the tools; once knocked out the pin disappears.</summary>
    public class DoorHingePin : ToolUseInteractable
    {
        [SerializeField] private PinnedDoor door;

        /// <summary>Screwdriver on the pin, hammer taps it out (see <see cref="HandStage.KnockPin"/>).</summary>
        protected override bool PlayAnimation(AudioClip sound, Action finished)
            => HandStage.Instance != null && HandStage.Instance.KnockPin(transform, sound, finished);

        protected override void Completed(bool restored)
        {
            gameObject.SetActive(false);
            if (door != null) door.PinRemoved(restored);
        }
    }
}
