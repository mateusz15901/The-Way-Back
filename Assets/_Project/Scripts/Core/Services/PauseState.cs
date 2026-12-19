using System;

namespace TheWayBack.Core
{
    /// <summary>
    /// Whether the in-game pause menu is open. Set by <c>TheWayBack.Menu.PauseMenu</c>; read by anything that
    /// must not act while the game is paused (e.g. the cinematic scene skipper).
    /// </summary>
    public static class PauseState
    {
        /// <summary>True while the pause menu is open (Time.timeScale is 0 and audio is paused).</summary>
        public static bool IsPaused { get; private set; }

        /// <summary>Set by a full-screen overlay (e.g. the death screen) to stop the pause menu opening over it.</summary>
        public static bool OpeningBlocked { get; set; }

        /// <summary>Raised when <see cref="IsPaused"/> changes.</summary>
        public static event Action<bool> Changed;

        public static void Set(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            Changed?.Invoke(paused);
        }
    }
}
