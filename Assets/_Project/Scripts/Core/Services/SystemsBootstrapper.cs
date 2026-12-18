using UnityEngine;

namespace TheWayBack.Core
{
    /// <summary>
    /// Spawns the persistent "[Systems]" prefab before the first scene loads, whichever scene you press Play in.
    /// This means every chapter scene can be opened and tested on its own in the editor.
    /// The prefab lives at Assets/_Project/Resources/TheWayBack/Systems.prefab.
    /// </summary>
    public static class SystemsBootstrapper
    {
        public const string SystemsResourcePath = "TheWayBack/Systems";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SpawnSystems()
        {
            var prefab = Resources.Load<GameObject>(SystemsResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning(
                    $"[TheWayBack] No Systems prefab found at Resources/{SystemsResourcePath}. " +
                    "Run Tools > The Way Back > Set Up Project to generate it.");
                return;
            }

            var instance = Object.Instantiate(prefab);
            instance.name = "[Systems]";
            Object.DontDestroyOnLoad(instance);
        }
    }
}
