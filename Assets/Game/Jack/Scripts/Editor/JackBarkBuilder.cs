using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Core.Save;
using TheWayBack.Core.Triggers;
using TheWayBack.EditorTools;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using TheWayBack.Audio;
using TheWayOut.Jack.Barks;
using TheWayOut.Jack.Props;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Gives Jack his gameplay voice in 07_JackWakes: spoken reactions to waking up, his injuries, locked doors, the boarded
    /// window, drawers, picking things up, the dark, the torch, noises upstairs, notes and photos, food and water.
    /// <para>
    /// Creates the bark data (<c>Assets/Game/Jack/Data/Barks/BARK_*.asset</c>, one per situation, linking the clips in
    /// <c>Assets/Game/Shared/Audio/VO/07_JackBarks</c>), a "Jack Barks" root with the player and one trigger per situation, a small
    /// dresser with three drawers, a photo and a stack of tins. It wires the existing doors, window, torch, note, water bottle and
    /// the upstairs noise to the barks by object name; anything it can't find is skipped with a warning, so it never breaks a rebuild.
    /// </para>
    /// Runs automatically when 07_JackWakes is rebuilt (<c>Chapter01SceneBuilder.SceneAdditions</c>). Use
    /// "Tools > The Way Back > Chapter 1 > Add Jack Barks to 07 Jack Wakes" for an existing scene (it replaces an older copy).
    /// All lines live in <see cref="Table"/>: change a line there, rerun, and the subtitle follows.
    /// </summary>
    [InitializeOnLoad]
    public static class JackBarkBuilder
    {
        public const string RootName = "Jack Barks";
        public const string PropsName = "Jack Bedroom Props";
        private const string DataFolder = "Assets/Game/Jack/Data/Barks";
        private const string ClipFolder = "Assets/Game/Shared/Audio/VO/07_JackBarks";

        private struct Def
        {
            public JackBarkSet.Order Order;
            public float Cooldown;
            public int MaxPlays;
            public float Chance;
            public float WaitIfBusy;
            public string Notes;
            public string[] Lines;
        }

        private static Def S(string notes, string[] lines, JackBarkSet.Order order = JackBarkSet.Order.Shuffle,
            float cooldown = 6f, int maxPlays = 0, float chance = 1f, float wait = 0f) =>
            new Def { Notes = notes, Lines = lines, Order = order, Cooldown = cooldown, MaxPlays = maxPlays, Chance = chance, WaitIfBusy = wait };

        private const JackBarkSet.Order InOrder = JackBarkSet.Order.InOrder;

        // Line n of set X is the clip VO_07_Bark_X_0n_jack. Every line here is voiced (Chris, ElevenLabs).
        private static readonly Dictionary<string, Def> Table = new Dictionary<string, Def>
        {
            ["Wake"] = S("First words once he can move. Awake, confused, not yet scared. Shouting only in the third.",
                new[] { "Okay. Okay... where am I?", "This isn't a hospital.", "Blake?! Blake, can you hear me?!" },
                cooldown: 0, maxPlays: 1, wait: 12),
            ["Pockets"] = S("Checks his pockets. His phone and jacket are still in the car (news 02).",
                new[] { "My phone's gone. Wallet, keys. Everything.", "Someone's been through my pockets." },
                cooldown: 0, maxPlays: 1, wait: 10),
            ["Pain"] = S("Now and then, up to four times: crash injuries, then the marks on his wrists.",
                new[] { "Ah... my ribs.", "Marks on my wrists. Like something was tied round them.", "My head's killing me.", "That's from the seatbelt. Has to be." },
                InOrder, cooldown: 60, maxPlays: 4),
            ["Window"] = S("The boarded window. Escalates: tries it, shouts, looks out.",
                new[] { "Won't budge. Not even a gap for my fingers.", "Hello?! Can anyone hear me?!", "Trees. Nothing but trees out there." },
                InOrder, cooldown: 5, maxPlays: 3),
            ["LockedDoor"] = S("Front or side door, still locked after he tries it.",
                new[] { "Locked.", "Come on!", "Hey! Open the door!", "Solid. I'm not kicking that in.", "There's got to be another way out." },
                cooldown: 6),
            ["BedroomDoor"] = S("First time he opens the bedroom door. Ties to 'fix the lock on the back room' on the shopping list.",
                new[] { "It's not locked. Why isn't it locked?" }, cooldown: 0, maxPlays: 1),
            ["DrawerStuck"] = S("A drawer that won't open.",
                new[] { "It's stuck.", "Something's jammed it shut." }, cooldown: 5, maxPlays: 3),
            ["DrawerEmpty"] = S("An empty drawer, first time it's opened.",
                new[] { "Nothing.", "Empty.", "Cleared out." }, cooldown: 4),
            ["DrawerCableTies"] = S("The drawer with a bag of cable ties.",
                new[] { "Cable ties. A whole bag of them." }, cooldown: 0, maxPlays: 1),
            ["Torch"] = S("Picking up the torch.", new[] { "A torch. Okay. That helps." }, cooldown: 0, maxPlays: 1, wait: 4),
            ["TorchOn"] = S("First time the torch goes on.", new[] { "That's better." }, cooldown: 0, maxPlays: 1),
            ["Dark"] = S("Walking into the dark end of the hallway without the torch on.",
                new[] { "Can't see a thing.", "Where's the light switch?" }, cooldown: 30, maxPlays: 2),
            ["Upstairs"] = S("Creaks and thuds overhead. Escalates. Dropped (not delayed) if Jack is busy, so it never lands after the phone call.",
                new[] { "What was that?", "That came from upstairs.", "There's someone up there.", "Hello?! Who's up there?!" },
                InOrder, cooldown: 40, maxPlays: 4, chance: 0.85f),
            ["ShoppingList"] = S("After he reads the torn notebook page (waits until the note is closed).",
                new[] { "Fix the lock on the back room... That's this room." }, cooldown: 0, maxPlays: 1, wait: 30),
            ["Photo"] = S("The framed photo: an older couple outside this house. It's someone's home.",
                new[] { "Who are these people?", "Is this their house?" }, InOrder, cooldown: 3, maxPlays: 2),
            ["Water"] = S("The sealed water bottle. He's thirsty but doesn't trust it yet.",
                new[] { "Still sealed.", "I'm parched... No. Not yet." }, InOrder, cooldown: 3, maxPlays: 2),
            ["Food"] = S("Tins stacked by the mattress: someone expects him to be here a while.",
                new[] { "Soup. Beans. Enough for days.", "How long am I meant to be here?" }, InOrder, cooldown: 3, maxPlays: 2),
        };

        static JackBarkBuilder()
        {
            Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.JackScene, out var existing);
            Chapter01SceneBuilder.SceneAdditions[D.JackScene] = existing + (System.Action)AddToOpenScene;
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Add Jack Barks to 07 Jack Wakes")]
        private static void AddFromMenu()
        {
            string path = Chapter01SceneBuilder.ScenePath(D.JackScene);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                EditorUtility.DisplayDialog("Add Jack Barks", "07_JackWakes doesn't exist yet. Run Tools > The Way Back > Set Up Project first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == RootName || root.name == PropsName) Object.DestroyImmediate(root);

            AddToOpenScene();
            Chapter01SceneBuilder.AssignSaveIds(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[JackBarkBuilder] Jack's barks added to 07_JackWakes.");
        }

        /// <summary>Builds the barks into the open scene (07_JackWakes).</summary>
        public static void AddToOpenScene()
        {
            var sets = BuildSets();
            var root = new GameObject(RootName).transform;

            var playerObject = Group(root, "Bark Player").gameObject;
            playerObject.AddComponent<JackBarkPlayer>();
            playerObject.AddComponent<SaveableEntity>();

            // On his own: first words, then pockets, then now and then his injuries.
            Timer(root, "Timer Wake", sets["Wake"], 3f, Vector2.zero);
            Timer(root, "Timer Pockets", sets["Pockets"], 35f, Vector2.zero);
            Timer(root, "Timer Pain", sets["Pain"], 80f, new Vector2(70f, 120f));

            // Doors.
            Hook(root, "Bark Front Door", sets["LockedDoor"], "Door_Front (locked)", "onInteract", JackBark.DoorCondition.StillLocked);
            Hook(root, "Bark Side Door", sets["LockedDoor"], "Door_Side (locked)", "onInteract", JackBark.DoorCondition.StillLocked);
            Hook(root, "Bark Master Bedroom Door", sets["BedroomDoor"], "Door_Master", "onInteract", JackBark.DoorCondition.Unlocked);

            // Things in the room.
            Hook(root, "Bark Window", sets["Window"], "BoardedWindow", "onInteract");
            Hook(root, "Bark Torch", sets["Torch"], "Pickup_Torch", "onInteract");
            Hook(root, "Bark Shopping List", sets["ShoppingList"], "Note_ShoppingList", "onInteract");
            Hook(root, "Bark Water", sets["Water"], "Water_Bottle", "onInteract");
            Hook(root, "Bark Tins", sets["Food"], "Tins", "onInteract");
            Hook(root, "Bark Photo", sets["Photo"], "Photo_Frame", "onInteract");
            Hook(root, "Bark Bench Drawer", sets["DrawerStuck"], "Bench Drawer", "onTriedStuck");

            var torchOn = Group(root, "Bark Torch On").gameObject.AddComponent<JackBarkOnFlashlight>();
            Set(torchOn, "set", sets["TorchOn"]);

            // Noises overhead (the phone call's sound-upstairs also counts, but the set drops it while he's on the phone).
            var upstairs = GameObject.Find("Upstairs Presence");
            if (upstairs != null && upstairs.GetComponent<RandomSoundEmitter>() != null)
            {
                var bark = upstairs.AddComponent<JackBark>();
                Set(bark, "set", sets["Upstairs"]);
                Set(bark, "delaySeconds", 0.8f);
                Set(bark, "blockedByFlag", "ch01.jack_heard_someone");
                upstairs.AddComponent<JackBarkOnSound>();
            }
            else Debug.LogWarning("[JackBarkBuilder] No 'Upstairs Presence' emitter in the scene; skipped the reaction to noises upstairs.");

            // The unlit hall, once the torch is the only light.
            var darkTrigger = new GameObject("Trigger_DarkHallway");
            darkTrigger.transform.SetParent(root, false);
            darkTrigger.transform.position = JackBasementHouseBuilder.Warp(new Vector3(4.7f, 1f, 2.9f));   // the hall, west of the stairs
            var box = darkTrigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(1.4f, 2f, 0.8f);
            var volume = darkTrigger.AddComponent<PlayerTriggerVolume>();
            Set(volume, "fireOnce", false);
            var darkBark = darkTrigger.AddComponent<JackBark>();
            Set(darkBark, "set", sets["Dark"]);
            Set(darkBark, "delaySeconds", 0.6f);
            Set(darkBark, "onlyInTheDark", true);
            AddListener(volume, "onPlayerEnter", darkBark.Say);

        }

        // ------------------------------------------------------------------ wiring

        private static void Timer(Transform root, string name, JackBarkSet set, float firstDelay, Vector2 repeat)
        {
            var timer = Group(root, name).gameObject.AddComponent<JackBarkTimer>();
            Set(timer, "set", set);
            Set(timer, "firstDelaySeconds", firstDelay);
            Set(timer, "repeatSeconds", repeat);
        }

        /// <summary>Makes an existing scene object's UnityEvent make Jack speak.</summary>
        private static void Hook(Transform root, string name, JackBarkSet set, string objectName, string eventField,
            JackBark.DoorCondition doorCondition = JackBark.DoorCondition.Any)
        {
            var target = GameObject.Find(objectName);
            var interactable = target != null ? target.GetComponent<TheWayBack.Interaction.Interactable>() : null;
            if (interactable == null)
            {
                Debug.LogWarning($"[JackBarkBuilder] '{objectName}' not found (or not interactable) in the scene; skipped '{name}'.");
                return;
            }
            var bark = WireBark(interactable, eventField, set, root, name);
            if (doorCondition != JackBark.DoorCondition.Any)
            {
                Set(bark, "door", interactable as TheWayBack.Interaction.Door);
                Set(bark, "doorCondition", (int)doorCondition);
            }
        }

        private static JackBark WireBark(Object owner, string eventField, JackBarkSet set, Transform parent, string name = null)
        {
            // The bark lives on its own object so it keeps working when the interactable hides itself (a picked-up torch).
            var holder = FindOrCreateBarkParent();
            var go = Group(holder, name ?? $"Bark {parent.name}").gameObject;
            var bark = go.AddComponent<JackBark>();
            Set(bark, "set", set);
            AddListener(owner, eventField, bark.Say);
            return bark;
        }

        private static Transform FindOrCreateBarkParent()
        {
            var existing = GameObject.Find(RootName);
            return existing != null ? existing.transform : new GameObject(RootName).transform;
        }

        // ------------------------------------------------------------------ data

        private static Dictionary<string, JackBarkSet> BuildSets()
        {
            ProjectPaths.EnsureFolder(DataFolder);
            var jack = AssetDatabase.LoadAssetAtPath<CharacterProfile>($"{ProjectPaths.Characters}/Character_jack.asset");
            if (jack == null) Debug.LogWarning("[JackBarkBuilder] Character_jack not found; subtitles will have no speaker name. Run Set Up Project first.");

            var result = new Dictionary<string, JackBarkSet>();
            foreach (var pair in Table)
            {
                string path = $"{DataFolder}/BARK_{pair.Key}.asset";
                var set = AssetDatabase.LoadAssetAtPath<JackBarkSet>(path);
                if (set == null)
                {
                    set = ScriptableObject.CreateInstance<JackBarkSet>();
                    AssetDatabase.CreateAsset(set, path);
                }

                var def = pair.Value;
                set.directorNotes = def.Notes;
                set.order = def.Order;
                set.cooldownSeconds = def.Cooldown;
                set.maxPlays = def.MaxPlays;
                set.chance = def.Chance;
                set.waitIfBusySeconds = def.WaitIfBusy;
                set.lines = new List<DialogueLine>();
                for (int i = 0; i < def.Lines.Length; i++)
                {
                    string clipPath = $"{ClipFolder}/VO_07_Bark_{pair.Key}_{i + 1:00}_jack.mp3";
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                    if (clip == null) Debug.LogWarning($"[JackBarkBuilder] Missing clip {clipPath}; that line is subtitles only.");
                    set.lines.Add(new DialogueLine { speaker = jack, text = def.Lines[i], voiceClip = clip, pauseAfter = 0f });
                }
                EditorUtility.SetDirty(set);
                result[pair.Key] = set;
            }
            AssetDatabase.SaveAssets();
            return result;
        }
    }
}
