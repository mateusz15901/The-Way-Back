using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core
{
    /// <summary>
    /// Minimal service locator for the game's long-lived systems (save, flow, audio, fader...).
    /// Systems register themselves in Awake and unregister in OnDestroy.
    /// Kept deliberately small: anything scene-specific should use serialized references instead.
    /// </summary>
    public static class Services
    {
        private static readonly Dictionary<Type, object> Registry = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            Registry[typeof(T)] = service;
        }

        public static void Unregister<T>(T service) where T : class
        {
            if (Registry.TryGetValue(typeof(T), out var existing) && ReferenceEquals(existing, service))
                Registry.Remove(typeof(T));
        }

        public static T Get<T>() where T : class
        {
            if (!Registry.TryGetValue(typeof(T), out var service)) return null;

            // Destroyed UnityEngine.Objects compare equal to null; treat them as missing.
            if (service is UnityEngine.Object unityObject && unityObject == null)
            {
                Registry.Remove(typeof(T));
                return null;
            }

            return (T)service;
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            service = Get<T>();
            return service != null;
        }

        // Supports "Enter Play Mode Options" with domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Registry.Clear();
    }
}
