using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core.Flow;
using TheWayBack.Core.Save;

namespace TheWayBack.Core.UI
{
    /// <summary>
    /// Main-menu actions: New Game / Continue / Quit. Wire buttons to these public methods.
    /// Continue is hidden when there is no save, and keyboard focus starts on the first available entry.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button continueButton;
        [SerializeField] private GameObject firstSelected;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var saves = Services.Get<SaveManager>();
            bool hasSave = saves != null && saves.HasAnySave();
            if (continueButton != null)
            {
                continueButton.interactable = hasSave;
                continueButton.gameObject.SetActive(hasSave);
            }

            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            GameObject focus = hasSave && continueButton != null ? continueButton.gameObject : firstSelected;
            if (eventSystem != null && focus != null) eventSystem.SetSelectedGameObject(focus);
        }

        /// <summary>
        /// Optional hook: when set, New Game calls it with the "really start" action instead of starting at once
        /// (used by the backstory cards in TheWayBack.Narrative). The hook must call the action to begin the game.
        /// </summary>
        public static System.Action<System.Action> NewGameHook;

        public void NewGame()
        {
            var flow = Services.Get<GameFlowManager>();
            if (flow == null) return;
            if (NewGameHook != null) NewGameHook(flow.StartNewGame);
            else flow.StartNewGame();
        }

        public void Continue()
        {
            var flow = Services.Get<GameFlowManager>();
            if (flow != null && !flow.ContinueGame()) Debug.LogWarning("[Menu] No save to continue from.");
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
