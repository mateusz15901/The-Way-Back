using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Player;

namespace TheWayOut.Jack.Barks
{
    /// <summary>Jack reacts the first times he switches the torch on (the set's play limit decides how many).</summary>
    public class JackBarkOnFlashlight : MonoBehaviour
    {
        [SerializeField] private JackBarkSet set;

        private Flashlight _flashlight;
        private bool _wasOn = true; // ignore a torch that's already on when the scene (or a save) loads

        private void Update()
        {
            if (_flashlight == null)
            {
                _flashlight = FindFirstObjectByType<Flashlight>();
                if (_flashlight == null) return;
                _wasOn = _flashlight.IsOn;
            }

            bool on = _flashlight.IsOn;
            if (on && !_wasOn)
            {
                var player = Services.Get<JackBarkPlayer>();
                if (player != null)
                {
                    player.Say(set);
                    if (player.IsUsedUp(set)) enabled = false;
                }
            }
            _wasOn = on;
        }
    }
}
