namespace TheWayBack.Interaction
{
    /// <summary>Anything the player can use by looking at it and pressing Interact.</summary>
    public interface IInteractable
    {
        /// <summary>Short verb shown on screen, e.g. "Open", "Read", "Take". Return null for no prompt.</summary>
        string GetPrompt(Interactor interactor);

        bool CanInteract(Interactor interactor);

        void Interact(Interactor interactor);
    }

    /// <summary>Raised whenever the object under the player's crosshair changes.</summary>
    public readonly struct InteractionFocusChanged
    {
        public readonly IInteractable Target;
        public readonly string Prompt;

        public InteractionFocusChanged(IInteractable target, string prompt)
        {
            Target = target;
            Prompt = prompt;
        }
    }
}
