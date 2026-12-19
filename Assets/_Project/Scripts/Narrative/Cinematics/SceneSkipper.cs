using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using TheWayBack.Core;
using TheWayBack.Core.Flow;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Press Right Arrow to skip the current cinematic chapter segment (scenes 01-06) and go straight to the next one.
    /// Never skips a playable segment (<see cref="ChapterSegment.isPlayable"/>, e.g. Jack's scene 07) or the main menu.
    /// <para>
    /// A skip quickly fades all audio out, pauses every Timeline in the scene, stops the scene's AudioSources,
    /// resets <see cref="Time.timeScale"/>, hides subtitles, then completes the segment through the normal
    /// <see cref="SegmentController"/> / <see cref="GameFlowManager"/> path, so the usual fade-to-black,
    /// story flags and autosave all still happen.
    /// </para>
    /// <para>
    /// Spawns itself before the first scene loads (no prefab or scene setup needed). On by default in the editor and
    /// in Development builds, off in release builds. Override with the scripting defines
    /// <c>TWB_SCENE_SKIP_ALWAYS</c> (on everywhere) or <c>TWB_SCENE_SKIP_OFF</c> (off everywhere),
    /// or set <see cref="Enabled"/> from code (e.g. an options menu).
    /// </para>
    /// </summary>
    public class SceneSkipper : MonoBehaviour
    {
        /// <summary>Master switch. Defaults to true in the editor and Development builds, false in release builds.</summary>
        public static bool Enabled { get; set; } = DefaultEnabled;

        /// <summary>Show the small "Press → to skip" hint at the start of each skippable segment.</summary>
        public static bool ShowHint { get; set; } = true;

        private const float AudioFadeOutSeconds = 0.3f;
        private const float AudioFadeInSeconds = 0.5f;
        private const float DebounceSeconds = 0.75f;
        private const float HintVisibleSeconds = 4f;
        private const float HintFadeSeconds = 1f;
        private const string HintText = "Press \u2192 to skip";

        private static bool DefaultEnabled
        {
            get
            {
#if TWB_SCENE_SKIP_OFF
                return false;
#elif TWB_SCENE_SKIP_ALWAYS
                return true;
#else
                return Application.isEditor || Debug.isDebugBuild;
#endif
            }
        }

        private bool _skipping;
        private float _ignoreUntil;
        private float _segmentStartedAt = -100f;
        private GUIStyle _hintStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Spawn()
        {
            Enabled = DefaultEnabled;
            var go = new GameObject("[SceneSkipper]");
            DontDestroyOnLoad(go);
            go.AddComponent<SceneSkipper>();
        }

        private void OnEnable() => EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        private void OnDisable() => EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);

        private void OnSegmentStarted(SegmentStarted evt)
        {
            _segmentStartedAt = Time.unscaledTime;
            // A press carried over from the previous scene must not skip this one too.
            _ignoreUntil = Mathf.Max(_ignoreUntil, Time.unscaledTime + DebounceSeconds);
        }

        private void Update()
        {
            if (!Enabled || _skipping || PauseState.IsPaused) return;
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.rightArrowKey.wasPressedThisFrame) return;
            if (Time.unscaledTime < _ignoreUntil || !CanSkipNow()) return;

            _ignoreUntil = Time.unscaledTime + DebounceSeconds;
            StartCoroutine(SkipRoutine());
        }

        /// <summary>True when a cinematic segment is running and no scene load is in progress.</summary>
        public static bool CanSkipNow()
        {
            var flow = Services.Get<GameFlowManager>();
            if (flow == null || !flow.InGame || flow.CurrentSegment.isPlayable) return false;
            var loader = Services.Get<SceneLoader>();
            return loader == null || !loader.IsLoading;
        }

        private IEnumerator SkipRoutine()
        {
            _skipping = true;
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            string skippedSegment = Services.Get<GameFlowManager>()?.CurrentSegment?.segmentId;
            Debug.Log($"[SceneSkipper] Skipping segment '{skippedSegment}'.");

            // 1. Short audio fade so voice/music/SFX don't cut with a click.
            float startVolume = AudioListener.volume;
            for (float t = 0f; t < AudioFadeOutSeconds; t += Time.unscaledDeltaTime)
            {
                AudioListener.volume = Mathf.Lerp(startVolume, 0f, t / AudioFadeOutSeconds);
                yield return null;
            }
            AudioListener.volume = 0f;

            // 2. Freeze the scene: pause Timelines (keeps their last frame, so no end-of-timeline signals fire)
            //    and stop the scene's own audio. Persistent [Systems] audio is left alone.
            foreach (var director in FindObjectsByType<PlayableDirector>(FindObjectsSortMode.None))
                if (director.gameObject.scene == scene && director.state == PlayState.Playing) director.Pause();
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (source.gameObject.scene == scene) source.Stop();
            Services.Get<ISubtitleDisplay>()?.Hide();
            Time.timeScale = 1f;

            // 3. Leave through the normal exit so flags, autosave and the fade-to-black match a regular transition.
            var segment = FindFirstObjectByType<SegmentController>();
            if (segment != null) segment.Complete();
            else Services.Get<GameFlowManager>()?.CompleteCurrentSegment();

            // 4. Wait for the next scene, then bring the sound back.
            var loader = Services.Get<SceneLoader>();
            if (loader != null && loader.IsLoading)
                while (loader != null && loader.IsLoading) yield return null;
            else
                Debug.LogWarning("[SceneSkipper] No scene load started; is the Systems prefab generated?");

            Time.timeScale = 1f;
            for (float t = 0f; t < AudioFadeInSeconds; t += Time.unscaledDeltaTime)
            {
                AudioListener.volume = Mathf.Lerp(0f, startVolume, t / AudioFadeInSeconds);
                yield return null;
            }
            AudioListener.volume = startVolume;
            _ignoreUntil = Mathf.Max(_ignoreUntil, Time.unscaledTime + DebounceSeconds);
            _skipping = false;
        }

        private void OnGUI()
        {
            if (!Enabled || !ShowHint || _skipping || !CanSkipNow()) return;
            float age = Time.unscaledTime - _segmentStartedAt;
            if (age > HintVisibleSeconds + HintFadeSeconds) return;
            float alpha = age <= HintVisibleSeconds ? 1f : 1f - (age - HintVisibleSeconds) / HintFadeSeconds;

            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight };
            }
            _hintStyle.fontSize = Mathf.RoundToInt(Screen.height * 0.022f);

            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.55f * alpha);
            float margin = Screen.height * 0.04f;
            GUI.Label(new Rect(0f, 0f, Screen.width - margin, Screen.height - margin), HintText, _hintStyle);
            GUI.color = previous;
        }

        private void OnDestroy()
        {
            // Never leave the game muted if this object goes away mid-skip.
            if (_skipping) AudioListener.volume = 1f;
        }
    }
}
