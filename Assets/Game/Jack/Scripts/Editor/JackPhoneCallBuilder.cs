using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using TheWayBack.Audio;
using TheWayBack.Core.Save;
using TheWayBack.EditorTools;
using TheWayBack.Narrative;
using TheWayOut.Jack.Phone;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Adds the hall phone to 07_JackWakes: a landline on a small table in the hallway. Jack can use it to ring his
    /// mum. Nobody answers (she is asleep on the sofa in 02_NewsCrash, where the same two calls buzz on the coffee
    /// table as "Unknown number"). The second call is cut short by a sound upstairs.
    /// <para>
    /// Runs automatically whenever 07_JackWakes is rebuilt (registered as a <c>Chapter01SceneBuilder.SceneAdditions</c>
    /// entry). "Tools > The Way Back > Chapter 1 > Add Hall Phone to 07 Jack Wakes" adds it to the existing scene
    /// without rebuilding anything else (it replaces an older copy of the phone if there is one).
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class JackPhoneCallBuilder
    {
        public const string RootName = "Hall Phone";
        private const string DialogueFolder = "Assets/Game/Jack/Data/Dialogue";

        /// <summary>Mum's mobile. 07700 900xxx is Ofcom's range reserved for drama, so it can never be a real number.</summary>
        private const string MumsNumber = "07700 900 416";

        // Hallway runs north-south (x 1.95..3.55); the table stands against the east wall, south of the side door.
        private static readonly Vector3 TablePosition = new Vector3(3.33f, 0f, 2.25f);

        static JackPhoneCallBuilder()
        {
            Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.JackScene, out var existing);
            Chapter01SceneBuilder.SceneAdditions[D.JackScene] = existing + (System.Action)AddToOpenScene;
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Add Hall Phone to 07 Jack Wakes")]
        private static void AddFromMenu()
        {
            string path = Chapter01SceneBuilder.ScenePath(D.JackScene);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                EditorUtility.DisplayDialog("Add Hall Phone",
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
            Debug.Log("[JackPhoneCallBuilder] Hall phone added to 07_JackWakes.");
        }

        /// <summary>Builds the phone into the open scene (07_JackWakes).</summary>
        public static void AddToOpenScene()
        {
            var root = new GameObject(RootName).transform;

            // Small hall table.
            var table = Group(root, "Hall Table", TablePosition).transform;
            var wood = PlaceholderArtGenerator.Load("M_WoodDark");
            Box(table, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(0.38f, 0.03f, 0.75f), wood);
            foreach (var x in new[] { -0.16f, 0.16f })
            foreach (var z in new[] { -0.34f, 0.34f })
                Box(table, "Leg", new Vector3(x, 0.375f, z), new Vector3(0.035f, 0.75f, 0.035f), wood, collider: false);

            // The phone: an old corded landline, facing into the hallway (-X).
            var plastic = PlaceholderArtGenerator.Load("M_Plastic");
            var phone = Group(table, "Landline", new Vector3(0f, 0.775f, -0.1f), -90f);
            var body = Box(phone.transform, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.2f, 0.06f, 0.22f), plastic);
            Box(phone.transform, "Keypad", new Vector3(0f, 0.062f, -0.045f), new Vector3(0.11f, 0.004f, 0.08f), wood, new Vector3(-12f, 0f, 0f), false);
            var handset = Box(phone.transform, "Handset (on cradle)", new Vector3(0f, 0.075f, 0.05f), new Vector3(0.22f, 0.035f, 0.055f), plastic, collider: false);

            var source = body.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // in Jack's ear
            var lineAudio = body.AddComponent<PhoneLineAudio>();

            var call = body.AddComponent<PhoneCall>();
            Set(call, "line", lineAudio);
            Set(call, "handsetOnCradle", handset);
            Set(call, "setFlagWhenDone", "ch01.jack_call_cut_short");

            // First call: he recalls the number, it rings out (about as long as it buzzes in 02_NewsCrash).
            call.Attempts.Clear();
            call.Attempts.Add(new PhoneCall.Attempt
            {
                whileDialling = Dialogue("DLG_07_PhoneDial1"),
                number = MumsNumber,
                keySpacing = 0.26f,
                connectDelay = 1.4f,
                ringSeconds = 8f,
                whileRinging = Dialogue("DLG_07_PhoneRing1"),
                whileRingingDelay = 1f,
                hangUpDelay = 0.3f,
            });
            // Second call: he's sure of the number now and dials fast. A sound upstairs, and he puts it down.
            var second = new PhoneCall.Attempt
            {
                whileDialling = Dialogue("DLG_07_PhoneDial2"),
                number = MumsNumber,
                keySpacing = 0.12f,
                connectDelay = 1.2f,
                ringSeconds = 3.2f,
                whileRinging = Dialogue("DLG_07_PhoneRing2"),
                whileRingingDelay = 0.8f,
                hangUpDelay = 0.35f,
            };
            call.Attempts.Add(second);

            var upstairs = GameObject.Find("Upstairs Presence");
            var emitter = upstairs != null ? upstairs.GetComponent<RandomSoundEmitter>() : null;
            if (emitter != null)
                UnityEventTools.AddPersistentListener(second.onRingEnd, new UnityAction(emitter.PlayOne));
            else
                Debug.LogWarning("[JackPhoneCallBuilder] No 'Upstairs Presence' sound emitter in the scene; the second call ends without a sound upstairs.");
            EditorUtility.SetDirty(call);

            var interactable = body.AddComponent<LandlinePhone>();
            Set(interactable, "call", call);
            Set(interactable, "prompt", "Use phone");
            Set(interactable, "singleUse", true);
            Set(interactable, "setFlagOnUse", "ch01.jack_called_mum");
            body.AddComponent<SaveableEntity>();
        }

        private static DialogueAsset Dialogue(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>($"{DialogueFolder}/{name}.asset");
            if (asset == null) Debug.LogWarning($"[JackPhoneCallBuilder] Missing {DialogueFolder}/{name}.asset; that part of the call will be silent.");
            return asset;
        }
    }
}
