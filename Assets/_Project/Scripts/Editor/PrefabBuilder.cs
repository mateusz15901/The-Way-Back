using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayBack.Core.Flow;
using TheWayBack.Core.Save;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using TheWayBack.Player;
using static TheWayBack.EditorTools.GreyboxKit;
using Object = UnityEngine.Object;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Builds the persistent Systems prefab, the Player prefab and placeholder prop prefabs ("PH_*").
    /// Scenes use prefab instances, so replacing a PH_ prefab's contents with a real model updates every scene.
    /// </summary>
    public static class PrefabBuilder
    {
        public const string SystemsPath = ProjectPaths.Resources + "/Systems.prefab";
        public const string PlayerPath = ProjectPaths.Prefabs + "/Player/Player.prefab";
        public const string PropsFolder = ProjectPaths.Prefabs + "/Placeholder";

        public static void BuildAll(bool rebuild)
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Resources);
            ProjectPaths.EnsureFolder(ProjectPaths.Prefabs + "/Player");
            ProjectPaths.EnsureFolder(PropsFolder);

            GetOrCreate(SystemsPath, rebuild, BuildSystems);
            GetOrCreate(PlayerPath, rebuild, BuildPlayer);

            Prop("PH_Door", rebuild, BuildDoor);
            Prop("PH_Chair", rebuild, BuildChair);
            Prop("PH_Table", rebuild, BuildTable);
            Prop("PH_HospitalBed", rebuild, BuildHospitalBed);
            Prop("PH_Mattress", rebuild, BuildMattress);
            Prop("PH_CarInterior", rebuild, BuildCarInterior);
            Prop("PH_CrashedCar", rebuild, BuildCrashedCar);
            Prop("PH_Ambulance", rebuild, BuildAmbulance);
            Prop("PH_NewsDesk", rebuild, BuildNewsDesk);
            Prop("PH_Monitor", rebuild, BuildMonitor);
            Prop("PH_Tree", rebuild, BuildTree);

            // People: the Blender/MPFB model when it's in Art/Models/Characters, else a capsule placeholder.
            PersonProp("PH_Person_Jack", "Jack", CharacterModels.Pose.Standing, "M_Fabric", rebuild);
            PersonProp("PH_Person_Jack_Driving", "Jack", CharacterModels.Pose.Driving, "M_Fabric", rebuild, new Vector3(0f, -0.25f, 0f),
                SteeringWheelFrom(DriverSeat), AcceleratorPedal - DriverSeat, FootRest - DriverSeat);
            PersonProp("PH_Person_Paramedic", "Paramedic", CharacterModels.Pose.Standing, "M_Uniform_Paramedic", rebuild);
            PersonProp("PH_Person_Paramedic_Kneeling", "Paramedic", CharacterModels.Pose.Kneeling, "M_Uniform_Paramedic", rebuild, new Vector3(0f, -0.55f, 0f));
            PersonProp("PH_Person_Nurse", "Nurse", CharacterModels.Pose.Standing, "M_Uniform_Medical", rebuild);
            PersonProp("PH_Person_Doctor", "Doctor", CharacterModels.Pose.Standing, "M_Bedding", rebuild);
            PersonProp("PH_Person_Police", "PoliceOfficer", CharacterModels.Pose.Standing, "M_Uniform_Police", rebuild);
            PersonProp("PH_Person_Anchor", "NewsAnchor", CharacterModels.Pose.Standing, "M_Uniform_Police", rebuild);
            PersonProp("PH_Person_Anchor_Seated", "NewsAnchor", CharacterModels.Pose.Seated, "M_Uniform_Police", rebuild);
            PersonProp("PH_Person_Hale_Seated", "DetectiveHale", CharacterModels.Pose.Seated, "M_Uniform_Police", rebuild);
            PersonProp("PH_Person_Moreno_Seated", "DetectiveMoreno", CharacterModels.Pose.Seated, "M_Uniform_Police", rebuild);
            PersonProp("PH_Person_Seated", null, CharacterModels.Pose.Seated, "M_Uniform_Police", rebuild);
        }

        public static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
        public static GameObject LoadProp(string name) => Load($"{PropsFolder}/{name}.prefab");

        private static GameObject GetOrCreate(string path, bool rebuild, Func<GameObject> build)
        {
            var existing = Load(path);
            if (existing != null && !rebuild) return existing;
            var temp = build();
            var prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        private static void Prop(string name, bool rebuild, Func<GameObject> build) =>
            GetOrCreate($"{PropsFolder}/{name}.prefab", rebuild, () =>
            {
                var go = build();
                go.name = name;
                return go;
            });

        private static Material M(string name) => PlaceholderArtGenerator.Load(name);
        private static AudioClip A(string name) => PlaceholderAudioGenerator.Load(name);

        // ------------------------------------------------------------------ Systems

        private static GameObject BuildSystems()
        {
            var root = new GameObject("Systems");

            var flow = Group(root.transform, "GameFlow");
            var flowManager = flow.AddComponent<GameFlowManager>();
            Set(flowManager, "catalog", Chapter01DataBuilder.Catalog);
            flow.AddComponent<SceneLoader>();
            flow.AddComponent<SaveManager>();

            Group(root.transform, "Audio").AddComponent<AudioManager>();

            var dialogue = Group(root.transform, "Dialogue");
            var voice = dialogue.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            var runner = dialogue.AddComponent<DialogueRunner>();
            Set(runner, "voiceSource2D", voice);

            var blur = Group(root.transform, "Vision Blur Volume");
            var blurVolume = blur.AddComponent<Volume>();
            blurVolume.isGlobal = true;
            blurVolume.priority = 100;
            blurVolume.weight = 0f;
            blurVolume.sharedProfile = RenderingSetup.BlurProfile;

            var canvas = UICanvas(root.transform, "UI", 100).transform;

            // HUD: centre dot, prompt verb, hints.
            var hud = UIStretch(canvas, "HUD");
            var hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
            hudGroup.blocksRaycasts = false;
            var dot = UIRect(hud, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            dot.sizeDelta = new Vector2(6f, 6f);
            var dotImage = UIImage(dot, new Color(1f, 1f, 1f, 0.15f));
            var prompt = UIRect(hud, "Prompt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            prompt.sizeDelta = new Vector2(400f, 40f);
            prompt.anchoredPosition = new Vector2(0f, -40f);
            var promptText = UIText(prompt, "", 24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f));
            var hint = UIRect(hud, "Hint", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hint.sizeDelta = new Vector2(1200f, 60f);
            hint.anchoredPosition = new Vector2(0f, 260f);
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            var hintText = UIText(hint, "", 28, TextAnchor.MiddleCenter, new Color(0.9f, 0.9f, 0.85f), FontStyle.Italic);
            var hudComponent = hud.gameObject.AddComponent<InteractionHud>();
            Set(hudComponent, "rootGroup", hudGroup);
            Set(hudComponent, "crosshairDot", dotImage);
            Set(hudComponent, "promptText", promptText);
            Set(hudComponent, "hintText", hintText);
            Set(hudComponent, "hintGroup", hintGroup);

            // Vision: vignette + eyelids.
            var vision = UIStretch(canvas, "Vision");
            var vignette = UIStretch(vision, "Vignette");
            var vignetteImage = vignette.gameObject.AddComponent<RawImage>();
            vignetteImage.texture = PlaceholderArtGenerator.LoadTexture("tex_ui_vignette");
            vignetteImage.raycastTarget = false;
            var vignetteGroup = vignette.gameObject.AddComponent<CanvasGroup>();
            var upper = UIRect(vision, "UpperLid", new Vector2(0f, 0.5f), Vector2.one, pivot: new Vector2(0.5f, 1f));
            UIImage(upper, Color.black);
            var lower = UIRect(vision, "LowerLid", Vector2.zero, new Vector2(1f, 0.5f), pivot: new Vector2(0.5f, 0f));
            UIImage(lower, Color.black);
            var visionComponent = vision.gameObject.AddComponent<VisionEffects>();
            Set(visionComponent, "upperLid", upper);
            Set(visionComponent, "lowerLid", lower);
            Set(visionComponent, "vignette", vignetteGroup);
            Set(visionComponent, "blurVolume", blurVolume);

            // Note reading view.
            var note = UIStretch(canvas, "Note");
            var noteGroup = note.gameObject.AddComponent<CanvasGroup>();
            UIImage(note, new Color(0f, 0f, 0f, 0.8f));
            var paper = UIRect(note, "Paper", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            paper.sizeDelta = new Vector2(760f, 900f);
            UIImage(paper, new Color(0.9f, 0.88f, 0.82f));
            var noteTitle = UIText(UIRect(paper, "Title", new Vector2(0f, 1f), Vector2.one, new Vector2(60f, -110f), new Vector2(-60f, -40f)),
                "", 34, TextAnchor.UpperLeft, new Color(0.15f, 0.13f, 0.12f), FontStyle.Bold, shadow: false);
            var noteBody = UIText(UIRect(paper, "Body", Vector2.zero, Vector2.one, new Vector2(60f, 80f), new Vector2(-60f, -130f)),
                "", 28, TextAnchor.UpperLeft, new Color(0.15f, 0.13f, 0.12f), shadow: false);
            UIText(UIRect(note, "CloseHint", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-300f, 30f), new Vector2(300f, 70f)),
                "[E] Put down", 22, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f));
            var noteView = note.gameObject.AddComponent<NoteView>();
            Set(noteView, "group", noteGroup);
            Set(noteView, "titleText", noteTitle);
            Set(noteView, "bodyText", noteBody);

            // Fader sits above gameplay UI...
            var fader = UIStretch(canvas, "Fader");
            UIImage(fader, Color.black);
            fader.gameObject.AddComponent<CanvasGroup>();
            var screenFader = fader.gameObject.AddComponent<ScreenFader>();
            Set(screenFader, "canvasGroup", fader.GetComponent<CanvasGroup>());

            // ...but subtitles sit above the fader: voices in the dark are a big part of this chapter.
            var subtitles = UIRect(canvas, "Subtitles", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            subtitles.sizeDelta = new Vector2(1400f, 140f);
            subtitles.anchoredPosition = new Vector2(0f, 110f);
            var subtitleGroup = subtitles.gameObject.AddComponent<CanvasGroup>();
            var subtitleText = UIText(subtitles, "", 34, TextAnchor.LowerCenter, Color.white);
            var subtitleView = subtitles.gameObject.AddComponent<SubtitleView>();
            Set(subtitleView, "group", subtitleGroup);
            Set(subtitleView, "text", subtitleText);

            return root;
        }

        // ------------------------------------------------------------------ Player

        private static GameObject BuildPlayer()
        {
            var root = new GameObject("Player");
            root.tag = "Player";

            var cc = root.AddComponent<CharacterController>();
            cc.radius = 0.3f;
            cc.height = 1.75f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;

            var input = root.AddComponent<PlayerInputReader>();
            var controller = root.AddComponent<FirstPersonController>();
            var footsteps = root.AddComponent<FootstepPlayer>();
            root.AddComponent<PlayerSaveable>();
            root.AddComponent<SaveableEntity>();

            var pivot = Group(root.transform, "CameraPivot", new Vector3(0f, 1.63f, 0f));
            var bob = Group(pivot.transform, "CameraBob");
            var headBob = bob.AddComponent<HeadBob>();

            var cameraGo = Group(bob.transform, "Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 68f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<CameraShake>();
            var interactor = cameraGo.AddComponent<Interactor>();
            RenderingSetup.EnablePostProcessing(camera);

            var torch = Group(cameraGo.transform, "Flashlight", new Vector3(0.18f, -0.12f, 0.1f));
            var torchLight = SpotLight(torch.transform, "Beam", Vector3.zero, Vector3.zero, new Color(1f, 0.95f, 0.85f), 6f, 18f, 55f);
            torchLight.enabled = false;
            var flashlight = torch.AddComponent<Flashlight>();
            torch.AddComponent<SaveableEntity>();

            Set(controller, "input", input);
            Set(controller, "cameraPivot", pivot.transform);
            Set(footsteps, "controller", controller);
            Set(footsteps, "defaultFootsteps", Chapter01DataBuilder.LoadFootsteps("Footsteps_Concrete"));
            Set(headBob, "controller", controller);
            Set(interactor, "input", input);
            Set(flashlight, "input", input);
            Set(flashlight, "lightSource", torchLight);
            Set(flashlight, "toggleSound", A("sfx_flashlight_click"));
            return root;
        }

        // ------------------------------------------------------------------ props

        private static GameObject BuildDoor()
        {
            // Root at floor level, centred in the doorway. The hinge is on the left edge.
            var root = new GameObject("Door");
            var hinge = Group(root.transform, "Hinge", new Vector3(-0.45f, 0f, 0f));
            Box(hinge.transform, "Panel", new Vector3(0.45f, 1.03f, 0f), new Vector3(0.88f, 2.04f, 0.045f), M("M_WoodDark"));
            Primitive(PrimitiveType.Sphere, hinge.transform, "Handle", new Vector3(0.8f, 1.0f, 0.05f), Vector3.one * 0.06f, M("M_Metal"), collider: false);
            var door = root.AddComponent<Door>();
            root.AddComponent<SaveableEntity>();
            Set(door, "hinge", hinge.transform);
            Set(door, "openSound", A("sfx_door_creak"));
            Set(door, "closeSound", A("sfx_door_close"));
            Set(door, "lockedSound", A("sfx_door_locked"));
            return root;
        }

        private static GameObject BuildChair()
        {
            var root = new GameObject("Chair");
            var t = root.transform;
            var mat = M("M_Metal");
            Box(t, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.04f, 0.45f), M("M_Plastic"));
            Box(t, "Back", new Vector3(0f, 0.75f, -0.21f), new Vector3(0.45f, 0.55f, 0.03f), M("M_Plastic"));
            foreach (var p in new[] { new Vector3(-0.2f, 0.22f, -0.2f), new Vector3(0.2f, 0.22f, -0.2f), new Vector3(-0.2f, 0.22f, 0.2f), new Vector3(0.2f, 0.22f, 0.2f) })
                Box(t, "Leg", p, new Vector3(0.03f, 0.45f, 0.03f), mat, collider: false);
            return root;
        }

        private static GameObject BuildTable()
        {
            var root = new GameObject("Table");
            var t = root.transform;
            Box(t, "Top", new Vector3(0f, 0.74f, 0f), new Vector3(1.4f, 0.04f, 0.8f), M("M_Plastic"));
            foreach (var p in new[] { new Vector3(-0.65f, 0.36f, -0.35f), new Vector3(0.65f, 0.36f, -0.35f), new Vector3(-0.65f, 0.36f, 0.35f), new Vector3(0.65f, 0.36f, 0.35f) })
                Box(t, "Leg", p, new Vector3(0.04f, 0.72f, 0.04f), M("M_Metal"), collider: false);
            return root;
        }

        private static GameObject BuildHospitalBed()
        {
            var root = new GameObject("HospitalBed");
            var t = root.transform;
            Box(t, "Frame", new Vector3(0f, 0.45f, 0f), new Vector3(0.95f, 0.12f, 2.1f), M("M_Metal"));
            Box(t, "Mattress", new Vector3(0f, 0.58f, 0f), new Vector3(0.9f, 0.14f, 2.0f), M("M_Bedding"));
            Box(t, "Backrest", new Vector3(0f, 0.75f, -0.8f), new Vector3(0.9f, 0.1f, 0.6f), M("M_Bedding"), new Vector3(-35f, 0f, 0f));
            Box(t, "Pillow", new Vector3(0f, 0.92f, -0.85f), new Vector3(0.6f, 0.1f, 0.35f), M("M_Bedding"), new Vector3(-35f, 0f, 0f), collider: false);
            Box(t, "Rail_L", new Vector3(-0.5f, 0.75f, 0f), new Vector3(0.03f, 0.25f, 1.2f), M("M_Metal"), collider: false);
            Box(t, "Rail_R", new Vector3(0.5f, 0.75f, 0f), new Vector3(0.03f, 0.25f, 1.2f), M("M_Metal"), collider: false);
            foreach (var p in new[] { new Vector3(-0.4f, 0.2f, -0.95f), new Vector3(0.4f, 0.2f, -0.95f), new Vector3(-0.4f, 0.2f, 0.95f), new Vector3(0.4f, 0.2f, 0.95f) })
                Box(t, "Leg", p, new Vector3(0.05f, 0.4f, 0.05f), M("M_Metal"), collider: false);
            return root;
        }

        private static GameObject BuildMattress()
        {
            var root = new GameObject("Mattress");
            Box(root.transform, "Mattress", new Vector3(0f, 0.1f, 0f), new Vector3(0.9f, 0.2f, 1.9f), M("M_Mattress"));
            Box(root.transform, "Blanket", new Vector3(0.05f, 0.21f, 0.3f), new Vector3(0.8f, 0.03f, 1.1f), M("M_Fabric"), new Vector3(0f, 6f, 0f), collider: false);
            return root;
        }

        public const string CarInteriorModelPath = ProjectPaths.Root + "/Art/Models/Vehicles/CarInterior/CarInterior.fbx";

        private static GameObject BuildCarInterior()
        {
            // Left-hand drive. Origin at floor centre, facing +Z.
            var model = Load(CarInteriorModelPath);
            if (model != null) return BuildCarInteriorFromModel(model);
            var root = new GameObject("CarInterior");
            var t = root.transform;
            var trim = M("M_CarInterior");
            var plastic = M("M_Plastic");
            Box(t, "Floor", new Vector3(0f, 0.1f, 0.2f), new Vector3(1.5f, 0.05f, 2.6f), trim);
            Box(t, "Dashboard", new Vector3(0f, 0.85f, 1.25f), new Vector3(1.5f, 0.3f, 0.45f), plastic);
            Box(t, "Roof", new Vector3(0f, 1.32f, 0.2f), new Vector3(1.5f, 0.05f, 2.2f), trim);
            Box(t, "Door_L", new Vector3(-0.78f, 0.7f, 0.3f), new Vector3(0.06f, 0.7f, 1.8f), trim);
            Box(t, "Door_R", new Vector3(0.78f, 0.7f, 0.3f), new Vector3(0.06f, 0.7f, 1.8f), trim);
            Box(t, "APillar_L", new Vector3(-0.72f, 1.15f, 1.15f), new Vector3(0.06f, 0.5f, 0.06f), plastic, new Vector3(-30f, 0f, 0f), collider: false);
            Box(t, "APillar_R", new Vector3(0.72f, 1.15f, 1.15f), new Vector3(0.06f, 0.5f, 0.06f), plastic, new Vector3(-30f, 0f, 0f), collider: false);
            Box(t, "SeatBase_Driver", new Vector3(-0.38f, 0.35f, DriverSeatZ), new Vector3(0.52f, 0.15f, 0.55f), trim);
            Box(t, "SeatBack_Driver", new Vector3(-0.38f, 0.75f, DriverSeatZ - 0.3f), new Vector3(0.52f, 0.7f, 0.12f), trim, new Vector3(-12f, 0f, 0f));
            Box(t, "SeatBase_Passenger", new Vector3(0.38f, 0.35f, 0.15f), new Vector3(0.52f, 0.15f, 0.55f), trim);
            Box(t, "SeatBack_Passenger", new Vector3(0.38f, 0.75f, -0.15f), new Vector3(0.52f, 0.7f, 0.12f), trim, new Vector3(-12f, 0f, 0f));
            Primitive(PrimitiveType.Cylinder, t, "SteeringWheel", new Vector3(-0.38f, 0.92f, 0.85f), new Vector3(0.38f, 0.015f, 0.38f), plastic, new Vector3(65f, 0f, 0f), collider: false);
            Box(t, "Gearstick", new Vector3(0f, 0.55f, 0.6f), new Vector3(0.05f, 0.25f, 0.05f), plastic, new Vector3(-15f, 0f, 0f), collider: false);
            Box(t, "Mirror", new Vector3(0f, 1.22f, 1.0f), new Vector3(0.25f, 0.07f, 0.02f), M("M_Glass"), collider: false);
            Box(t, "Bonnet", new Vector3(0f, 0.8f, 2.2f), new Vector3(1.6f, 0.1f, 1.4f), M("M_CarPaint"));
            var dashGlow = PointLight(t, "DashGlow", new Vector3(0f, 1.0f, 1.0f), new Color(0.4f, 0.6f, 1f), 0.25f, 1.2f, LightShadows.None);
            dashGlow.name = "DashGlow";
            SpotLight(t, "Headlight_L", new Vector3(-0.6f, 0.75f, 2.9f), new Vector3(6f, 0f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 45f, 50f);
            SpotLight(t, "Headlight_R", new Vector3(0.6f, 0.75f, 2.9f), new Vector3(6f, 0f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 45f, 50f);
            return root;
        }

        /// <summary>The Blender car interior (same layout: driver x=-0.38, passenger x=+0.38, facing +Z) plus the lights.</summary>
        private static GameObject BuildCarInteriorFromModel(GameObject model)
        {
            var root = new GameObject("CarInterior");
            var t = root.transform;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, t);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            // Driver's seat forward to a realistic distance from the wheel and pedals. Idempotent: does nothing once the
            // model itself has the seat there (see Source~/build_car_interior.py, DRIVER_SEAT_Y).
            foreach (var part in instance.GetComponentsInChildren<Transform>(true))
            {
                if (part.name != "Seat_Driver") continue;
                float z = part.position.z - instance.transform.position.z;
                if (z < DriverSeatZ - 0.01f) part.position += Vector3.forward * (DriverSeatZ - z);
            }
            // Glass must let light through: otherwise headlights from behind (01_TheDrive) never reach the cabin.
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                if (r.name == "Glass" || Array.TrueForAll(r.sharedMaterials, m => m != null && m.name.StartsWith("Glass")))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            var dashGlow = PointLight(t, "DashGlow", new Vector3(0f, 1.0f, 1.0f), new Color(0.4f, 0.6f, 1f), 0.25f, 1.2f, LightShadows.None);
            dashGlow.name = "DashGlow";
            SpotLight(t, "Headlight_L", new Vector3(-0.6f, 0.75f, 2.9f), new Vector3(6f, 0f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 45f, 50f);
            SpotLight(t, "Headlight_R", new Vector3(0.6f, 0.75f, 2.9f), new Vector3(6f, 0f, 0f), new Color(1f, 0.95f, 0.85f), 12f, 45f, 50f);
            return root;
        }

        private static GameObject BuildCrashedCar()
        {
            var root = new GameObject("CrashedCar");
            var body = Group(root.transform, "Body", new Vector3(0f, 0.75f, 0f));
            body.transform.localRotation = Quaternion.Euler(4f, 18f, 168f); // on its roof, nose dug into the verge
            Box(body.transform, "Lower", Vector3.zero, new Vector3(1.8f, 0.7f, 4.3f), M("M_CarPaint"));
            Box(body.transform, "Cabin", new Vector3(0f, 0.6f, -0.2f), new Vector3(1.6f, 0.5f, 2.2f), M("M_CarPaint"));
            foreach (var p in new[] { new Vector3(-0.85f, -0.4f, 1.4f), new Vector3(0.85f, -0.4f, 1.4f), new Vector3(-0.85f, -0.4f, -1.4f), new Vector3(0.85f, -0.4f, -1.4f) })
                Primitive(PrimitiveType.Cylinder, body.transform, "Wheel", p, new Vector3(0.65f, 0.12f, 0.65f), M("M_Plastic"), new Vector3(0f, 0f, 90f), collider: false);
            // Debris on the road.
            for (int i = 0; i < 12; i++)
            {
                var rng = new System.Random(i * 31);
                var p = new Vector3((float)rng.NextDouble() * 6f - 3f, 0.02f, (float)rng.NextDouble() * 8f - 6f);
                Box(root.transform, "Debris", p, new Vector3(0.1f + (float)rng.NextDouble() * 0.3f, 0.02f, 0.1f + (float)rng.NextDouble() * 0.2f),
                    i % 3 == 0 ? M("M_Glass") : M("M_Plastic"), new Vector3(0f, rng.Next(360), 0f), collider: false);
            }
            return root;
        }

        private static GameObject BuildAmbulance()
        {
            var root = new GameObject("Ambulance");
            var t = root.transform;
            Box(t, "Box", new Vector3(0f, 1.45f, -0.6f), new Vector3(2.2f, 2.3f, 4.2f), M("M_Bedding"));
            Box(t, "Cab", new Vector3(0f, 1.1f, 2.1f), new Vector3(2.1f, 1.6f, 1.6f), M("M_Bedding"));
            Box(t, "Stripe", new Vector3(0f, 1.0f, 0f), new Vector3(2.22f, 0.3f, 5.8f), M("M_Uniform_Paramedic"), collider: false);
            var flasher = root.AddComponent<Chapter01.EmergencyLightFlasher>();
            var red = new[]
            {
                PointLight(t, "Red_L", new Vector3(-0.9f, 2.7f, 1.0f), new Color(1f, 0.1f, 0.05f), 0f, 18f, LightShadows.None),
                PointLight(t, "Red_R", new Vector3(0.9f, 2.7f, -2.6f), new Color(1f, 0.1f, 0.05f), 0f, 18f, LightShadows.None)
            };
            var blue = new[]
            {
                PointLight(t, "Blue_R", new Vector3(0.9f, 2.7f, 1.0f), new Color(0.1f, 0.25f, 1f), 0f, 18f, LightShadows.None),
                PointLight(t, "Blue_L", new Vector3(-0.9f, 2.7f, -2.6f), new Color(0.1f, 0.25f, 1f), 0f, 18f, LightShadows.None)
            };
            Set(flasher, "redLights", red);
            Set(flasher, "blueLights", blue);
            return root;
        }

        private static GameObject BuildNewsDesk()
        {
            var root = new GameObject("NewsDesk");
            Box(root.transform, "Desk", new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 1f, 0.8f), M("M_NewsBackdrop"));
            Box(root.transform, "Top", new Vector3(0f, 1.01f, 0f), new Vector3(2.5f, 0.03f, 0.9f), M("M_Glass"));
            Box(root.transform, "Papers", new Vector3(0.3f, 1.04f, 0.1f), new Vector3(0.21f, 0.01f, 0.3f), M("M_Paper"), collider: false);
            return root;
        }

        private static GameObject BuildMonitor()
        {
            var root = new GameObject("Monitor");
            Box(root.transform, "Pole", new Vector3(0f, 0.8f, 0f), new Vector3(0.05f, 1.6f, 0.05f), M("M_Metal"));
            Box(root.transform, "Screen", new Vector3(0f, 1.5f, 0.05f), new Vector3(0.4f, 0.3f, 0.08f), M("M_Screen"));
            var beep = root.AddComponent<AudioSource>();
            beep.clip = A("amb_monitor_loop");
            beep.loop = true;
            beep.playOnAwake = true;
            beep.spatialBlend = 1f;
            beep.volume = 0.35f;
            beep.maxDistance = 8f;
            beep.rolloffMode = AudioRolloffMode.Linear;
            return root;
        }

        private static GameObject BuildTree()
        {
            var root = new GameObject("Tree");
            Primitive(PrimitiveType.Cylinder, root.transform, "Trunk", new Vector3(0f, 2.5f, 0f), new Vector3(0.35f, 2.5f, 0.35f), M("M_WoodDark"));
            Primitive(PrimitiveType.Sphere, root.transform, "Canopy", new Vector3(0f, 6f, 0f), new Vector3(3.5f, 4.5f, 3.5f), M("M_Grass"), collider: false);
            return root;
        }

        private static void PersonProp(string name, string character, CharacterModels.Pose pose, string clothing, bool rebuild,
            Vector3 fallbackOffset = default, Vector3? wheelCentre = null, Vector3? rightFoot = null, Vector3? leftFoot = null) =>
            Prop(name, rebuild, () => CharacterModels.MakePerson(name, character, pose, M(clothing), M("M_Skin"), fallbackOffset,
                wheelCentre, rightFoot, leftFoot));

        /// <summary>
        /// How far (car z) the driver's seat cushion centre sits. The Blender model had it at 0.15, which left the
        /// driver 0.75 m from the wheel hub and 1.1 m from the pedals; 0.53 lets him sit back against the seat with a gentle bend in his arms, knees bent, feet on the pedals.
        /// </summary>
        public const float DriverSeatZ = 0.53f;

        /// <summary>
        /// Where the driver prefab sits inside PH_CarInterior (Chapter01SceneBuilder uses the same value): the hip
        /// joint, about 13 cm in front of the bottom of the seat back.
        /// </summary>
        public static readonly Vector3 DriverSeat = new Vector3(-0.38f, 0f, DriverSeatZ - 0.12f);

        /// <summary>Accelerator pad centre and the left foot rest (dead pedal), car space; from Source~/build_car_interior.py.</summary>
        public static readonly Vector3 AcceleratorPedal = new Vector3(-0.25f, 0.225f, 1.265f);
        public static readonly Vector3 FootRest = new Vector3(-0.62f, 0.20f, 1.24f);

        /// <summary>The car model's steering wheel hub relative to a person placed at seat, or null without the model.</summary>
        private static Vector3? SteeringWheelFrom(Vector3 seat)
        {
            var model = Load(CarInteriorModelPath);
            if (model == null) return null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == "SteeringWheel") return t.position - model.transform.position - seat;
            return null;
        }
    }
}
