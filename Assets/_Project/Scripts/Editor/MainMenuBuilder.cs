using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TheWayBack.Chapter01;
using TheWayBack.Core.UI;
using TheWayBack.Menu;
using static TheWayBack.EditorTools.GreyboxKit;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Builds 00_MainMenu: a slow walk along the dark, wet forest road from the opening drive (same generated road
    /// and forest, plus rain, fog and an occasional car's headlights passing), under a left-aligned title and menu
    /// with Main, Settings and Credits screens. Called from <see cref="Chapter01SceneBuilder"/> on Rebuild.
    ///
    /// Scene contents: Menu Camera (MenuCameraDrift), Environment (forest road, weather, passing headlights),
    /// [MenuAudio], [MainMenu] (MainMenuController, MenuScreenManager, MenuIntro), EventSystem, Menu Canvas.
    /// </summary>
    internal static partial class MainMenuBuilder
    {
        private const string GenFolder = ProjectPaths.Root + "/Art/Generated/Menu";
        private const string BebasPath = "Assets/Game/Blake/Fonts/BebasNeue-Regular.ttf";
        private const string MonoPath = "Assets/Game/Blake/Fonts/CourierPrime-Regular.ttf";
        private const string DronePath = "Assets/Game/Blake/Audio/Music/MUS_TitleDrone_glueIsobar_CC0.ogg";
        private const int Seed = 4021;

        private static readonly Color Ink = new Color(0.96f, 0.94f, 0.9f);
        private static readonly Color Dim = new Color(0.58f, 0.57f, 0.54f);
        private static readonly Color Faint = new Color(0.4f, 0.39f, 0.37f);
        private static readonly Color Blood = new Color(0.62f, 0.13f, 0.1f);

        private static Font _display, _mono;
        private static Sprite _vignette, _gradient;

        public static void Build()
        {
            ProjectPaths.EnsureFolder(GenFolder);
            LoadFonts();
            MakeSprites();
            var uiSounds = MakeUiSounds();

            BuildWorld(out var drift);
            BuildAudio(uiSounds);
            BuildUi(drift);
        }

        // ------------------------------------------------------------------ world

        private static void BuildWorld(out MenuCameraDrift drift)
        {
            Color fog = new Color(0.04f, 0.048f, 0.06f);
            Chapter01SceneBuilder.Lighting(new Color(0.02f, 0.024f, 0.03f), fog, 0.042f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.03f, 0.038f, 0.052f);
            RenderSettings.ambientEquatorColor = new Color(0.018f, 0.022f, 0.028f);
            RenderSettings.ambientGroundColor = new Color(0.006f, 0.006f, 0.007f);

            var env = new GameObject("--- Environment ---").transform;
            RenderingSetup.AddGlobalVolume(env);
            if (RenderingSetup.DriveProfile != null)
                RenderingSetup.AddSceneVolume(env, RenderingSetup.DriveProfile, "Volume (night grade)");

            var moon = Group(env, "Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.85f);
            moon.intensity = 0.05f;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.Euler(35f, 160f, 0f);

            // The same generated forest road as the opening drive, with its own mesh asset (the drive rebuilds its own).
            var site = new ForestRoadBuilder.CrashSite { flatFrom = -1f, flatTo = -1f };
            var road = Group(env, "Road Path").AddComponent<RoadPath>();
            road.SetPoints(ForestRoadBuilder.GeneratePath(380f, site, Seed, 90f), 1f);
            var treeSpots = new System.Collections.Generic.List<(Vector3 position, Quaternion rotation, float scale, bool dead)>();
            var forestRoad = Group(env, "Forest Road").transform;
            ForestRoadBuilder.Build(forestRoad, road, site, Seed, GenFolder + "/MenuForestRoad.asset", treeSpots);
            // Real spruce models instead of the procedural trees; only those near the road (the fog hides the rest).
            var nearTrees = treeSpots.FindAll(t => NearRoad(road, t.position));
            PlaceModelTrees(Group(forestRoad, "Model Trees").transform, road, nearTrees);

            // Camera.
            var cameraGo = new GameObject("Menu Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.fieldOfView = 54f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 150f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = fog;
            cameraGo.AddComponent<AudioListener>();
            RenderingSetup.EnablePostProcessing(camera);
            drift = cameraGo.AddComponent<MenuCameraDrift>();
            Set(drift, "road", road);

            // Weather travels with the camera.
            Chapter01SceneBuilder.Rain(cameraGo.transform, new Vector3(0f, 9f, 12f), new Vector2(22f, 28f), 1600);
            Chapter01SceneBuilder.GroundMist(cameraGo.transform);
            var mist = cameraGo.transform.Find("Ground Mist");
            if (mist != null) mist.localPosition = new Vector3(0f, -1.0f, 24f);

            // A car now and then, lights and engine only.
            var rig = Group(env, "Passing Car (lights + engine)");
            var lights = new[]
            {
                SpotLight(rig.transform, "Headlight_L", new Vector3(-0.72f, 0f, 0f), new Vector3(3f, 0f, 0f), new Color(0.92f, 0.95f, 1f), 0f, 70f, 55f, LightShadows.None),
                SpotLight(rig.transform, "Headlight_R", new Vector3(0.72f, 0f, 0f), new Vector3(3f, 0f, 0f), new Color(0.92f, 0.95f, 1f), 0f, 70f, 55f, LightShadows.None),
            };
            var engine = rig.AddComponent<AudioSource>();
            engine.clip = PlaceholderAudioGenerator.Load("amb_engine_loop");
            engine.loop = true;
            engine.playOnAwake = false;
            engine.volume = 0f;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.maxDistance = 90f;
            var pass = rig.AddComponent<MenuHeadlightPass>();
            Set(pass, "drift", drift);
            Set(pass, "road", road);
            Set(pass, "engine", engine);
            Set(pass, "lights", new Object[] { lights[0], lights[1] });
        }

        internal static bool NearRoad(RoadPath road, Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < road.Count; i += 2)
            {
                var d = road[i] - p;
                d.y = 0f;
                best = Mathf.Min(best, d.sqrMagnitude);
            }
            return best < TreeMaxDistance * TreeMaxDistance;
        }

        private static void BuildAudio(AudioClip[] ui)
        {
            var go = new GameObject("[MenuAudio]");
            var audio = go.AddComponent<MenuAudio>();
            Set(audio, "music", AssetDatabase.LoadAssetAtPath<AudioClip>(DronePath));
            Set(audio, "rain", PlaceholderAudioGenerator.Load("amb_rain_loop"));
            Set(audio, "hover", ui[0]);
            Set(audio, "click", ui[1]);
            Set(audio, "back", ui[2]);
        }

        // ------------------------------------------------------------------ UI

        private static void BuildUi(MenuCameraDrift drift)
        {
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetAsLastSibling();

            var canvas = UICanvas(null, "Menu Canvas", 0);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var root = canvas.transform;

            // Look: dark gradient from the left for legibility, vignette, thin cinematic bars.
            Pic(Stretch(root, "Vignette"), Color.white, _vignette);
            var gradient = Rt(root, "Left Shade", new Vector2(0f, 0f), new Vector2(0.7f, 1f));
            Pic(gradient, new Color(0f, 0f, 0f, 0.9f), _gradient);
            Pic(Rt(root, "Bar Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -46f), Vector2.zero, new Vector2(0.5f, 1f)), Color.black);
            Pic(Rt(root, "Bar Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 46f), new Vector2(0.5f, 0f)), Color.black);

            var menu = new GameObject("[MainMenu]").AddComponent<MainMenuController>();
            var screens = menu.gameObject.AddComponent<MenuScreenManager>();
            var intro = menu.gameObject.AddComponent<MenuIntro>();

            // ---- Main screen
            var main = Layer(root, "Main");
            var titleGroup = Rt(main, "Title", new Vector2(0.085f, 0.6f), new Vector2(0.75f, 0.8f));
            var titleCg = titleGroup.gameObject.AddComponent<CanvasGroup>();
            var title = Label(titleGroup, "THE WAY OUT", _display, 190, TextAnchor.MiddleLeft, Ink, 14f);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var titleSpacing = titleGroup.GetComponent<LetterSpacing>();

            var subtitleRect = Rt(main, "Subtitle", new Vector2(0.088f, 0.545f), new Vector2(0.75f, 0.6f));
            var subtitleCg = subtitleRect.gameObject.AddComponent<CanvasGroup>();
            Label(subtitleRect, "CHAPTER ONE   /   THE DISAPPEARANCE", _mono, 26, TextAnchor.MiddleLeft, Dim, 6f);
            var rule = Rt(subtitleRect, "Rule", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, -10f), new Vector2(240f, -8f), new Vector2(0f, 1f));
            Pic(rule, Blood);

            var list = Rt(main, "Entries", new Vector2(0.085f, 0.14f), new Vector2(0.4f, 0.5f), pivot: new Vector2(0f, 1f));
            list.anchorMin = new Vector2(0.085f, 0.5f);
            list.anchorMax = new Vector2(0.085f, 0.5f);
            list.pivot = new Vector2(0f, 1f);
            list.anchoredPosition = new Vector2(0f, -10f);
            list.sizeDelta = new Vector2(560f, 420f);
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var cont = MenuEntry(list, "Continue", "CONTINUE");
            var newGame = MenuEntry(list, "NewGame", "NEW GAME");
            var settingsEntry = MenuEntry(list, "Settings", "SETTINGS");
            var creditsEntry = MenuEntry(list, "Credits", "CREDITS");
            var quit = MenuEntry(list, "Quit", "QUIT");

            var footer = Rt(main, "Footer", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(120f, 60f), new Vector2(-120f, 100f), new Vector2(0.5f, 0f));
            Label(footer, "EARLY BUILD  -  ART AND AUDIO ARE PLACEHOLDERS", _mono, 18, TextAnchor.LowerRight, Faint, 3f);

            // ---- Settings screen
            var settingsRoot = Layer(root, "Settings");
            var settings = BuildSettings(settingsRoot, out var settingsFirst, out var settingsBack);

            // ---- Credits screen
            var creditsRoot = Layer(root, "Credits");
            Pic(Stretch(creditsRoot, "Backdrop"), new Color(0f, 0f, 0f, 0.93f)).raycastTarget = true;
            var heading = Rt(creditsRoot, "Heading", new Vector2(0.18f, 0.9f), new Vector2(0.82f, 0.97f));
            Label(heading, "CREDITS", _display, 64, TextAnchor.MiddleCenter, Ink, 10f);
            var viewport = Rt(creditsRoot, "Viewport", new Vector2(0.18f, 0.16f), new Vector2(0.82f, 0.88f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var body = Rt(viewport, "Body", new Vector2(0f, 1f), new Vector2(1f, 1f), pivot: new Vector2(0.5f, 1f));
            var bodyText = Label(body, "", _mono, 24, TextAnchor.UpperCenter, new Color(0.82f, 0.82f, 0.8f), 0f);
            var creditsBack = FooterButton(creditsRoot, "Back", "BACK", new Vector2(0.5f, 0f), new Vector2(0f, 90f), TextAnchor.MiddleCenter);
            var credits = creditsRoot.gameObject.AddComponent<CreditsScreen>();
            Set(credits, "panel", creditsRoot.gameObject);
            Set(credits, "body", bodyText);
            Set(credits, "backButton", creditsBack.gameObject);
            Set(credits, "manageVisibility", false);

            // ---- Wiring
            UnityEventTools.AddPersistentListener(newGame.onClick, menu.NewGame);
            UnityEventTools.AddPersistentListener(cont.onClick, menu.Continue);
            UnityEventTools.AddPersistentListener(quit.onClick, menu.Quit);
            UnityEventTools.AddStringPersistentListener(settingsEntry.onClick, screens.Show, "Settings");
            UnityEventTools.AddStringPersistentListener(creditsEntry.onClick, screens.Show, "Credits");
            UnityEventTools.AddStringPersistentListener(creditsBack.onClick, screens.Show, "Main");
            UnityEventTools.AddStringPersistentListener(settings.OnClose, screens.Show, "Main");
            UnityEventTools.AddPersistentListener(settingsBack.onClick, settings.Close);
            Set(menu, "continueButton", cont);
            Set(menu, "firstSelected", newGame.gameObject);

            SetScreens(screens, new[]
            {
                (name: "Main", group: main.GetComponent<CanvasGroup>(), first: newGame.gameObject, back: (Button)null),
                (name: "Settings", group: settingsRoot.GetComponent<CanvasGroup>(), first: settingsFirst, back: settingsBack),
                (name: "Credits", group: creditsRoot.GetComponent<CanvasGroup>(), first: creditsBack.gameObject, back: creditsBack),
            });

            // ---- Intro cover and loop cover (both black, never block clicks)
            var loopCover = CoverGroup(root, "Loop Cover", 0f);
            var introCover = CoverGroup(root, "Intro Cover", 1f);
            Set(drift, "loopCover", loopCover);
            Set(intro, "cover", introCover);
            Set(intro, "title", titleCg);
            Set(intro, "titleSpacing", titleSpacing);
            Set(intro, "subtitle", subtitleCg);
            Set(intro, "entries", new Object[]
            {
                cont.GetComponent<CanvasGroup>(), newGame.GetComponent<CanvasGroup>(), settingsEntry.GetComponent<CanvasGroup>(),
                creditsEntry.GetComponent<CanvasGroup>(), quit.GetComponent<CanvasGroup>(),
            });
        }

        private static void SetScreens(MenuScreenManager manager, (string name, CanvasGroup group, GameObject first, Button back)[] screens)
        {
            var so = new SerializedObject(manager);
            var array = so.FindProperty("screens");
            array.arraySize = screens.Length;
            for (int i = 0; i < screens.Length; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("name").stringValue = screens[i].name;
                element.FindPropertyRelative("group").objectReferenceValue = screens[i].group;
                element.FindPropertyRelative("firstSelected").objectReferenceValue = screens[i].first;
                element.FindPropertyRelative("backButton").objectReferenceValue = screens[i].back;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CanvasGroup CoverGroup(Transform parent, string name, float alpha)
        {
            var rect = Stretch(parent, name);
            Pic(rect, Color.black);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = alpha;
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        /// <summary>A full-screen layer the screen manager fades in and out.</summary>
        private static RectTransform Layer(Transform parent, string name)
        {
            var rect = Stretch(parent, name + " Screen");
            rect.gameObject.AddComponent<CanvasGroup>();
            return rect;
        }

        /// <summary>One entry of the main list: accent line, label, glow. Returns its Button.</summary>
        private static Button MenuEntry(Transform parent, string name, string text)
        {
            var rect = Rt(parent, "Entry_" + name, Vector2.zero, Vector2.one);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            rect.gameObject.AddComponent<CanvasGroup>();
            var glow = Pic(rect, new Color(1f, 1f, 1f, 0f));
            glow.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = glow;
            button.transition = Selectable.Transition.None;

            var line = Rt(rect, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            line.sizeDelta = new Vector2(24f, 2f);
            line.anchoredPosition = new Vector2(2f, 0f);
            Pic(line, Blood);
            line.localScale = new Vector3(0f, 1f, 1f);

            var label = Rt(rect, "Label", Vector2.zero, Vector2.one, new Vector2(40f, 0f), Vector2.zero);
            var labelText = Label(label, text, _display, 44, TextAnchor.MiddleLeft, Dim, 5f);

            AddFx(rect.gameObject, labelText, line, glow, true);
            return button;
        }

        private static void AddFx(GameObject target, Text label, RectTransform accent, Image glow, bool playClick)
        {
            var fx = target.AddComponent<MenuButtonFx>();
            Set(fx, "label", label);
            Set(fx, "accentLine", accent);
            Set(fx, "glow", glow);
            Set(fx, "playClick", playClick);
        }

        private static Button FooterButton(Transform parent, string name, string text, Vector2 anchor, Vector2 position, TextAnchor align)
        {
            var rect = Rt(parent, "Button_" + name, anchor, anchor);
            rect.sizeDelta = new Vector2(320f, 60f);
            rect.anchoredPosition = position;
            var glow = Pic(rect, new Color(1f, 1f, 1f, 0f));
            glow.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = glow;
            button.transition = Selectable.Transition.None;
            var line = Rt(rect, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            line.sizeDelta = new Vector2(20f, 2f);
            line.anchoredPosition = new Vector2(2f, 0f);
            Pic(line, Blood);
            line.localScale = new Vector3(0f, 1f, 1f);
            var label = Rt(rect, "Label", Vector2.zero, Vector2.one, new Vector2(34f, 0f), Vector2.zero);
            var labelText = Label(label, text, _display, 38, align, Dim, 5f);
            AddFx(rect.gameObject, labelText, line, glow, true);
            return button;
        }

        // ------------------------------------------------------------------ settings UI

        private static SettingsScreen BuildSettings(RectTransform screen, out GameObject firstSelected, out Button back)
        {
            var panel = Rt(screen, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(1180f, 860f);
            Pic(panel, new Color(0.02f, 0.022f, 0.026f, 0.9f)).raycastTarget = true; // swallows clicks meant for the scene
            var topRule = Rt(panel, "Top Rule", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 1f));
            topRule.sizeDelta = new Vector2(0f, 3f);
            Pic(topRule, Blood);

            var heading = Rt(panel, "Heading", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(60f, -130f), new Vector2(-60f, -34f), new Vector2(0.5f, 1f));
            Label(heading, "SETTINGS", _display, 76, TextAnchor.MiddleLeft, Ink, 10f);

            var settings = screen.gameObject.AddComponent<SettingsScreen>();

            // Tabs
            string[] tabNames = { "DISPLAY", "GAMEPLAY", "AUDIO" };
            var tabButtons = new Button[3];
            var tabLabels = new Text[3];
            var tabsRow = Rt(panel, "Tabs", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(60f, -206f), new Vector2(-60f, -140f), new Vector2(0.5f, 1f));
            for (int i = 0; i < 3; i++)
            {
                var tab = Rt(tabsRow, "Tab_" + tabNames[i], new Vector2(0f, 0f), new Vector2(0f, 1f));
                tab.pivot = new Vector2(0f, 0.5f);
                tab.sizeDelta = new Vector2(230f, 0f);
                tab.anchoredPosition = new Vector2(i * 240f, 0f);
                var glow = Pic(tab, new Color(1f, 1f, 1f, 0f));
                glow.raycastTarget = true;
                var button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = glow;
                button.transition = Selectable.Transition.None;
                var line = Rt(tab, "Accent", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
                line.sizeDelta = new Vector2(0f, 2f);
                Pic(line, Blood);
                line.localScale = new Vector3(0f, 1f, 1f);
                var labelRect = Stretch(tab, "Label");
                var label = Label(labelRect, tabNames[i], _display, 40, TextAnchor.MiddleLeft, Dim, 4f);
                tabButtons[i] = button;
                tabLabels[i] = label;
                var fx = tab.gameObject.AddComponent<MenuButtonFx>();
                Set(fx, "label", label);
                Set(fx, "accentLine", line);
                Set(fx, "glow", glow);
                Set(fx, "slide", 0f);
                Set(fx, "playClick", true);
            }

            // Pages
            GameObject[] pages = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                var page = Rt(panel, "Page_" + tabNames[i], new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(60f, 120f), new Vector2(-60f, -230f));
                var group = page.gameObject.AddComponent<VerticalLayoutGroup>();
                group.spacing = 4f;
                group.childAlignment = TextAnchor.UpperLeft;
                group.childControlWidth = true;
                group.childControlHeight = true;
                group.childForceExpandWidth = true;
                group.childForceExpandHeight = false;
                pages[i] = page.gameObject;
            }

            var displayMode = OptionRowUi(pages[0].transform, "Display Mode", "DISPLAY MODE");
            var resolution = OptionRowUi(pages[0].transform, "Resolution", "RESOLUTION");
            var quality = OptionRowUi(pages[0].transform, "Quality", "QUALITY PRESET");
            var vsync = OptionRowUi(pages[0].transform, "VSync", "VSYNC");
            var frameCap = OptionRowUi(pages[0].transform, "Frame Cap", "FRAME RATE CAP");
            var brightness = SliderUi(pages[0].transform, "Brightness", "BRIGHTNESS", SliderValueLabel.Format.Percent);

            var fov = SliderUi(pages[1].transform, "FOV", "FIELD OF VIEW", SliderValueLabel.Format.Degrees);
            var sensitivity = SliderUi(pages[1].transform, "Sensitivity", "MOUSE SENSITIVITY", SliderValueLabel.Format.Multiplier);
            var invertY = OptionRowUi(pages[1].transform, "Invert Y", "INVERT Y AXIS");
            var subtitles = OptionRowUi(pages[1].transform, "Subtitles", "SUBTITLES");
            var subtitleSize = OptionRowUi(pages[1].transform, "Subtitle Size", "SUBTITLE SIZE");

            var master = SliderUi(pages[2].transform, "Master", "MASTER VOLUME", SliderValueLabel.Format.Percent);
            var music = SliderUi(pages[2].transform, "Music", "MUSIC", SliderValueLabel.Format.Percent);
            var sfx = SliderUi(pages[2].transform, "SFX", "EFFECTS", SliderValueLabel.Format.Percent);
            var voice = SliderUi(pages[2].transform, "Voice", "VOICE", SliderValueLabel.Format.Percent);

            // Footer
            var reset = FooterButtonIn(panel, "Reset", "RESET TO DEFAULTS", new Vector2(0f, 0f), new Vector2(60f, 50f), 360f);
            back = FooterButtonIn(panel, "Back", "SAVE AND BACK", new Vector2(1f, 0f), new Vector2(-60f - 340f, 50f), 340f);
            UnityEventTools.AddPersistentListener(reset.onClick, settings.ResetToDefaults);

            // Bind everything.
            Set(settings, "displayMode", displayMode);
            Set(settings, "resolution", resolution);
            Set(settings, "quality", quality);
            Set(settings, "vsync", vsync);
            Set(settings, "frameCap", frameCap);
            Set(settings, "brightness", brightness);
            Set(settings, "fieldOfView", fov);
            Set(settings, "sensitivity", sensitivity);
            Set(settings, "invertY", invertY);
            Set(settings, "subtitles", subtitles);
            Set(settings, "subtitleSize", subtitleSize);
            Set(settings, "master", master);
            Set(settings, "music", music);
            Set(settings, "sfx", sfx);
            Set(settings, "voice", voice);

            var so = new SerializedObject(settings);
            var tabsProp = so.FindProperty("tabs");
            tabsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                var element = tabsProp.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("button").objectReferenceValue = tabButtons[i];
                element.FindPropertyRelative("page").objectReferenceValue = pages[i];
                element.FindPropertyRelative("label").objectReferenceValue = tabLabels[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            firstSelected = displayMode.gameObject;
            return settings;
        }

        private static Button FooterButtonIn(Transform parent, string name, string text, Vector2 anchor, Vector2 position, float width)
        {
            var rect = Rt(parent, "Button_" + name, anchor, anchor, Vector2.zero, Vector2.zero, new Vector2(0f, 0f));
            rect.sizeDelta = new Vector2(width, 60f);
            rect.anchoredPosition = position;
            var glow = Pic(rect, new Color(1f, 1f, 1f, 0f));
            glow.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = glow;
            button.transition = Selectable.Transition.None;
            var line = Rt(rect, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            line.sizeDelta = new Vector2(20f, 2f);
            line.anchoredPosition = new Vector2(2f, 0f);
            Pic(line, Blood);
            line.localScale = new Vector3(0f, 1f, 1f);
            var label = Label(Rt(rect, "Label", Vector2.zero, Vector2.one, new Vector2(34f, 0f), Vector2.zero), text, _display, 36, TextAnchor.MiddleLeft, Dim, 4f);
            AddFx(rect.gameObject, label, line, glow, true);
            return button;
        }

        private static OptionRow OptionRowUi(Transform parent, string name, string text)
        {
            var rect = Rt(parent, "Row_" + name, Vector2.zero, Vector2.one);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            var glow = Pic(rect, new Color(1f, 1f, 1f, 0f));
            glow.raycastTarget = true;
            var row = rect.gameObject.AddComponent<OptionRow>();
            row.targetGraphic = glow;
            row.transition = Selectable.Transition.None;

            var line = Rt(rect, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            line.sizeDelta = new Vector2(16f, 2f);
            line.anchoredPosition = new Vector2(2f, 0f);
            Pic(line, Blood);
            line.localScale = new Vector3(0f, 1f, 1f);

            var label = Label(Rt(rect, "Label", new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(30f, 0f), Vector2.zero), text, _display, 34, TextAnchor.MiddleLeft, Dim, 3f);
            var value = Label(Rt(rect, "Value", new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(44f, 0f), new Vector2(-44f, 0f)), "", _mono, 28, TextAnchor.MiddleCenter, Ink, 0f);
            Label(Rt(rect, "Arrow Left", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(40f, 0f), new Vector2(0f, 0.5f)), "<", _mono, 30, TextAnchor.MiddleCenter, Faint, 0f);
            Label(Rt(rect, "Arrow Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-40f, 0f), new Vector2(0f, 0f), new Vector2(1f, 0.5f)), ">", _mono, 30, TextAnchor.MiddleCenter, Faint, 0f);

            Set(row, "valueLabel", value);
            AddFx(rect.gameObject, label, line, glow, false);
            return row;
        }

        private static Slider SliderUi(Transform parent, string name, string text, SliderValueLabel.Format format)
        {
            var rect = Rt(parent, "Row_" + name, Vector2.zero, Vector2.one);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            var glow = Pic(rect, new Color(1f, 1f, 1f, 0f));
            glow.raycastTarget = true;

            var line = Rt(rect, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f));
            line.sizeDelta = new Vector2(16f, 2f);
            line.anchoredPosition = new Vector2(2f, 0f);
            Pic(line, Blood);
            line.localScale = new Vector3(0f, 1f, 1f);

            var label = Label(Rt(rect, "Label", new Vector2(0f, 0f), new Vector2(0.45f, 1f), new Vector2(30f, 0f), Vector2.zero), text, _display, 34, TextAnchor.MiddleLeft, Dim, 3f);

            // Track: invisible tall hit area, thin visible line, fill, handle.
            var track = Rt(rect, "Track", new Vector2(0.46f, 0f), new Vector2(0.88f, 1f), new Vector2(0f, 8f), new Vector2(0f, -8f));
            Pic(track, new Color(0f, 0f, 0f, 0f)).raycastTarget = true;
            var trackLine = Rt(track, "Line", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
            trackLine.sizeDelta = new Vector2(0f, 3f);
            Pic(trackLine, new Color(1f, 1f, 1f, 0.18f));

            var fillArea = Rt(track, "Fill Area", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
            fillArea.sizeDelta = new Vector2(0f, 3f);
            var fill = Rt(fillArea, "Fill", new Vector2(0f, 0f), new Vector2(0f, 1f));
            fill.sizeDelta = new Vector2(0f, 0f);
            Pic(fill, Blood);

            var handleArea = Rt(track, "Handle Slide Area", Vector2.zero, Vector2.one, new Vector2(7f, 0f), new Vector2(-7f, 0f));
            var handle = Rt(handleArea, "Handle", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            handle.sizeDelta = new Vector2(14f, 34f);
            var handleImage = Pic(handle, Ink);

            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.5f;

            var valueRect = Rt(rect, "Value", new Vector2(0.88f, 0f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, 0f));
            var valueText = Label(valueRect, "", _mono, 26, TextAnchor.MiddleRight, Ink, 0f);
            var valueLabel = valueRect.gameObject.AddComponent<SliderValueLabel>();
            Set(valueLabel, "slider", slider);
            Set(valueLabel, "format", (int)format);

            AddFx(rect.gameObject, label, line, glow, false);
            return slider;
        }

        // ------------------------------------------------------------------ small UI helpers

        private static RectTransform Rt(Transform parent, string name, Vector2 min, Vector2 max,
            Vector2 offsetMin = default, Vector2 offsetMax = default, Vector2? pivot = null) =>
            UIRect(parent, name, min, max, offsetMin, offsetMax, pivot);

        private static RectTransform Stretch(Transform parent, string name) => UIStretch(parent, name);

        private static Image Pic(RectTransform rect, Color color, Sprite sprite = null)
        {
            var image = UIImage(rect, color);
            if (sprite != null) image.sprite = sprite;
            return image;
        }

        /// <summary>Adds tracked text (no drop shadow: LetterSpacing needs one quad per letter).</summary>
        private static Text Label(RectTransform rect, string content, Font font, int size, TextAnchor alignment, Color color, float tracking)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font != null ? font : UIFont;
            text.text = content;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            if (tracking > 0f) rect.gameObject.AddComponent<LetterSpacing>().Spacing = tracking;
            return text;
        }

        private static void LoadFonts()
        {
            _display = AssetDatabase.LoadAssetAtPath<Font>(BebasPath);
            _mono = AssetDatabase.LoadAssetAtPath<Font>(MonoPath);
            if (_display == null || _mono == null)
                Debug.LogWarning("[Setup] Menu fonts (Assets/Game/Blake/Fonts) not found; falling back to the built-in font. Is Git LFS set up?");
        }

        // ------------------------------------------------------------------ generated art and sound

        private static void MakeSprites()
        {
            // Vignette: clear in the middle, black at the corners.
            var vignette = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float dx = (x / 255f - 0.5f) * 2f, dy = (y / 255f - 0.5f) * 2f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d)) * 0.85f;
                vignette.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
            _vignette = SaveSprite(vignette, "Vignette");

            // Horizontal fade: opaque at the left edge, clear at the right.
            var gradient = new Texture2D(256, 4, TextureFormat.RGBA32, false);
            for (int x = 0; x < 256; x++)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, x / 255f);
                for (int y = 0; y < 4; y++) gradient.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            _gradient = SaveSprite(gradient, "LeftShade");
        }

        private static Sprite SaveSprite(Texture2D texture, string name)
        {
            string path = $"{GenFolder}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Hover tick, click thump and a falling "back" tone, synthesised so no extra files are needed.</summary>
        private static AudioClip[] MakeUiSounds()
        {
            const int rate = 44100;
            var hover = Synth(0.09f, rate, t => Mathf.Sin(2f * Mathf.PI * 1900f * t) * Mathf.Exp(-t * 70f) * 0.35f);
            var click = Synth(0.26f, rate, t =>
                Mathf.Sin(2f * Mathf.PI * (95f - 30f * t) * t) * Mathf.Exp(-t * 16f) * 0.9f +
                Mathf.Sin(2f * Mathf.PI * 1300f * t) * Mathf.Exp(-t * 90f) * 0.25f);
            var back = Synth(0.3f, rate, t =>
                Mathf.Sin(2f * Mathf.PI * (240f - 260f * t) * t) * Mathf.Exp(-t * 11f) * 0.7f);

            string[] names = { "ui_hover", "ui_click", "ui_back" };
            float[][] data = { hover, click, back };
            var clips = new AudioClip[3];
            for (int i = 0; i < 3; i++)
            {
                string path = $"{GenFolder}/{names[i]}.wav";
                WriteWav(path, data[i], rate);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            return clips;
        }

        private static float[] Synth(float seconds, int rate, System.Func<float, float> sample)
        {
            var data = new float[Mathf.CeilToInt(seconds * rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float fadeOut = Mathf.Clamp01((seconds - t) / 0.01f); // no click at the end
                data[i] = Mathf.Clamp(sample(t) * fadeOut, -1f, 1f);
            }
            return data;
        }

        private static void WriteWav(string path, float[] samples, int rate)
        {
            using var stream = new FileStream(path, FileMode.Create);
            using var writer = new BinaryWriter(stream);
            int byteCount = samples.Length * 2;
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + byteCount);
            writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(byteCount);
            foreach (float s in samples) writer.Write((short)(Mathf.Clamp(s, -1f, 1f) * short.MaxValue));
        }
    }
}
