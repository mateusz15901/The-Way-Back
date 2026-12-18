using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayBack.Core.Save;
using TheWayBack.EditorTools;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Adds small hints about the people holding Jack ("the Fold", see <c>Docs/Story/TheFold.md</c>) to 07_JackWakes:
    /// their mark painted on the bedroom wall, three identical coats and boots by a bench, the house rules pinned by
    /// the coats, a ledger on the bench, and a hand-painted SHUT THE GATE board. Each one plays a short line from
    /// Jack (DLG_07_Fold_*) when the player examines it. Nothing names the group except the last line of the rules.
    /// <para>
    /// Runs automatically whenever 07_JackWakes is rebuilt (a <c>Chapter01SceneBuilder.SceneAdditions</c> entry).
    /// "Tools > The Way Back > Chapter 1 > Add Fold Hints to 07 Jack Wakes" adds them to the existing scene without
    /// rebuilding anything else (it replaces an older copy if there is one).
    /// </para>
    /// <para>
    /// Voice clips are optional: a clip at <c>Assets/Game/Shared/Audio/VO/07_Fold/VO_07_Fold_&lt;Key&gt;_jack.mp3</c> is
    /// linked by file name each time this runs; without one the line is subtitles only.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class JackFoldHintsBuilder
    {
        public const string RootName = "Fold Hints";
        private const string DialogueFolder = "Assets/Game/Jack/Data/Dialogue";
        private const string ArtFolder = "Assets/Game/Shared/Art/TheFold";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string VoiceFolder = "Assets/Game/Shared/Audio/VO/07_Fold";

        // Room layout from Chapter01SceneBuilder.BuildJack: bedroom inner x -1.8..1.8, z -2.1..2.1 (door in the east
        // wall at z 1.2); hallway inner x 1.95..3.55, z -2..6. The end-of-slice trigger starts at z 4.5, so every hint
        // sits south of it.

        static JackFoldHintsBuilder()
        {
            Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.JackScene, out var existing);
            Chapter01SceneBuilder.SceneAdditions[D.JackScene] = existing + (System.Action)AddToOpenScene;
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Add Fold Hints to 07 Jack Wakes")]
        private static void AddFromMenu()
        {
            string path = Chapter01SceneBuilder.ScenePath(D.JackScene);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                EditorUtility.DisplayDialog("Add Fold Hints",
                    "07_JackWakes doesn't exist yet. Run Tools > The Way Back > Set Up Project first.", "OK");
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
            Debug.Log("[JackFoldHintsBuilder] Fold hints added to 07_JackWakes.");
        }

        /// <summary>Builds the hints into the open scene (07_JackWakes).</summary>
        public static void AddToOpenScene()
        {
            var root = new GameObject(RootName).transform;
            var wood = PlaceholderArtGenerator.Load("M_WoodDark");
            var paper = PlaceholderArtGenerator.Load("M_Paper");

            // 1. The mark, painted on the bedroom's east wall. Jack faces this wall when he gets up, and the
            //    moonlight through the boards falls across it.
            var mark = Decal(root, "Fold Mark (bedroom wall)", new Vector3(1.79f, 1.45f, -0.75f), 90f, new Vector2(0.55f, 0.55f),
                MarkMaterial());
            Examine(mark, "Look at the mark", "ch01.jack_saw_fold_mark",
                Lines("DLG_07_Fold_Mark", "Jack notices the painted mark on the bedroom wall. Unsettled, not scared yet. Normal voice.",
                    ("Mark", "Somebody painted that. Took their time over it, too.", 0.3f)));

            // 2. Coats and boots by the bench, south end of the hallway's east wall.
            var coats = Group(root, "Fold Coats and Boots", new Vector3(3.43f, 0f, -0.75f));
            var jacketMat = LitMaterial("M_FoldJacket", new Color(0.16f, 0.18f, 0.12f), 0.35f);
            var bootMat = LitMaterial("M_FoldBoots", new Color(0.09f, 0.07f, 0.05f), 0.3f);
            Box(coats.transform, "Hook Rail", new Vector3(0.1f, 1.78f, 0f), new Vector3(0.04f, 0.06f, 1.2f), wood, collider: false);
            for (int i = 0; i < 3; i++)
            {
                float z = -0.4f + i * 0.4f;
                var coat = Group(coats.transform, "Jacket", new Vector3(0f, 0f, z));
                Box(coat.transform, "Body", new Vector3(0f, 1.32f, 0f), new Vector3(0.14f, 0.82f, 0.36f), jacketMat, collider: false);
                Box(coat.transform, "Collar", new Vector3(0.02f, 1.74f, 0f), new Vector3(0.12f, 0.07f, 0.2f), jacketMat, collider: false);
                // Boots under the bench, toes into the hallway, all the same.
                for (int s = -1; s <= 1; s += 2)
                    Box(coat.transform, "Boot", new Vector3(-0.04f, 0.07f, s * 0.065f), new Vector3(0.29f, 0.14f, 0.1f), bootMat, collider: false);
            }
            // Bench over the boots (solid, so the player walks round it).
            Box(coats.transform, "Bench Top", new Vector3(-0.08f, 0.43f, 0f), new Vector3(0.36f, 0.04f, 1.2f), wood);
            foreach (var z in new[] { -0.56f, 0.56f })
                Box(coats.transform, "Bench End", new Vector3(-0.08f, 0.21f, z), new Vector3(0.34f, 0.42f, 0.04f), wood, collider: false);
            // One collider over the coats for examining them.
            var coatCollider = coats.AddComponent<BoxCollider>();
            coatCollider.center = new Vector3(0f, 1.32f, 0f);
            coatCollider.size = new Vector3(0.18f, 0.86f, 1.2f);
            Examine(coats, "Examine", "ch01.jack_saw_fold_coats",
                Lines("DLG_07_Fold_Coats", "Three identical coats and boots by the door. First sign there is more than one of them.",
                    ("Coats_01", "Three coats. All the same.", 0.5f),
                    ("Coats_02", "Same boots. Same size. There's more than one of them.", 0.3f)));

            // 3. The ledger, left on the bench. A work rota; one line is about Fernley, where their dad lives.
            var ledger = Box(root, "Fold Ledger", new Vector3(3.35f, 0.462f, -0.43f), new Vector3(0.21f, 0.022f, 0.16f),
                LitMaterial("M_FoldLedger", new Color(0.2f, 0.22f, 0.26f), 0.2f), new Vector3(0f, 8f, 0f));
            Note(ledger, "Exercise book, the cover marked with the same circle",
                "WEEK 50\n\n" +
                "Mon — feed run, Ashby. (D.)\n" +
                "Tue — top field fence. (all)\n" +
                "Wed — water + tins to the cottage. Check the back room lock.\n" +
                "Thu — Fernley. Collect. (J.)   [crossed out]\n" +
                "Fri — Old Mill Rd. Both cars. Lay-by past the bridge.\n" +
                "Sat — \n" +
                "Sun — all up to the farm.\n\n" +
                "Gate this week: M. / C. / R.",
                "ch01.jack_read_fold_ledger",
                Lines("DLG_07_Fold_Ledger", "Reads the ledger, stops on Fernley. Quiet realisation, not panic. Normal voice.",
                    ("Ledger", "Fernley. Dad lives in Fernley.", 0.3f)));

            // 4. House rules pinned on the wall by the coats.
            var rules = Box(root, "Fold House Rules", new Vector3(3.545f, 1.45f, 0.25f), new Vector3(0.004f, 0.3f, 0.21f), paper, new Vector3(1.5f, 0f, 0f));
            Note(rules, "Sheet pinned by the coats",
                "THIS HOUSE\n\n" +
                "Boots off at the door. Coats on the hooks.\n" +
                "Nobody goes in the back room on their own.\n" +
                "Water and food at 8 and 6. Leave it inside the door.\n" +
                "Don't talk to him. Don't answer him.\n" +
                "Lights off by ten.\n" +
                "Gate shut. Always.\n\n" +
                "Nothing leaves the Fold.",
                "ch01.jack_read_fold_rules",
                Lines("DLG_07_Fold_Rules", "Reads the rules, realises the 'him' is him. Normal volume, slow.",
                    ("Rules", "\"Don't talk to him.\" ...That's me. That's about me.", 0.3f)));

            // 5. Hand-painted board on the hallway's west wall, under the bulb, before the end trigger.
            var sign = Group(root, "Fold Sign (Shut the Gate)", new Vector3(1.965f, 1.85f, 3.55f));
            var board = Box(sign.transform, "Board", Vector3.zero, new Vector3(0.03f, 0.25f, 0.9f), wood);
            Decal(sign.transform, "Painted Face", new Vector3(0.016f, 0f, 0f), -90f, new Vector2(0.86f, 0.215f),
                LitMaterial("M_FoldSign", Color.white, 0.15f, Texture("TheFold_Sign_ShutTheGate")), collider: false);
            Examine(board, "Examine", "ch01.jack_saw_fold_sign",
                Lines("DLG_07_Fold_Sign", "Sees the painted SHUT THE GATE board with the mark again. Flat, uneasy.",
                    ("Sign", "Shut the gate. That mark again.", 0.3f)));
        }

        // ------------------------------------------------------------------ pieces

        private static void Examine(GameObject target, string prompt, string flag, DialogueAsset lines)
        {
            var interactable = target.AddComponent<Interactable>();
            Set(interactable, "prompt", prompt);
            Set(interactable, "setFlagOnUse", flag);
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
            Say(target, note, lines, 1.2f); // let the page come up first
        }

        /// <summary>Plays the lines once, the first time the object is used.</summary>
        private static void Say(GameObject target, Interactable source, DialogueAsset lines, float delay)
        {
            if (lines == null) return;
            var trigger = target.AddComponent<DialogueTrigger>();
            Set(trigger, "dialogue", lines);
            Set(trigger, "delaySeconds", delay);
            Set(trigger, "playOnce", true);
            AddListener(source, "onInteract", trigger.Play);
        }

        private static GameObject Decal(Transform parent, string name, Vector3 position, float yaw, Vector2 size, Material material,
            bool collider = true)
        {
            var quad = Primitive(PrimitiveType.Quad, parent, name, position, new Vector3(size.x, size.y, 1f), material,
                new Vector3(0f, yaw, 0f), collider);
            var renderer = quad.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return quad;
        }

        // ------------------------------------------------------------------ dialogue

        /// <summary>Creates or refreshes a dialogue asset of Jack's lines; links VO_07_Fold_&lt;key&gt;_jack.mp3 when present.</summary>
        private static DialogueAsset Lines(string assetName, string notes, params (string key, string text, float pauseAfter)[] lines)
        {
            if (!AssetDatabase.IsValidFolder(DialogueFolder)) EnsureFolder(DialogueFolder);
            string path = $"{DialogueFolder}/{assetName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
            bool isNew = asset == null;
            if (isNew) asset = ScriptableObject.CreateInstance<DialogueAsset>();

            var jack = D.Character("jack") ??
                       AssetDatabase.LoadAssetAtPath<CharacterProfile>($"{ProjectPaths.Characters}/Character_jack.asset");
            asset.dialogueId = assetName.Replace("DLG_", "").ToLowerInvariant();
            asset.directorNotes = notes;
            asset.lines.Clear();
            foreach (var (key, text, pause) in lines)
            {
                asset.lines.Add(new DialogueLine
                {
                    speaker = jack,
                    text = text,
                    voiceClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{VoiceFolder}/VO_07_Fold_{key}_jack.mp3"),
                    pauseAfter = pause,
                });
            }

            if (isNew) AssetDatabase.CreateAsset(asset, path);
            else EditorUtility.SetDirty(asset);
            return asset;
        }

        // ------------------------------------------------------------------ materials

        private static Texture2D Texture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtFolder}/{name}.png");

        private static Material MarkMaterial()
        {
            var material = LitMaterial("M_FoldMark_Painted", Color.white, 0.25f, Texture("TheFold_Mark_Painted"));
            // Alpha-tested so the bare wall shows through the worn paint.
            if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
            if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", 0.35f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LitMaterial(string name, Color color, float smoothness, Texture2D texture = null)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = material == null;
            if (isNew)
                material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            material.color = color;
            if (texture != null) material.mainTexture = texture;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolder(string path)
        {
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
