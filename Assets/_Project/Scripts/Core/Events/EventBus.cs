using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core
{
    /// <summary>
    /// Type-safe, allocation-free global event channel. Use small structs as event payloads.
    /// <code>
    /// EventBus&lt;CinematicStateChanged&gt;.Subscribe(OnCinematic);
    /// EventBus&lt;CinematicStateChanged&gt;.Raise(new CinematicStateChanged(true));
    /// </code>
    /// Always unsubscribe in OnDisable/OnDestroy.
    /// </summary>
    public static class EventBus<T> where T : struct
    {
        private static Action<T> _handlers;
        private static bool _registeredForReset;

        public static void Subscribe(Action<T> handler)
        {
            if (!_registeredForReset)
            {
                EventBusRegistry.RegisterReset(Reset);
                _registeredForReset = true;
            }
            _handlers -= handler; // prevent double subscription
            _handlers += handler;
        }

        public static void Unsubscribe(Action<T> handler) => _handlers -= handler;

        public static void Raise(T evt) => _handlers?.Invoke(evt);

        private static void Reset()
        {
            _handlers = null;
            _registeredForReset = false;
        }
    }

    internal static class EventBusRegistry
    {
        private static readonly List<Action> Resets = new List<Action>();

        public static void RegisterReset(Action reset) => Resets.Add(reset);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAll()
        {
            foreach (var reset in Resets) reset();
            Resets.Clear();
        }
    }
}
