using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core
{
    /// <summary>
    /// Reference-counted "player control is blocked" state.
    /// Cinematics, dialogue, notes, menus and loading each add their own owner object,
    /// so one system releasing its lock never re-enables control another system still needs blocked.
    /// </summary>
    public static class ControlLocks
    {
        private static readonly HashSet<object> Owners = new HashSet<object>();

        /// <summary>Invoked with true when control becomes locked, false when fully released.</summary>
        public static event Action<bool> Changed;

        public static bool IsLocked => Owners.Count > 0;

        public static void Add(object owner)
        {
            if (owner == null) return;
            bool wasLocked = IsLocked;
            Owners.Add(owner);
            if (!wasLocked && IsLocked) Changed?.Invoke(true);
        }

        public static void Remove(object owner)
        {
            if (owner == null) return;
            bool wasLocked = IsLocked;
            Owners.Remove(owner);
            if (wasLocked && !IsLocked) Changed?.Invoke(false);
        }

        /// <summary>Releases every lock. Called on scene changes so a destroyed owner can't leave the player stuck.</summary>
        public static void Clear()
        {
            bool wasLocked = IsLocked;
            Owners.Clear();
            if (wasLocked) Changed?.Invoke(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Owners.Clear();
            Changed = null;
        }
    }
}
