using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>One hinge pin of a <see cref="PinnedDoor"/>. Needs the tools; once knocked out the pin disappears.</summary>
    public class DoorHingePin : ToolUseInteractable
    {
        [SerializeField] private PinnedDoor door;

        protected override void Completed(bool restored)
        {
            gameObject.SetActive(false);
            if (door != null) door.PinRemoved(restored);
        }
    }
}
