using UnityEngine;
using TheWayBack.Core.Save;

namespace TheWayBack.Core.Triggers
{
    /// <summary>Autosaves when the player enters. Use sparingly at natural pauses in tension.</summary>
    public class Checkpoint : PlayerTriggerVolume
    {
        [SerializeField] private string checkpointId = "checkpoint";

        protected override void OnPlayerEntered()
        {
            var saves = Services.Get<SaveManager>();
            if (saves != null) saves.Autosave(checkpointId);
        }
    }
}
