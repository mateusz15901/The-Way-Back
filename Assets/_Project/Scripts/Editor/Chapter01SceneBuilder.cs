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

        /// <summary>
        /// Replacement builders for single scenes, keyed by scene name. A side registers its own version of a scene
        /// here (from an [InitializeOnLoad] class in its own folder) and BuildAll uses it instead of the greybox below.
        /// The replacement builds into the open, empty scene; saving and save ids are handled here as usual.
        /// </summary>
        public static readonly Dictionary<string, System.Action> SceneOverrides = new Dictionary<string, System.Action>();

        /// <summary>
        /// Extra content added to a scene after it is built (greybox or override), keyed by scene name. A side adds
        /// to a scene here (from an [InitializeOnLoad] class in its own folder) without touching that scene's builder.
        /// Combine with +=, so several additions can share a scene.
        /// </summary>
        public static readonly Dictionary<string, System.Action> SceneAdditions = new Dictionary<string, System.Action>();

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

            if (SceneOverrides.TryGetValue(sceneName, out var replacement) && replacement != null) build = replacement;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            if (SceneAdditions.TryGetValue(sceneName, out var additions)) additions?.Invoke();
            ThirdPartyArt.ApplyWorldUvs(scene, sceneName);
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
            var creditsButton = UIButton(canvas, "Button_Credits", "Credits", new Vector2(0f, -220f), new Vector2(360f, 64f));
            var quit = UIButton(canvas, "Button_Quit", "Quit", new Vector2(0f, -300f), new Vector2(360f, 64f));
            UnityEditor.Events.UnityEventTools.AddPersistentListener(newGame.onClick, menu.NewGame);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(cont.onClick, menu.Continue);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(quit.onClick, menu.Quit);
            Set(menu, "continueButton", cont);
            Set(menu, "firstSelected", newGame.gameObject);

            // Credits: full-screen panel over the menu, text from Resources/TheWayOut/Credits.txt (third-party licences).
            var creditsPanel = UIStretch(canvas, "CreditsPanel");
            UIImage(creditsPanel, new Color(0f, 0f, 0f, 0.97f)).raycastTarget = true; // blocks the menu underneath
            var viewport = UIRect(creditsPanel, "Viewport", new Vector2(0.18f, 0.14f), new Vector2(0.82f, 0.94f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var body = UIRect(viewport, "Body", new Vector2(0f, 1f), new Vector2(1f, 1f), pivot: new Vector2(0.5f, 1f));
            var bodyText = UIText(body, "", 24, TextAnchor.UpperCenter, new Color(0.82f, 0.82f, 0.8f), FontStyle.Normal, shadow: false);
            var back = UIButton(creditsPanel, "Button_Back", "Back", new Vector2(0f, -470f), new Vector2(300f, 60f));
            var credits = menu.gameObject.AddComponent<CreditsScreen>();
            Set(credits, "panel", creditsPanel.gameObject);
            Set(credits, "body", bodyText);
            Set(credits, "returnSelection", creditsButton.gameObject);
            Set(credits, "backButton", back.gameObject);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(creditsButton.onClick, credits.Show);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(back.onClick, credits.Hide);

            var footer = UIRect(canvas, "BuildNote", new Vector2(0f, 0f), new Vector2(1f, 0.06f));
            UIText(footer, "Placeholder build: greybox art, synthesised audio, draft script", 20, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.3f));
        }

        // ------------------------------------------------------------------ 01 The Drive

        // Drive layout. The car really moves now: it follows a generated road through the forest, its distance
        // tied to the Timeline so the crash bend arrives exactly on Blake's cut-off "Jack-".
        private const float DriveSpeed = 18f;           // m/s, about 40 mph: sensible for the road, too fast for the water
        private const float DriveStartDistance = 40f;   // metres into the road when the scene opens
        private const double SlideDuration = 2.8;       // seconds of authored slide (losing grip to the tree)
        private const float OffRoadMargin = 0.3f;       // metres past the tarmac edge (car centre) where vision cuts out
        private const float SlideDeceleration = 2.6f;   // m/s² while sliding
        private const int ForestSeed = 1207;

        private static void BuildDrive()
        {
            Lighting(new Color(0.022f, 0.026f, 0.034f), new Color(0.03f, 0.034f, 0.042f), 0.038f);
            // Sky, horizon and ground ambient instead of one flat colour: tree tops catch a little cold sky light,
            // the forest floor and trunks stay dark.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.034f, 0.042f, 0.058f);
            RenderSettings.ambientEquatorColor = new Color(0.02f, 0.024f, 0.03f);
            RenderSettings.ambientGroundColor = new Color(0.007f, 0.007f, 0.008f);
            var segment = Segment(holdBlack: false);
            if (RenderingSetup.DriveProfile != null)
                RenderingSetup.AddSceneVolume(segment.transform, RenderingSetup.DriveProfile, "Volume (night drive grade)");

            var env = Header("Environment");
            var moon = Group(env, "Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.85f);
            moon.intensity = 0.06f;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.Euler(35f, 160f, 0f);

            // Timing first: the road is laid out so the crash bend sits where the car will be when the lines end.
            var dialogue = D.LoadDialogue("DLG_01_TheDrive");
            var tl = TimelineBuilder.Create("TL_01_TheDrive");
            const double linesStart = 2.5;
            double end = tl.Lines(dialogue, linesStart);
            // The screen cuts straight to black the moment the car leaves the road, on Blake's cut-off "Jack-".
            double crash = end - 0.6;
            double offRoad = OffRoadTime();                       // seconds into the slide when it leaves the tarmac
            double lossTime = System.Math.Max(1.0, crash - offRoad);
            float lossDistance = DriveStartDistance + DriveSpeed * (float)lossTime;

            // ---- Road and forest
            var site = new ForestRoadBuilder.CrashSite();
            var road = Group(env, "Road Path").AddComponent<RoadPath>();
            road.SetPoints(ForestRoadBuilder.GeneratePath(lossDistance - 6f, site, ForestSeed), 1f);
            site.flatFrom = site.bendStart - 15f;
            site.flatTo = site.bendStart + 90f;
            var slide = BuildSlideClip(road, site, lossDistance);
            float playedFraction = (float)(offRoad / SlideDuration);
            CarOnRoad.State atCut = slide.Evaluate(playedFraction);
            ForestRoadBuilder.Build(Group(env, "Forest Road").transform, road, site, ForestSeed);

            // ---- Car, driver, wheel
            var car = Instance("PH_CarInterior", env, Vector3.zero);
            var carOnRoad = car.AddComponent<CarOnRoad>();
            var anchor = Group(env, "Road Anchor (car on road, no slide)");
            Set(carOnRoad, "road", road);
            Set(carOnRoad, "laneOffset", ForestRoadBuilder.LaneOffset);
            Set(carOnRoad, "startDistance", DriveStartDistance);
            Set(carOnRoad, "roadAnchor", anchor.transform);

            var wheelMesh = FindDeep(car.transform, "SteeringWheel");
            SteeringWheel steering = null;
            if (wheelMesh != null)
            {
                steering = car.AddComponent<SteeringWheel>();
                Set(steering, "wheel", wheelMesh);
                Set(carOnRoad, "steeringWheel", steering);
            }
            else Debug.LogWarning("[Setup] 01_TheDrive: no 'SteeringWheel' found in PH_CarInterior; the wheel won't turn.");

            var jack = Instance("PH_Person_Jack_Driving", car.transform, PrefabBuilder.DriverSeat);
            jack.name = "Jack";
            carOnRoad.SetState(new CarOnRoad.State { distance = DriveStartDistance });
            var grip = jack.GetComponent<SteeringWheelGrip>();
            if (grip != null && steering != null)
            {
                Set(grip, "wheel", steering);
                grip.Solve(SteeringWheelGrip.WheelFrame.From(steering));
                EditorUtility.SetDirty(grip);
            }

            // Weather travels with the car.
            Rain(car.transform, new Vector3(0f, 9f, 18f), new Vector2(26f, 34f), 2200);
            GroundMist(car.transform);
            LoopingSource(env, "Rain (2D bed)", Vector3.zero, A("amb_rain_loop"), 0.4f, 0f);
            Ambience(env, A("amb_car_interior_loop"), 0.7f);

            // Engine: its own loop on the car, pitch follows speed and revs up in the slide, cuts out with the picture.
            var engineSource = LoopingSource(car.transform, "Engine", new Vector3(0f, 0.6f, 1.6f), A("amb_engine_loop"), 0f, 0f);
            var engine = car.AddComponent<EngineSound>();
            Set(engine, "car", carOnRoad);
            Set(engine, "source", engineSource);
            DashboardLife(car, carOnRoad, engine, lossTime);

            // Blake's eyes, passenger seat. The player can look round a little (towards Jack, out of the windows).
            var head = Group(car.transform, "Blake Head", new Vector3(0.38f, 1.12f, 0.05f));
            head.transform.localRotation = Quaternion.Euler(4f, -14f, 0f);
            head.AddComponent<CinematicHeadLook>();
            var camera = CinematicCamera(head.transform, Vector3.zero, Vector3.zero, 62f);
            camera.farClipPlane = 220f;
            Crosshair();

            // The car that comes up behind them (PR #5). Only its lights exist; it follows the road behind them.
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
            Set(headlights, "followTarget", anchor.transform);

            // ---- Timeline: drive, lose it on the water, off the road into the tree.
            var route = tl.Asset.CreateTrack<CarRouteTrack>(null, "Car Route");
            var cruise = route.CreateClip<CarRouteClip>();
            cruise.displayName = "Cruise";
            cruise.start = 0;
            cruise.duration = lossTime;
            var cruiseAsset = (CarRouteClip)cruise.asset;
            cruiseAsset.distanceFrom = DriveStartDistance;
            cruiseAsset.distanceTo = lossDistance;
            cruiseAsset.progress = AnimationCurve.Linear(0f, 0f, 1f, 1f);

            var slideClip = route.CreateClip<CarRouteClip>();
            slideClip.displayName = "Loses grip, off the road";
            slideClip.start = lossTime;
            slideClip.duration = offRoad;                 // only the part on the road is seen; the rest happens in the dark
            CopySlide(slide, (CarRouteClip)slideClip.asset);
            ((CarRouteClip)slideClip.asset).playedFraction = playedFraction;

            var stopped = route.CreateClip<CarRouteClip>();
            stopped.displayName = "Stopped against the tree";
            stopped.start = crash;
            stopped.duration = 4.5;
            var stoppedAsset = (CarRouteClip)stopped.asset;
            // Behind the black: hold where it left the road, so the engine note dies with the picture.
            stoppedAsset.distanceFrom = stoppedAsset.distanceTo = atCut.distance;
            stoppedAsset.lateral = AnimationCurve.Constant(0f, 1f, atCut.lateral);
            stoppedAsset.yaw = AnimationCurve.Constant(0f, 1f, atCut.yaw);
            stoppedAsset.roll = AnimationCurve.Constant(0f, 1f, atCut.roll);
            stoppedAsset.pitch = AnimationCurve.Constant(0f, 1f, atCut.pitch);
            stoppedAsset.heave = AnimationCurve.Constant(0f, 1f, atCut.heave);
            stoppedAsset.steer = AnimationCurve.Constant(0f, 1f, atCut.extraSteer);
            EditorUtility.SetDirty(cruiseAsset);
            EditorUtility.SetDirty(slideClip.asset);
            EditorUtility.SetDirty(stoppedAsset);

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
                HeadlightsClip(headlightsTrack, "Tailgating", cue + 0.2, lossTime - cue - 0.2, 1f, 1f, 1f, 1f, 6f, 4.2f);
                // They brake as the brothers lose it, and fall back.
                HeadlightsClip(headlightsTrack, "Falls back", lossTime, crash - lossTime, 1f, 1f, 1f, 1f, 4.2f, 22f);
            }
            tl.Shake(0, lossTime, 0.08f, 0.5, 0.1)                 // engine / road vibration
              .Shake(lossTime, offRoad, 0.25f, 0.2, 0.0)             // tyres skating on the water
              .Audio("SFX 3", A("sfx_tyre_skid"), lossTime, 0.9f, offRoad) // spray and squeal, cut with the picture
              .Fade(crash, 4.5, 1f, 1f)                              // hard cut to black, no fade, held to the end
              .Audio("SFX", A("sfx_car_crash"), crash)               // the impact is heard, not seen
              .Audio("SFX 2", A("sfx_tinnitus"), crash + 0.5, 0.6f);
            var sequence = Cinematic(tl.Finish(crash + 4.5), completeSegment: true);
            var director = sequence.GetComponent<PlayableDirector>();
            director.SetGenericBinding(route, carOnRoad);
            if (headlightsTrack != null) director.SetGenericBinding(headlightsTrack, headlights);
        }

        // ------------------------------------------------------------------ 01 dashboard: gauges, radio, backlights

        /// <summary>
        /// Brings the dashboard to life: glowing dial faces with moving needles over the model's two dials, a lit radio
        /// screen over its infotainment display, and warm/cool backlights. Positions come from the car model
        /// (Source~/build_car_interior.py: dials at driver x ± 0.085, height 1.008, face 1.114; screen centre (0, 0.905, 0.956)).
        /// </summary>
        private static void DashboardLife(GameObject car, CarOnRoad carOnRoad, EngineSound engine, double lossTime)
        {
            var dash = Group(car.transform, "Dashboard (live)").transform;
            float driverX = PrefabBuilder.DriverSeat.x;

            // Dials: driver looks along +Z, so faces and needles face -Z.
            var tachFace = GaugeFaceMaterial("M_Gauge_Tach", "tex_gauge_tach", redFrom: 0.78f);
            var speedFace = GaugeFaceMaterial("M_Gauge_Speed", "tex_gauge_speed", redFrom: 2f);
            var needleMat = UnlitMaterial("M_Gauge_Needle", new Color(1f, 0.35f, 0.12f));
            Transform Dial(string name, float x, Material face)
            {
                var root = Group(dash, name, new Vector3(x, 1.008f, 1.108f)).transform;
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Face";
                Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(root, false);
                quad.transform.localScale = Vector3.one * 0.07f;
                quad.GetComponent<Renderer>().sharedMaterial = face;
                quad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var pivot = Group(root, "Needle", new Vector3(0f, 0f, -0.003f)).transform;
                var needle = Box(pivot, "Pointer", new Vector3(0f, 0.012f, 0f), new Vector3(0.0025f, 0.034f, 0.001f), needleMat, collider: false);
                needle.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Primitive(PrimitiveType.Cylinder, pivot, "Hub", new Vector3(0f, 0f, -0.001f), new Vector3(0.008f, 0.001f, 0.008f),
                    UnlitMaterial("M_Gauge_Hub", new Color(0.05f, 0.05f, 0.06f)), new Vector3(90f, 0f, 0f), collider: false);
                return pivot;
            }
            var revNeedle = Dial("Rev Counter", driverX - 0.085f, tachFace);
            var speedNeedle = Dial("Speedometer", driverX + 0.085f, speedFace);
            var gauges = car.AddComponent<DashboardGauges>();
            Set(gauges, "car", carOnRoad);
            Set(gauges, "engine", engine);
            Set(gauges, "speedNeedle", speedNeedle);
            Set(gauges, "revNeedle", revNeedle);

            // Cluster backlight and screen glow (small, unshadowed, so they only light the dash and hands).
            PointLight(dash, "Cluster Backlight", new Vector3(driverX, 1.0f, 1.02f), new Color(1f, 0.62f, 0.3f), 0.35f, 0.55f, LightShadows.None);
            PointLight(dash, "Radio Glow", new Vector3(0f, 0.9f, 0.88f), new Color(0.55f, 0.75f, 1f), 0.3f, 0.7f, LightShadows.None);
            PointLight(dash, "Footwell", new Vector3(driverX, 0.35f, 0.95f), new Color(1f, 0.6f, 0.3f), 0.08f, 0.6f, LightShadows.None);

            // Radio: a world-space canvas laid over the model's screen (tilted 9.5°, facing the cabin).
            var screenNormal = new Vector3(0f, -0.165f, -0.986f);   // towards the cabin, from the model
            var go = new GameObject("Radio Screen", typeof(RectTransform));
            go.transform.SetParent(dash, false);
            go.transform.localPosition = new Vector3(0f, 0.905f, 0.956f) + screenNormal * 0.002f;
            go.transform.localRotation = Quaternion.LookRotation(-screenNormal, Vector3.up);
            go.transform.localScale = Vector3.one * 0.0005f;           // 450 x 236 units = 0.225 x 0.118 m
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(450f, 236f);
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            UIImage(UIStretch(go.transform, "Background"), new Color(0.02f, 0.05f, 0.09f, 1f));
            var cyan = new Color(0.62f, 0.86f, 1f);
            var station = UIText(UIRect(go.transform, "Station", new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.8f)), "", 46, TextAnchor.MiddleLeft, cyan, FontStyle.Bold, shadow: false);
            var playing = UIText(UIRect(go.transform, "Now Playing", new Vector2(0.05f, 0.28f), new Vector2(0.95f, 0.5f)), "", 26, TextAnchor.MiddleLeft, new Color(cyan.r, cyan.g, cyan.b, 0.75f), shadow: false);
            var clock = UIText(UIRect(go.transform, "Clock", new Vector2(0.62f, 0.8f), new Vector2(0.95f, 0.98f)), "", 30, TextAnchor.MiddleRight, cyan, shadow: false);
            var info = UIText(UIRect(go.transform, "Info", new Vector2(0.05f, 0.05f), new Vector2(0.6f, 0.25f)), "", 24, TextAnchor.MiddleLeft, new Color(cyan.r, cyan.g, cyan.b, 0.6f), shadow: false);
            var bars = new Image[4];
            for (int i = 0; i < bars.Length; i++)
            {
                var bar = UIRect(go.transform, $"Signal_{i}", new Vector2(0.05f + i * 0.03f, 0.82f), new Vector2(0.07f + i * 0.03f, 0.86f + i * 0.03f));
                bars[i] = UIImage(bar, cyan);
            }
            var radio = go.AddComponent<CarRadioDisplay>();
            Set(radio, "station", station);
            Set(radio, "nowPlaying", playing);
            Set(radio, "clock", clock);
            Set(radio, "info", info);
            Set(radio, "signalBars", bars);
            Set(radio, "signalFade", new Vector2((float)lossTime * 0.45f, (float)lossTime * 0.75f));
        }

        private static Material UnlitMaterial(string name, Color color)
        {
            string path = $"{PlaceholderArtGenerator.MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            material = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Glowing round dial face (unlit, alpha-cut to a circle) with ticks over a 250° sweep.</summary>
        private static Material GaugeFaceMaterial(string name, string textureName, float redFrom)
        {
            string path = $"{PlaceholderArtGenerator.MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent Cutout");
            material = new Material(shader) { color = Color.white, mainTexture = GaugeTexture(textureName, redFrom) };
            if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
            if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Texture2D GaugeTexture(string name, float redFrom)
        {
            string path = $"{PlaceholderArtGenerator.TextureFolder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int size = 256;
            const float sweepFrom = -125f, sweepTo = 125f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            var face = new Color(0.03f, 0.035f, 0.04f, 1f);
            var tick = new Color(1f, 0.78f, 0.5f, 1f);
            var red = new Color(1f, 0.25f, 0.15f, 1f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x / (size - 1f) * 2f - 1f, dy = y / (size - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 0.98f) { pixels[y * size + x] = Color.clear; continue; }
                    float angle = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;              // 0 = up, clockwise positive
                    float f = Mathf.InverseLerp(sweepFrom, sweepTo, angle);
                    var c = face;
                    bool inSweep = angle >= sweepFrom && angle <= sweepTo;
                    if (inSweep)
                    {
                        float major = Mathf.Repeat(f * 10f + 0.5f, 1f) - 0.5f;      // 11 major ticks
                        float minor = Mathf.Repeat(f * 40f + 0.5f, 1f) - 0.5f;      // 41 minor ticks
                        bool isMajor = Mathf.Abs(major) < 0.05f && r > 0.66f && r < 0.9f;
                        bool isMinor = Mathf.Abs(minor) < 0.09f && r > 0.78f && r < 0.9f;
                        bool arc = r > 0.9f && r < 0.93f;
                        if (isMajor || isMinor || arc) c = f >= redFrom ? red : tick;
                    }
                    if (r > 0.93f && r <= 0.98f) c = new Color(0.25f, 0.25f, 0.27f, 1f); // bezel
                    pixels[y * size + x] = c;
                }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// The loss of control as one clip: the back steps out on the standing water at the start of the left-hander,
        /// Jack catches it, it swings the other way, he over-corrects, and the car runs wide off the right of the road,
        /// through the ditch and into the trees. Drop and tilt come from the actual ground under the wheels.
        /// </summary>
        private static CarRouteClip BuildSlideClip(RoadPath road, ForestRoadBuilder.CrashSite site, float lossDistance)
        {
            var clip = ScriptableObject.CreateInstance<CarRouteClip>();
            float T = (float)SlideDuration;
            float travel = DriveSpeed * T - 0.5f * SlideDeceleration * T * T;
            clip.distanceFrom = lossDistance;
            clip.distanceTo = lossDistance + travel;

            // Authored in seconds; converted to 0..1 of the clip.
            clip.lateral = SlideLateral();
            clip.yaw = Curve(T, (0f, 0f), (0.35f, -9f), (0.8f, 12f), (1.3f, -7f), (1.8f, 19f), (2.3f, 29f), (2.8f, 33f));
            clip.steer = Curve(T, (0f, 0f), (0.3f, 70f), (0.75f, -150f), (1.25f, 120f), (1.7f, -90f), (2.1f, -210f), (2.8f, -230f));

            var progress = new AnimationCurve();
            var heave = new AnimationCurve();
            var roll = new AnimationCurve();
            var pitch = new AnimationCurve();
            float restHeight = WheelHeights(road, site, lossDistance, 0f, 0f, out _, out _, out _, out _);
            for (float t = 0f; t <= T + 1e-3f; t += 0.1f)
            {
                float u = t / T;
                float distance = DriveSpeed * t - 0.5f * SlideDeceleration * t * t;
                progress.AddKey(u, distance / travel);
                float d = lossDistance + distance;
                float lateral = clip.lateral.Evaluate(u), yaw = clip.yaw.Evaluate(u);
                float mean = WheelHeights(road, site, d, lateral, yaw, out float fl, out float fr, out float rl, out float rr);
                heave.AddKey(u, mean - restHeight);
                roll.AddKey(u, Mathf.Atan2((fr + rr) - (fl + rl), 2f * 1.5f) * Mathf.Rad2Deg);   // right side lower -> negative
                pitch.AddKey(u, Mathf.Atan2((rl + rr) - (fl + fr), 2f * 2.6f) * Mathf.Rad2Deg);  // front lower -> nose down (+)

                // Keep the slide clear of trees and bushes: the car body from the rear axle to the front bumper.
                Vector3 centre = road.Position(d) + road.Right(d) * (ForestRoadBuilder.LaneOffset + lateral);
                Vector3 fwd = Quaternion.AngleAxis(yaw, Vector3.up) * road.Tangent(d);
                site.slide.Add(centre);
                site.slide.Add(centre + fwd * 2.4f);
            }
            for (int i = 0; i < progress.length; i++) { progress.SmoothTangents(i, 0f); heave.SmoothTangents(i, 0f); roll.SmoothTangents(i, 0f); pitch.SmoothTangents(i, 0f); }
            clip.progress = progress;
            clip.heave = heave;
            clip.roll = roll;
            clip.pitch = pitch;

            // The tree they hit: just beyond the front bumper at the end of the slide.
            var end = clip.Evaluate(1f);
            Vector3 c = road.Position(end.distance) + road.Right(end.distance) * (ForestRoadBuilder.LaneOffset + end.lateral);
            Vector3 f = Quaternion.AngleAxis(end.yaw, Vector3.up) * road.Tangent(end.distance);
            f.y = 0f;
            Vector3 treeXZ = c + f.normalized * 3.25f;
            float along = Vector3.Dot(treeXZ - road.Position(end.distance), road.Tangent(end.distance));
            float across = Vector3.Dot(treeXZ - road.Position(end.distance), road.Right(end.distance));
            site.impactTree = ForestRoadBuilder.GroundPoint(road, end.distance + along, across, site);
            return clip;
        }

        /// <summary>Metres the car drifts right of its lane during the slide (keys in 0..1 of SlideDuration).</summary>
        private static AnimationCurve SlideLateral() =>
            Curve((float)SlideDuration, (0f, 0f), (0.35f, 0.05f), (0.8f, 0.45f), (1.3f, 1.2f), (1.8f, 2.6f), (2.3f, 4.8f), (2.8f, 7.4f));

        /// <summary>Seconds into the slide when the car's centre is past the edge of the tarmac: the moment vision cuts out.</summary>
        private static double OffRoadTime()
        {
            var lateral = SlideLateral();
            float edge = ForestRoadBuilder.RoadHalfWidth + OffRoadMargin - ForestRoadBuilder.LaneOffset;
            for (float t = 0f; t <= (float)SlideDuration; t += 0.02f)
                if (lateral.Evaluate(t / (float)SlideDuration) >= edge) return t;
            return SlideDuration;
        }

        /// <summary>Height (relative to the road centre at 'd') under each wheel of a car at (d, lateral, yaw); returns the mean.</summary>
        private static float WheelHeights(RoadPath road, ForestRoadBuilder.CrashSite site, float d, float lateral, float yaw,
            out float fl, out float fr, out float rl, out float rr)
        {
            float baseY = road.Position(d).y;
            float s = Mathf.Sin(yaw * Mathf.Deg2Rad), c = Mathf.Cos(yaw * Mathf.Deg2Rad);
            float H(float wx, float wz)
            {
                float dd = d + wz * c - wx * s;
                float ll = ForestRoadBuilder.LaneOffset + lateral + wz * s + wx * c;
                float a = Mathf.Abs(ll);
                float offset = a <= ForestRoadBuilder.RoadHalfWidth ? ForestRoadBuilder.RoadSurface(ll)
                    : a <= ForestRoadBuilder.RoadHalfWidth + 0.45f ? -0.07f
                    : ForestRoadBuilder.GroundOffset(dd, ll, site);
                return road.Position(dd).y - baseY + offset;
            }
            fl = H(-0.75f, 2.0f); fr = H(0.75f, 2.0f); rl = H(-0.75f, -0.6f); rr = H(0.75f, -0.6f);
            return (fl + fr + rl + rr) * 0.25f;
        }

        private static AnimationCurve Curve(float duration, params (float time, float value)[] keys)
        {
            var curve = new AnimationCurve();
            foreach (var k in keys) curve.AddKey(k.time / duration, k.value);
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        private static void CopySlide(CarRouteClip from, CarRouteClip to)
        {
            to.distanceFrom = from.distanceFrom;
            to.distanceTo = from.distanceTo;
            to.progress = from.progress;
            to.lateral = from.lateral;
            to.yaw = from.yaw;
            to.roll = from.roll;
            to.pitch = from.pitch;
            to.heave = from.heave;
            to.steer = from.steer;
            Object.DestroyImmediate(from);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform child in parent)
            {
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Low mist drifting through the headlights: big faint particles around the car, simulated in world space.</summary>
        private static void GroundMist(Transform car)
        {
            var go = Group(car, "Ground Mist", new Vector3(0f, 0.6f, 25f));
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 9f;
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startColor = new Color(0.7f, 0.75f, 0.8f, 0.09f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 1.2f, 50f);
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = MistMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Material MistMaterial()
        {
            string path = PlaceholderArtGenerator.MaterialFolder + "/M_Mist.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            // Lit, so the mist only shows where the headlights catch it.
            var shader = Shader.Find("Universal Render Pipeline/Particles/Lit") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            material = new Material(shader) { color = Color.white };
            // Transparent, alpha blended, no depth write (URP particle shader properties).
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.mainTexture = SoftParticleTexture();
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Texture2D SoftParticleTexture()
        {
            string path = PlaceholderArtGenerator.TextureFolder + "/tex_soft_puff.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x / (size - 1f) * 2f - 1f, dy = y / (size - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * (0.6f + 0.6f * n)));
                }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A small dot in the centre of the screen, always shown (below the fader, so the black still covers it).</summary>
        private static void Crosshair()
        {
            var canvas = UICanvas(null, "HUD (crosshair)", 5).transform;
            var dot = UIRect(canvas, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            dot.sizeDelta = new Vector2(7f, 7f);
            var image = UIImage(dot, new Color(1f, 1f, 1f, 0.75f));
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            dot.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.6f);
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
