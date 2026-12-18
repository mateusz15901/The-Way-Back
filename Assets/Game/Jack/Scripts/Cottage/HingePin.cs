using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>A hinge pin on the bedroom door. Needs the screwdriver; hides itself once knocked out.</summary>
    public class HingePin : Interactable
    {
        [SerializeField] private HingeDoor door;
        [SerializeField] private string toolItemId = "screwdriver";

        public override string GetPrompt(Interactor interactor) => "Knock out the pin";

        protected override void OnInteract(Interactor interactor)
        {
            if (!Inventory.Has(toolItemId))
            {
                CottageDirector.Hint("It won't budge by hand. I need something flat and hard.");
                return;
            }

            gameObject.SetActive(false);
            if (door != null) door.PinRemoved();
        }
    }
}
