using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// The fuse box in the cellar. The house is dark until the trip switch is thrown; the clunk is heard upstairs
    /// (the watcher pauses) but costs nothing. Turns on every light under <see cref="lightsRoot"/>.
    /// </summary>
    public class PowerSwitch : Interactable
    {
        [SerializeField] private GameObject lightsRoot;
        [SerializeField] private StealthWatcher watcher;
        [SerializeField] private AudioClip clunk;

        private bool _on;

        public override string GetPrompt(Interactor interactor) => _on ? "Fuse box" : "Throw the trip switch";

        public override bool CanInteract(Interactor interactor) => !_on && base.CanInteract(interactor);

        protected override void OnInteract(Interactor interactor)
        {
            if (_on) return;
            _on = true;
            if (lightsRoot != null) lightsRoot.SetActive(true);
            CottageDirector.PlayAt(clunk, transform.position, 1f);
            if (watcher != null) watcher.NoteDownstairsNoise();
            CottageDirector.Hint("The lights come on. Somewhere above, a floorboard creaks.");
        }
    }
}
