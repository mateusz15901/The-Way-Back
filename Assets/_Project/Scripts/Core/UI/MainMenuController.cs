using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core.Flow;
using TheWayBack.Core.Save;

namespace TheWayBack.Core.UI
{
    /// <summary>Placeholder front end: New Game / Continue / Quit. Wire buttons to these public methods.</summary>
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private Button continueButton;
        [SerializeField] private GameObject firstSelected;

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var saves = Services.Get<SaveManager>();
            if (continueButton != null) continueButton.interactable = saves != null && saves.HasAnySave();

            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem != null && firstSelected != null) eventSystem.SetSelectedGameObject(firstSelected);
        }

        public void NewGame() => Services.Get<GameFlowManager>()?.StartNewGame();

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
