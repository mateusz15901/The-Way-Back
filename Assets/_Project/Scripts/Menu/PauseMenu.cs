using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Core.Flow;

namespace TheWayBack.Menu
{
    /// <summary>
    /// The in-game Escape menu (Resume, Settings, Main Menu, Quit), in the main menu's look.
    /// <para>
    /// Spawns itself before the first scene loads from <c>Resources/TheWayBack/PauseMenu.prefab</c> (built by
    /// <c>Rebuild Placeholder Prefabs and Scenes</c>) and persists across scenes. Escape or the gamepad Start button
    /// opens it while a chapter segment is running (never in the main menu, never during a scene load).
    /// While open: <c>Time.timeScale</c> is 0 (so Timelines, dialogue timers and physics stop), audio is paused,
    /// player control is locked through <see cref="ControlLocks"/> and the cursor is shown.
    /// Escape / B on the first page resumes; on the Settings page they go back (handled by <see cref="MenuScreenManager"/>).
    /// </para>
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public const string ResourcePath = "TheWayBack/PauseMenu";

        [SerializeField] private MenuScreenManager screens;
        [SerializeField, Tooltip("Visual root, switched off while the menu is closed.")] private GameObject content;
        [SerializeField, Tooltip("Own EventSystem, only on while open so it never clashes with the main menu's.")] private GameObject eventSystem;
        [SerializeField] private GameObject firstSelected;

        private bool _open;
        private int _openedFrame = -1;
        private string _screenLastFrame;
        private float _previousTimeScale = 1f;
        private CursorLockMode _previousLock;
        private bool _previousCursorVisible;

        /// <summary>True while the menu is showing.</summary>
        public bool IsOpen => _open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Spawn()
        {
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning($"[PauseMenu] No prefab at Resources/{ResourcePath}. Run Tools > The Way Back > Rebuild Placeholder Prefabs and Scenes.");
                return;
            }
            var instance = Instantiate(prefab);
            instance.name = "[PauseMenu]";
            DontDestroyOnLoad(instance);
        }

        private void Awake()
        {
            SetVisible(false);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_open) Close(restoreCursor: false);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A new scene always starts running; the menu must never carry a frozen game across.
            if (_open) Close(restoreCursor: false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool openKey = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);

            if (!_open)
            {
                if (openKey && CanOpen()) Open();
                return;
            }

            bool closeKey = openKey || (pad != null && pad.buttonEast.wasPressedThisFrame);
            // Only resume from the first page. The snapshot is last frame's page, so the Escape that just
            // closed Settings (handled by MenuScreenManager earlier this frame) can't also resume.
            if (closeKey && Time.frameCount != _openedFrame && _screenLastFrame == "Main") Resume();
        }

        private void LateUpdate()
        {
            if (_open && screens != null) _screenLastFrame = screens.CurrentName;
        }

        private static bool CanOpen()
        {
            if (PauseState.OpeningBlocked) return false;
            var flow = Services.Get<GameFlowManager>();
            if (flow == null || !flow.InGame) return false;
            var loader = Services.Get<SceneLoader>();
            return loader == null || !loader.IsLoading;
        }

        /// <summary>Pauses the game and shows the menu.</summary>
        public void Open()
        {
            if (_open) return;
            _open = true;
            _openedFrame = Time.frameCount;
            _screenLastFrame = "Main";

            _previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            _previousLock = Cursor.lockState;
            _previousCursorVisible = Cursor.visible;

            screens?.ResetTo("Main");
            SetVisible(true);
            PauseState.Set(true);
            Time.timeScale = 0f;
            AudioListener.pause = true;
            ControlLocks.Add(this);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events != null && firstSelected != null) events.SetSelectedGameObject(firstSelected);
        }

        /// <summary>Hides the menu and carries on.</summary>
        public void Resume() => Close(restoreCursor: true);

        private void Close(bool restoreCursor)
        {
            if (!_open) return;
            _open = false;
            SetVisible(false);
            Time.timeScale = _previousTimeScale;
            AudioListener.pause = false;
            PauseState.Set(false);
            ControlLocks.Remove(this); // may re-lock the cursor through the player controller
            if (restoreCursor && ControlLocks.IsLocked)
            {
                Cursor.lockState = _previousLock;
                Cursor.visible = _previousCursorVisible;
            }
        }

        /// <summary>Opens the Settings page (button hook).</summary>
        public void OpenSettings() => screens?.Show("Settings");

        /// <summary>Leaves the chapter for the main menu (button hook). Progress up to the last autosave is kept.</summary>
        public void ReturnToMainMenu()
        {
            var flow = Services.Get<GameFlowManager>();
            Close(restoreCursor: false);
            flow?.ReturnToMainMenu();
        }

        /// <summary>Quits the game (button hook).</summary>
        public void Quit()
        {
            Close(restoreCursor: false);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetVisible(bool visible)
        {
            if (content != null) content.SetActive(visible);
            if (eventSystem != null) eventSystem.SetActive(visible);
        }
    }
}
