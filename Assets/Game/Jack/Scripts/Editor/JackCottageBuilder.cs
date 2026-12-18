using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;
using TheWayBack.Core.Save;
using TheWayBack.Core.Triggers;
using TheWayBack.EditorTools;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using TheWayOut.Jack.Cottage;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Builds the rest of the cottage for Part 1 of Jack's story (see <c>Docs/Story/JackCampaign.md</c>) on top of the
    /// bedroom and hallway that already exist in 07_JackWakes: lounge, kitchen, back porch, cellar, stairs, the
    /// upstairs room where the watcher sits, and the yard with a shed, a woodshed and the treeline. Also wires the
    /// puzzles: spoon opens the stuck drawer, the screwdriver inside takes the bedroom door off its hinges after it
    /// is locked, the cellar fuse box lights the house, the radio gives the deadline, the house keys hang upstairs
    /// beside a watcher who listens, and the front door opens onto a yard where headlights arrive.
    /// <para>
    /// Everything is greybox and self-contained under the root <c>Cottage</c>. The old end-of-slice trigger is turned
    /// off, because the segment now ends at the treeline.
    /// </para>
    /// <para>
    /// Runs when 07_JackWakes is rebuilt, or from "Tools > The Way Back > Chapter 1 > Build Cottage (Part 1)" on the
    /// existing scene. Built in the cloud: not yet opened in Unity.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class JackCottageBuilder
    {
        public const string RootName = "Cottage";
        private const string DialogueFolder = "Assets/Game/Jack/Data/Dialogue";

        private static Material _wood, _woodDark, _paper, _fabric, _metal, _concrete, _wallpaper, _grass, _bark, _plastic, _skin;

        static JackCottageBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.JackScene, out var existing);
                Chapter01SceneBuilder.SceneAdditions[D.JackScene] = existing + (System.Action)AddToOpenScene;
            };
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Build Cottage (Part 1)")]
        private static void BuildFromMenu()
        {
            string path = Chapter01SceneBuilder.ScenePath(D.JackScene);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                EditorUtility.DisplayDialog("Build Cottage", "07_JackWakes doesn't exist yet. Run Tools > The Way Back > Set Up Project first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == RootName) Object.DestroyImmediate(root);

            AddToOpenScene();
            Chapter01SceneBuilder.AssignSaveIds(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[JackCottageBuilder] Cottage added to 07_JackWakes. If the hallway walls look doubled, rebuild the scene first (Rebuild Placeholder Prefabs and Scenes).");
        }

        /// <summary>Builds the cottage into the open scene (07_JackWakes).</summary>
        public static void AddToOpenScene()
        {
            _wood = Mat("M_Wood"); _woodDark = Mat("M_WoodDark"); _paper = Mat("M_Paper"); _fabric = Mat("M_Fabric");
            _metal = Mat("M_Metal"); _concrete = Mat("M_Concrete"); _wallpaper = Mat("M_Wallpaper"); _grass = Mat("M_Grass");
            _bark = Mat("M_Bark"); _plastic = Mat("M_Plastic"); _skin = Mat("M_Skin");

            var hall = GameObject.Find("Hallway");
            var bedroomDoor = GameObject.Find("Door_Bedroom");
            if (hall == null || bedroomDoor == null)
            {
                Debug.LogError("[JackCottageBuilder] Can't find the Hallway or Door_Bedroom: is this 07_JackWakes?");
                return;
            }

            var root = new GameObject(RootName).transform;
            var ctx = new Context { Root = root };

            OpenHallwayWalls(hall.transform, root);
            BuildStairsAndUpstairs(root, ctx);
            BuildLounge(root);
            BuildKitchen(root);
            BuildPorch(root);
            BuildCellar(root, ctx);
            BuildYard(root, ctx);
            BuildBedroomPuzzle(root, ctx, bedroomDoor);
            BuildFrontDoor(ctx);
            WireDirector(root, ctx, bedroomDoor);

            var end = GameObject.Find("Trigger_EndOfSlice");
            if (end != null) end.SetActive(false); // the segment now ends at the treeline

            Debug.Log("[JackCottageBuilder] Cottage built. Rooms are greybox; lights in the lounge, kitchen, porch and cellar stay off until the fuse box is thrown.");
        }

        private sealed class Context
        {
            public Transform Root;
            public StealthWatcher Watcher;
            public GameObject PowerLights;
            public YardArrival Arrival;
            public Transform CaughtSpawn;
            public Transform UpstairsPoint;
        }

        // ------------------------------------------------------------------ hallway openings

        /// <summary>Opens the hallway: the front door, the stair door and a door to the lounge each need a gap in the walls.</summary>
        private static void OpenHallwayWalls(Transform hall, Transform root)
        {
            // Front (north) and stair (south) doorways, 0.95 m wide, centred on the hallway.
            ReplaceWallWithGap(hall, "Wall_North", 4.075f);
            ReplaceWallWithGap(hall, "Wall_South", -4.075f);

            // West wall north of the bedroom: gap into the lounge at z 4.6..5.5.
            var west = GameObject.Find("HallwayWall_West_North");
            if (west != null)
            {
                var parent = west.transform.parent;
                Object.DestroyImmediate(west);
                Box(parent, "HallwayWall_West_North_A", new Vector3(1.875f, 1.25f, 3.35f), new Vector3(0.15f, 2.5f, 2.5f), _wallpaper);
                Box(parent, "HallwayWall_West_North_B", new Vector3(1.875f, 1.25f, 5.75f), new Vector3(0.15f, 2.5f, 0.5f), _wallpaper);
                Box(parent, "HallwayWall_West_North_Lintel", new Vector3(1.875f, 2.3f, 5.05f), new Vector3(0.15f, 0.4f, 0.9f), _wallpaper);
            }
            else Debug.LogWarning("[JackCottageBuilder] HallwayWall_West_North not found; the lounge door has no opening.");

            // Lounge door in that gap, stair door in the south gap.
            var loungeDoor = AddDoor(root, "Door_Lounge", new Vector3(1.875f, 0f, 5.05f), 90f, false, "");
            loungeDoor.name = "Door_Lounge";
            AddDoor(root, "Door_Stairs", new Vector3(2.75f, 0f, -1.925f), 0f, false, "");
        }

        private static void ReplaceWallWithGap(Transform room, string wallName, float localZ)
        {
            var old = room.Find(wallName);
            if (old == null) { Debug.LogWarning($"[JackCottageBuilder] {room.name}/{wallName} not found."); return; }
            Object.DestroyImmediate(old.gameObject);
            Box(room, wallName + "_L", new Vector3(-0.7125f, 1.25f, localZ), new Vector3(0.475f, 2.5f, 0.15f), _wallpaper);
            Box(room, wallName + "_R", new Vector3(0.7125f, 1.25f, localZ), new Vector3(0.475f, 2.5f, 0.15f), _wallpaper);
            Box(room, wallName + "_Lintel", new Vector3(0f, 2.3f, localZ), new Vector3(0.95f, 0.4f, 0.15f), _wallpaper);
        }

        // ------------------------------------------------------------------ stairs and upstairs

        private static void BuildStairsAndUpstairs(Transform root, Context ctx)
        {
            // Stairwell south of the hallway: 1.6 m wide, z -7..-2, tall enough for the climb.
            var well = Room(root, "Stairwell", new Vector3(2.75f, 0f, -4.5f), new Vector3(1.6f, 5.5f, 5.0f), _wood, _wallpaper, _concrete,
                omitWall: "north");
            TagFloor(well, "Footsteps_Wood");
            // The stairs arrive through the south end into the upstairs room: no wall there.
            var wellSouth = well.transform.Find("Wall_South");
            if (wellSouth != null) Object.DestroyImmediate(wellSouth.gameObject);

            // A ramp the player walks up, with steps drawn over it.
            const float rise = 2.8f, run = 4.5f;
            float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float length = Mathf.Sqrt(rise * rise + run * run);
            Box(root, "Stair Ramp", new Vector3(2.75f, 0.2f + rise / 2f - 0.1f, -2.3f - run / 2f), new Vector3(1.6f, 0.2f, length), _woodDark,
                new Vector3(angle, 0f, 0f));
            for (int i = 0; i < 14; i++)
            {
                float z = -2.3f - i * (run / 14f);
                float y = 0.2f + i * (rise / 14f);
                Box(root, "Step", new Vector3(2.75f, y, z), new Vector3(1.5f, 0.12f, run / 14f), _wood, collider: false);
            }
            PointLight(root, "Stairwell Bulb", new Vector3(2.75f, 2.3f, -3.2f), new Color(1f, 0.72f, 0.4f), 0.25f, 4f);

            // The radio on a small shelf at the foot of the stairs.
            var radio = Box(root, "Radio", new Vector3(3.45f, 1.0f, -2.9f), new Vector3(0.1f, 0.2f, 0.28f), _plastic);
            Box(root, "Radio Shelf", new Vector3(3.42f, 0.9f, -2.9f), new Vector3(0.2f, 0.03f, 0.5f), _woodDark, collider: false);
            var radioUse = radio.AddComponent<Interactable>();
            Set(radioUse, "prompt", "Listen to the radio");
            Set(radioUse, "requiredFlag", CottageDirector.CallCutShortFlag);
            Set(radioUse, "setFlagOnUse", CottageDirector.RadioFlag);
            radio.AddComponent<SaveableEntity>();
            Say(radio, radioUse, Lines("DLG_07_Radio", "A handheld radio left on a shelf. A man's voice, then the woman upstairs, flat and unhurried. Not shouting.",
                RadioId,
                ("Gate", "Wood, Gate. Did he ring out?", 0.6f),
                ("Wood", "He did. Twice.", 0.6f),
                ("Gate", "Who to?", 0.5f),
                ("Wood", "Doesn't matter who.", 0.7f),
                ("Gate", "We're coming up at seven with the truck. He's to be moved before it's light.", 0.6f),
                ("Gate", "And don't speak to him.", 0.4f)), 0.2f);

            // Upstairs: one room, the watcher at the far (west) end. Stairs arrive through the north wall's gap.
            var up = Room(root, "Upstairs", new Vector3(0.025f, 3f, -8.45f), new Vector3(7.05f, 2.5f, 3.1f), _wood, _wallpaper, _concrete,
                doorWall: "north", doorOffset: 2.725f, doorWidth: 1.6f, doorHeight: 2.3f);
            TagFloor(up, "Footsteps_Wood");

            ctx.UpstairsPoint = Group(root, "Upstairs Point", new Vector3(-1f, 3.5f, -8f)).transform;
            ctx.CaughtSpawn = Group(root, "Caught Spawn (hall)", new Vector3(2.75f, 0.02f, -0.9f)).transform;

            // Watcher: seated, back to the stairs, never shown from the front.
            var table = Box(root, "Watcher Table", new Vector3(-3.3f, 3.37f, -8.45f), new Vector3(0.7f, 0.04f, 1.0f), _woodDark);
            Box(root, "Watcher Table Leg", new Vector3(-3.3f, 3.18f, -8.45f), new Vector3(0.5f, 0.35f, 0.8f), _woodDark, collider: false);
            var person = MakePerson(root, "Watcher", new Vector3(-2.7f, 3f, -8.45f), -90f, _fabric, _skin, seated: true);
            var lamp = PointLight(root, "Watcher Lamp", new Vector3(-3.2f, 4.2f, -8.45f), new Color(1f, 0.82f, 0.5f), 0.9f, 5f);
            Box(root, "Flask", new Vector3(-3.4f, 3.47f, -8.1f), new Vector3(0.07f, 0.16f, 0.07f), _metal, collider: false);
            var bag = Box(root, "Nurse's Bag", new Vector3(-2.9f, 3.15f, -7.2f), new Vector3(0.42f, 0.28f, 0.2f), _plastic);
            Examine(bag, "Look at the bag", "ch01.jack_saw_nurse_bag", "A district nurse's bag. Someone dressed my head. Someone who knew how.");

            var audioGo = Group(root, "Watcher Audio", new Vector3(-2.7f, 3.8f, -8.45f));
            var source = audioGo.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.playOnAwake = false;

            var zoneGo = Group(root, "Upstairs Zone", new Vector3(0.025f, 4.25f, -8.45f));
            var zone = zoneGo.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.size = new Vector3(7f, 2.5f, 3.0f);

            var watcher = person.AddComponent<StealthWatcher>();
            Set(watcher, "body", person.transform);
            Set(watcher, "upstairsZone", zone);
            Set(watcher, "caughtSpawn", ctx.CaughtSpawn);
            Set(watcher, "audioSource", source);
            Set(watcher, "hiss", PlaceholderAudioGenerator.Load("sfx_flashlight_click"));
            Set(watcher, "creak", PlaceholderAudioGenerator.Load("sfx_floor_creak"));
            ctx.Watcher = watcher;

            // Loose boards along the north wall, between the stairs and the keys.
            foreach (float x in new[] { 1.9f, 0.8f, -0.3f })
            {
                var board = Group(root, "Creak Board", new Vector3(x, 3.5f, -7.4f));
                var box = board.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(0.9f, 1.4f, 0.9f);
                var creak = board.AddComponent<CreakBoard>();
                Set(creak, "watcher", watcher);
            }

            // The house keys on a hook in the north wall.
            var hook = Box(root, "Key Hook", new Vector3(-0.8f, 4.45f, -6.92f), new Vector3(0.14f, 0.1f, 0.03f), _metal);
            var keys = hook.AddComponent<PickupItem>();
            hook.AddComponent<SaveableEntity>();
            Set(keys, "itemId", "house_keys");
            Set(keys, "displayName", "House keys");
            Set(keys, "pickupSound", PlaceholderAudioGenerator.Load("sfx_pickup"));
            Set(keys, "hintOnUse", "The house keys. Her back is still turned.");
        }

        // ------------------------------------------------------------------ ground floor

        private static void BuildLounge(Transform root)
        {
            var lounge = Room(root, "Lounge", new Vector3(-0.6f, 0f, 4.2f), new Vector3(4.8f, 2.5f, 3.6f), _wood, _wallpaper, _concrete,
                doorWall: "west", doorOffset: 0.6f, doorWidth: 0.95f, omitWall: "east");
            TagFloor(lounge, "Footsteps_Wood");
            AddDoor(root, "Door_Kitchen", new Vector3(-3.075f, 0f, 4.8f), 90f, false, "");

            // Dust sheets over the old couple's furniture.
            Box(root, "Sofa (dust sheet)", new Vector3(-1.4f, 0.4f, 5.5f), new Vector3(2.0f, 0.8f, 0.9f), _paper);
            Box(root, "Armchair (dust sheet)", new Vector3(0.9f, 0.4f, 3.2f), new Vector3(0.8f, 0.8f, 0.8f), _paper);
            Box(root, "Dead TV", new Vector3(-2.7f, 0.65f, 3.2f), new Vector3(0.6f, 0.5f, 0.45f), _plastic);
            Box(root, "TV Stand", new Vector3(-2.7f, 0.2f, 3.2f), new Vector3(0.7f, 0.4f, 0.5f), _woodDark);
            var mantel = Box(root, "Mantelpiece", new Vector3(-0.2f, 0.55f, 2.52f), new Vector3(1.4f, 1.1f, 0.25f), _woodDark);

            var photos = Box(root, "Photo Wall", new Vector3(-1.4f, 1.55f, 6.0f), new Vector3(1.6f, 0.9f, 0.04f), _paper, collider: true);
            Examine(photos, "Look at the photos", "ch01.jack_saw_photo_wall", null,
                Lines("DLG_07_PhotoWall", "School photos, a wedding, a boy on a tractor. Jack realises this was someone's whole life.",
                    JackId,
                    ("Photos", "A wedding. A kid on a tractor. This was somebody's whole life.", 0.4f)));

            var pension = Box(root, "Pension Book", new Vector3(-0.2f, 1.12f, 2.52f), new Vector3(0.14f, 0.02f, 0.1f), _paper);
            Note(pension, "Post Office pension book",
                "MR. E. ELLIS\n\nLast paid: 4th of March.\n\nThere is a sticky note on the cover in a different hand:\n\"Signed over. Nothing to chase. - D.\"",
                "ch01.jack_read_pension_book", null);

            Boards(root, new Vector3(0.7f, 1.4f, 5.92f), 0f, 0.9f, 1.1f); // boarded window in the north wall
        }

        private static void BuildKitchen(Transform root)
        {
            var kitchen = Room(root, "Kitchen", new Vector3(-5.2f, 0f, 4.2f), new Vector3(4.4f, 2.5f, 3.6f), _woodDark, _wallpaper, _concrete,
                doorWall: "north", doorOffset: 1.2f, doorWidth: 0.95f, omitWall: "east");
            TagFloor(kitchen, "Footsteps_Wood");
            // Doorway to the cellar in the kitchen's west wall (z 3.725..4.675).
            var westWall = kitchen.transform.Find("Wall_West");
            if (westWall != null)
            {
                Object.DestroyImmediate(westWall.gameObject);
                Box(kitchen.transform, "Wall_West_A", new Vector3(-2.275f, 1.25f, -1.1375f), new Vector3(0.15f, 2.5f, 1.325f), _wallpaper);
                Box(kitchen.transform, "Wall_West_B", new Vector3(-2.275f, 1.25f, 1.1375f), new Vector3(0.15f, 2.5f, 1.325f), _wallpaper);
                Box(kitchen.transform, "Wall_West_Lintel", new Vector3(-2.275f, 2.3f, 0f), new Vector3(0.15f, 0.4f, 0.95f), _wallpaper);
            }
            AddDoor(root, "Door_Porch", new Vector3(-4.0f, 0f, 6.075f), 0f, false, "");

            Box(root, "Kitchen Table", new Vector3(-5.2f, 0.75f, 4.0f), new Vector3(1.4f, 0.06f, 0.8f), _wood);
            Box(root, "Kitchen Counter", new Vector3(-6.9f, 0.45f, 5.2f), new Vector3(0.6f, 0.9f, 1.6f), _wood);

            // Tins and a spoon: the spoon is what frees the stuck drawer.
            var spoon = Box(root, "Spoon", new Vector3(-6.85f, 0.92f, 4.6f), new Vector3(0.18f, 0.015f, 0.03f), _metal);
            var spoonPick = spoon.AddComponent<PickupItem>();
            spoon.AddComponent<SaveableEntity>();
            Set(spoonPick, "itemId", "spoon");
            Set(spoonPick, "displayName", "Spoon");
            Set(spoonPick, "pickupSound", PlaceholderAudioGenerator.Load("sfx_pickup"));
            Set(spoonPick, "hintOnUse", "A tin spoon. Thin enough to go into a gap.");

            // The boarded window with one gap.
            var window = Group(root, "Kitchen Window", new Vector3(-5.2f, 0f, 5.92f));
            Boards(window.transform, Vector3.zero + new Vector3(0f, 1.4f, 0f), 0f, 0.9f, 1.1f);
            var gap = Box(window.transform, "Gap", new Vector3(0.15f, 1.5f, -0.02f), new Vector3(0.18f, 0.08f, 0.05f), _plastic);
            Examine(gap, "Look through the gap", "ch01.jack_saw_track", null,
                Lines("DLG_07_KitchenGap", "Through a crack between two boards: a dirt track going down through the trees, a gate, and one light, very far off.",
                    JackId,
                    ("Gap", "A track. A gate at the bottom. One light, a long way down.", 0.4f)));

            PointLight(root, "Kitchen Light (off)", new Vector3(-5.2f, 2.3f, 4.2f), new Color(1f, 0.85f, 0.6f), 0.8f, 5f).gameObject.name = "Kitchen Light";
        }

        private static void BuildPorch(Transform root)
        {
            var porch = Room(root, "Back Porch", new Vector3(-5.2f, 0f, 7.2f), new Vector3(4.4f, 2.5f, 2.4f), _concrete, _wallpaper, _concrete,
                omitWall: "south");
            TagFloor(porch, "Footsteps_Wood");
            var back = AddDoor(root, "Door_Back (bolted)", new Vector3(-5.2f, 0f, 8.35f), 0f, true, "Bolted top and bottom, a padlock on the mortice. No key anywhere in sight.");
            Box(root, "Boot Rack", new Vector3(-6.8f, 0.2f, 7.2f), new Vector3(0.6f, 0.4f, 1.4f), _woodDark);
            PointLight(root, "Porch Light (off)", new Vector3(-5.2f, 2.3f, 7.2f), new Color(1f, 0.85f, 0.6f), 0.5f, 4f).gameObject.name = "Porch Light";
        }

        private static void BuildCellar(Transform root, Context ctx)
        {
            // A half-sunk cold store behind the kitchen; the fuse box is on its far wall.
            var cellar = Room(root, "Cellar", new Vector3(-9.55f, 0f, 4.2f), new Vector3(4.0f, 2.5f, 3.6f), _concrete, _concrete, _concrete,
                omitWall: "east");
            TagFloor(cellar, "Footsteps_Concrete");
            AddDoor(root, "Door_Cellar", new Vector3(-7.475f, 0f, 4.2f), 90f, false, "");

            // Fuse box.
            var fuseBox = Box(root, "Fuse Box", new Vector3(-11.45f, 1.5f, 3.0f), new Vector3(0.12f, 0.5f, 0.35f), _metal);
            var power = fuseBox.AddComponent<PowerSwitch>();
            fuseBox.AddComponent<SaveableEntity>();
            Set(power, "watcher", ctx.Watcher);
            Set(power, "clunk", PlaceholderAudioGenerator.Load("sfx_door_close"));

            // The coal chute: a padlocked hatch high on the wall, a shed visible through the gap.
            var chute = Box(root, "Coal Chute Hatch", new Vector3(-11.45f, 1.9f, 5.3f), new Vector3(0.1f, 0.5f, 0.6f), _metal);
            Examine(chute, "Try the hatch", "ch01.jack_saw_chute", null,
                Lines("DLG_07_CoalChute", "A padlocked iron hatch. Through a rust hole, a shed and a hook with bolt cutters on it.",
                    JackId,
                    ("Chute", "Padlocked from the outside. There's a shed out there. Bolt cutters on a hook.", 0.4f)));

            // The old couple's boxes and the unsent letter.
            Box(root, "Boxes A", new Vector3(-9.2f, 0.35f, 5.5f), new Vector3(0.8f, 0.7f, 0.6f), _wood);
            var letterBox = Box(root, "Boxes B", new Vector3(-10.1f, 0.4f, 5.5f), new Vector3(0.8f, 0.8f, 0.6f), _wood);
            var letter = Box(root, "Unsent Letter", new Vector3(-10.1f, 0.82f, 5.5f), new Vector3(0.2f, 0.01f, 0.28f), _paper);
            Note(letter, "Unsent letter (blue biro)",
                "Dear Margaret,\n\nWe've sold the house. Don't let anyone tell you we were pushed. Nobody pushed.\n\n" +
                "It's only that they were always there. In the lane. At the shop. At the end of the pew. Kind, every one of them. " +
                "And then the offer came and everybody agreed we should take it, and it seemed rude to say no.\n\n" +
                "We're going to Eric's sister in Wales. Tell the girls we're fine.\n\nDad",
                "ch01.jack_read_ellis_letter",
                Lines("DLG_07_EllisLetter", "Jack finishes the letter. Quiet, careful; he is putting it together.",
                    JackId,
                    ("Letter", "Nobody pushed them. They were just always there.", 0.5f),
                    ("Letter", "That's how you take a house.", 0.4f)));

            // Lights for the whole ground floor, off until the fuse box is thrown.
            ctx.PowerLights = new GameObject("Power Lights (off)");
            ctx.PowerLights.transform.SetParent(root, false);
            foreach (var name in new[] { "Kitchen Light", "Porch Light" })
            {
                var light = GameObject.Find(name);
                if (light != null) light.transform.SetParent(ctx.PowerLights.transform, true);
            }
            PointLight(ctx.PowerLights.transform, "Lounge Light", new Vector3(-0.6f, 2.3f, 4.2f), new Color(1f, 0.85f, 0.6f), 0.8f, 5f);
            PointLight(ctx.PowerLights.transform, "Cellar Bulb", new Vector3(-9.55f, 2.3f, 4.2f), new Color(1f, 0.9f, 0.7f), 0.9f, 5f);
            ctx.PowerLights.SetActive(false);
            Set(power, "lightsRoot", ctx.PowerLights);
        }

        // ------------------------------------------------------------------ yard

        private static void BuildYard(Transform root, Context ctx)
        {
            // Ground: frosty grass, split so it doesn't clip into the porch.
            Box(root, "Yard Ground A", new Vector3(3.5f, -0.075f, 7.5f), new Vector3(13f, 0.15f, 2.7f), _grass);
            Box(root, "Yard Ground B", new Vector3(0f, -0.075f, 22f), new Vector3(36f, 0.15f, 27f), _grass);
            PointLight(root, "Yard Glow", new Vector3(0f, 7f, 14f), new Color(0.45f, 0.55f, 0.85f), 0.9f, 26f);

            // Land Rover with no engine, a shed and a woodshed.
            Box(root, "Old Land Rover", new Vector3(-0.5f, 0.8f, 16f), new Vector3(2.0f, 1.6f, 4.5f), _plastic);
            var shed = Room(root, "Shed", new Vector3(7f, 0f, 13f), new Vector3(3f, 2.4f, 2.6f), _woodDark, _woodDark, _woodDark,
                doorWall: "west", doorOffset: 0f, doorWidth: 1.0f);
            TagFloor(shed, "Footsteps_Wood");
            var cutters = Box(root, "Bolt Cutters", new Vector3(8.2f, 1.3f, 13f), new Vector3(0.08f, 0.08f, 0.7f), _metal);
            var cutPick = cutters.AddComponent<PickupItem>();
            cutters.AddComponent<SaveableEntity>();
            Set(cutPick, "itemId", "bolt_cutters");
            Set(cutPick, "displayName", "Bolt cutters");
            Set(cutPick, "pickupSound", PlaceholderAudioGenerator.Load("sfx_pickup"));
            Set(cutPick, "hintOnUse", "The bolt cutters from the hook. These will open more than a hatch.");

            var woodshed = Room(root, "Woodshed", new Vector3(-6f, 0f, 13f), new Vector3(3f, 2.2f, 2.2f), _woodDark, _woodDark, _woodDark,
                doorWall: "east", doorOffset: 0f, doorWidth: 1.2f);
            TagFloor(woodshed, "Footsteps_Wood");
            Box(root, "Log Stack", new Vector3(-7.2f, 0.5f, 13f), new Vector3(0.9f, 1.0f, 1.8f), _wood);

            // Treeline: a ring of trunks with a gap for the track.
            for (float x = -16f; x <= 16f; x += 2.2f)
            {
                if (Mathf.Abs(x) < 3f) continue;
                Primitive(PrimitiveType.Cylinder, root, "Tree", new Vector3(x, 3.5f, 28f), new Vector3(0.7f, 3.5f, 0.7f), _bark);
            }
            for (float z = 9f; z <= 28f; z += 2.4f)
            {
                Primitive(PrimitiveType.Cylinder, root, "Tree", new Vector3(-17f, 3.5f, z), new Vector3(0.7f, 3.5f, 0.7f), _bark);
                Primitive(PrimitiveType.Cylinder, root, "Tree", new Vector3(17f, 3.5f, z), new Vector3(0.7f, 3.5f, 0.7f), _bark);
            }

            // Zones.
            var yardZone = TriggerBox(root, "Yard Zone", new Vector3(0f, 1.2f, 16f), new Vector3(30f, 2.5f, 19f));
            var hideZone = TriggerBox(root, "Woodshed Hide Zone", new Vector3(-6f, 1f, 13f), new Vector3(2.6f, 2f, 1.8f));
            var restart = Group(root, "Yard Restart", new Vector3(2.75f, 0.02f, 7.2f), 0f);

            // Truck and searchers.
            var truck = Group(root, "Fold Truck", new Vector3(0f, 0.9f, 60f));
            var headlights = new[] { -0.7f, 0.7f };
            foreach (var x in headlights)
                SpotLight(truck.transform, "Headlight", new Vector3(x, 0f, 0f), new Vector3(4f, 180f, 0f), new Color(1f, 0.97f, 0.85f), 6f, 45f, 55f);
            Box(truck.transform, "Truck Body", new Vector3(0f, 0.3f, 1.8f), new Vector3(2.0f, 1.5f, 4.0f), _plastic, collider: false);
            var truckStart = Group(root, "Truck Start", new Vector3(0f, 0.9f, 60f));
            var truckStop = Group(root, "Truck Stop", new Vector3(0f, 0.9f, 22f));
            var engineSource = truck.AddComponent<AudioSource>();
            engineSource.clip = PlaceholderAudioGenerator.Load("amb_engine_loop");
            engineSource.loop = true;
            engineSource.spatialBlend = 1f;
            engineSource.playOnAwake = false;

            var searcherA = SpotLight(root, "Searcher Torch A", new Vector3(1.5f, 1.4f, 9.5f), new Vector3(10f, 180f, 0f), Color.white, 4f, 18f, 35f);
            var searcherB = SpotLight(root, "Searcher Torch B", new Vector3(-2.5f, 1.4f, 11.5f), new Vector3(10f, 180f, 0f), Color.white, 4f, 18f, 35f);

            var arrival = root.gameObject.AddComponent<YardArrival>();
            Set(arrival, "truck", truck.transform);
            Set(arrival, "truckStart", truckStart.transform);
            Set(arrival, "truckStop", truckStop.transform);
            Set(arrival, "engine", engineSource);
            Set(arrival, "searchers", new Object[] { searcherA.transform, searcherB.transform });
            Set(arrival, "yardZone", yardZone);
            Set(arrival, "hideZone", hideZone);
            Set(arrival, "restartSpawn", restart.transform);
            ctx.Arrival = arrival;

            // The trigger just outside the front door starts the arrival; the treeline ends the segment.
            var outside = TriggerBox(root, "Trigger_Outside_Door", new Vector3(2.75f, 1f, 7.2f), new Vector3(2f, 2f, 1.2f));
            var begin = outside.gameObject.AddComponent<PlayerTriggerVolume>();
            outside.gameObject.AddComponent<SaveableEntity>();
            AddListener(begin, "onPlayerEnter", arrival.Begin);

            var tree = TriggerBox(root, "Trigger_Treeline", new Vector3(0f, 1.5f, 25.5f), new Vector3(32f, 3f, 2f));
            var escape = tree.gameObject.AddComponent<PlayerTriggerVolume>();
            tree.gameObject.AddComponent<SaveableEntity>();
            AddListener(escape, "onPlayerEnter", arrival.Escaped);
        }

        // ------------------------------------------------------------------ bedroom: the lock-in and the hinge pins

        private static void BuildBedroomPuzzle(Transform root, Context ctx, GameObject bedroomDoor)
        {
            // Zone that tells the director whether Jack is in his room when the check comes.
            var zoneGo = Group(root, "Bedroom Zone", new Vector3(0f, 1f, 0f));
            var zone = zoneGo.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.size = new Vector3(3.4f, 2f, 4.0f);

            var spawn = Group(root, "Bedroom Spawn", new Vector3(-0.2f, 0.02f, 0.5f), 70f);

            // The screwdriver lies in the stuck drawer: StuckDrawerPry moves it into the drawer at start and shows it
            // once the drawer is open.
            var screwdriver = Box(root, "Screwdriver", new Vector3(-1.45f, 0.95f, -1.9f), new Vector3(0.03f, 0.03f, 0.22f), _metal);
            var sdPick = screwdriver.AddComponent<PickupItem>();
            screwdriver.AddComponent<SaveableEntity>();
            Set(sdPick, "itemId", "screwdriver");
            Set(sdPick, "displayName", "Screwdriver");
            Set(sdPick, "pickupSound", PlaceholderAudioGenerator.Load("sfx_pickup"));
            Set(sdPick, "hintOnUse", "A flat screwdriver. The one they used on the lock.");
            screwdriver.SetActive(false); // appears inside the stuck drawer once the drawer has been freed and opened

            // Three pins on the door's inner face.
            var hinges = Group(root, "Bedroom Hinges", new Vector3(1.76f, 0f, 1.65f));
            var hingeDoor = hinges.AddComponent<HingeDoor>();
            Set(hingeDoor, "doorToRemove", bedroomDoor);
            Set(hingeDoor, "pinsNeeded", 3);
            Set(hingeDoor, "watcher", ctx.Watcher);
            Set(hingeDoor, "liftClip", PlaceholderAudioGenerator.Load("sfx_door_close"));
            foreach (float y in new[] { 0.3f, 1.05f, 1.8f })
            {
                var pin = Primitive(PrimitiveType.Cylinder, hinges.transform, "Hinge Pin", new Vector3(0f, y, 0f), new Vector3(0.05f, 0.05f, 0.05f), _metal);
                var component = pin.AddComponent<HingePin>();
                pin.AddComponent<SaveableEntity>();
                Set(component, "door", hingeDoor);
            }

            // Drawer pry.
            var pry = root.gameObject.AddComponent<StuckDrawerPry>();
            Set(pry, "reveal", screwdriver);

            _bedroomZone = zone;
            _bedroomSpawn = spawn.transform;
        }

        private static Collider _bedroomZone;
        private static Transform _bedroomSpawn;

        private static void BuildFrontDoor(Context ctx)
        {
            var front = GameObject.Find("Door_Front (locked)");
            if (front == null) return;
            var door = front.GetComponent<TheWayBack.Interaction.Door>();
            if (door == null) return;
            Set(door, "keyItemId", "house_keys");
            Set(door, "lockedHint", "Locked. No key in it. Whoever sits upstairs would have it.");
            Set(door, "unlockedHint", "The key turns.");
        }

        private static void WireDirector(Transform root, Context ctx, GameObject bedroomDoor)
        {
            var directorGo = new GameObject("Cottage Director");
            directorGo.transform.SetParent(root, false);
            var director = directorGo.AddComponent<CottageDirector>();
            Set(director, "bedroomDoor", bedroomDoor.GetComponent<TheWayBack.Interaction.Door>());
            Set(director, "bedroomZone", _bedroomZone);
            Set(director, "bedroomSpawn", _bedroomSpawn);
            Set(director, "upstairsPoint", ctx.UpstairsPoint);
            Set(director, "footstepsCue", PlaceholderAudioGenerator.Load("sfx_distant_thud"));
            Set(director, "lockClip", PlaceholderAudioGenerator.Load("sfx_door_locked"));
        }

        // ------------------------------------------------------------------ pieces

        private static GameObject AddDoor(Transform parent, string name, Vector3 position, float yaw, bool locked, string lockedHint)
        {
            var prefab = PrefabBuilder.LoadProp("PH_Door");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.name = name;
            var door = go.GetComponent<TheWayBack.Interaction.Door>();
            if (door != null && locked)
            {
                Set(door, "locked", true);
                Set(door, "lockedHint", lockedHint);
            }
            return go;
        }

        private static void Boards(Transform parent, Vector3 position, float yaw, float width, float height)
        {
            var group = Group(parent, "Boarded Window", position, yaw);
            for (int i = 0; i < 4; i++)
                Box(group.transform, "Board", new Vector3(0f, -height / 2f + (i + 0.5f) * height / 4f, 0f), new Vector3(width, height / 5f, 0.04f), _woodDark,
                    new Vector3(0f, 0f, i % 2 == 0 ? 2f : -3f));
        }

        private static BoxCollider TriggerBox(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var go = Group(parent, name, position);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            return box;
        }

        private static void TagFloor(GameObject room, string footsteps)
        {
            var floor = room.transform.Find("Floor");
            if (floor == null) return;
            floor.gameObject.AddComponent<SurfaceIdentifier>().footsteps = D.LoadFootsteps(footsteps);
        }

        private static void Examine(GameObject target, string prompt, string flag, string hint, DialogueAsset lines = null)
        {
            var interactable = target.AddComponent<Interactable>();
            Set(interactable, "prompt", prompt);
            Set(interactable, "setFlagOnUse", flag);
            if (!string.IsNullOrEmpty(hint)) Set(interactable, "hintOnUse", hint);
            target.AddComponent<SaveableEntity>();
            Say(target, interactable, lines, 0.2f);
        }

        private static void Note(GameObject target, string title, string body, string flag, DialogueAsset lines)
        {
            var note = target.AddComponent<ReadableNote>();
            Set(note, "title", title);
            Set(note, "body", body);
            Set(note, "setFlagOnUse", flag);
            target.AddComponent<SaveableEntity>();
            Say(target, note, lines, 1.2f);
        }

        private static void Say(GameObject target, Interactable source, DialogueAsset lines, float delay)
        {
            if (lines == null) return;
            var trigger = target.AddComponent<DialogueTrigger>();
            Set(trigger, "dialogue", lines);
            Set(trigger, "delaySeconds", delay);
            Set(trigger, "playOnce", true);
            AddListener(source, "onInteract", trigger.Play);
        }

        private const string JackId = "jack";
        private const string RadioId = "radio";

        /// <summary>Creates or refreshes a dialogue asset. Voice clips are optional and linked by file name later.</summary>
        private static DialogueAsset Lines(string assetName, string notes, string speakerId,
            params (string key, string text, float pauseAfter)[] lines)
        {
            if (!AssetDatabase.IsValidFolder(DialogueFolder)) EnsureFolder(DialogueFolder);
            string path = $"{DialogueFolder}/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
            bool isNew = asset == null;
            if (isNew) asset = ScriptableObject.CreateInstance<DialogueAsset>();

            var speaker = D.Character(speakerId) ??
                          AssetDatabase.LoadAssetAtPath<CharacterProfile>($"{ProjectPaths.Characters}/Character_{speakerId}.asset");
            asset.dialogueId = assetName.Replace("DLG_", "").ToLowerInvariant();
            asset.directorNotes = notes;
            asset.lines.Clear();
            foreach (var (key, text, pause) in lines)
                asset.lines.Add(new DialogueLine { speaker = speaker, text = text, pauseAfter = pause });

            if (isNew) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Material Mat(string name) => PlaceholderArtGenerator.Load(name);

        private static void EnsureFolder(string path)
        {
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
