using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;
using TheWayBack.Audio;
using TheWayBack.Chapter01;
using TheWayBack.Core.Environment;
using TheWayBack.Core.Flow;
using TheWayBack.Core.Save;
using TheWayBack.Core.Triggers;
using TheWayBack.Core.UI;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Builds greybox versions of every Chapter 1 scene, wired to the real systems, so the whole chapter
    /// can be played start to finish today. Each scene's art pass replaces the PH_ prefabs and primitives
    /// but keeps the "[Segment]", "[Cinematic]", camera and gameplay objects.
    /// </summary>
    public static class Chapter01SceneBuilder
    {
        public static string ScenePath(string sceneName) =>
            sceneName == D.MainMenuScene
                ? $"{ProjectPaths.Scenes}/{sceneName}.unity"
                : $"{ProjectPaths.Chapter01Scenes}/{sceneName}.unity";

        public static void BuildAll(bool rebuild)
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Chapter01Scenes);
            Build(D.MainMenuScene, rebuild, BuildMainMenu);
            Build(D.DriveScene, rebuild, BuildDrive);
            Build(D.NewsCrashScene, rebuild, () => BuildNews("TL_02_NewsCrash", "DLG_02_NewsCrash",
                "SERIOUS CRASH ON OLD MILL ROAD",
                "One man taken to hospital  |  Condition of second occupant not confirmed",
                "Old Mill Road closed between Ashby Vale and Fernley while investigators remain at the scene   •   Drivers advised to find alternative routes   •   Heavy rain overnight across the region   •   ",
                "06:12"));
            Build(D.RescueScene, rebuild, BuildRescue);
            Build(D.HospitalScene, rebuild, BuildHospital);
            Build(D.PoliceScene, rebuild, BuildPolice);
            Build(D.NewsMissingScene, rebuild, () => BuildNews("TL_06_NewsMissing", "DLG_06_NewsMissing",
                "SEARCH FOR MISSING DRIVER",
                "Police appeal for dashcam footage from Old Mill Road",
                "Jack, 27, has not been seen since Tuesday night's crash   •   Search teams working in woodland near Ashby Vale   •   Anyone with information is asked to contact police   •   Appeal shared more than 40,000 times online   •   ",
                "18:47"));
            Build(D.JackScene, rebuild, BuildJack);
        }

        public static void ApplyBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath(D.MainMenuScene), true) };
            foreach (string scene in D.ChapterScenes) scenes.Add(new EditorBuildSettingsScene(ScenePath(scene), true));

            // Keep anything else that was already listed (e.g. the template's SampleScene), but disabled.
            foreach (var existing in EditorBuildSettings.scenes)
                if (scenes.TrueForAll(s => s.path != existing.path))
                    scenes.Add(new EditorBuildSettingsScene(existing.path, false));

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ scaffolding

        private static void Build(string sceneName, bool rebuild, System.Action build)
        {
            string path = ScenePath(sceneName);
            if (!rebuild && File.Exists(path)) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            AssignSaveIds(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>Gives every SaveableEntity in the scene a unique id (prefab instances start empty).</summary>
        public static int AssignSaveIds(Scene scene)
        {
            int changed = 0;
            var seen = new HashSet<string>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var entity in root.GetComponentsInChildren<SaveableEntity>(true))
                {
                    if (!string.IsNullOrEmpty(entity.Id) && seen.Add(entity.Id)) continue;
                    entity.RegenerateId();
                    seen.Add(entity.Id);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(entity);
                    EditorUtility.SetDirty(entity);
                    changed++;
                }
            }
            return changed;
        }

        private static Material M(string name) => PlaceholderArtGenerator.Load(name);
        private static AudioClip A(string name) => PlaceholderAudioGenerator.Load(name);

        private static GameObject Instance(string prop, Transform parent, Vector3 position, float yaw = 0f)
        {
            var prefab = PrefabBuilder.LoadProp(prop);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static void Lighting(Color ambient, Color fogColor, float fogDensity)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.fog = fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
        }

        private static Transform Header(string name) => new GameObject($"--- {name} ---").transform;

        private static SegmentController Segment(bool holdBlack)
        {
            var go = new GameObject("[Segment]");
            var segment = go.AddComponent<SegmentController>();
            Set(segment, "holdBlackOnStart", holdBlack);
            RenderingSetup.AddGlobalVolume(go.transform);
            return segment;
        }

        private static void Ambience(Transform parent, AudioClip clip, float volume)
        {
            var go = Group(parent, "Ambience");
            var zone = go.AddComponent<AmbienceZone>();
            Set(zone, "ambience", clip);
            Set(zone, "volume", volume);
            Set(zone, "applyOnStart", true);
        }

        private static Camera CinematicCamera(Transform parent, Vector3 position, Vector3 euler, float fov)
        {
            var go = Group(parent, "Cinematic Camera", position);
            go.transform.localRotation = Quaternion.Euler(euler);
            go.tag = "MainCamera";
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.05f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            go.AddComponent<AudioListener>();
            go.AddComponent<CameraShake>();
            RenderingSetup.EnablePostProcessing(camera);
            return camera;
        }

        private static CinematicSequence Cinematic(TimelineAsset timeline, bool completeSegment, bool lockControl = true)
        {
            var go = new GameObject("[Cinematic]");
            var director = go.AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            var sequence = go.AddComponent<CinematicSequence>();
            Set(sequence, "completeSegmentOnFinish", completeSegment);
            Set(sequence, "lockPlayerControl", lockControl);
            return sequence;
        }

        private static void Rain(Transform parent, Vector3 position, Vector2 area, int rate)
        {
            var go = Group(parent, "Rain", position);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // emit downwards
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.1f;
            main.startSpeed = 16f;
            main.startSize = 0.015f;
            main.startColor = new Color(0.6f, 0.65f, 0.7f, 0.5f);
            main.maxParticles = rate * 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(area.x, area.y, 0.1f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 6f;
            renderer.velocityScale = 0.02f;
            renderer.sharedMaterial = RainMaterial();
        }

        private static Material RainMaterial()
        {
            string path = PlaceholderArtGenerator.MaterialFolder + "/M_Rain.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            material = new Material(shader) { color = new Color(0.55f, 0.6f, 0.65f) };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void TagFloor(GameObject room, string footsteps)
        {
            var floor = room.transform.Find("Floor");
            if (floor == null) return;
            floor.gameObject.AddComponent<SurfaceIdentifier>().footsteps = D.LoadFootsteps(footsteps);
        }

        private static BoxCollider TriggerBox(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var go = Group(parent, name, position);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            return box;
        }

        // ------------------------------------------------------------------ 00 Main menu

        private static void BuildMainMenu()
        {
            Lighting(Color.black, Color.black, 0f);
            var camera = CinematicCamera(null, new Vector3(0f, 1f, -10f), Vector3.zero, 60f);
            camera.name = "Menu Camera";
            Object.DestroyImmediate(camera.GetComponent<CameraShake>());

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetAsLastSibling();

            var canvas = UICanvas(null, "Menu Canvas", 0).transform;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            var title = UIRect(canvas, "Title", new Vector2(0f, 0.6f), new Vector2(1f, 0.8f));
            UIText(title, "THE WAY BACK", 96, TextAnchor.MiddleCenter, new Color(0.85f, 0.84f, 0.8f), FontStyle.Normal);
            var subtitle = UIRect(canvas, "Subtitle", new Vector2(0f, 0.53f), new Vector2(1f, 0.6f));
            UIText(subtitle, "Chapter 1: The Disappearance", 32, TextAnchor.MiddleCenter, new Color(0.6f, 0.6f, 0.58f), FontStyle.Italic);

            var menu = new GameObject("[MainMenu]").AddComponent<MainMenuController>();
            var newGame = UIButton(canvas, "Button_NewGame", "New Game", new Vector2(0f, -60f), new Vector2(360f, 64f));
            var cont = UIButton(canvas, "Button_Continue", "Continue", new Vector2(0f, -140f), new Vector2(360f, 64f));
            var quit = UIButton(canvas, "Button_Quit", "Quit", new Vector2(0f, -220f), new Vector2(360f, 64f));
            UnityEditor.Events.UnityEventTools.AddPersistentListener(newGame.onClick, menu.NewGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(cont.onClick, menu.Continue);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(quit.onClick, menu.Quit);
            Set(menu, "continueButton", cont);
            Set(menu, "firstSelected", newGame.gameObject);

            var footer = UIRect(canvas, "BuildNote", new Vector2(0f, 0f), new Vector2(1f, 0.06f));
            UIText(footer, "Placeholder build: greybox art, synthesised audio, draft script", 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.3f));
        }

        // ------------------------------------------------------------------ 01 The Drive

        private static void BuildDrive()
        {
            Lighting(new Color(0.03f, 0.035f, 0.045f), new Color(0.04f, 0.045f, 0.055f), 0.035f);
            Segment(holdBlack: false);

            var env = Header("Environment");
            var moon = Group(env, "Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.85f);
            moon.intensity = 0.08f;
            moon.transform.rotation = Quaternion.Euler(35f, 160f, 0f);

            var road = Group(env, "ScrollingRoad").AddComponent<ScrollingRoad>();
            var rng = new System.Random(7);
            for (int i = 0; i < 6; i++)
            {
                var tile = Group(road.transform, $"RoadTile_{i}", new Vector3(0f, 0f, i * 40f - 40f)).transform;
                Box(tile, "Asphalt", new Vector3(0f, -0.05f, 0f), new Vector3(7f, 0.1f, 40f), M("M_Asphalt"));
                for (int dash = 0; dash < 4; dash++)
                    Box(tile, "CentreLine", new Vector3(0f, 0.005f, -15f + dash * 10f), new Vector3(0.12f, 0.01f, 3f), M("M_RoadLine"), collider: false);
                Box(tile, "Verge_L", new Vector3(-13.5f, -0.1f, 0f), new Vector3(20f, 0.1f, 40f), M("M_Grass"));
                Box(tile, "Verge_R", new Vector3(13.5f, -0.1f, 0f), new Vector3(20f, 0.1f, 40f), M("M_Grass"));
                for (int tree = 0; tree < 3; tree++)
                {
                    float side = rng.Next(2) == 0 ? -1f : 1f;
                    var t = Instance("PH_Tree", tile, new Vector3(side * (6f + (float)rng.NextDouble() * 8f), 0f, (float)rng.NextDouble() * 40f - 20f));
                    t.transform.localScale = Vector3.one * (0.8f + (float)rng.NextDouble() * 0.5f);
                }
            }

            var car = Instance("PH_CarInterior", env, new Vector3(1.75f, 0f, 0f));
            var jack = Instance("PH_Person_Jack_Driving", car.transform, PrefabBuilder.DriverSeat);
            jack.name = "Jack";
            Rain(env, new Vector3(0f, 9f, 22f), new Vector2(24f, 30f), 1800);
            LoopingSource(env, "Rain (2D bed)", Vector3.zero, A("amb_rain_loop"), 0.35f, 0f);
            Ambience(env, A("amb_car_interior_loop"), 0.7f);

            // Blake's eyes, passenger seat, glancing between Jack and the road.
            CinematicCamera(car.transform, new Vector3(0.38f, 1.12f, 0.05f), new Vector3(4f, -14f, 0f), 62f);

            // The car that comes up behind them. Only its lights exist: nobody turns round, so no model is needed,
            // but its beams have to flood the cabin and throw the brothers' shadow up the road ahead.
            var follower = Group(env, "FollowingCar (lights only)");
            var followerLights = new[]
            {
                SpotLight(follower.transform, "Headlight_L", new Vector3(-0.72f, 0.8f, 0f), Vector3.zero, new Color(0.92f, 0.95f, 1f), 0f, 30f, 60f),
                SpotLight(follower.transform, "Headlight_R", new Vector3(0.72f, 0.8f, 0f), Vector3.zero, new Color(0.92f, 0.95f, 1f), 0f, 30f, 60f),
            };
            var headlights = follower.AddComponent<VehicleHeadlights>();
            Set(headlights, "lights", followerLights);
            var spill = SpotLight(follower.transform, "CabinSpill", new Vector3(0f, 1.15f, 0f), Vector3.zero, new Color(0.92f, 0.95f, 1f), 0f, 14f, 35f, LightShadows.None);
            Set(headlights, "spillLights", new[] { spill });
            Set(headlights, "followTarget", car.transform);

            var dialogue = D.LoadDialogue("DLG_01_TheDrive");
            var tl = TimelineBuilder.Create("TL_01_TheDrive");
            const double linesStart = 2.5;
            double end = tl.Lines(dialogue, linesStart);
            double crash = end - 0.6; // Blake's last word is cut off by the impact

            // Synced to Jack's "Someone's right up behind us. Full beams on.": dipped lights creep up from far back
            // over the previous lines, then snap to full beam as he says it and sit close until the crash.
            VehicleHeadlightsTrack headlightsTrack = null;
            int fullBeamsLine = dialogue != null ? dialogue.lines.FindIndex(l => l.text.Contains("Full beams")) : -1;
            if (fullBeamsLine >= 0)
            {
                double cue = TimelineBuilder.LineStart(dialogue, linesStart, fullBeamsLine);
                headlightsTrack = tl.Asset.CreateTrack<VehicleHeadlightsTrack>(null, "Following Car Headlights");
                HeadlightsClip(headlightsTrack, "Approaching (dipped)", cue - 9.0, 8.4, 0f, 1f, 0f, 0f, 70f, 9f);
                HeadlightsClip(headlightsTrack, "Full beams", cue - 0.6, 0.8, 1f, 1f, 0f, 1f, 9f, 6f);
                HeadlightsClip(headlightsTrack, "Tailgating", cue + 0.2, crash - cue - 0.2, 1f, 1f, 1f, 1f, 6f, 4.2f);
            }
            tl.Shake(0, crash, 0.08f, 0.5, 0.1)                    // engine / road vibration
              .Shake(crash - 0.05, 1.6, 1f, 0.02, 1.0)             // impact
              .Audio("SFX", A("sfx_car_crash"), crash - 0.05)
              .Fade(crash + 0.12, 0.08, 0f, 1f)
              .Audio("SFX 2", A("sfx_tinnitus"), crash + 0.4, 0.6f);
            var sequence = Cinematic(tl.Finish(crash + 4.5), completeSegment: true);
            if (headlightsTrack != null) sequence.GetComponent<PlayableDirector>().SetGenericBinding(headlightsTrack, headlights);
        }

        private static void HeadlightsClip(VehicleHeadlightsTrack track, string name, double start, double duration,
            float presenceFrom, float presenceTo, float highFrom, float highTo, float distanceFrom, float distanceTo)
        {
            var clip = track.CreateClip<VehicleHeadlightsClip>();
            clip.start = System.Math.Max(0.0, start);
            clip.duration = System.Math.Max(0.1, duration);
            clip.displayName = name;
            var asset = (VehicleHeadlightsClip)clip.asset;
            asset.presenceFrom = presenceFrom;
            asset.presenceTo = presenceTo;
            asset.highBeamFrom = highFrom;
            asset.highBeamTo = highTo;
            asset.distanceFrom = distanceFrom;
            asset.distanceTo = distanceTo;
        }

        // ------------------------------------------------------------------ 02/06 News

        private static void BuildNews(string timelineName, string dialogueName, string headline, string sub, string ticker, string clock)
        {
            Lighting(new Color(0.12f, 0.13f, 0.16f), Color.black, 0f);
            Segment(holdBlack: false);

            var env = Header("Studio");
            Box(env, "Floor", new Vector3(0f, -0.05f, 1f), new Vector3(10f, 0.1f, 8f), M("M_Plastic"));
            Box(env, "Backdrop", new Vector3(0f, 2.25f, 3f), new Vector3(9f, 4.5f, 0.2f), M("M_NewsBackdrop"));
            Box(env, "Screen", new Vector3(1.6f, 1.9f, 2.85f), new Vector3(2.4f, 1.35f, 0.05f), M("M_Screen"), collider: false);
            Instance("PH_NewsDesk", env, new Vector3(0f, 0f, 0.6f));
            Instance("PH_Person_Anchor", env, new Vector3(-0.3f, -0.05f, 1.25f), 180f).name = "Anchor";
            SpotLight(env, "Key", new Vector3(-1.5f, 3f, -1.5f), new Vector3(35f, 30f, 0f), new Color(1f, 0.96f, 0.9f), 8f, 10f, 45f);
            PointLight(env, "Fill", new Vector3(1.8f, 2f, -1f), new Color(0.8f, 0.85f, 1f), 0.8f, 8f, LightShadows.None);
            PointLight(env, "Rim", new Vector3(0f, 2.8f, 2.5f), new Color(0.6f, 0.75f, 1f), 1.2f, 4f, LightShadows.None);

            CinematicCamera(null, new Vector3(-0.15f, 1.3f, -2.4f), new Vector3(3f, 0f, 0f), 30f);

            // Broadcast graphics (scene-local canvas, below the Systems UI).
            var canvas = UICanvas(null, "Broadcast Graphics", 10).transform;
            var view = canvas.gameObject.AddComponent<NewsBroadcastView>();

            var bug = UIRect(canvas, "ChannelBug", new Vector2(0f, 1f), new Vector2(0f, 1f), pivot: new Vector2(0f, 1f));
            bug.sizeDelta = new Vector2(220f, 60f);
            bug.anchoredPosition = new Vector2(60f, -50f);
            UIImage(bug, new Color(0.75f, 0.08f, 0.08f, 0.95f));
            UIText(UIStretch(bug, "Label"), "ACN NEWS", 30, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold, shadow: false);

            var live = UIRect(canvas, "Live", new Vector2(1f, 1f), new Vector2(1f, 1f), pivot: new Vector2(1f, 1f));
            live.sizeDelta = new Vector2(220f, 50f);
            live.anchoredPosition = new Vector2(-60f, -55f);
            UIImage(live, new Color(0f, 0f, 0f, 0.6f));
            var clockText = UIText(UIStretch(live, "Clock"), "", 28, TextAnchor.MiddleCenter, Color.white, shadow: false);

            var lowerThird = UIRect(canvas, "LowerThird", new Vector2(0.05f, 0.12f), new Vector2(0.8f, 0.27f));
            var tag = UIRect(lowerThird, "Breaking", new Vector2(0f, 0.6f), new Vector2(0.22f, 1f));
            UIImage(tag, new Color(0.75f, 0.08f, 0.08f));
            UIText(UIStretch(tag, "Label"), "BREAKING NEWS", 28, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold, shadow: false);
            var headBar = UIRect(lowerThird, "HeadlineBar", new Vector2(0f, 0f), new Vector2(1f, 0.6f));
            UIImage(headBar, new Color(0.95f, 0.95f, 0.95f));
            var headlineText = UIText(UIRect(headBar, "Headline", new Vector2(0f, 0.4f), Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f)),
                "", 40, TextAnchor.MiddleLeft, new Color(0.08f, 0.08f, 0.1f), FontStyle.Bold, shadow: false);
            var subText = UIText(UIRect(headBar, "Subheadline", Vector2.zero, new Vector2(1f, 0.4f), new Vector2(24f, 4f), new Vector2(-24f, 0f)),
                "", 26, TextAnchor.MiddleLeft, new Color(0.2f, 0.2f, 0.25f), shadow: false);

            var tickerBar = UIRect(canvas, "TickerBar", new Vector2(0f, 0.04f), new Vector2(1f, 0.1f));
            UIImage(tickerBar, new Color(0.05f, 0.08f, 0.16f, 0.95f));
            tickerBar.gameObject.AddComponent<RectMask2D>();
            var tickerRect = UIRect(tickerBar, "Ticker", new Vector2(1f, 0f), new Vector2(1f, 1f), pivot: new Vector2(0f, 0.5f));
            tickerRect.sizeDelta = new Vector2(3600f, 0f);
            var tickerText = UIText(tickerRect, ticker + ticker, 28, TextAnchor.MiddleLeft, Color.white, shadow: false);
            tickerText.horizontalOverflow = HorizontalWrapMode.Overflow;

            view.headlineText = headline;
            view.subheadlineText = sub;
            Set(view, "headline", headlineText);
            Set(view, "subheadline", subText);
            Set(view, "clock", clockText);
            Set(view, "ticker", tickerRect);
            Set(view, "broadcastTime", clock);

            var tl = TimelineBuilder.Create(timelineName);
            tl.Audio("Music", A("sfx_news_sting"), 0, 0.8f);
            double end = tl.Lines(D.LoadDialogue(dialogueName), 1.6);
            tl.Audio("Bed", A("amb_newsroom_loop"), 1.2, 0.35f, end - 0.2, loop: true)
              .Fade(end + 0.3, 1.2, 0f, 1f);
            Cinematic(tl.Finish(end + 1.8), completeSegment: true);
        }

        // ------------------------------------------------------------------ 03 Emergency rescue

        private static void BuildRescue()
        {
            Lighting(new Color(0.02f, 0.025f, 0.035f), new Color(0.03f, 0.035f, 0.045f), 0.05f);
            Segment(holdBlack: true);

            var env = Header("Crash Site");
            Box(env, "Road", new Vector3(0f, -0.05f, 10f), new Vector3(7f, 0.1f, 60f), M("M_Asphalt"));
            Box(env, "Verge_R", new Vector3(13.5f, -0.1f, 10f), new Vector3(20f, 0.1f, 60f), M("M_Grass"));
            Box(env, "Verge_L", new Vector3(-13.5f, -0.1f, 10f), new Vector3(20f, 0.1f, 60f), M("M_Grass"));
            Instance("PH_CrashedCar", env, new Vector3(5f, 0f, 6f), 20f);
            Instance("PH_Ambulance", env, new Vector3(-1.5f, 0f, 14f), 165f);
            var fire = Instance("PH_Ambulance", env, new Vector3(2.5f, 0f, 24f), 190f);
            fire.name = "Second Vehicle (placeholder)";
            Instance("PH_Tree", env, new Vector3(9f, 0f, 9f));
            Instance("PH_Tree", env, new Vector3(-8f, 0f, 18f));
            var medic = Instance("PH_Person_Paramedic_Kneeling", env, new Vector3(0.55f, 0f, 1.1f), 210f);
            medic.name = "Paramedic (kneeling)";
            Instance("PH_Person_Paramedic", env, new Vector3(-1.3f, 0f, 3.2f), 160f).name = "Paramedic 2";
            Instance("PH_Person_Police", env, new Vector3(3f, 0f, 9f), 230f).name = "Officer";
            var torch = SpotLight(env, "Medic Torch", new Vector3(0.4f, 1.2f, 0.9f), new Vector3(60f, 200f, 0f), new Color(1f, 0.97f, 0.9f), 3f, 6f, 40f);
            torch.name = "Medic Torch";
            Rain(env, new Vector3(0f, 8f, 8f), new Vector2(16f, 20f), 1500);
            LoopingSource(env, "Rain (2D bed)", Vector3.zero, A("amb_rain_loop"), 0.4f, 0f);
            Ambience(env, A("amb_siren_distant_loop"), 0.45f);

            // Blake lying on the road, head tilted.
            CinematicCamera(null, new Vector3(0f, 0.22f, 0f), new Vector3(-28f, 12f, 14f), 58f);

            var dialogue = D.LoadDialogue("DLG_03_Rescue");
            var tl = TimelineBuilder.Create("TL_03_Rescue");
            tl.Fade(0, 0.2, 1f, 0f)                                         // screen clear, eyelids still shut
              .Vision(0, 3, 0f, 0f, 1f, 1f, 1f, 1f)
              .Vision(3, 7, 0f, 0.55f, 1f, 0.7f, 1f, 0.7f, flutter: 0.7f)   // struggling to open
              .Vision(10, 2.5, 0.55f, 0f, 0.7f, 1f, 0.7f, 1f)               // losing consciousness
              .Vision(12.5, 7, 0f, 0f, 1f, 1f, 1f, 1f)
              .Audio("Body", A("sfx_heartbeat_loop"), 0, 0.8f, 6, loop: true)
              .Audio("Ears", A("sfx_tinnitus"), 0.4, 0.5f);
            tl.Lines(dialogue, 3.6, 0, 5);
            double radioEnd = tl.Lines(dialogue, 13.5, 5, 1); // radio heard after he's gone under again
            tl.Fade(radioEnd, 0.6, 0f, 1f);
            Cinematic(tl.Finish(radioEnd + 1.2), completeSegment: true);
        }

        // ------------------------------------------------------------------ 04 Hospital

        private static void BuildHospital()
        {
            Lighting(new Color(0.12f, 0.13f, 0.14f), Color.black, 0f);
            Segment(holdBlack: true);

            var env = Header("Ward");
            var room = Room(env, "Room", Vector3.zero, new Vector3(4.5f, 2.8f, 5f), M("M_FloorTiles"), M("M_HospitalWall"), M("M_HospitalWall"),
                doorWall: "north", doorOffset: 0.6f, doorWidth: 1.3f);
            TagFloor(room, "Footsteps_Lino");
            var corridor = Room(env, "Corridor", new Vector3(0f, 0f, 3.85f), new Vector3(14f, 2.8f, 2.4f), M("M_FloorTiles"), M("M_HospitalWall"), M("M_HospitalWall"),
                omitWall: "south");
            TagFloor(corridor, "Footsteps_Lino");

            foreach (var (pos, flicker) in new[] { (new Vector3(0f, 2.78f, -0.8f), false), (new Vector3(0f, 2.78f, 1.4f), true), (new Vector3(-3f, 2.78f, 3.85f), false), (new Vector3(3.5f, 2.78f, 3.85f), false) })
            {
                var fixture = Box(env, "LightFixture", pos, new Vector3(1.2f, 0.04f, 0.3f), M("M_LightFixture"), collider: false);
                var light = PointLight(env, "CeilingLight", pos - Vector3.up * 0.15f, new Color(0.92f, 0.97f, 1f), 1.3f, 6f);
                if (flicker)
                {
                    var f = light.gameObject.AddComponent<LightFlicker>();
                    Set(f, "instability", 0.05f);
                    Set(f, "emissiveRenderer", fixture.GetComponent<Renderer>());
                }
            }

            Instance("PH_HospitalBed", env, Vector3.zero);
            Instance("PH_Monitor", env, new Vector3(-0.85f, 0f, -0.9f));
            Instance("PH_Person_Nurse", env, new Vector3(0.8f, 0f, 0.1f), -100f).name = "Nurse";
            Instance("PH_Person_Doctor", env, new Vector3(0.7f, 0f, 3.2f), 190f).name = "Doctor";
            Instance("PH_Chair", env, new Vector3(-1.5f, 0f, 1.2f), 70f);
            Ambience(env, A("amb_hospital_roomtone_loop"), 0.5f);

            // Blake in the bed, head on the pillow, looking towards the door.
            CinematicCamera(null, new Vector3(0f, 1.08f, -0.72f), new Vector3(-4f, 4f, 0f), 60f);

            var dialogue = D.LoadDialogue("DLG_04_Hospital");
            var tl = TimelineBuilder.Create("TL_04_Hospital");
            tl.Fade(0, 0.2, 1f, 0f)
              .Vision(0, 4, 0f, 0.4f, 1f, 0.85f, 0.8f, 0.6f, flutter: 0.35f)
              .Vision(4, 5, 0.4f, 1f, 0.85f, 0.25f, 0.6f, 0.25f)
              .Audio("Ears", A("sfx_tinnitus"), 0, 0.3f);
            double end = tl.Lines(dialogue, 4.5);
            tl.Vision(9, end - 9 + 1, 1f, 1f, 0.25f, 0.12f, 0.25f, 0.2f)
              .Fade(end + 0.2, 1.5, 0f, 1f);
            Cinematic(tl.Finish(end + 2.2), completeSegment: true);
        }

        // ------------------------------------------------------------------ 05 Police interview

        private static void BuildPolice()
        {
            Lighting(new Color(0.1f, 0.1f, 0.11f), Color.black, 0f);
            Segment(holdBlack: false);

            var env = Header("Interview Room");
            Room(env, "Room", Vector3.zero, new Vector3(4f, 2.7f, 4f), M("M_FloorTiles"), M("M_Concrete"), M("M_HospitalWall"),
                doorWall: "south", doorOffset: 1.2f);
            Box(env, "Mirror", new Vector3(1.99f, 1.5f, 0.3f), new Vector3(0.02f, 1f, 2f), M("M_Glass"), collider: false);
            Instance("PH_Table", env, Vector3.zero);
            Instance("PH_Chair", env, new Vector3(0f, 0f, -0.85f));
            Instance("PH_Chair", env, new Vector3(-0.4f, 0f, 0.85f), 180f);
            Instance("PH_Chair", env, new Vector3(0.45f, 0f, 0.85f), 180f);
            Instance("PH_Person_Hale_Seated", env, new Vector3(-0.4f, 0f, 0.95f), 180f).name = "DS Hale";
            Instance("PH_Person_Moreno_Seated", env, new Vector3(0.45f, 0f, 0.95f), 180f).name = "DC Moreno";
            Box(env, "Recorder", new Vector3(-0.45f, 0.79f, 0.1f), new Vector3(0.3f, 0.07f, 0.18f), M("M_Plastic"), collider: false);
            Box(env, "Notepad", new Vector3(0.4f, 0.765f, 0.25f), new Vector3(0.21f, 0.01f, 0.3f), M("M_Paper"), collider: false);
            var fixture = Box(env, "LightFixture", new Vector3(0f, 2.68f, 0f), new Vector3(1.2f, 0.04f, 0.3f), M("M_LightFixture"), collider: false);
            var light = PointLight(env, "CeilingLight", new Vector3(0f, 2.5f, 0f), new Color(1f, 0.97f, 0.92f), 1.4f, 6f);
            var flicker = light.gameObject.AddComponent<LightFlicker>();
            Set(flicker, "instability", 0.02f);
            Set(flicker, "emissiveRenderer", fixture.GetComponent<Renderer>());
            Ambience(env, A("amb_hospital_roomtone_loop"), 0.25f);

            CinematicCamera(null, new Vector3(0f, 1.2f, -0.95f), new Vector3(7f, 0f, 0f), 55f);

            var tl = TimelineBuilder.Create("TL_05_PoliceInterview");
            double end = tl.Lines(D.LoadDialogue("DLG_05_PoliceInterview"), 1.8);
            tl.Fade(end + 0.3, 1.5, 0f, 1f);
            Cinematic(tl.Finish(end + 2.2), completeSegment: true);
        }

        // ------------------------------------------------------------------ 07 Jack wakes (playable)

        private static void BuildJack()
        {
            Lighting(new Color(0.012f, 0.014f, 0.02f), Color.black, 0f);
            var segment = Segment(holdBlack: true);

            var env = Header("House");
            // Back bedroom, door in the east wall leading to a hallway.
            var bedroom = Room(env, "BackBedroom", Vector3.zero, new Vector3(3.6f, 2.5f, 4.2f), M("M_Wood"), M("M_Wallpaper"), M("M_Concrete"),
                doorWall: "east", doorOffset: 1.2f, doorWidth: 0.95f);
            TagFloor(bedroom, "Footsteps_Wood");
            var hallway = Room(env, "Hallway", new Vector3(2.75f, 0f, 2f), new Vector3(1.6f, 2.5f, 8f), M("M_Wood"), M("M_Wallpaper"), M("M_Concrete"),
                omitWall: "west");
            TagFloor(hallway, "Footsteps_Wood");
            // Hallway's west side is the bedroom's east wall south of the room; close the rest.
            Box(env, "HallwayWall_West_North", new Vector3(1.875f, 1.25f, 4.05f), new Vector3(0.15f, 2.5f, 3.9f), M("M_Wallpaper"));

            Instance("PH_Door", env, new Vector3(1.875f, 0f, 1.2f), 90f).name = "Door_Bedroom";

            var front = Instance("PH_Door", env, new Vector3(2.75f, 0f, 5.95f), 0f);
            front.name = "Door_Front (locked)";
            var frontDoor = front.GetComponent<Door>();
            Set(frontDoor, "locked", true);
            Set(frontDoor, "lockedHint", "Locked. The key's not in it.");

            var side = Instance("PH_Door", env, new Vector3(3.52f, 0f, 3.2f), -90f);
            side.name = "Door_Side (locked)";
            Set(side.GetComponent<Door>(), "locked", true);
            Set(side.GetComponent<Door>(), "lockedHint", "Locked.");

            // Boarded window, west wall: the only light is the moon through the gaps.
            var window = Group(env, "BoardedWindow", new Vector3(-1.78f, 0f, -0.4f));
            for (int i = 0; i < 5; i++)
                Box(window.transform, "Board", new Vector3(0f, 1.0f + i * 0.21f, 0f), new Vector3(0.03f, 0.16f, 1.1f), M("M_WoodDark"), new Vector3(i % 2 == 0 ? 2f : -3f, 0f, 0f));
            var windowExamine = window.AddComponent<Interactable>();
            Set(windowExamine, "prompt", "Examine");
            Set(windowExamine, "hintOnUse", "The boards are screwed on from the outside.");
            Set(windowExamine, "setFlagOnUse", "ch01.jack_saw_boarded_window");
            var moonSpill = SpotLight(env, "Moonlight Through Boards", new Vector3(-1.6f, 2.0f, -0.4f), new Vector3(35f, 90f, 0f),
                new Color(0.55f, 0.65f, 0.9f), 1.2f, 6f, 70f);
            moonSpill.name = "Moonlight Through Boards";

            Instance("PH_Mattress", env, new Vector3(-0.95f, 0f, -1.1f));
            Instance("PH_Chair", env, new Vector3(1.2f, 0f, -0.4f), -60f);
            var table = Instance("PH_Table", env, new Vector3(0.75f, 0f, -1.65f));
            table.transform.localScale = new Vector3(0.6f, 1f, 0.7f);

            var note = Box(env, "Note_ShoppingList", new Vector3(0.6f, 0.765f, -1.6f), new Vector3(0.15f, 0.004f, 0.21f), M("M_Paper"), new Vector3(0f, 12f, 0f));
            var noteComponent = note.AddComponent<ReadableNote>();
            note.AddComponent<SaveableEntity>();
            Set(noteComponent, "title", "Torn notebook page");
            Set(noteComponent, "body",
                "water x6\ntins (soup, beans)\nbleach\ncable ties - the strong ones\nbatteries AA\n\nfix the lock on the back room\nmove the car");
            Set(noteComponent, "setFlagOnUse", "ch01.jack_read_list");

            var torch = Primitive(PrimitiveType.Cylinder, env, "Pickup_Torch", new Vector3(0.95f, 0.79f, -1.55f), new Vector3(0.05f, 0.09f, 0.05f), M("M_Plastic"), new Vector3(0f, 0f, 90f));
            var pickup = torch.AddComponent<PickupItem>();
            torch.AddComponent<SaveableEntity>();
            Set(pickup, "itemId", "flashlight");
            Set(pickup, "displayName", "Torch");
            Set(pickup, "pickupSound", A("sfx_pickup"));
            Set(pickup, "hintOnUse", "A torch. [F] to switch it on.");

            var water = Primitive(PrimitiveType.Cylinder, env, "Water_Bottle", new Vector3(-0.3f, 0.12f, -1.85f), new Vector3(0.07f, 0.12f, 0.07f), M("M_Glass"));
            var waterExamine = water.AddComponent<Interactable>();
            Set(waterExamine, "hintOnUse", "Bottled water. Still sealed. Someone left it here for me.");

            var bulb = PointLight(env, "Hallway Bulb", new Vector3(2.75f, 2.2f, 4.2f), new Color(1f, 0.75f, 0.45f), 0.7f, 4f);
            var bulbFlicker = bulb.gameObject.AddComponent<LightFlicker>();
            Set(bulbFlicker, "instability", 0.25f);

            // "Somebody else is here": sounds from the floor above.
            var upstairs = Group(env, "Upstairs Presence", new Vector3(1.5f, 4.2f, 2f));
            var emitter = upstairs.AddComponent<RandomSoundEmitter>();
            Set(emitter, "clips", new Object[] { A("sfx_floor_creak"), A("sfx_distant_thud"), A("sfx_floor_creak") });
            Set(emitter, "intervalSeconds", new Vector2(14f, 32f));
            Ambience(env, A("amb_house_night_loop"), 0.55f);

            // Player.
            var gameplay = Header("Gameplay");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Load(PrefabBuilder.PlayerPath));
            player.transform.SetParent(gameplay, false);
            player.transform.localPosition = new Vector3(0f, 0.02f, -0.3f);
            player.transform.localRotation = Quaternion.Euler(0f, 70f, 0f);
            Set(player.GetComponent<TheWayBack.Player.FootstepPlayer>(), "defaultFootsteps", D.LoadFootsteps("Footsteps_Wood"));

            var checkpoint = TriggerBox(gameplay, "Checkpoint_Hallway", new Vector3(2.75f, 1f, 1.2f), new Vector3(1.4f, 2f, 0.8f)).gameObject;
            var cp = checkpoint.AddComponent<Checkpoint>();
            checkpoint.AddComponent<SaveableEntity>();
            Set(cp, "checkpointId", "ch01_hallway");

            // End of the current slice: a noise upstairs, Jack calls out, chapter ends.
            var heard = new GameObject("Dialogue_HearsSomeone").AddComponent<DialogueTrigger>();
            heard.transform.SetParent(gameplay, false);
            Set(heard, "dialogue", HearsSomeoneDialogue());
            Set(heard, "delaySeconds", 1.2f);
            AddListener(heard, "onFinished", segment.Complete);

            var endTrigger = TriggerBox(gameplay, "Trigger_EndOfSlice", new Vector3(2.75f, 1f, 4.9f), new Vector3(1.4f, 2f, 0.8f)).gameObject;
            var end = endTrigger.AddComponent<PlayerTriggerVolume>();
            Set(end, "setFlagOnEnter", "ch01.jack_heard_someone");
            AddListener(end, "onPlayerEnter", emitter.PlayOne);
            AddListener(end, "onPlayerEnter", heard.Play);

            // Waking up: eyes open on the mattress, then control is handed over.
            var wake = TimelineBuilder.Create("TL_07_JackWakes");
            wake.Fade(0, 0.2, 1f, 0f)
                .Vision(0, 3.5, 0f, 0.3f, 1f, 1f, 0.9f, 0.7f, flutter: 0.5f)
                .Vision(3.5, 3, 0.3f, 1f, 1f, 0f, 0.7f, 0.15f)
                .Vision(6.5, 0.5, 1f, 1f, 0f, 0f, 0.15f, 0f);
            wake.Lines(D.LoadDialogue("DLG_07_JackWakes"), 4.2);
            Cinematic(wake.Finish(7.2), completeSegment: false);
        }

        private static DialogueAsset HearsSomeoneDialogue()
        {
            string path = $"{ProjectPaths.Dialogue}/DLG_07_JackHearsSomeone.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<DialogueAsset>();
            asset.dialogueId = "07_jack_hears_someone";
            asset.lines.Add(new DialogueLine { speaker = D.Character("jack"), text = "...Hello?", pauseAfter = 2.5f });
            asset.lines.Add(new DialogueLine { speaker = D.Character("jack"), text = "Is someone there?", pauseAfter = 3f });
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
