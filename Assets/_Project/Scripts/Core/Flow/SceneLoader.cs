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

        /// <param name="loadingScreen">Show the full loading screen with a progress bar (new game / continue).</param>
        /// <param name="onReadyWhileBlack">Runs after the scene loads but before fading in (restore saves here).</param>
        public void Load(string sceneName, float fadeOutSeconds, float fadeInSeconds, Action onReadyWhileBlack = null, bool loadingScreen = false)
        {
            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] Ignoring request for '{sceneName}': a load is already in progress.");
                return;
            }
            StartCoroutine(LoadRoutine(sceneName, fadeOutSeconds, fadeInSeconds, onReadyWhileBlack, loadingScreen));
        }

        private IEnumerator LoadRoutine(string sceneName, float fadeOut, float fadeIn, Action onReadyWhileBlack, bool loadingScreen)
        {
            IsLoading = true;
            ControlLocks.Add(this);
            LoadTrace.Begin(sceneName);

            var fader = Services.Get<ScreenFader>();
            if (fader != null) yield return fader.FadeToBlack(fadeOut);

            LoadingScreen screen = null;
            float shownAt = Time.unscaledTime;
            if (loadingScreen)
            {
                screen = LoadingScreen.Instance;
                yield return screen.Show();
                screen.Report(0.03f, "Opening the road");
                yield return null;
            }

            LoadTrace.Step("LoadSceneAsync starting");
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                Debug.LogError($"[SceneLoader] Scene '{sceneName}' could not be loaded. Is it in the build scene list?");
                if (screen != null) yield return screen.Hide(0.4f);
                ControlLocks.Remove(this);
                IsLoading = false;
                yield break;
            }

            if (screen != null)
            {
                // Hold activation at 90% so the bar can show real progress, then switch. Only in builds: in the editor,
                // holding a heavy scene half-loaded has been suspected in editor crashes at ~5%, so there it loads straight through.
                bool hold = !Application.isEditor;
                operation.allowSceneActivation = !hold;
                screen.Report(0.05f, "Loading scene, models and textures");
                float nextLog = 0f;
                while (operation.progress < 0.9f && !operation.isDone)
                {
                    if (operation.progress >= nextLog) { LoadTrace.Step($"scene load progress {operation.progress:0.00}"); nextLog += 0.1f; }
                    screen.Report(0.05f + 0.55f * (operation.progress / 0.9f), null);
                    yield return null;
                }
                LoadTrace.Step("scene data loaded, activating");
                screen.Report(0.60f, "Building the world");
                operation.allowSceneActivation = true;
            }
            while (!operation.isDone) yield return null;
            LoadTrace.Step("scene activated");

            // Locks owned by objects of the old scene are gone now.
            ControlLocks.Clear();
            ControlLocks.Add(this);

            // Let Awake/Start of the new scene run before restoring state.
            yield return null;

            if (screen != null)
            {
                // Do NOT call Shader.WarmupAllShaders() here: it compiles every loaded shader, including
                // URP/Terrain/Shader Graph fallback shaders whose keyword spaces do not match, and floods the
                // console with "State comes from an incompatible keyword space" errors.
                screen.Report(0.68f, "Compiling shaders");
                yield return null; yield return null;
                screen.Report(0.82f, "Preparing materials and audio");
                yield return null;
                var unload = Resources.UnloadUnusedAssets();
                while (!unload.isDone)
                {
                    screen.Report(0.82f + 0.08f * unload.progress, null);
                    yield return null;
                }
                System.GC.Collect();
                screen.Report(0.92f, "Restoring your progress");
                yield return null;
            }

            Scene scene = SceneManager.GetActiveScene();
            LoadTrace.Step("restoring state (onReadyWhileBlack)");
            onReadyWhileBlack?.Invoke();
            SceneReady?.Invoke(scene);
            LoadTrace.Step("state restored");

            if (screen != null)
            {
                // Let the first frames of the new scene settle, and keep the screen long enough to feel intentional.
                screen.Report(0.97f, "Almost there");
                for (int i = 0; i < 20; i++) yield return null;
                while (Time.unscaledTime - shownAt < 4.5f) yield return null;
                screen.Report(1f, "Ready");
                while (!screen.IsFull) yield return null;
                yield return new WaitForSecondsRealtime(0.35f);
            }

            ControlLocks.Remove(this);
            IsLoading = false;

            // Segments that open on a black screen (e.g. the rescue sequence) fade in themselves.
            var segment = FindFirstObjectByType<SegmentController>();
            bool holdBlack = segment != null && segment.HoldBlackOnStart;
            if (fader != null && !holdBlack) fader.FadeFromBlack(fadeIn);
            if (screen != null) yield return screen.Hide();
        }
    }
}
