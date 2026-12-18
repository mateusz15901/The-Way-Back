using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Timeline;
using UnityEngine.UI;
using TheWayBack.Audio;
using TheWayBack.Chapter01;
using TheWayBack.Core.Flow;
using TheWayBack.EditorTools;
using TheWayBack.Narrative;
using TheWayOut.Blake.Audio;
using TheWayOut.Blake.Cinematics;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Builds scene 02 (first news report) as an in-world cinematic instead of a full-screen TV broadcast:
    /// a dark living room at dawn, rain outside, the TV left on. The camera moves through the room in slow shots
    /// (doorway, over the sofa, the brothers' photo, a phone ringing on the table, push in to the TV) while the
    /// anchor's report plays from the TV. The TV picture is live: a broadcast camera films a studio and crash
    /// footage set placed out of sight, and the TV's light on the room follows that picture.
    /// <para>
    /// Registers itself as the builder for 02_NewsCrash, so "Tools > The Way Back > Rebuild Placeholder Prefabs and
    /// Scenes" builds this version. "Tools > The Way Back > Chapter 1 > Rebuild 02 News Crash (living room)"
    /// rebuilds only this scene. Voice lines, subtitles and their timing come from DLG_02_NewsCrash, as before.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class NewsCrashHomeBuilder
    {
        private const string MaterialFolder = "Assets/Game/Blake/Art/Generated/Materials";
        private const string Dialogue = "DLG_02_NewsCrash";
        private const string TimelineName = "TL_02_NewsCrash";

        // CC0 music and sounds (sources and licenses: Assets/Game/Blake/Audio/CREDITS.md). Missing files are skipped.
        private const string MusicFolder = "Assets/Game/Blake/Audio/Music";
        private const string SfxFolder = "Assets/Game/Blake/Audio/SFX/02_NewsCrash";
        private const string ScoreDrone = MusicFolder + "/MUS_Searching_yd_CC0.ogg";
        private const string ScorePiano = MusicFolder + "/MUS_Sadness_Kistol_CC0.ogg";
        /// <summary>Piano level under the anchor: -18 dB.</summary>
        private const float PianoVolume = 0.126f;
        /// <summary>The drone sits a little lower (-21 dB): it is a bed, not a tune.</summary>
        private const float DroneVolume = 0.09f;

        // Out-of-sight sets the broadcast and photo cameras film.
        private static readonly Vector3 StudioOrigin = new Vector3(500f, 0f, 0f);
        private static readonly Vector3 FootageOrigin = new Vector3(560f, 0f, 0f);
        private static readonly Vector3 PhotoOrigin = new Vector3(620f, 0f, 0f);

        // Living room landmarks (room centre on the floor is the origin; the TV is on the north wall).
        private static readonly Vector3 TvScreenCentre = new Vector3(0f, 0.95f, 2.03f);
        private static readonly Vector3 PhonePosition = new Vector3(0.25f, 0.455f, 0.4f);
        private static readonly Vector3 PhotoPosition = new Vector3(-2.45f, 0.93f, 0.35f);

        static NewsCrashHomeBuilder()
        {
            Chapter01SceneBuilder.SceneOverrides[D.NewsCrashScene] = Build;
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Rebuild 02 News Crash (living room)")]
        private static void RebuildFromMenu()
        {
            if (PrefabBuilder.LoadProp("PH_NewsDesk") == null || D.LoadDialogue(Dialogue) == null)
            {
                EditorUtility.DisplayDialog("Rebuild 02 News Crash",
                    "Placeholder prefabs or dialogue are missing. Run Tools > The Way Back > Set Up Project first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string path = Chapter01SceneBuilder.ScenePath(D.NewsCrashScene);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Build();
            Chapter01SceneBuilder.AssignSaveIds(scene);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Blake] Rebuilt {path} (living room version). Open Window > Sequencing > Timeline and select [Cinematic] to scrub it.");
        }

        // ------------------------------------------------------------------ scene

        /// <summary>Builds the scene's content into the open (empty) scene.</summary>
        public static void Build()
        {
            ProjectPaths.EnsureFolder(MaterialFolder);
            SceneLighting();
            var segment = new GameObject("[Segment]");
            var segmentController = segment.AddComponent<SegmentController>();
            Set(segmentController, "holdBlackOnStart", false);
            RenderingSetup.AddGlobalVolume(segment.transform);

            var room = Header("Living Room");
            BuildRoom(room);
            var tv = BuildTv(room, out var screen, out var spillLights, out var tvSpeaker);
            BuildPhone(room, out var ringing);
            var photoFrame = BuildPhotoFrame(room);
            BuildSleeper(room);
            Sound(room);

            var broadcast = Header("Broadcast (off-screen)");
            var feedCamera = BuildStudio(broadcast);
            BuildFootage(broadcast);
            var feed = tv.AddComponent<BroadcastFeed>();
            Set(feed, "feedCamera", feedCamera);
            Set(feed, "screen", screen);
            var spill = tv.AddComponent<ScreenLightSpill>();
            Set(spill, "feed", feed);
            Set(spill, "lights", spillLights);

            BuildPhotoSet(photoFrame);

            var camera = RoomCamera();
            var drone = ScoreSource(camera.transform, "Score Drone");
            var piano = ScoreSource(camera.transform, "Score Piano");
            BuildTimeline(camera, feedCamera, ringing, tvSpeaker, drone, piano);
        }

        private static void SceneLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.018f, 0.021f, 0.03f);
            RenderSettings.fog = false;
        }

        private static Transform Header(string name) => new GameObject($"--- {name} ---").transform;

        private static Material M(string name) => PlaceholderArtGenerator.Load(name);
        private static AudioClip A(string name) => PlaceholderAudioGenerator.Load(name);

        private static GameObject Prop(string prop, Transform parent, Vector3 position, float yaw = 0f)
        {
            var prefab = PrefabBuilder.LoadProp(prop);
            if (prefab == null)
            {
                Debug.LogWarning($"[Blake] Placeholder prop {prop} is missing; run Tools > The Way Back > Set Up Project.");
                return Group(parent, prop + " (missing)", position, yaw);
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static Vector3 Look(Vector3 from, Vector3 to) => Quaternion.LookRotation(to - from).eulerAngles;

        // ------------------------------------------------------------------ room

        private static void BuildRoom(Transform room)
        {
            // 5.5 x 2.5 x 4.5 m, doorway to the hall in the south wall.
            Room(room, "Room", Vector3.zero, new Vector3(5.5f, 2.5f, 4.5f), M("M_Wood"), M("M_Wallpaper"), M("M_Concrete"),
                doorWall: "south", doorOffset: 1.6f);

            var hall = Group(room, "Hall", new Vector3(1.6f, 0f, -3.65f)).transform;
            Box(hall, "Floor", new Vector3(0f, -0.075f, 0f), new Vector3(1.4f, 0.15f, 2.6f), M("M_Wood"));
            Box(hall, "Ceiling", new Vector3(0f, 2.575f, 0f), new Vector3(1.4f, 0.15f, 2.6f), M("M_Concrete"));
            Box(hall, "Wall_E", new Vector3(0.775f, 1.25f, 0f), new Vector3(0.15f, 2.5f, 2.6f), M("M_Wallpaper"));
            Box(hall, "Wall_W", new Vector3(-0.775f, 1.25f, 0f), new Vector3(0.15f, 2.5f, 2.6f), M("M_Wallpaper"));
            Box(hall, "Wall_S", new Vector3(0f, 1.25f, -1.375f), new Vector3(1.7f, 2.5f, 0.15f), M("M_Wallpaper"));
            Box(hall, "Coats", new Vector3(0.62f, 1.45f, -0.4f), new Vector3(0.18f, 0.7f, 0.5f), M("M_Fabric"), collider: false);

            var furniture = Group(room, "Furniture").transform;
            // Sofa facing the TV.
            var sofa = Group(furniture, "Sofa", new Vector3(0f, 0f, -0.9f)).transform;
            Box(sofa, "Seat", new Vector3(0f, 0.21f, 0f), new Vector3(2.1f, 0.42f, 0.9f), M("M_Fabric"));
            Box(sofa, "Back", new Vector3(0f, 0.62f, -0.37f), new Vector3(2.1f, 0.5f, 0.18f), M("M_Fabric"));
            Box(sofa, "Arm_L", new Vector3(-0.97f, 0.52f, 0f), new Vector3(0.18f, 0.24f, 0.9f), M("M_Fabric"));
            Box(sofa, "Arm_R", new Vector3(0.97f, 0.52f, 0f), new Vector3(0.18f, 0.24f, 0.9f), M("M_Fabric"));

            // Coffee table, a mug gone cold, the remote.
            var table = Group(furniture, "Coffee Table", new Vector3(0f, 0f, 0.45f)).transform;
            Box(table, "Top", new Vector3(0f, 0.42f, 0f), new Vector3(1.1f, 0.05f, 0.55f), M("M_WoodDark"));
            foreach (var x in new[] { -0.5f, 0.5f })
            foreach (var z in new[] { -0.22f, 0.22f })
                Box(table, "Leg", new Vector3(x, 0.2f, z), new Vector3(0.05f, 0.4f, 0.05f), M("M_WoodDark"));
            Primitive(PrimitiveType.Cylinder, table, "Mug", new Vector3(0.02f, 0.495f, 0.08f), new Vector3(0.08f, 0.05f, 0.08f), M("M_Paper"), collider: false);
            Box(table, "Remote", new Vector3(-0.3f, 0.452f, -0.05f), new Vector3(0.05f, 0.015f, 0.17f), M("M_Plastic"), new Vector3(0f, 25f, 0f), false);

            // Sideboard on the west wall with the brothers' photo, a lamp that is off, books.
            var sideboard = Group(furniture, "Sideboard", new Vector3(-2.5f, 0f, 0.6f)).transform;
            Box(sideboard, "Body", new Vector3(0f, 0.4f, 0f), new Vector3(0.45f, 0.8f, 1.6f), M("M_WoodDark"));
            Primitive(PrimitiveType.Cylinder, sideboard, "Lamp Base", new Vector3(0.02f, 0.9f, 0.55f), new Vector3(0.12f, 0.1f, 0.12f), M("M_Plastic"), collider: false);
            Primitive(PrimitiveType.Cylinder, sideboard, "Lamp Shade", new Vector3(0.02f, 1.1f, 0.55f), new Vector3(0.28f, 0.1f, 0.28f), M("M_Paper"), collider: false);
            Box(sideboard, "Books", new Vector3(0.02f, 0.87f, -0.55f), new Vector3(0.2f, 0.14f, 0.3f), M("M_Fabric"), collider: false);

            // Window on the east wall: grey-blue dawn, rain (heard, not seen).
            var window = Group(room, "Window", new Vector3(2.73f, 1.45f, -0.3f)).transform;
            var glass = Primitive(PrimitiveType.Quad, window, "Glass (dawn)", Vector3.zero, new Vector3(1.3f, 1.15f, 1f),
                UnlitMaterial("M_Blake_WindowDawn", new Color(0.07f, 0.1f, 0.17f)), new Vector3(0f, 90f, 0f), false);
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(window, "Frame_Top", new Vector3(-0.02f, 0.6f, 0f), new Vector3(0.06f, 0.06f, 1.4f), M("M_Paper"), collider: false);
            Box(window, "Frame_Bottom", new Vector3(-0.04f, -0.6f, 0f), new Vector3(0.12f, 0.06f, 1.4f), M("M_Paper"), collider: false);
            Box(window, "Mullion", new Vector3(-0.02f, 0f, 0f), new Vector3(0.05f, 1.2f, 0.05f), M("M_Paper"), collider: false);
            Box(window, "Curtain", new Vector3(-0.08f, 0f, -0.78f), new Vector3(0.06f, 1.5f, 0.35f), M("M_Fabric"), collider: false);
            SpotLight(window, "Dawn Light", new Vector3(-0.1f, 0.3f, 0f), new Vector3(20f, -90f, 0f),
                new Color(0.42f, 0.52f, 0.78f), 0.9f, 7f, 80f);
        }

        /// <summary>TV on a stand against the north wall. Its spill lights are driven by the picture at runtime.</summary>
        private static GameObject BuildTv(Transform room, out Renderer screen, out Light[] spillLights, out AudioSource speaker)
        {
            var tv = Group(room, "TV", Vector3.zero);
            var t = tv.transform;
            Box(t, "Stand", new Vector3(0f, 0.25f, 2.0f), new Vector3(1.6f, 0.5f, 0.45f), M("M_WoodDark"));
            Box(t, "Body", new Vector3(0f, TvScreenCentre.y, 2.07f), new Vector3(1.25f, 0.74f, 0.05f), M("M_Plastic"));
            Box(t, "Foot", new Vector3(0f, 0.53f, 2.05f), new Vector3(0.35f, 0.06f, 0.2f), M("M_Plastic"), collider: false);
            var screenGo = Primitive(PrimitiveType.Quad, t, "Screen", TvScreenCentre, new Vector3(1.18f, 0.665f, 1f),
                UnlitMaterial("M_Blake_TVScreen", Color.black), default, false);
            screen = screenGo.GetComponent<Renderer>();
            screen.shadowCastingMode = ShadowCastingMode.Off;

            var spill = SpotLight(t, "Screen Spill", TvScreenCentre + new Vector3(0f, 0f, -0.08f), new Vector3(0f, 180f, 0f),
                new Color(0.7f, 0.75f, 0.9f), 2.4f, 8f, 125f);
            var near = PointLight(t, "Screen Glow", TvScreenCentre + new Vector3(0f, 0f, -0.35f),
                new Color(0.7f, 0.75f, 0.9f), 0.7f, 3.2f, LightShadows.None);
            spillLights = new[] { spill, near };

            // The broadcast's music and newsroom bed come out of the TV, muffled by its small speakers.
            var speakerGo = Group(t, "TV Speaker", TvScreenCentre + new Vector3(0f, -0.3f, 0f));
            speaker = speakerGo.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0.6f;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            speaker.minDistance = 1f;
            speaker.maxDistance = 12f;
            speakerGo.AddComponent<AudioHighPassFilter>().cutoffFrequency = 250f;
            speakerGo.AddComponent<AudioLowPassFilter>().cutoffFrequency = 4200f;
            return tv;
        }

        /// <summary>Phone face up on the coffee table. "Ringing" (lit screen, light, buzz) is switched by the timeline.</summary>
        private static GameObject BuildPhone(Transform room, out GameObject ringing)
        {
            var phone = Group(room, "Phone", PhonePosition, 18f);
            var t = phone.transform;
            Box(t, "Body", Vector3.zero, new Vector3(0.075f, 0.009f, 0.155f), M("M_Plastic"), collider: false);
            Primitive(PrimitiveType.Quad, t, "Screen (off)", new Vector3(0f, 0.0047f, 0f), new Vector3(0.069f, 0.148f, 1f),
                UnlitMaterial("M_Blake_PhoneOff", new Color(0.01f, 0.01f, 0.012f)), new Vector3(90f, 0f, 0f), false);

            ringing = Group(t, "Ringing", Vector3.zero);
            var r = ringing.transform;
            var lit = Primitive(PrimitiveType.Quad, r, "Screen (lit)", new Vector3(0f, 0.0049f, 0f), new Vector3(0.069f, 0.148f, 1f),
                UnlitMaterial("M_Blake_PhoneLit", new Color(0.55f, 0.62f, 0.75f)), new Vector3(90f, 0f, 0f), false);
            lit.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            PointLight(r, "Screen Light", new Vector3(0f, 0.05f, 0f), new Color(0.65f, 0.75f, 1f), 0.35f, 0.7f, LightShadows.None);

            // Caller screen. Top of the phone points +Z in its local space.
            var canvasGo = new GameObject("Caller", typeof(RectTransform));
            canvasGo.transform.SetParent(r, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0.0052f, 0f);
            canvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.0001f;
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvasGo.transform;
            rect.sizeDelta = new Vector2(680f, 1460f);
            var dark = new Color(0.06f, 0.07f, 0.1f);
            UIText(UIRect(rect, "Label", new Vector2(0f, 0.74f), new Vector2(1f, 0.82f)), "Incoming call", 52, TextAnchor.MiddleCenter, dark, shadow: false);
            // A landline with its number withheld: Jack, on the hall phone in 07_JackWakes. Early morning, still dark.
            UIText(UIRect(rect, "Time", new Vector2(0f, 0.88f), new Vector2(1f, 0.95f)), "06:12", 60, TextAnchor.MiddleCenter, dark, shadow: false);
            UIText(UIRect(rect, "Number", new Vector2(0f, 0.64f), new Vector2(1f, 0.74f)), "Unknown number", 76, TextAnchor.MiddleCenter, dark, FontStyle.Bold, shadow: false);
            UIImage(UIRect(rect, "Decline", new Vector2(0.14f, 0.1f), new Vector2(0.34f, 0.19f)), new Color(0.75f, 0.2f, 0.2f));
            UIImage(UIRect(rect, "Answer", new Vector2(0.66f, 0.1f), new Vector2(0.86f, 0.19f)), new Color(0.2f, 0.62f, 0.32f));

            var source = ringing.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0.85f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 0.4f;
            source.maxDistance = 9f;
            ringing.AddComponent<VoiceMixExempt>(); // must stay audible over the anchor
            var buzz = ringing.AddComponent<PhoneBuzz>();
            Set(buzz, "body", t);
            ringing.SetActive(false);
            return phone;
        }

        private static Renderer BuildPhotoFrame(Transform room)
        {
            // Leaning back slightly, facing into the room (+X).
            var frame = Group(room, "Photo Frame (Blake and Jack)", PhotoPosition);
            frame.transform.localRotation = Quaternion.Euler(8f, -90f, 0f);
            var t = frame.transform;
            Box(t, "Frame", new Vector3(0f, 0f, 0.012f), new Vector3(0.23f, 0.28f, 0.02f), M("M_WoodDark"), collider: false);
            Box(t, "Stand", new Vector3(0f, -0.05f, 0.07f), new Vector3(0.03f, 0.2f, 0.01f), M("M_WoodDark"), new Vector3(-30f, 0f, 0f), false);
            var photo = Primitive(PrimitiveType.Quad, t, "Photo", Vector3.zero, new Vector3(0.19f, 0.2375f, 1f),
                LitMaterial("M_Blake_Photo", Color.white, 0.82f), default, false);
            return photo.GetComponent<Renderer>();
        }

        /// <summary>The mum model (Art/Models/Characters/MumAsleep, built by Source~/build_sleeping_mum.py).</summary>
        private const string MumModelPath = "Assets/_Project/Art/Models/Characters/MumAsleep/MumAsleep.fbx";

        /// <summary>
        /// Blake and Jack's mum, who waited up for them and fell asleep on the sofa under a throw, curled on her side
        /// with her back to the room and her face to the TV. She never stirs: her phone on the table is on vibrate, and
        /// the TV light plays over her like it does over the rest of the room. Uses the MumAsleep model (middle-aged woman,
        /// grey knit top, wool throw that rises and falls with her breathing). If the model is not imported yet, falls back to
        /// a plain blanket and a head so the scene still builds.
        /// </summary>
        private static void BuildSleeper(Transform room)
        {
            // Sofa seat: centre (0, 0.42 top, -0.9), 0.9 deep, backrest front face at z = -1.18.
            var sleeper = Group(room, "Mum (asleep on sofa)", new Vector3(-0.12f, 0.43f, -0.88f)).transform;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MumModelPath);
            if (model == null)
            {
                Debug.LogWarning($"[Blake] {MumModelPath} is missing; using the placeholder blanket for mum. Run build_sleeping_mum.py (see Source~).");
                sleeper.localPosition = new Vector3(0f, 0f, -0.88f);
                Primitive(PrimitiveType.Capsule, sleeper, "Blanket", new Vector3(0.15f, 0.58f, 0.02f), new Vector3(0.42f, 0.75f, 0.36f),
                    M("M_Bedding"), new Vector3(0f, 0f, 90f), false);
                Primitive(PrimitiveType.Sphere, sleeper, "Head", new Vector3(-0.72f, 0.64f, -0.02f), new Vector3(0.2f, 0.19f, 0.22f),
                    M("M_WoodDark"), default, false);
                Box(sleeper, "Cushion", new Vector3(-0.8f, 0.5f, 0f), new Vector3(0.3f, 0.12f, 0.4f), M("M_Fabric"), new Vector3(0f, 0f, 10f), false);
                return;
            }

            var figure = (GameObject)PrefabUtility.InstantiatePrefab(model, sleeper);
            figure.name = "Mum";
            figure.transform.localPosition = Vector3.zero;
            figure.transform.localRotation = Quaternion.identity;
            // Curled up she is 0.75 m front to back; shrink her a touch so her back rests against the sofa back.
            figure.transform.localScale = Vector3.one * 0.86f;
            foreach (var c in figure.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var t in figure.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith("_Blanket")) continue;
                var breath = t.gameObject.AddComponent<SleepingBreath>();
                Set(breath, "phase", 1.3f);
            }

            // The cushion her head is on (head is at -X, hair centre about 0.4 m from her middle).
            Box(sleeper, "Cushion", new Vector3(-0.42f, 0.04f, 0.1f), new Vector3(0.34f, 0.1f, 0.46f), M("M_Fabric"), default, false);
        }

        private static void Sound(Transform room)
        {
            var go = Group(room, "Ambience");
            var zone = go.AddComponent<AmbienceZone>();
            Set(zone, "ambience", A("amb_house_night_loop"));
            Set(zone, "volume", 0.35f);
            Set(zone, "applyOnStart", true);

            var rainClip = Clip(SfxFolder + "/SFX_RainOnWindow_CC0.ogg") ?? A("amb_rain_loop");
            var rain = LoopingSource(room, "Rain on the window", new Vector3(2.6f, 1.4f, -0.3f), rainClip, 0.45f, 0.5f, 14f);
            rain.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1400f; // heard through glass

            // A wall clock in the quiet room: the only steady thing while the news plays.
            var tick = Clip(SfxFolder + "/SFX_ClockTick_CC0.ogg");
            if (tick != null)
            {
                var clock = Group(room, "Wall Clock", new Vector3(-1.4f, 1.95f, 2.12f)).transform;
                Primitive(PrimitiveType.Cylinder, clock, "Face", Vector3.zero, new Vector3(0.28f, 0.01f, 0.28f), M("M_Paper"),
                    new Vector3(90f, 0f, 0f), false);
                var source = LoopingSource(clock, "Tick", Vector3.zero, tick, 0.22f, 0.9f, 7f);
                source.minDistance = 0.8f;
            }
        }

        private static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        /// <summary>
        /// Non-diegetic score: a 2D source on the camera (one per score track), exempt from dialogue ducking so it
        /// sits at a steady level under the anchor instead of pumping with every line.
        /// </summary>
        private static AudioSource ScoreSource(Transform camera, string name)
        {
            var go = Group(camera, name);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 64;
            go.AddComponent<VoiceMixExempt>();
            return source;
        }

        private static Camera RoomCamera()
        {
            var go = new GameObject("Cinematic Camera");
            go.tag = "MainCamera";
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = 45f;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = 60f; // never reaches the broadcast sets
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            go.AddComponent<AudioListener>();
            // No CameraShake here: it pins the camera to its start pose every frame, which would undo the shots.
            RenderingSetup.EnablePostProcessing(camera);
            go.transform.SetPositionAndRotation(new Vector3(1.6f, 1.55f, -4.3f), Quaternion.Euler(Look(new Vector3(1.6f, 1.55f, -4.3f), new Vector3(0.6f, 1f, 2f))));
            return camera;
        }

        // ------------------------------------------------------------------ what the TV shows

        /// <summary>News studio, as in the old version of this scene, filmed by the broadcast camera with its graphics.</summary>
        private static Camera BuildStudio(Transform broadcast)
        {
            var studio = Group(broadcast, "Studio", StudioOrigin).transform;
            Box(studio, "Floor", new Vector3(0f, -0.05f, 1f), new Vector3(10f, 0.1f, 8f), M("M_Plastic"));
            Box(studio, "Backdrop", new Vector3(0f, 2.25f, 3f), new Vector3(9f, 4.5f, 0.2f), M("M_NewsBackdrop"));
            Box(studio, "Wall Screen", new Vector3(1.6f, 1.9f, 2.85f), new Vector3(2.4f, 1.35f, 0.05f), M("M_Screen"), collider: false);
            Prop("PH_NewsDesk", studio, new Vector3(0f, 0f, 0.6f));
            Prop("PH_Person_Anchor", studio, new Vector3(-0.3f, -0.05f, 1.25f), 180f).name = "Anchor";
            SpotLight(studio, "Key", new Vector3(-1.5f, 3f, -1.5f), new Vector3(35f, 30f, 0f), new Color(1f, 0.96f, 0.9f), 8f, 10f, 45f);
            PointLight(studio, "Fill", new Vector3(1.8f, 2f, -1f), new Color(0.8f, 0.85f, 1f), 1.2f, 8f, LightShadows.None);
            PointLight(studio, "Rim", new Vector3(0f, 2.8f, 2.5f), new Color(0.6f, 0.75f, 1f), 1.2f, 4f, LightShadows.None);

            var camGo = new GameObject("Broadcast Camera");
            camGo.transform.SetPositionAndRotation(StudioOrigin + AnchorShotPosition, Quaternion.Euler(AnchorShotRotation));
            var camera = camGo.AddComponent<Camera>();
            camera.fieldOfView = 30f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 120f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.depth = -10f;

            BroadcastGraphics(camera);
            return camera;
        }

        private static readonly Vector3 AnchorShotPosition = new Vector3(-0.15f, 1.3f, -2.4f);
        private static readonly Vector3 AnchorShotRotation = new Vector3(3f, 0f, 0f);

        /// <summary>Lower third, channel bug and ticker, drawn into the broadcast picture (not on the player's screen).</summary>
        private static void BroadcastGraphics(Camera feedCamera)
        {
            var canvas = UICanvas(feedCamera.transform, "Broadcast Graphics", 0);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = feedCamera;
            canvas.planeDistance = 0.5f;
            var root = canvas.transform;
            var view = canvas.gameObject.AddComponent<NewsBroadcastView>();

            var bug = UIRect(root, "ChannelBug", new Vector2(0f, 1f), new Vector2(0f, 1f), pivot: new Vector2(0f, 1f));
            bug.sizeDelta = new Vector2(220f, 60f);
            bug.anchoredPosition = new Vector2(60f, -50f);
            UIImage(bug, new Color(0.75f, 0.08f, 0.08f, 0.95f));
            UIText(UIStretch(bug, "Label"), "ACN NEWS", 30, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold, shadow: false);

            var live = UIRect(root, "Live", new Vector2(1f, 1f), new Vector2(1f, 1f), pivot: new Vector2(1f, 1f));
            live.sizeDelta = new Vector2(220f, 50f);
            live.anchoredPosition = new Vector2(-60f, -55f);
            UIImage(live, new Color(0f, 0f, 0f, 0.6f));
            var clockText = UIText(UIStretch(live, "Clock"), "", 28, TextAnchor.MiddleCenter, Color.white, shadow: false);

            var lowerThird = UIRect(root, "LowerThird", new Vector2(0.05f, 0.12f), new Vector2(0.8f, 0.27f));
            var tag = UIRect(lowerThird, "Breaking", new Vector2(0f, 0.6f), new Vector2(0.22f, 1f));
            UIImage(tag, new Color(0.75f, 0.08f, 0.08f));
            UIText(UIStretch(tag, "Label"), "BREAKING NEWS", 28, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold, shadow: false);
            var headBar = UIRect(lowerThird, "HeadlineBar", Vector2.zero, new Vector2(1f, 0.6f));
            UIImage(headBar, new Color(0.95f, 0.95f, 0.95f));
            var headline = UIText(UIRect(headBar, "Headline", new Vector2(0f, 0.4f), Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f)),
                "", 40, TextAnchor.MiddleLeft, new Color(0.08f, 0.08f, 0.1f), FontStyle.Bold, shadow: false);
            var sub = UIText(UIRect(headBar, "Subheadline", Vector2.zero, new Vector2(1f, 0.4f), new Vector2(24f, 4f), new Vector2(-24f, 0f)),
                "", 26, TextAnchor.MiddleLeft, new Color(0.2f, 0.2f, 0.25f), shadow: false);

            var tickerBar = UIRect(root, "TickerBar", new Vector2(0f, 0.04f), new Vector2(1f, 0.1f));
            UIImage(tickerBar, new Color(0.05f, 0.08f, 0.16f, 0.95f));
            tickerBar.gameObject.AddComponent<RectMask2D>();
            var tickerRect = UIRect(tickerBar, "Ticker", new Vector2(1f, 0f), new Vector2(1f, 1f), pivot: new Vector2(0f, 0.5f));
            tickerRect.sizeDelta = new Vector2(3600f, 0f);
            const string ticker = "Old Mill Road closed between Ashby Vale and Fernley while investigators remain at the scene   •   Drivers advised to find alternative routes   •   Heavy rain overnight across the region   •   ";
            var tickerText = UIText(tickerRect, ticker + ticker, 28, TextAnchor.MiddleLeft, Color.white, shadow: false);
            tickerText.horizontalOverflow = HorizontalWrapMode.Overflow;

            view.headlineText = "SERIOUS CRASH ON OLD MILL ROAD";
            view.subheadlineText = "One man taken to hospital  |  Second occupant not yet found";
            Set(view, "headline", headline);
            Set(view, "subheadline", sub);
            Set(view, "clock", clockText);
            Set(view, "ticker", tickerRect);
            Set(view, "broadcastTime", "06:12");
            Set(view, "subtitleRaise", 0f); // graphics are on the TV, the player's subtitles stay where they are
        }

        /// <summary>Night footage from the scene of the crash, cut into the report: road closed, emergency lights.</summary>
        private static void BuildFootage(Transform broadcast)
        {
            var site = Group(broadcast, "Crash Footage", FootageOrigin).transform;
            Box(site, "Road", new Vector3(0f, -0.05f, 10f), new Vector3(7f, 0.1f, 40f), M("M_Asphalt"));
            Box(site, "Verge_R", new Vector3(13.5f, -0.1f, 10f), new Vector3(20f, 0.1f, 40f), M("M_Grass"));
            Box(site, "Verge_L", new Vector3(-13.5f, -0.1f, 10f), new Vector3(20f, 0.1f, 40f), M("M_Grass"));
            Prop("PH_CrashedCar", site, new Vector3(4.5f, 0f, 8f), 25f);
            Prop("PH_Ambulance", site, new Vector3(-1.2f, 0f, 13f), 165f);
            Prop("PH_Person_Police", site, new Vector3(1.2f, 0f, 6f), 200f).name = "Officer";
            Prop("PH_Tree", site, new Vector3(8.5f, 0f, 10f));
            Prop("PH_Tree", site, new Vector3(-7f, 0f, 16f));
            Box(site, "Cordon Tape", new Vector3(0f, 0.95f, 4f), new Vector3(6.5f, 0.04f, 0.01f), UnlitMaterial("M_Blake_Tape", new Color(0.9f, 0.85f, 0.75f)), collider: false);

            var red = PointLight(site, "Beacon Red", new Vector3(-1.9f, 2.4f, 12.2f), new Color(1f, 0.1f, 0.08f), 6f, 14f, LightShadows.None);
            var blue = PointLight(site, "Beacon Blue", new Vector3(-0.5f, 2.4f, 12.2f), new Color(0.15f, 0.3f, 1f), 6f, 14f, LightShadows.None);
            var flasher = site.gameObject.AddComponent<EmergencyLightFlasher>();
            Set(flasher, "redLights", new[] { red });
            Set(flasher, "blueLights", new[] { blue });
            SpotLight(site, "Work Light", new Vector3(-3f, 3.5f, 3f), new Vector3(30f, 45f, 0f), new Color(1f, 0.95f, 0.85f), 5f, 20f, 60f);
        }

        private static readonly Vector3 FootageWideFrom = new Vector3(-2.6f, 1.7f, -1.5f);
        private static readonly Vector3 FootageWideTo = new Vector3(-2.2f, 1.65f, -0.6f);
        private static readonly Vector3 FootageLookAt = new Vector3(3.5f, 0.7f, 8f);
        private static readonly Vector3 FootageCloseFrom = new Vector3(-0.6f, 1.5f, 1.5f);
        private static readonly Vector3 FootageCloseTo = new Vector3(-0.4f, 1.5f, 2.2f);
        private static readonly Vector3 FootageCloseLookAt = new Vector3(1.2f, 1.2f, 6f);

        /// <summary>Blake and Jack posed side by side somewhere bright; photographed once into the frame on the sideboard.</summary>
        private static void BuildPhotoSet(Renderer photo)
        {
            var set = Group(Header("Photo (off-screen)"), "Photo Set", PhotoOrigin).transform;
            Box(set, "Backdrop", new Vector3(0f, 1.5f, 4f), new Vector3(6f, 3f, 0.1f), LitMaterial("M_Blake_PhotoSky", new Color(0.62f, 0.72f, 0.82f), 0.1f));
            Box(set, "Ground", new Vector3(0f, -0.05f, 2f), new Vector3(6f, 0.1f, 6f), M("M_Grass"));
            var blake = CharacterModels.MakePerson("Blake (photo)", "Blake", CharacterModels.Pose.Standing, M("M_Fabric"), M("M_Skin"));
            blake.transform.SetParent(set, false);
            blake.transform.SetLocalPositionAndRotation(new Vector3(-0.28f, 0f, 2f), Quaternion.Euler(0f, 172f, 0f));
            var jack = CharacterModels.MakePerson("Jack (photo)", "Jack", CharacterModels.Pose.Standing, M("M_Fabric"), M("M_Skin"));
            jack.transform.SetParent(set, false);
            jack.transform.SetLocalPositionAndRotation(new Vector3(0.28f, 0f, 2f), Quaternion.Euler(0f, 188f, 0f));
            SpotLight(set, "Sun", new Vector3(-1.5f, 3f, 0.3f), new Vector3(40f, 35f, 0f), new Color(1f, 0.93f, 0.8f), 6f, 8f, 60f);
            PointLight(set, "Bounce", new Vector3(0.8f, 1.2f, 0.8f), new Color(0.85f, 0.9f, 1f), 1.2f, 5f, LightShadows.None);

            var camGo = Group(set, "Photo Camera", new Vector3(0f, 1.5f, 0.55f));
            camGo.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            var camera = camGo.AddComponent<Camera>();
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.6f, 0.7f, 0.8f);
            camera.depth = -20f;
            camera.enabled = false;

            var shot = camGo.AddComponent<RenderOnce>();
            Set(shot, "photoCamera", camera);
            Set(shot, "target", photo);
        }

        // ------------------------------------------------------------------ timeline

        private static void BuildTimeline(Camera roomCamera, Camera feedCamera, GameObject ringing, AudioSource tvSpeaker,
            AudioSource scoreDrone, AudioSource scorePiano)
        {
            var dialogue = D.LoadDialogue(Dialogue);
            var tl = TimelineBuilder.Create(TimelineName);
            tl.Audio("Music", A("sfx_news_sting"), 0, 0.8f);

            // Same timing as the studio version: the report starts at 1.6 s. Note when each line starts.
            int lineCount = dialogue != null ? dialogue.lines.Count : 0;
            var starts = new double[4];
            double t = 1.6;
            for (int i = 0; i < 4; i++)
            {
                starts[i] = t;
                if (i < lineCount) t = tl.Lines(dialogue, t, i, 1);
                else t += 7.0; // no line: keep a sensible gap so the shots still work
            }
            if (lineCount > 4) t = tl.Lines(dialogue, t, 4);
            double end = t;

            tl.Audio("Bed", A("amb_newsroom_loop"), 1.2, 0.35f, end - 0.2, loop: true)
              .Fade(end + 0.3, 1.2, 0f, 1f);
            // The phone: Jack calling his mum from the hall phone in 07_JackWakes (Assets/Game/Jack, PhoneCall).
            // Call 1 rings out while the camera is on the phone; he hangs up, redials, and call 2 buzzes in the
            // dark after the fade, then stops dead when he puts the phone down. Keep these in step with the
            // attempts in JackPhoneCallBuilder (ring lengths 8 s and 3.2 s, about 6 s between them).
            // Call 2 should come as the report ends, not over it, so call 1 starts no earlier than that allows.
            double ring1Length = 8.0, ringGap = 6.0, ring2Length = 3.2;
            double ring1Start = System.Math.Max(starts[2] + 1.3, end - ring1Length - ringGap);
            double ring2Start = ring1Start + ring1Length + ringGap;
            double length = System.Math.Max(end + 1.8, ring2Start + ring2Length + 0.6);
            var timeline = tl.Asset;

            // --- Score (not from the TV): a low drone from the first shot, then a sparse piano from the photo of
            // the brothers to the end. -21 / -18 dB, eased in and out so it never starts or stops abruptly.
            double pianoIn = starts[2] - 0.6;
            ScoreClip(tl, "Score Drone", Clip(ScoreDrone), 0.4, length - 0.4, 4.0, 2.5, DroneVolume);
            ScoreClip(tl, "Score Piano", Clip(ScorePiano), pianoIn, length - pianoIn, 3.0, 2.5, PianoVolume);

            // --- Room shots
            var room = timeline.CreateTrack<CameraShotTrack>(null, "Room Camera");
            double a = starts[0] + 4.2;            // doorway
            double b = starts[1] - 0.2;            // over the sofa
            double c = starts[2] + 0.6;            // photo (crash footage on the TV lights it blue)
            double d = starts[3] + 0.3;            // phone ringing
            var hallFrom = new Vector3(1.6f, 1.55f, -4.3f);
            var hallTo = new Vector3(1.55f, 1.5f, -3.0f);
            var hallLook = new Vector3(0.6f, 1f, 2f);
            Shot(room, 0, a, hallFrom, Look(hallFrom, hallLook), hallTo, Look(hallTo, hallLook), 50f, 48f, 0.2f);

            var sofaFrom = new Vector3(-1.25f, 1.28f, -1.95f);
            var sofaTo = new Vector3(-0.7f, 1.24f, -1.95f);
            Shot(room, a, b - a, sofaFrom, Look(sofaFrom, TvScreenCentre), sofaTo, Look(sofaTo, TvScreenCentre + Vector3.right * 0.2f), 42f, 42f, 0.25f);

            var photoFrom = PhotoPosition + new Vector3(0.55f, 0.08f, -0.08f);
            var photoTo = PhotoPosition + new Vector3(0.4f, 0.05f, -0.04f);
            Shot(room, b, c - b, photoFrom, Look(photoFrom, PhotoPosition), photoTo, Look(photoTo, PhotoPosition), 34f, 32f, 0.15f);

            var phoneFrom = PhonePosition + new Vector3(0.38f, 0.38f, -0.4f);
            var phoneTo = PhonePosition + new Vector3(0.28f, 0.3f, -0.3f);
            Shot(room, c, d - c, phoneFrom, Look(phoneFrom, PhonePosition), phoneTo, Look(phoneTo, PhonePosition), 38f, 36f, 0.2f);

            var pushFrom = new Vector3(0.35f, 1.32f, -1.9f);
            var pushTo = new Vector3(0f, 1.0f, 0.95f);
            Shot(room, d, length - d, pushFrom, Look(pushFrom, TvScreenCentre), pushTo, Look(pushTo, TvScreenCentre), 48f, 40f, 0.15f, ShotEase.EaseOut);

            // --- What the TV shows: anchor, crash footage, anchor, footage, anchor.
            var tv = timeline.CreateTrack<CameraShotTrack>(null, "Broadcast Camera");
            var anchorPos = StudioOrigin + AnchorShotPosition;
            var wideFrom = FootageOrigin + FootageWideFrom;
            var wideTo = FootageOrigin + FootageWideTo;
            var wideLook = FootageOrigin + FootageLookAt;
            var closeFrom = FootageOrigin + FootageCloseFrom;
            var closeTo = FootageOrigin + FootageCloseTo;
            var closeLook = FootageOrigin + FootageCloseLookAt;
            double footage1 = starts[1];
            double anchor2 = starts[2] + 2.5;
            double footage2 = starts[3] + 0.5;
            double anchor3 = starts[3] + 4.0;
            Shot(tv, 0, footage1, anchorPos, AnchorShotRotation, anchorPos, AnchorShotRotation, 30f, 30f, 0f);
            Shot(tv, footage1, anchor2 - footage1, wideFrom, Look(wideFrom, wideLook), wideTo, Look(wideTo, wideLook), 40f, 36f, 0.7f, ShotEase.Linear);
            Shot(tv, anchor2, footage2 - anchor2, anchorPos, AnchorShotRotation, anchorPos, AnchorShotRotation, 30f, 30f, 0f);
            Shot(tv, footage2, anchor3 - footage2, closeFrom, Look(closeFrom, closeLook), closeTo, Look(closeTo, closeLook), 34f, 32f, 0.8f, ShotEase.Linear);
            Shot(tv, anchor3, length - anchor3, anchorPos, AnchorShotRotation, anchorPos, AnchorShotRotation, 30f, 28f, 0f);

            // --- Phone: Jack's two calls (timing above). Nobody answers.
            var phoneTrack = timeline.CreateTrack<ActivationTrack>(null, "Phone Ringing");
            phoneTrack.postPlaybackState = ActivationTrack.PostPlaybackState.Inactive;
            Ring(phoneTrack, ring1Start, ring1Length);
            Ring(phoneTrack, ring2Start, ring2Length);

            var finished = tl.Finish(length);

            var go = new GameObject("[Cinematic]");
            var director = go.AddComponent<PlayableDirector>();
            director.playableAsset = finished;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            var sequence = go.AddComponent<CinematicSequence>();
            Set(sequence, "completeSegmentOnFinish", true);
            Set(sequence, "lockPlayerControl", true);

            director.SetGenericBinding(room, roomCamera);
            director.SetGenericBinding(tv, feedCamera);
            director.SetGenericBinding(phoneTrack, ringing);
            foreach (var track in finished.GetOutputTracks())
                if (track is AudioTrack && (track.name == "Music" || track.name == "Bed"))
                    director.SetGenericBinding(track, tvSpeaker);
                else if (track is AudioTrack && track.name == "Score Drone")
                    director.SetGenericBinding(track, scoreDrone);
                else if (track is AudioTrack && track.name == "Score Piano")
                    director.SetGenericBinding(track, scorePiano);
            EditorUtility.SetDirty(director);
        }

        private static void Shot(CameraShotTrack track, double start, double duration, Vector3 fromPos, Vector3 fromRot,
            Vector3 toPos, Vector3 toRot, float fromFov, float toFov, float handheld, ShotEase ease = ShotEase.EaseInOut)
        {
            if (duration <= 0.01) return;
            var clip = track.CreateClip<CameraShotClip>();
            clip.start = start;
            clip.duration = duration;
            var shot = (CameraShotClip)clip.asset;
            shot.fromPosition = fromPos;
            shot.fromRotation = fromRot;
            shot.toPosition = toPos;
            shot.toRotation = toRot;
            shot.fromFov = fromFov;
            shot.toFov = toFov;
            shot.handheld = handheld;
            shot.ease = ease;
            clip.displayName = $"Shot {start:0.0}s";
        }

        /// <summary>One looping score clip on its own track, with ease-in/out as the fades.</summary>
        private static void ScoreClip(TimelineBuilder tl, string trackName, AudioClip clip, double start, double duration,
            double fadeIn, double fadeOut, float volume)
        {
            if (clip == null)
            {
                Debug.LogWarning($"[Blake] {trackName}: music file missing under {MusicFolder}; scene builds without it.");
                return;
            }
            tl.Audio(trackName, clip, start, volume, duration, loop: true);
            foreach (var track in tl.Asset.GetOutputTracks())
            {
                if (track.name != trackName) continue;
                foreach (var c in track.GetClips())
                {
                    c.easeInDuration = System.Math.Min(fadeIn, c.duration * 0.4);
                    c.easeOutDuration = System.Math.Min(fadeOut, c.duration * 0.4);
                }
            }
        }

        private static void Ring(ActivationTrack track, double start, double duration)
        {
            var clip = track.CreateDefaultClip();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = "Ringing";
        }

        // ------------------------------------------------------------------ materials

        private static Material UnlitMaterial(string name, Color color) =>
            GetOrCreateMaterial(name, "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", color));

        private static Material LitMaterial(string name, Color color, float smoothness) =>
            GetOrCreateMaterial(name, "Universal Render Pipeline/Lit", m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
            });

        private static Material GetOrCreateMaterial(string name, string shaderName, System.Action<Material> setup)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find(shaderName) ?? Shader.Find("Standard");
            material = new Material(shader) { name = name };
            setup(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
