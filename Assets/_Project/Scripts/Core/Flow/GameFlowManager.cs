using UnityEngine;
using UnityEngine.SceneManagement;
using TheWayBack.Core.Save;

namespace TheWayBack.Core.Flow
{
    /// <summary>
    /// Owns "where are we in the story": current chapter, current segment, story flags and play time.
    /// Scenes never load each other directly; they call <see cref="CompleteCurrentSegment"/> (usually through
    /// their <see cref="SegmentController"/>) and this class decides what comes next.
    /// Lives on the persistent Systems prefab.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        [SerializeField] private GameCatalog catalog;

        public StoryState Story { get; } = new StoryState();
        public GameCatalog Catalog => catalog;
        public ChapterDefinition CurrentChapter => catalog != null ? catalog.GetChapter(_chapterIndex) : null;
        public ChapterSegment CurrentSegment => CurrentChapter != null ? CurrentChapter.GetSegment(_segmentIndex) : null;
        public float PlayTimeSeconds { get; set; }
        public bool InGame => CurrentSegment != null;

        private int _chapterIndex = -1;
        private int _segmentIndex = -1;

        private SceneLoader Loader => Services.Get<SceneLoader>();
        private SaveManager Saves => Services.Get<SaveManager>();

        private void Awake()
        {
            Services.Register(this);
            Services.Register(Story);
        }

        private void OnDestroy()
        {
            Services.Unregister(this);
            Services.Unregister(Story);
        }

        private void Start()
        {
            // Editor convenience: pressing Play inside a chapter scene behaves as if the player arrived there.
            if (catalog == null) return;
            string activeScene = SceneManager.GetActiveScene().name;
            if (catalog.TryFindScene(activeScene, out int chapter, out int segment))
            {
                _chapterIndex = chapter;
                _segmentIndex = segment;
                OnSegmentReady(restoreFromCache: false, autosave: false);
                var fader = Services.Get<ScreenFader>();
                var controller = FindFirstObjectByType<SegmentController>();
                if (fader != null && (controller == null || !controller.HoldBlackOnStart))
                    fader.FadeFromBlack(CurrentSegment.fadeInSeconds);
            }
            else
            {
                Services.Get<ScreenFader>()?.FadeFromBlack(1f);
            }
        }

        private void Update()
        {
            if (InGame && !(Loader != null && Loader.IsLoading)) PlayTimeSeconds += Time.unscaledDeltaTime;
        }

        // ---------------------------------------------------------------- public API

        public void StartNewGame()
        {
            Story.Clear();
            PlayTimeSeconds = 0f;
            Saves?.ClearWorldState();
            GoToSegment(0, 0, loadingScreen: true);
        }

        /// <summary>Loads the newest save. Returns false if none exists.</summary>
        public bool ContinueGame()
        {
            var saves = Saves;
            if (saves == null || !saves.TryLoadMostRecent(out int slot, out SaveData data)) return false;
            LoadFromSave(slot, data);
            return true;
        }

        public void LoadFromSave(int slot, SaveData data)
        {
            int chapter = catalog.IndexOfChapter(data.chapterId);
            int segment = chapter >= 0 ? catalog.GetChapter(chapter).IndexOfSegment(data.segmentId) : -1;
            if (segment < 0)
            {
                Debug.LogError($"[GameFlow] Save refers to unknown chapter/segment '{data.chapterId}/{data.segmentId}'.");
                return;
            }

            Story.LoadFrom(data.story);
            PlayTimeSeconds = data.playTimeSeconds;
            Saves.SetWorldState(data.world);

            _chapterIndex = chapter;
            _segmentIndex = segment;
            var target = CurrentSegment;
            Loader.Load(target.sceneName, 1f, target.fadeInSeconds, () =>
            {
                OnSegmentReady(restoreFromCache: true, autosave: false);
                EventBus<GameLoaded>.Raise(new GameLoaded(slot));
            }, loadingScreen: true);
        }

        /// <summary>Called by a segment when it has finished (cinematic ended, player reached the exit...).</summary>
        public void CompleteCurrentSegment()
        {
            if (Loader != null && Loader.IsLoading) return;

            var chapter = CurrentChapter;
            if (chapter == null)
            {
                ReturnToMainMenu();
                return;
            }

            Story.SetFlag($"{chapter.chapterId}.{CurrentSegment.segmentId}_complete");

            if (_segmentIndex + 1 < chapter.segments.Count)
            {
                GoToSegment(_chapterIndex, _segmentIndex + 1);
            }
            else
            {
                Story.SetFlag($"{chapter.chapterId}_complete");
                if (_chapterIndex + 1 < catalog.chapters.Count) GoToSegment(_chapterIndex + 1, 0);
                else ReturnToMainMenu(); // End of available content.
            }
        }

        public void GoToSegment(int chapterIndex, int segmentIndex, bool loadingScreen = false)
        {
            var chapter = catalog.GetChapter(chapterIndex);
            var segment = chapter != null ? chapter.GetSegment(segmentIndex) : null;
            if (segment == null)
            {
                Debug.LogError($"[GameFlow] No segment {segmentIndex} in chapter {chapterIndex}.");
                return;
            }

            float fadeOut = CurrentSegment?.fadeOutSeconds ?? 1f;
            Saves?.CaptureSceneToWorldState();

            _chapterIndex = chapterIndex;
            _segmentIndex = segmentIndex;
            Loader.Load(segment.sceneName, fadeOut, segment.fadeInSeconds, () => OnSegmentReady(restoreFromCache: true), loadingScreen);
        }

        public void ReturnToMainMenu()
        {
            _chapterIndex = -1;
            _segmentIndex = -1;
            Loader.Load(catalog.mainMenuScene, 1.5f, 1.5f);
        }

        // ---------------------------------------------------------------- internals

        private void OnSegmentReady(bool restoreFromCache, bool autosave = true)
        {
            var chapter = CurrentChapter;
            var segment = CurrentSegment;
            if (restoreFromCache) Saves?.RestoreSceneFromWorldState();

            EventBus<SegmentStarted>.Raise(new SegmentStarted(chapter.chapterId, segment.segmentId, segment.isPlayable));

            if (autosave && segment.autosaveOnEnter) Saves?.Autosave(checkpointId: "segment_start");
        }
    }
}
