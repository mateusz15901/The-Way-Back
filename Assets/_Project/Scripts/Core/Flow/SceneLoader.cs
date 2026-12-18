using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheWayBack.Core.Flow
{
    /// <summary>
    /// Loads scenes behind a fade to black. Persistent systems live on the DontDestroyOnLoad "[Systems]" object,
    /// so each chapter scene is loaded in Single mode and only contains its own content.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        public bool IsLoading { get; private set; }

        /// <summary>Invoked after the new scene is loaded and initialised, while the screen is still black.</summary>
        public event Action<Scene> SceneReady;

        private void Awake() => Services.Register(this);
        private void OnDestroy() => Services.Unregister(this);

        /// <param name="onReadyWhileBlack">Runs after the scene loads but before fading in (restore saves here).</param>
        public void Load(string sceneName, float fadeOutSeconds, float fadeInSeconds, Action onReadyWhileBlack = null)
        {
            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] Ignoring request for '{sceneName}': a load is already in progress.");
                return;
            }
            StartCoroutine(LoadRoutine(sceneName, fadeOutSeconds, fadeInSeconds, onReadyWhileBlack));
        }

        private IEnumerator LoadRoutine(string sceneName, float fadeOut, float fadeIn, Action onReadyWhileBlack)
        {
            IsLoading = true;
            ControlLocks.Add(this);

            var fader = Services.Get<ScreenFader>();
            if (fader != null) yield return fader.FadeToBlack(fadeOut);

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                Debug.LogError($"[SceneLoader] Scene '{sceneName}' could not be loaded. Is it in the build scene list?");
                ControlLocks.Remove(this);
                IsLoading = false;
                yield break;
            }
            while (!operation.isDone) yield return null;

            // Locks owned by objects of the old scene are gone now.
            ControlLocks.Clear();
            ControlLocks.Add(this);

            // Let Awake/Start of the new scene run before restoring state.
            yield return null;

            Scene scene = SceneManager.GetActiveScene();
            onReadyWhileBlack?.Invoke();
            SceneReady?.Invoke(scene);

            ControlLocks.Remove(this);
            IsLoading = false;

            // Segments that open on a black screen (e.g. the rescue sequence) fade in themselves.
            var segment = FindFirstObjectByType<SegmentController>();
            bool holdBlack = segment != null && segment.HoldBlackOnStart;
            if (fader != null && !holdBlack) fader.FadeFromBlack(fadeIn);
        }
    }
}
