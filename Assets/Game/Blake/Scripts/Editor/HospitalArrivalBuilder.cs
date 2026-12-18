using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Timeline;
using TheWayBack.Audio;
using TheWayBack.Core.Environment;
using TheWayBack.Core.Flow;
using TheWayBack.EditorTools;
using TheWayBack.Narrative;
using TheWayOut.Blake.Cinematics;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Builds scene 04 (hospital) in three beats, on one timeline:
    /// <list type="number">
    /// <item><b>Arrival.</b> Blake's POV flat on a trolley being run down an A&amp;E corridor to Resus: ceiling lights and
    /// hanging signs pass overhead, the bed rocks and jolts over floor joints, his head lolls towards the doctor,
    /// staff hand over and push on ("he's critical, we need to go"). Swing doors bang open, the bed stops under the
    /// Resus lamp, "one, two, three", hard cut to black and silence.</item>
    /// <item><b>Time jump.</b> A title card on black: "Six hours later".</item>
    /// <item><b>Ward.</b> The existing wake-up in the ward (same room, camera, dialogue and timing as the greybox).</item>
    /// </list>
    /// The camera stays still and the corridor slides past it (a <see cref="TransformPoseTrack"/>), so the crew around
    /// the bed never drift. Registers itself as the builder for 04_Hospital, so "Tools > The Way Back > Rebuild
    /// Placeholder Prefabs and Scenes" builds this version; "Tools > The Way Back > Chapter 1 > Rebuild 04 Hospital
    /// (arrival + ward)" rebuilds only this scene.
    /// <para>
    /// Arrival lines live in <c>DLG_04_HospitalArrival</c> (created under Assets/Game/Blake/Data/Dialogue the first time
    /// this runs). Voice clips named <c>VO_04_HospitalArrival_NN_speaker</c> are linked by <see cref="VoiceLineLinker"/>;
    /// until they exist the lines run as subtitles at reading speed.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class HospitalArrivalBuilder
    {
        private const string MaterialFolder = "Assets/Game/Blake/Art/Generated/Materials";
        private const string DataFolder = "Assets/Game/Blake/Data";
        private const string DialogueFolder = DataFolder + "/Dialogue";
        private const string CharacterFolder = DataFolder + "/Characters";
        private const string SfxFolder = "Assets/Game/Blake/Audio/SFX/04_Hospital";
        private const string ArrivalDialogueName = "DLG_04_HospitalArrival";
        private const string WardDialogueName = "DLG_04_Hospital";
        private const string TimelineName = "TL_04_Hospital";

        /// <summary>The on-screen time jump between the arrival and the ward.</summary>
        public const string TimeJumpText = "SIX HOURS LATER";
        private const string TimeJumpSubText = "Ashby General Hospital";

        // The arrival set is built well away from the ward; only one of them is active at a time.
        private static readonly Vector3 ArrivalOrigin = new Vector3(200f, 0f, 0f);

        /// <summary>Trolley speed down the corridor, m/s (a fast walk / slow run).</summary>
        private const float Speed = 2.3f;
        /// <summary>Seconds the trolley takes to stop after the swing doors.</summary>
        private const float StopSeconds = 2.2f;
        /// <summary>Where Blake's eyes are relative to the bed (same as the ward camera).</summary>
        private static readonly Vector3 HeadOnBed = new Vector3(0f, 1.08f, -0.72f);
        /// <summary>Foot end of the bed: what hits the doors.</summary>
        private const float BedFront = 1.05f;
        private const float CorridorWidth = 2.6f;
        private const float CorridorHeight = 2.7f;

        static HospitalArrivalBuilder()
        {
            Chapter01SceneBuilder.SceneOverrides[D.HospitalScene] = Build;
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Rebuild 04 Hospital (arrival + ward)")]
        private static void RebuildFromMenu()
        {
            if (PrefabBuilder.LoadProp("PH_HospitalBed") == null || D.LoadDialogue(WardDialogueName) == null)
            {
                EditorUtility.DisplayDialog("Rebuild 04 Hospital",
                    "Placeholder prefabs or dialogue are missing. Run Tools > The Way Back > Set Up Project first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string path = Chapter01SceneBuilder.ScenePath(D.HospitalScene);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Build();
            Chapter01SceneBuilder.AssignSaveIds(scene);
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log($"[Blake] Rebuilt {path} (arrival + time jump + ward). Select [Cinematic] in Window > Sequencing > Timeline to scrub it.");
        }

        // ------------------------------------------------------------------ scene

        /// <summary>Builds the scene's content into the open (empty) scene.</summary>
        public static void Build()
        {
            ProjectPaths.EnsureFolder(MaterialFolder);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.14f);
            RenderSettings.fog = false;

            var segment = new GameObject("[Segment]");
            Set(segment.AddComponent<SegmentController>(), "holdBlackOnStart", true);
            RenderingSetup.AddGlobalVolume(segment.transform);

            // Fade out whatever bed the last scene left playing (the rescue's sirens). Every sound here is on the
            // timeline, so the cut to black can cut to silence too.
            var silence = new GameObject("Ambience (none: sound is on the timeline)").AddComponent<AmbienceZone>();
            Set(silence, "ambience", null);
            Set(silence, "fadeSeconds", 0.4f);
            Set(silence, "applyOnStart", true);

            var arrivalDialogue = ArrivalDialogue();
            var wardDialogue = D.LoadDialogue(WardDialogueName);
            var plan = Plan(arrivalDialogue);

            var arrival = Header("Arrival (A&E corridor)");
            arrival.position = ArrivalOrigin;
            var corridor = BuildCorridor(arrival, plan, out var doorLeft, out var doorRight);
            var head = BuildTrolley(arrival);
            BuildCrew(arrival);
            var arrivalCamera = MakeCamera(head, "Arrival Camera (Blake)", 62f, 80f);

            var ward = Header("Ward");
            BuildWard(ward);
            var wardCamera = MakeCamera(null, "Ward Camera (Blake)", 60f, 1000f);
            wardCamera.transform.SetParent(ward, false);
            wardCamera.transform.SetLocalPositionAndRotation(new Vector3(0f, 1.08f, -0.72f), Quaternion.Euler(-4f, 4f, 0f));
            ward.gameObject.SetActive(false); // the timeline switches to it after the time jump

            var card = TitleCard();
            BuildTimeline(plan, arrivalDialogue, wardDialogue, arrival.gameObject, ward.gameObject, corridor,
                doorLeft, doorRight, arrivalCamera, card);
        }

        private static Transform Header(string name) => new GameObject($"--- {name} ---").transform;
        private static Material M(string name) => PlaceholderArtGenerator.Load(name);
        private static AudioClip A(string name) => PlaceholderAudioGenerator.Load(name);
        private static AudioClip Sfx(string file)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxFolder}/{file}");
            if (clip == null) Debug.LogWarning($"[Blake] {SfxFolder}/{file} is missing; 04_Hospital builds without it.");
            return clip;
        }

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

        private static Camera MakeCamera(Transform parent, string name, float fov, float far)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.tag = "MainCamera";
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.03f;
            camera.farClipPlane = far;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            go.AddComponent<AudioListener>();
            // No CameraShake: it pins the camera to its start pose every frame and would undo the timeline's shots.
            RenderingSetup.EnablePostProcessing(camera);
            return camera;
        }

        // ------------------------------------------------------------------ timing

        /// <summary>When things happen in the arrival, worked out from the dialogue so voice clips can change length.</summary>
        private class ArrivalPlan
        {
            public double LinesStart = 1.7;   // after the PA chime
            public double DoorsTime;          // foot of the bed hits the swing doors
            public double StopTime;           // bed comes to rest under the Resus lamp
            public double CutTime;            // "...three": hard cut to black
            public double DoctorLookStart;    // head rolls towards the doctor
            public double DoctorLookEnd;
            public float DoorsDistance;       // how far the corridor has moved when the doors are hit
            public float TotalDistance;
            public double CardStart, CardLength = 4.4, WardStart;
        }

        private static ArrivalPlan Plan(DialogueAsset dialogue)
        {
            var p = new ArrivalPlan();
            int count = dialogue != null ? dialogue.lines.Count : 0;
            if (count == 0)
            {
                p.StopTime = 14.0;
                p.CutTime = 17.0;
            }
            else
            {
                int last = count - 1;
                double lastStart = TimelineBuilder.LineStart(dialogue, p.LinesStart, last);
                p.CutTime = lastStart + dialogue.lines[last].GetDuration() + 0.05;
                p.StopTime = lastStart - 0.3;
                int doctor = Mathf.Min(3, last); // "Right, he's critical..."
                p.DoctorLookStart = TimelineBuilder.LineStart(dialogue, p.LinesStart, doctor) - 0.4;
                p.DoctorLookEnd = TimelineBuilder.LineStart(dialogue, p.LinesStart, Mathf.Min(doctor + 1, last)) + 0.6;
            }
            p.DoorsTime = System.Math.Max(6.0, p.StopTime - StopSeconds);
            p.StopTime = p.DoorsTime + StopSeconds;
            if (p.CutTime < p.StopTime + 1.0) p.CutTime = p.StopTime + 1.0;
            if (p.DoctorLookEnd <= p.DoctorLookStart) { p.DoctorLookStart = 5.0; p.DoctorLookEnd = 8.5; }
            p.DoctorLookEnd = System.Math.Max(p.DoctorLookStart + 2.5, System.Math.Min(p.DoctorLookEnd, p.DoorsTime - 0.8));
            if (p.DoctorLookEnd > p.DoorsTime - 0.5) { p.DoctorLookEnd = p.DoorsTime - 0.5; p.DoctorLookStart = p.DoctorLookEnd - 2.5; }

            p.DoorsDistance = (float)(Speed * p.DoorsTime);
            // Ease-out stop: starting at full speed, an ease-out over T covers speed * T / 2.
            p.TotalDistance = p.DoorsDistance + Speed * StopSeconds * 0.5f;

            p.CardStart = p.CutTime + 1.4;
            p.WardStart = p.CardStart + p.CardLength + 1.0;
            return p;
        }

        // ------------------------------------------------------------------ the arrival set

        /// <summary>The corridor, swing doors and Resus bay, under one root that the timeline slides past the camera.</summary>
        private static Transform BuildCorridor(Transform arrival, ArrivalPlan plan, out Transform doorLeft, out Transform doorRight)
        {
            var root = Group(arrival, "Corridor (moves past the bed)").transform;
            float doorZ = plan.DoorsDistance + BedFront;
            float start = -10f, end = doorZ;
            float length = end - start, mid = (start + end) * 0.5f;
            float w = CorridorWidth, h = CorridorHeight, k = 0.15f;

            var shell = Group(root, "Shell").transform;
            Box(shell, "Floor", new Vector3(0f, -0.05f, mid), new Vector3(w + 2 * k, 0.1f, length), M("M_FloorTiles"));
            Box(shell, "Ceiling", new Vector3(0f, h + 0.05f, mid), new Vector3(w + 2 * k, 0.1f, length), CeilingTiles());
            Box(shell, "Wall_L", new Vector3(-w / 2f - k / 2f, h / 2f, mid), new Vector3(k, h, length), M("M_HospitalWall"));
            Box(shell, "Wall_R", new Vector3(w / 2f + k / 2f, h / 2f, mid), new Vector3(k, h, length), M("M_HospitalWall"));
            Box(shell, "Wall_Back", new Vector3(0f, h / 2f, start - k / 2f), new Vector3(w + 2 * k, h, k), M("M_HospitalWall"));

            var details = Group(root, "Details").transform;
            var rail = Lit("M_Blake_Handrail", new Color(0.55f, 0.6f, 0.62f), 0.5f);
            var kick = Lit("M_Blake_KickBoard", new Color(0.18f, 0.32f, 0.5f), 0.4f);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (w / 2f - 0.04f);
                Box(details, "Handrail", new Vector3(x, 0.95f, mid), new Vector3(0.06f, 0.08f, length - 1f), rail, collider: false);
                Box(details, "Bumper Strip", new Vector3(x, 0.3f, mid), new Vector3(0.04f, 0.2f, length - 1f), kick, collider: false);
            }

            // Ceiling: light panels every 2.4 m with a real light every other one, vents and smoke heads between,
            // and hanging signs. Looking up from the bed, these passing overhead are the motion.
            var ceiling = Group(root, "Ceiling Fittings").transform;
            var vent = Lit("M_Blake_Vent", new Color(0.7f, 0.72f, 0.72f), 0.2f);
            int index = 0;
            for (float z = start + 1.2f; z < end - 0.6f; z += 2.4f, index++)
            {
                var panel = Box(ceiling, "Light Panel", new Vector3(0f, h - 0.015f, z), new Vector3(0.6f, 0.03f, 1.2f), M("M_LightFixture"), collider: false);
                if (index % 2 == 0)
                {
                    var light = PointLight(ceiling, "Panel Light", new Vector3(0f, h - 0.2f, z), new Color(0.93f, 0.97f, 1f), 1.5f, 5.5f, LightShadows.None);
                    if (index % 9 == 4)
                    {
                        // One tired tube near the doors: the slight flicker reads at speed.
                        var flicker = light.gameObject.AddComponent<LightFlicker>();
                        Set(flicker, "instability", 0.08f);
                        Set(flicker, "emissiveRenderer", panel.GetComponent<Renderer>());
                    }
                }
                Box(ceiling, "Vent", new Vector3(0.85f, h - 0.01f, z + 1.2f), new Vector3(0.45f, 0.02f, 0.45f), vent, collider: false);
                Primitive(PrimitiveType.Cylinder, ceiling, "Smoke Detector", new Vector3(-0.8f, h - 0.02f, z + 0.6f),
                    new Vector3(0.12f, 0.015f, 0.12f), M("M_Paper"), collider: false);
            }

            var signBlue = Lit("M_Blake_SignBlue", new Color(0.0f, 0.28f, 0.62f), 0.3f);
            var signGreen = Unlit("M_Blake_SignExit", new Color(0.1f, 0.7f, 0.3f));
            for (float z = start + 7f; z < end - 3f; z += 9f)
            {
                var sign = Group(ceiling, "Hanging Sign", new Vector3(0f, h - 0.32f, z)).transform;
                Box(sign, "Board", Vector3.zero, new Vector3(1.4f, 0.28f, 0.03f), signBlue, collider: false);
                Box(sign, "Lettering", new Vector3(0f, 0f, -0.018f), new Vector3(1.1f, 0.06f, 0.005f), M("M_Paper"), collider: false);
                Box(sign, "Chain_L", new Vector3(-0.6f, 0.2f, 0f), new Vector3(0.01f, 0.14f, 0.01f), M("M_Metal"), collider: false);
                Box(sign, "Chain_R", new Vector3(0.6f, 0.2f, 0f), new Vector3(0.01f, 0.14f, 0.01f), M("M_Metal"), collider: false);
            }
            Box(ceiling, "Exit Sign", new Vector3(-0.9f, h - 0.15f, start + 2f), new Vector3(0.35f, 0.15f, 0.03f), signGreen, collider: false);

            // Side rooms, a parked wheelchair, a hand-gel station: things glimpsed when the head rolls to the side.
            var door = Lit("M_Blake_SideDoor", new Color(0.62f, 0.55f, 0.45f), 0.3f);
            for (float z = start + 4f; z < end - 3f; z += 6.5f)
            {
                float s = (Mathf.RoundToInt(z) % 2 == 0) ? 1f : -1f;
                Box(details, "Side Door", new Vector3(s * (w / 2f - 0.01f), 1.05f, z), new Vector3(0.04f, 2.1f, 1.0f), door, collider: false);
                Box(details, "Door Window", new Vector3(s * (w / 2f - 0.035f), 1.5f, z + 0.2f), new Vector3(0.01f, 0.5f, 0.2f), M("M_Glass"), collider: false);
                Box(details, "Gel Station", new Vector3(-s * (w / 2f - 0.05f), 1.25f, z + 1.5f), new Vector3(0.08f, 0.25f, 0.12f), M("M_Paper"), collider: false);
            }
            var chair = Group(details, "Wheelchair (parked)", new Vector3(-w / 2f + 0.4f, 0f, start + 15f)).transform;
            Box(chair, "Seat", new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 0.05f, 0.45f), M("M_Fabric"), collider: false);
            Box(chair, "Back", new Vector3(0f, 0.8f, -0.22f), new Vector3(0.5f, 0.5f, 0.04f), M("M_Fabric"), collider: false);
            foreach (float x in new[] { -0.3f, 0.3f })
                Primitive(PrimitiveType.Cylinder, chair, "Wheel", new Vector3(x, 0.3f, -0.05f), new Vector3(0.6f, 0.02f, 0.6f), M("M_Metal"),
                    new Vector3(0f, 0f, 90f), false);

            // Swing doors into Resus, hinged at the sides so they open away from the bed.
            var doors = Group(root, "Swing Doors (Resus)", new Vector3(0f, 0f, doorZ)).transform;
            // The doorway wall spans the (wider, taller) Resus bay, so nothing is open around the corridor's end.
            float opening = 1.8f, bayWidth = 6.5f, bayHeight = 3f;
            float wallWidth = bayWidth + 2 * k, jamb = (wallWidth - opening) / 2f;
            Box(doors, "Header", new Vector3(0f, (bayHeight + k + 2.2f) / 2f, 0f), new Vector3(wallWidth, bayHeight + k - 2.2f, k), M("M_HospitalWall"));
            Box(doors, "Jamb_L", new Vector3(-(opening + jamb) / 2f, 1.1f, 0f), new Vector3(jamb, 2.2f, k), M("M_HospitalWall"));
            Box(doors, "Jamb_R", new Vector3((opening + jamb) / 2f, 1.1f, 0f), new Vector3(jamb, 2.2f, k), M("M_HospitalWall"));
            var resusSign = Group(doors, "Resus Sign", new Vector3(0f, 2.42f, -0.09f)).transform;
            Box(resusSign, "Board", Vector3.zero, new Vector3(1.2f, 0.26f, 0.02f), Unlit("M_Blake_SignRed", new Color(0.75f, 0.08f, 0.08f)), collider: false);
            doorLeft = DoorLeaf(doors, "Leaf_L (hinge)", -opening / 2f, +1f);
            doorRight = DoorLeaf(doors, "Leaf_R (hinge)", opening / 2f, -1f);

            // Resus bay: wider, brighter, the operating lamp the bed stops under.
            float bayLength = 9f;
            var bay = Room(root, "Resus Bay", new Vector3(0f, 0f, doorZ + k / 2f + bayLength / 2f), new Vector3(bayWidth, bayHeight, bayLength),
                M("M_FloorTiles"), M("M_HospitalWall"), CeilingTiles(), omitWall: "south");
            foreach (float x in new[] { -2f, 2f })
            for (float z = 1.5f; z < bayLength; z += 3f)
            {
                Box(bay.transform, "Bay Panel", new Vector3(x, 2.985f, z - bayLength / 2f), new Vector3(0.6f, 0.03f, 1.2f), M("M_LightFixture"), collider: false);
                PointLight(bay.transform, "Bay Light", new Vector3(x, 2.75f, z - bayLength / 2f), new Color(0.95f, 0.98f, 1f), 2f, 7f, LightShadows.None);
            }
            float lampZ = plan.TotalDistance + HeadOnBed.z + 0.45f; // just past Blake's head when the bed stops
            var lamp = Group(root, "Resus Lamp", new Vector3(0f, 2.45f, lampZ)).transform;
            Box(lamp, "Arm", new Vector3(0f, 0.3f, 0f), new Vector3(0.06f, 0.6f, 0.06f), M("M_Metal"), collider: false);
            Primitive(PrimitiveType.Cylinder, lamp, "Head", Vector3.zero, new Vector3(0.75f, 0.06f, 0.75f), M("M_Metal"), collider: false);
            Primitive(PrimitiveType.Cylinder, lamp, "Lens", new Vector3(0f, -0.065f, 0f), new Vector3(0.6f, 0.01f, 0.6f), M("M_LightFixture"), collider: false);
            SpotLight(lamp, "Lamp Light", new Vector3(0f, -0.1f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.98f, 0.94f), 6f, 4f, 55f);
            var wallMonitor = Group(root, "Wall Monitor", new Vector3(2.9f, 1.8f, lampZ + 0.6f)).transform;
            Box(wallMonitor, "Body", Vector3.zero, new Vector3(0.08f, 0.4f, 0.55f), M("M_Plastic"), collider: false);
            Box(wallMonitor, "Screen", new Vector3(-0.045f, 0f, 0f), new Vector3(0.01f, 0.32f, 0.47f), M("M_Screen"), collider: false);
            return root;
        }

        private static Transform DoorLeaf(Transform doors, string name, float hingeX, float direction)
        {
            var hinge = Group(doors, name, new Vector3(hingeX, 0f, 0.02f)).transform;
            float width = 0.9f;
            var leafMat = Lit("M_Blake_SwingDoor", new Color(0.78f, 0.8f, 0.78f), 0.35f);
            Box(hinge, "Leaf", new Vector3(direction * width / 2f, 1.05f, 0f), new Vector3(width - 0.02f, 2.08f, 0.05f), leafMat, collider: false);
            Box(hinge, "Vision Panel", new Vector3(direction * width / 2f, 1.45f, -0.027f), new Vector3(0.3f, 0.5f, 0.01f), M("M_Glass"), collider: false);
            Box(hinge, "Kick Plate", new Vector3(direction * width / 2f, 0.2f, -0.028f), new Vector3(width - 0.1f, 0.35f, 0.01f), M("M_Metal"), collider: false);
            return hinge;
        }

        /// <summary>The trolley and Blake's head; returns the head pivot the camera sits under.</summary>
        private static Transform BuildTrolley(Transform arrival)
        {
            var trolley = Group(arrival, "Trolley (Blake)").transform;
            var sway = trolley.gameObject.AddComponent<RideSway>();
            Set(sway, "roll", 1.1f);
            Set(sway, "pitch", 0.7f);
            Set(sway, "yaw", 0.9f);
            Set(sway, "rockFrequency", 0.55f);
            Set(sway, "bob", 0.004f);
            Set(sway, "bobFrequency", 1.6f);
            Set(sway, "joltInterval", 0.5f); // floor joints, same spacing as the clacks in SFX_GurneyRoll_Loop
            Set(sway, "joltHeight", 0.007f);
            Set(sway, "joltPitch", 0.8f);
            Set(sway, "seed", 2.1f);
            Prop("PH_HospitalBed", trolley, Vector3.zero);

            // Drip stand clipped to the bed, the bag swinging: top left of Blake's view.
            var drip = Group(trolley, "Drip Stand", new Vector3(-0.42f, 0f, -0.98f)).transform;
            Primitive(PrimitiveType.Cylinder, drip, "Pole", new Vector3(0f, 1.25f, 0f), new Vector3(0.025f, 0.85f, 0.025f), M("M_Metal"), collider: false);
            var bagPivot = Group(drip, "Bag (swings)", new Vector3(0f, 2.08f, 0f)).transform;
            var bagSway = bagPivot.gameObject.AddComponent<RideSway>();
            Set(bagSway, "roll", 4f);
            Set(bagSway, "pitch", 5f);
            Set(bagSway, "yaw", 0f);
            Set(bagSway, "rockFrequency", 1.1f);
            Set(bagSway, "bob", 0f);
            Set(bagSway, "joltInterval", 0.5f);
            Set(bagSway, "joltHeight", 0f);
            Set(bagSway, "joltPitch", 2.5f);
            Set(bagSway, "seed", 5.7f);
            Box(bagPivot, "Bag", new Vector3(0f, -0.14f, 0f), new Vector3(0.12f, 0.2f, 0.03f), Unlit("M_Blake_DripBag", new Color(0.82f, 0.88f, 0.9f)), collider: false);
            Primitive(PrimitiveType.Cylinder, bagPivot, "Line", new Vector3(0.12f, -0.55f, 0.15f), new Vector3(0.006f, 0.35f, 0.006f), M("M_Paper"),
                new Vector3(30f, 0f, -20f), false);
            // Portable monitor on the foot of the bed (its alarm is on the timeline).
            var monitor = Group(trolley, "Transport Monitor", new Vector3(0f, 0.78f, 0.95f)).transform;
            Box(monitor, "Body", Vector3.zero, new Vector3(0.3f, 0.2f, 0.1f), M("M_Plastic"), collider: false);
            Box(monitor, "Screen", new Vector3(0f, 0f, -0.051f), new Vector3(0.24f, 0.15f, 0.005f), M("M_Screen"), new Vector3(0f, 180f, 0f), false);

            var head = Group(trolley, "Head", HeadOnBed).transform;
            return head;
        }

        /// <summary>The crew running with the bed. They stay with the camera; the corridor moves.</summary>
        private static void BuildCrew(Transform arrival)
        {
            var crew = Group(arrival, "Crew").transform;
            Runner(Prop("PH_Person_Paramedic", crew, new Vector3(0.1f, 0f, -1.65f)), "Paramedic (pushing, head end)", 0.0f);
            Runner(Prop("PH_Person_Paramedic", crew, new Vector3(-0.85f, 0f, 0.15f)), "Paramedic 2 (left, bagging)", 1.7f);
            Runner(Prop("PH_Person_Doctor", crew, new Vector3(0.85f, 0f, -0.25f)), "Doctor (right)", 3.1f);
            Runner(Prop("PH_Person_Nurse", crew, new Vector3(0.35f, 0f, 2.05f), 180f), "Nurse (pulling, foot end)", 4.4f);
        }

        private static void Runner(GameObject person, string name, float seed)
        {
            person.name = name;
            var sway = person.AddComponent<RideSway>();
            Set(sway, "roll", 2f);
            Set(sway, "pitch", 1.5f);
            Set(sway, "yaw", 2f);
            Set(sway, "rockFrequency", 0.9f);
            Set(sway, "bob", 0.025f);
            Set(sway, "bobFrequency", 2.9f); // hurried steps
            Set(sway, "joltInterval", 0f);
            Set(sway, "seed", seed);
        }

        // ------------------------------------------------------------------ the ward (unchanged from the greybox)

        private static void BuildWard(Transform env)
        {
            var room = Room(env, "Room", Vector3.zero, new Vector3(4.5f, 2.8f, 5f), M("M_FloorTiles"), M("M_HospitalWall"), M("M_HospitalWall"),
                doorWall: "north", doorOffset: 0.6f, doorWidth: 1.3f);
            TagFloor(room);
            var corridor = Room(env, "Corridor", new Vector3(0f, 0f, 3.85f), new Vector3(14f, 2.8f, 2.4f), M("M_FloorTiles"), M("M_HospitalWall"), M("M_HospitalWall"),
                omitWall: "south");
            TagFloor(corridor);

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

            Prop("PH_HospitalBed", env, Vector3.zero);
            Prop("PH_Monitor", env, new Vector3(-0.85f, 0f, -0.9f));
            Prop("PH_Person_Nurse", env, new Vector3(0.8f, 0f, 0.1f), -100f).name = "Nurse";
            Prop("PH_Person_Doctor", env, new Vector3(0.7f, 0f, 3.2f), 190f).name = "Doctor";
            Prop("PH_Chair", env, new Vector3(-1.5f, 0f, 1.2f), 70f);
        }

        private static void TagFloor(GameObject room)
        {
            var floor = room.transform.Find("Floor");
            if (floor == null) return;
            floor.gameObject.AddComponent<SurfaceIdentifier>().footsteps = D.LoadFootsteps("Footsteps_Lino");
        }

        // ------------------------------------------------------------------ title card

        /// <summary>"Six hours later" on black. Sorts above the Systems UI (and its fader), hidden until the timeline shows it.</summary>
        private static CanvasGroup TitleCard()
        {
            var canvas = UICanvas(null, "Time Jump Card", 110);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var main = UIRect(canvas.transform, "Time", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -10f), new Vector2(0f, 50f));
            UIText(main, TimeJumpText, 46, TextAnchor.MiddleCenter, new Color(0.92f, 0.92f, 0.9f), shadow: false);
            var sub = UIRect(canvas.transform, "Place", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -60f), new Vector2(0f, -20f));
            UIText(sub, TimeJumpSubText, 26, TextAnchor.MiddleCenter, new Color(0.6f, 0.6f, 0.6f), shadow: false);
            return group;
        }

        // ------------------------------------------------------------------ timeline

        private static void BuildTimeline(ArrivalPlan p, DialogueAsset arrivalDialogue, DialogueAsset wardDialogue,
            GameObject arrivalSet, GameObject wardSet, Transform corridor, Transform doorLeft, Transform doorRight,
            Camera arrivalCamera, CanvasGroup card)
        {
            var tl = TimelineBuilder.Create(TimelineName);
            var timeline = tl.Asset;
            double cut = p.CutTime;

            // --- 1. Arrival -------------------------------------------------------------------------------
            tl.Fade(0, 0.3, 1f, 0f);
            // Barely conscious: eyes half open and drifting, blurred, dark at the edges; a long blink mid-way.
            tl.Vision(0, 2.5, 0.15f, 0.5f, 0.9f, 0.6f, 0.9f, 0.7f, flutter: 0.5f)
              .Vision(2.5, p.DoorsTime - 2.5, 0.5f, 0.55f, 0.6f, 0.5f, 0.7f, 0.65f, flutter: 0.75f)
              .Vision(p.DoorsTime, cut - p.DoorsTime, 0.55f, 0.35f, 0.5f, 0.75f, 0.65f, 0.85f, flutter: 0.6f)
              .Vision(cut, p.WardStart - cut, 0f, 0f, 1f, 1f, 1f, 1f);

            tl.Audio("SFX PA", Sfx("SFX_PA_Chime.ogg"), 0.25, 0.55f);
            if (arrivalDialogue != null) tl.Lines(arrivalDialogue, p.LinesStart);

            Loop(tl, "Trolley Wheels", Sfx("SFX_GurneyRoll_Loop.ogg"), 0, p.StopTime + 0.15, 0.6f, fadeOut: 0.6);
            Loop(tl, "Running Feet", Sfx("SFX_RunningSteps_Loop.ogg"), 0, p.StopTime + 0.3, 0.45f, fadeOut: 0.9);
            Loop(tl, "Monitor Alarm", Sfx("SFX_MonitorAlarm_Loop.ogg"), 0, cut, 0.32f);
            Loop(tl, "Corridor Room Tone", A("amb_hospital_roomtone_loop"), 0, cut, 0.5f);
            tl.Audio("SFX Doors", Sfx("SFX_SwingDoors_Bang.ogg"), p.DoorsTime - 0.03, 0.9f);
            tl.Audio("Ears", A("sfx_tinnitus"), cut - 2.2, 0.22f, 2.2);
            // Cut: no fade on anything. The screen goes black on "three" and every sound above stops with it.
            tl.Fade(cut, 0.034, 0f, 1f);

            // Corridor slides towards the camera's back: full speed until the doors, then an ease-out stop.
            var slide = timeline.CreateTrack<TransformPoseTrack>(null, "Corridor Slide");
            Pose(slide, 0, p.DoorsTime, Vector3.zero, Vector3.zero, Vector3.back * p.DoorsDistance, Vector3.zero, ShotEase.Linear);
            Pose(slide, p.DoorsTime, StopSeconds, Vector3.back * p.DoorsDistance, Vector3.zero, Vector3.back * p.TotalDistance, Vector3.zero, ShotEase.EaseOut);
            Pose(slide, p.StopTime, cut - p.StopTime, Vector3.back * p.TotalDistance, Vector3.zero, Vector3.back * p.TotalDistance, Vector3.zero, ShotEase.Linear);

            // Doors burst open as the foot of the bed hits them, then drift part-way back.
            var rightDoors = timeline.CreateTrack<TransformPoseTrack>(null, "Swing Door R");
            var leftClosed = doorLeft.localPosition;
            var rightClosed = doorRight.localPosition;
            var leftDoors = timeline.CreateTrack<TransformPoseTrack>(null, "Swing Door L");
            Pose(leftDoors, p.DoorsTime - 0.05, 0.35, leftClosed, Vector3.zero, leftClosed, new Vector3(0f, -88f, 0f), ShotEase.EaseOut);
            Pose(leftDoors, p.DoorsTime + 0.3, 1.6, leftClosed, new Vector3(0f, -88f, 0f), leftClosed, new Vector3(0f, -55f, 0f), ShotEase.EaseInOut);
            Pose(rightDoors, p.DoorsTime - 0.02, 0.35, rightClosed, Vector3.zero, rightClosed, new Vector3(0f, 85f, 0f), ShotEase.EaseOut);
            Pose(rightDoors, p.DoorsTime + 0.33, 1.6, rightClosed, new Vector3(0f, 85f, 0f), rightClosed, new Vector3(0f, 50f, 0f), ShotEase.EaseInOut);

            // Where Blake is looking (head space: forward is the foot of the bed, up is the ceiling).
            var look = timeline.CreateTrack<CameraShotTrack>(null, "Blake's Head");
            var ceiling = new Vector3(-76f, 0f, 0f);
            var lolled = new Vector3(-70f, -8f, 6f);
            var doctorHead = new Vector3(0.85f, 1.62f, -0.25f) - HeadOnBed;
            var towardsDoctor = Quaternion.LookRotation(doctorHead.normalized, Vector3.up).eulerAngles;
            towardsDoctor.z = -14f; // head rolled on the pillow
            var lampUp = new Vector3(-86f, 0f, 0f);
            double lookIn = p.DoctorLookStart, lookOut = p.DoctorLookEnd;
            Shot(look, 0, lookIn, ceiling, lolled, 62f, 62f, 0.9f, ShotEase.EaseInOut);
            Shot(look, lookIn, 1.4, lolled, towardsDoctor, 62f, 58f, 0.6f, ShotEase.EaseOut);
            Shot(look, lookIn + 1.4, lookOut - lookIn - 1.4, towardsDoctor, towardsDoctor + new Vector3(-6f, 4f, 0f), 58f, 58f, 0.8f, ShotEase.Linear);
            Shot(look, lookOut, p.DoorsTime - lookOut, towardsDoctor, ceiling, 58f, 62f, 0.9f, ShotEase.EaseInOut);
            Shot(look, p.DoorsTime, cut - p.DoorsTime, ceiling, lampUp, 62f, 55f, 0.5f, ShotEase.EaseOut);

            // --- 2. Black, then the time jump card --------------------------------------------------------
            var cardTrack = timeline.CreateTrack<CanvasFadeTrack>(null, "Time Jump Card");
            var cardClip = cardTrack.CreateClip<CanvasFadeClip>();
            cardClip.start = p.CardStart;
            cardClip.duration = p.CardLength;
            cardClip.easeInDuration = 1.0;
            cardClip.easeOutDuration = 1.0;
            cardClip.displayName = TimeJumpText;

            // Switch sets while the screen is black.
            var arrivalActive = timeline.CreateTrack<ActivationTrack>(null, "Arrival Set");
            arrivalActive.postPlaybackState = ActivationTrack.PostPlaybackState.Inactive;
            Active(arrivalActive, 0, cut + 0.05, "Arrival");
            var wardActive = timeline.CreateTrack<ActivationTrack>(null, "Ward Set");
            wardActive.postPlaybackState = ActivationTrack.PostPlaybackState.Active;

            // --- 3. Ward: the greybox wake-up, moved back by the arrival and the time jump -----------------
            double w = p.WardStart;
            tl.Fade(w, 0.2, 1f, 0f)
              .Vision(w, 4, 0f, 0.4f, 1f, 0.85f, 0.8f, 0.6f, flutter: 0.35f)
              .Vision(w + 4, 5, 0.4f, 1f, 0.85f, 0.25f, 0.6f, 0.25f)
              .Audio("Ears", A("sfx_tinnitus"), w, 0.3f);
            double end = wardDialogue != null ? tl.Lines(wardDialogue, w + 4.5) : w + 12.0;
            tl.Vision(w + 9, end - (w + 9) + 1, 1f, 1f, 0.25f, 0.12f, 0.25f, 0.2f)
              .Fade(end + 0.2, 1.5, 0f, 1f);
            double length = end + 2.2;
            Active(wardActive, cut + 0.05, length - cut - 0.05, "Ward");
            // The ward's room tone creeps in under the card (time has passed, it is quiet now); a calm monitor
            // replaces the alarm.
            double toneIn = cut + 3.0;
            Loop(tl, "Ward Room Tone", A("amb_hospital_roomtone_loop"), toneIn, length - toneIn, 0.5f, fadeIn: 2.5);
            Loop(tl, "Ward Monitor", A("amb_monitor_loop"), w - 0.5, length - (w - 0.5), 0.18f, fadeIn: 1.5);

            var finished = tl.Finish(length);

            var go = new GameObject("[Cinematic]");
            var director = go.AddComponent<PlayableDirector>();
            director.playableAsset = finished;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            var sequence = go.AddComponent<CinematicSequence>();
            Set(sequence, "completeSegmentOnFinish", true);
            Set(sequence, "lockPlayerControl", true);

            director.SetGenericBinding(slide, corridor);
            director.SetGenericBinding(leftDoors, doorLeft);
            director.SetGenericBinding(rightDoors, doorRight);
            director.SetGenericBinding(look, arrivalCamera);
            director.SetGenericBinding(cardTrack, card);
            director.SetGenericBinding(arrivalActive, arrivalSet);
            director.SetGenericBinding(wardActive, wardSet);
            EditorUtility.SetDirty(director);
        }

        /// <summary>A looping clip on its own track, with the clip's ease-in/out as fades.</summary>
        private static void Loop(TimelineBuilder tl, string track, AudioClip clip, double start, double duration, float volume,
            double fadeIn = 0.0, double fadeOut = 0.0)
        {
            if (clip == null) return;
            tl.Audio(track, clip, start, volume, duration, loop: true);
            foreach (var t in tl.Asset.GetOutputTracks())
            {
                if (t.name != track) continue;
                foreach (var c in t.GetClips())
                {
                    if (c.start != start) continue;
                    c.easeInDuration = System.Math.Min(fadeIn, c.duration * 0.45);
                    c.easeOutDuration = System.Math.Min(fadeOut, c.duration * 0.45);
                }
            }
        }

        private static void Pose(TransformPoseTrack track, double start, double duration, Vector3 fromPos, Vector3 fromRot,
            Vector3 toPos, Vector3 toRot, ShotEase ease)
        {
            if (duration <= 0.01) return;
            var clip = track.CreateClip<TransformPoseClip>();
            clip.start = start;
            clip.duration = duration;
            var pose = (TransformPoseClip)clip.asset;
            pose.fromPosition = fromPos;
            pose.fromRotation = fromRot;
            pose.toPosition = toPos;
            pose.toRotation = toRot;
            pose.ease = ease;
            clip.displayName = $"Move {start:0.0}s";
        }

        private static void Shot(CameraShotTrack track, double start, double duration, Vector3 fromRot, Vector3 toRot,
            float fromFov, float toFov, float handheld, ShotEase ease)
        {
            if (duration <= 0.01) return;
            var clip = track.CreateClip<CameraShotClip>();
            clip.start = start;
            clip.duration = duration;
            var shot = (CameraShotClip)clip.asset;
            shot.fromPosition = Vector3.zero; // the camera sits at the head pivot; only the look changes
            shot.toPosition = Vector3.zero;
            shot.fromRotation = fromRot;
            shot.toRotation = toRot;
            shot.fromFov = fromFov;
            shot.toFov = toFov;
            shot.handheld = handheld;
            shot.ease = ease;
            clip.displayName = $"Look {start:0.0}s";
        }

        private static void Active(ActivationTrack track, double start, double duration, string label)
        {
            var clip = track.CreateDefaultClip();
            clip.start = start;
            clip.duration = duration;
            clip.displayName = label;
        }

        // ------------------------------------------------------------------ dialogue

        /// <summary>
        /// The arrival lines. Created once; after that the asset is left alone so edits (and linked voice clips) stay.
        /// Delete the asset to regenerate it from here.
        /// </summary>
        private static DialogueAsset ArrivalDialogue()
        {
            string path = $"{DialogueFolder}/{ArrivalDialogueName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
            if (existing != null) return existing;

            ProjectPaths.EnsureFolder(DialogueFolder);
            var asset = ScriptableObject.CreateInstance<DialogueAsset>();
            asset.dialogueId = "04_hospitalarrival";
            asset.directorNotes = "A&E corridor, just after midnight. Blake on a trolley, barely conscious. Fast, clipped, professional: " +
                                  "urgency without panic. Nobody shouts except the warning about the doors.";
            Line(asset, "announcer", "Trauma team to Resus, please. Trauma team to Resus.");
            Line(asset, "paramedic", "Male, mid-twenties, car versus tree. Trapped about forty minutes.");
            Line(asset, "paramedic2", "GCS eleven at scene. He's dropped to eight on the way in.");
            Line(asset, "doctor", "Okay, he's critical. We need to go, now. Straight through.");
            Line(asset, "paramedic2", "Pressure's ninety over fifty and falling.");
            Line(asset, "doctor", "Keep moving. Doors!");
            Line(asset, "paramedic", "Stay with us, mate. Nearly there.");
            Line(asset, "doctor", "Resus two. On my count, across. One, two, three.");
            AssetDatabase.CreateAsset(asset, path); // fields first, then create: see Chapter01DataBuilder.CreateOrLoad
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static void Line(DialogueAsset asset, string speaker, string text) =>
            asset.lines.Add(new DialogueLine { speaker = Character(speaker), text = text, pauseAfter = 0.2f });

        private static CharacterProfile Character(string id)
        {
            var shared = AssetDatabase.LoadAssetAtPath<CharacterProfile>($"{ProjectPaths.Characters}/Character_{id}.asset");
            if (shared != null) return shared;

            // New voices for this scene live on the Blake side.
            string path = $"{CharacterFolder}/Character_{id}.asset";
            var own = AssetDatabase.LoadAssetAtPath<CharacterProfile>(path);
            if (own != null) return own;
            if (id != "announcer")
            {
                Debug.LogWarning($"[Blake] Character_{id} is missing; run Tools > The Way Back > Set Up Project first.");
                return null;
            }
            ProjectPaths.EnsureFolder(CharacterFolder);
            var profile = ScriptableObject.CreateInstance<CharacterProfile>();
            profile.characterId = "announcer";
            profile.displayName = "Tannoy";
            profile.subtitleColor = new Color(0.78f, 0.82f, 0.86f);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        // ------------------------------------------------------------------ materials

        private static Material CeilingTiles() => Lit("M_Blake_CeilingTiles", new Color(0.86f, 0.87f, 0.85f), 0.1f);

        private static Material Unlit(string name, Color color) =>
            GetOrCreateMaterial(name, "Universal Render Pipeline/Unlit", m => m.SetColor("_BaseColor", color));

        private static Material Lit(string name, Color color, float smoothness) =>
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
