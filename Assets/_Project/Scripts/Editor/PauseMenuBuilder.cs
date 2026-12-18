using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TheWayBack.Menu;
using static TheWayBack.EditorTools.GreyboxKit;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Builds the in-game Escape menu prefab (Resources/TheWayBack/PauseMenu.prefab) with the main menu's own look:
    /// same fonts, colours, entry style, hover effect and Settings screen, over the paused game.
    /// Pages: Main (Resume, Settings, Main Menu, Quit) and Settings. Behaviour lives in <see cref="PauseMenu"/>.
    /// </summary>
    internal static partial class MainMenuBuilder
    {
        private const string PausePrefabPath = ProjectPaths.Resources + "/PauseMenu.prefab";

        public static bool PauseMenuExists => AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefabPath) != null;

        public static void BuildPauseMenu()
        {
            ProjectPaths.EnsureFolder(GenFolder);
            ProjectPaths.EnsureFolder(ProjectPaths.Resources);
            LoadFonts();
            MakeSprites();

            var root = new GameObject("PauseMenu");
            var pause = root.AddComponent<PauseMenu>();
            var screens = root.AddComponent<MenuScreenManager>();

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(root.transform, false);

            var canvas = UICanvas(root.transform, "Pause Canvas", 500);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var ui = canvas.transform;

            // Look: the game stays faintly visible behind a dark wash, with the same left shade, vignette and bars.
            Pic(Stretch(ui, "Dim"), new Color(0f, 0f, 0f, 0.5f)).raycastTarget = true; // swallows clicks meant for the game
            Pic(Stretch(ui, "Vignette"), Color.white, _vignette);
            Pic(Rt(ui, "Left Shade", new Vector2(0f, 0f), new Vector2(0.7f, 1f)), new Color(0f, 0f, 0f, 0.9f), _gradient);
            Pic(Rt(ui, "Bar Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -46f), Vector2.zero, new Vector2(0.5f, 1f)), Color.black);
            Pic(Rt(ui, "Bar Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 46f), new Vector2(0.5f, 0f)), Color.black);

            // ---- Main page
            var main = Layer(ui, "Main");
            var titleRect = Rt(main, "Title", new Vector2(0.085f, 0.6f), new Vector2(0.75f, 0.8f));
            var title = Label(titleRect, "PAUSED", _display, 150, TextAnchor.MiddleLeft, Ink, 14f);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var subtitleRect = Rt(main, "Subtitle", new Vector2(0.088f, 0.545f), new Vector2(0.75f, 0.6f));
            Label(subtitleRect, "THE WAY OUT   /   CHAPTER ONE", _mono, 26, TextAnchor.MiddleLeft, Dim, 6f);
            Pic(Rt(subtitleRect, "Rule", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, -10f), new Vector2(240f, -8f), new Vector2(0f, 1f)), Blood);

            var list = Rt(main, "Entries", new Vector2(0.085f, 0.5f), new Vector2(0.085f, 0.5f), pivot: new Vector2(0f, 1f));
            list.anchoredPosition = new Vector2(0f, -10f);
            list.sizeDelta = new Vector2(560f, 340f);
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var resume = MenuEntry(list, "Resume", "RESUME");
            var settingsEntry = MenuEntry(list, "Settings", "SETTINGS");
            var mainMenu = MenuEntry(list, "MainMenu", "MAIN MENU");
            var quit = MenuEntry(list, "Quit", "QUIT");

            // ---- Settings page (the same screen as the main menu's)
            var settingsRoot = Layer(ui, "Settings");
            var settings = BuildSettings(settingsRoot, out var settingsFirst, out var settingsBack);

            // ---- Wiring
            UnityEventTools.AddPersistentListener(resume.onClick, pause.Resume);
            UnityEventTools.AddPersistentListener(settingsEntry.onClick, pause.OpenSettings);
            UnityEventTools.AddPersistentListener(mainMenu.onClick, pause.ReturnToMainMenu);
            UnityEventTools.AddPersistentListener(quit.onClick, pause.Quit);
            UnityEventTools.AddStringPersistentListener(settings.OnClose, screens.Show, "Main");
            UnityEventTools.AddPersistentListener(settingsBack.onClick, settings.Close);

            // Escape on Main is handled by PauseMenu (so the opening press can't close it again); Settings uses Back.
            SetScreens(screens, new[]
            {
                (name: "Main", group: main.GetComponent<CanvasGroup>(), first: resume.gameObject, back: (Button)null),
                (name: "Settings", group: settingsRoot.GetComponent<CanvasGroup>(), first: settingsFirst, back: settingsBack),
            });

            Set(pause, "screens", screens);
            Set(pause, "content", canvas.gameObject);
            Set(pause, "eventSystem", eventSystem);
            Set(pause, "firstSelected", resume.gameObject);

            PrefabUtility.SaveAsPrefabAsset(root, PausePrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Setup] Built " + PausePrefabPath);
        }
    }
}
