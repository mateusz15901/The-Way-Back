using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Phone
{
    /// <summary>
    /// The interactable part of a landline: look at it, press Interact, and its <see cref="PhoneCall"/> plays.
    /// Use the base class fields for the prompt, single use and the story flag. Needs a Collider.
    /// </summary>
    public class LandlinePhone : Interactable
    {
        [SerializeField] private PhoneCall call;

        public override bool CanInteract(Interactor interactor) =>
            base.CanInteract(interactor) && call != null && !call.IsRunning;

        protected override void OnInteract(Interactor interactor) => call.Begin();
    }
}
