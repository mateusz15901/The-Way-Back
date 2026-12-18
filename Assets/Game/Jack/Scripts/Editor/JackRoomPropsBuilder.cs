using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TheWayBack.Audio;
using TheWayBack.EditorTools;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Art pass on 07_JackWakes. Swaps the greybox stand-ins in Jack's room and the hallway for real models:
    /// CC0 Poly Haven models (table, chair, torch, picture frame, rubber boots, water jugs, bleach, bucket, box,
    /// bin bag) and our own Blender-built ones (hanging coats, a sealed water bottle, an old stained mattress with
    /// pillow and blanket, the hall landline). Also gives the boarded window a real frame, glass and the night behind
    /// it, prints labels on the tins, turns the shopping list into a torn notebook page, puts an old photo of an
    /// older couple on their porch in the frame, and swaps the "someone upstairs" sound for muffled footsteps.
    /// <para>
    /// Gameplay is untouched: every interactable keeps its components, name and save id; only what it looks like
    /// (and its collider, fitted to the new model) changes. A placeholder is only hidden once its model is in place,
    /// and each item is dressed on its own, so one missing file never leaves a hole in the room.
    /// </para>
    /// <para>
    /// Files: Poly Haven models in <c>Assets/Game/Shared/Art/ThirdParty/PolyHaven/Props</c>; our models, textures and
    /// sounds in <c>Assets/Game/Jack/Art/Props</c> and <c>Assets/Game/Jack/Audio</c> (Blender sources in the
    /// <c>Source~</c> folder there). Materials are generated into <c>Assets/Game/Jack/Art/Generated</c> (not committed).
    /// </para>
    /// <para>
    /// Runs automatically at the end of every 07_JackWakes rebuild, after the other scene 07 additions (bark props,
    /// Fold hints, hall phone), so it can dress what they built. "Tools > The Way Back > Chapter 1 > Dress Jack's
    /// Room (07)" applies it to the existing scene.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class JackRoomPropsBuilder
    {
        public const string RootName = "Jack Room Dressing";
        private const string PolyHavenRoot = "Assets/Game/Shared/Art/ThirdParty/PolyHaven/Props";
        private const string PropsRoot = "Assets/Game/Jack/Art/Props";
        private const string OwnModels = PropsRoot + "/Models";
        private const string TextureRoot = PropsRoot + "/Textures";
        private const string SoundRoot = "Assets/Game/Jack/Audio/SFX/07_Upstairs";
        private const string MaterialFolder = "Assets/Game/Jack/Art/Generated/Materials";
        private const string WoolSet = "Assets/Game/Shared/Art/ThirdParty/PolyHaven/Surfaces/poly_wool_herringbone/poly_wool_herringbone";
        private const string PlanksSet = "Assets/Game/Shared/Art/ThirdParty/PolyHaven/Surfaces/brown_planks_04/brown_planks_04";

        // Bedroom inner x -1.8..1.8, z -2.1..2.1, floor y 0 (see Chapter01SceneBuilder.BuildJack). Door: east wall, z 1.2.

        private static int _dressed, _skipped;

        static JackRoomPropsBuilder()
        {
            // Registered one tick later so it is appended after every other 07 addition, whatever order their
            // static constructors ran in: it dresses objects those additions create.
            EditorApplication.delayCall += () =>
            {
                Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.JackScene, out var existing);
                Chapter01SceneBuilder.SceneAdditions[D.JackScene] = existing + (System.Action)AddToOpenScene;
            };
        }

        [MenuItem("Tools/The Way Back/Chapter 1/Dress Jack's Room (07)")]
        private static void AddFromMenu()
        {
            string path = Chapter01SceneBuilder.ScenePath(D.JackScene);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
            {
                EditorUtility.DisplayDialog("Dress Jack's Room",
                    "07_JackWakes doesn't exist yet. Run Tools > The Way Back > Set Up Project first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == RootName)
                {
                    EditorUtility.DisplayDialog("Dress Jack's Room",
                        "07_JackWakes is already dressed. Run Rebuild Placeholder Prefabs and Scenes to redo it.", "OK");
                    return;
                }
            AddToOpenScene();
            Chapter01SceneBuilder.AssignSaveIds(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Dresses the open 07_JackWakes scene. Anything it can't do is skipped with a warning naming why.</summary>
        public static void AddToOpenScene()
        {
            _dressed = _skipped = 0;
            if (LfsMissing()) return;
            var scene = SceneManager.GetActiveScene();
            var root = new GameObject(RootName).transform;

            Step("table", () => SwapPrefabLook(scene, "PH_Table", PolyHaven("wooden_table_02"), root, 0f, height: 0.76f));
            Step("chair", () => SwapPrefabLook(scene, "PH_Chair", PolyHaven("painted_wooden_chair_02"), root, 180f, height: 0.92f));
            Step("mattress", () => SwapPrefabLook(scene, "PH_Mattress", Own("OldMattress"), root, 0f, longest: 1.9f, alignNode: "Mattress"));

            Step("water bottle", () => Reskin(Find(scene, "Water_Bottle"), Own("WaterBottle"), height: 0.325f, yaw: 20f));
            Step("torch", () => Reskin(Find(scene, "Pickup_Torch"), PolyHaven("small_plastic_torch"), longest: 0.2f, yaw: 30f, upright: false));
            Step("photo", () => DressPhoto(scene));
            Step("note", () => DressNote(scene));
            Step("tins", () => DressTins(scene));
            Step("coats", () => DressCoats(scene));
            Step("boots", () => DressBoots(scene));
            Step("window", () => DressWindow(scene));
            Step("phone", () => DressPhone(scene));
            Step("upstairs sound", () => DressUpstairs(scene));
            Step("hallway bulb", () => DressHallBulb(scene, root));

            // Clutter. Everything someone keeping a person in this room for a while would leave behind.
            Step("clutter", () =>
            {
                // The rest of the water from the list, in gallon jugs by the mattress.
                Place(PolyHaven("plastic_bottle_gallon"), root, "Water Jug (spare)", new Vector3(-0.1f, 0f, -1.9f), 200f, longest: 0.27f);
                Place(PolyHaven("plastic_bottle_gallon"), root, "Water Jug (spare)", new Vector3(-0.02f, 0f, -1.62f), 160f, longest: 0.27f);
                // "bleach" is on the shopping list; here it is, on the table.
                Place(PolyHaven("bleach_bottle"), root, "Bleach", new Vector3(0.38f, 0.76f, -1.85f), 200f, height: 0.29f);
                // A bucket in the corner. No one says what it's for.
                Place(PolyHaven("wooden_bucket_01"), root, "Bucket", new Vector3(1.52f, 0f, -1.78f), 30f, height: 0.33f);
                // North wall, beside the dresser: a box of stuff and a pile of old local papers.
                Place(PolyHaven("cardboard_box_01"), root, "Cardboard Box", new Vector3(0.2f, 0f, 1.76f), 8f, height: 0.34f);
                Newspapers(root, new Vector3(0.68f, 0f, 1.78f), -14f);
                // A full bin bag by the window wall.
                Place(PolyHaven("trashbag"), root, "Bin Bag", new Vector3(-1.48f, 0f, 0.9f), 70f, height: 0.5f);
                return true;
            });

            string summary = $"[JackRoomProps] 07_JackWakes dressed: {_dressed} item(s) done, {_skipped} skipped.";
            if (_skipped > 0) Debug.LogWarning(summary + " The messages above say why; skipped items keep their greybox look.");
            else Debug.Log(summary);
        }

        private static void Step(string what, System.Func<bool> action)
        {
            try
            {
                if (action()) _dressed++;
                else { _skipped++; Debug.LogWarning($"[JackRoomProps] Skipped the {what}."); }
            }
            catch (System.Exception e)
            {
                _skipped++;
                Debug.LogError($"[JackRoomProps] The {what} failed: {e.Message}\n{e.StackTrace}");
            }
        }

        /// <summary>
        /// Model and texture files arrive through Git LFS. Without it they are small text pointers that Unity can't
        /// import, which leaves white materials and missing models. Says so loudly instead.
        /// </summary>
        private static bool LfsMissing()
        {
            foreach (var path in new[] { PolyHaven("wooden_table_02"), Own("OldMattress"), TextureRoot + "/Photo_Porch.jpg" })
            {
                if (!File.Exists(path)) continue;
                var head = new byte[24];
                using (var f = File.OpenRead(path)) f.Read(head, 0, head.Length);
                if (System.Text.Encoding.ASCII.GetString(head).StartsWith("version https://git-lfs"))
                {
                    Debug.LogError("[JackRoomProps] Model and texture files are Git LFS pointers, not the real files " +
                                   $"({path}). Run 'git lfs install' then 'git lfs pull' (or pull again in GitHub Desktop), " +
                                   "then Rebuild again. Jack's room was left as greybox.");
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ individual items

        private static bool SwapPrefabLook(Scene scene, string prefix, string model, Transform root, float extraYaw,
            float height = 0f, float longest = 0f, string alignNode = null)
        {
            var target = FindByPrefix(scene, prefix);
            if (target == null) return false;
            var at = Bottom(target);
            var placed = Place(model, root, target.name.Replace("PH_", ""), at, target.transform.eulerAngles.y + extraYaw, height, longest, alignNode: alignNode);
            if (placed == null) return false;
            Hide(target);          // only now: the greybox stays visible if the model couldn't be loaded
            return true;
        }

        private static bool DressPhoto(Scene scene)
        {
            var photo = Find(scene, "Photo_Frame");
            if (photo == null) return false;
            if (!Reskin(photo, PolyHaven("standing_picture_frame_01"), longest: 0.25f, yaw: 0f)) return false;

            // Turn the frame so the picture faces into the room (towards the mattress), whatever the model's axes.
            var frame = photo.transform.GetChild(photo.transform.childCount - 1).gameObject;
            var facing = new Vector3(-0.15f, 0f, -1f).normalized;
            var normal = SubmeshNormal(frame, "photo");
            if (normal.sqrMagnitude > 0.01f)
            {
                normal.y = 0f;
                float turn = Vector3.SignedAngle(normal.normalized, facing, Vector3.up);
                frame.transform.RotateAround(WorldBounds(frame).center, Vector3.up, turn);
                FitCollider(photo, frame);
            }
            return true;
        }

        private static bool DressNote(Scene scene)
        {
            var note = Find(scene, "Note_ShoppingList");
            var tex = LoadTexture(TextureRoot + "/Note_Page");
            if (note == null || tex == null) return false;
            note.GetComponent<Renderer>().sharedMaterial = Lit("M_Jack_NotePage", tex, Color.white, 0.15f, alphaClip: true);
            return true;
        }

        private static bool DressTins(Scene scene)
        {
            var tins = Find(scene, "Tins");
            if (tins == null) return false;
            // On the floor beside the mattress, not half sunk into it.
            tins.transform.position = new Vector3(-0.36f, 0f, -1.5f);
            var soup = Lit("M_Jack_TinSoup", LoadTexture(TextureRoot + "/Tin_Soup"), Color.white, 0.45f);
            var beans = Lit("M_Jack_TinBeans", LoadTexture(TextureRoot + "/Tin_Beans"), Color.white, 0.45f);
            var steel = Lit("M_Jack_TinSteel", null, new Color(0.62f, 0.62f, 0.6f), 0.7f, metallic: 1f);
            var cans = new List<Transform>();
            foreach (Transform child in tins.transform)
                if (child.name == "Tin") cans.Add(child);
            int i = 0;
            foreach (var tin in cans)
            {
                tin.GetComponent<Renderer>().sharedMaterial = i++ % 2 == 0 ? soup : beans;
                tin.localRotation = Quaternion.Euler(0f, 37f * i, 0f);
                // Pressed steel lids so the label isn't stretched over the top.
                var s = tin.localScale;
                foreach (float y in new[] { 1f, -1f })
                {
                    var lid = GreyboxKit.Primitive(PrimitiveType.Cylinder, tins.transform, "Lid",
                        tin.localPosition + new Vector3(0f, y * s.y, 0f), new Vector3(s.x * 1.03f, 0.002f, s.z * 1.03f), steel, collider: false);
                    lid.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            return i > 0;
        }

        /// <summary>The three Fold coats: a modelled coat on each hook instead of the two boxes.</summary>
        private static bool DressCoats(Scene scene)
        {
            var coats = Find(scene, "Fold Coats and Boots");
            if (coats == null) return false;
            int done = 0;
            var jackets = new List<Transform>();
            foreach (Transform child in coats.transform)
                if (child.name == "Jacket") jackets.Add(child);
            foreach (var jacket in jackets)
            {
                // Hangs from the hook rail (1.78 m) down past the bench; front faces into the hallway (-X).
                var hook = new Vector3(jacket.position.x + 0.02f, jacket.position.y + 1.8f, jacket.position.z);
                var coat = Place(Own("HangingCoat"), jacket, "Coat", hook - new Vector3(0f, 1.08f, 0f),
                    coats.transform.eulerAngles.y - 90f, height: 1.08f);
                if (coat == null) continue;
                foreach (var part in new[] { "Body", "Collar" })
                {
                    var t = jacket.Find(part);
                    if (t != null) t.GetComponent<Renderer>().enabled = false;
                }
                done++;
            }
            return done > 0;
        }

        /// <summary>The same pair of muddy wellies under every coat.</summary>
        private static bool DressBoots(Scene scene)
        {
            var coats = Find(scene, "Fold Coats and Boots");
            if (coats == null) return false;
            int done = 0;
            var jackets = new List<Transform>();
            foreach (Transform child in coats.transform)
                if (child.name == "Jacket") jackets.Add(child);
            foreach (var jacket in jackets)
            {
                var boots = new List<GameObject>();
                foreach (Transform part in jacket)
                    if (part.name == "Boot") boots.Add(part.gameObject);
                if (boots.Count == 0) continue;
                var at = Bottom(boots[0]);
                at.z = jacket.position.z;
                var pair = Place(PolyHaven("rubber_boots"), jacket, "Rubber Boots", at, coats.transform.eulerAngles.y + 90f,
                    height: 0.36f, keepNodes: "dirt");
                if (pair == null) continue;
                foreach (var b in boots) b.GetComponent<Renderer>().enabled = false;
                done++;
            }
            return done > 0;
        }

        /// <summary>
        /// The boards were just planks on a wall. Now there is a window behind them: frame, sill, glass on the room
        /// side (the boards are screwed on from the outside, as Jack says) and the night showing through the gaps.
        /// </summary>
        private static bool DressWindow(Scene scene)
        {
            var window = Find(scene, "BoardedWindow");
            if (window == null) return false;
            var frameMat = Lit("M_Jack_WindowFrame", LoadTexture(PlanksSet + "_BaseColor"), new Color(0.85f, 0.82f, 0.75f), 0.35f, tiling: 0.4f);
            var night = Lit("M_Jack_NightOutside", null, new Color(0.01f, 0.012f, 0.02f), 0.1f);
            night.EnableKeyword("_EMISSION");
            night.SetColor("_EmissionColor", new Color(0.02f, 0.03f, 0.06f));
            night.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            // The window group sits on the west wall (inner face at local x = -0.02); local +X points into the room.
            var g = GreyboxKit.Group(window.transform, "Window", Vector3.zero).transform;
            GreyboxKit.Box(g, "Night Behind Boards", new Vector3(-0.017f, 1.43f, 0f), new Vector3(0.002f, 1.0f, 1.12f), night, collider: false);
            GreyboxKit.Box(g, "Frame Top", new Vector3(0f, 1.98f, 0f), new Vector3(0.07f, 0.08f, 1.32f), frameMat, collider: false);
            GreyboxKit.Box(g, "Frame Bottom", new Vector3(0f, 0.9f, 0f), new Vector3(0.07f, 0.06f, 1.32f), frameMat, collider: false);
            GreyboxKit.Box(g, "Frame Left", new Vector3(0f, 1.44f, -0.62f), new Vector3(0.07f, 1.14f, 0.08f), frameMat, collider: false);
            GreyboxKit.Box(g, "Frame Right", new Vector3(0f, 1.44f, 0.62f), new Vector3(0.07f, 1.14f, 0.08f), frameMat, collider: false);
            GreyboxKit.Box(g, "Sill", new Vector3(0.06f, 0.86f, 0f), new Vector3(0.14f, 0.035f, 1.4f), frameMat, collider: false);
            GreyboxKit.Box(g, "Glazing Bar", new Vector3(0.03f, 1.44f, 0f), new Vector3(0.025f, 1.02f, 0.035f), frameMat, collider: false);
            var glass = GreyboxKit.Box(g, "Glass", new Vector3(0.028f, 1.44f, 0f), new Vector3(0.004f, 1.02f, 1.16f), Glass(), collider: false);
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        /// <summary>The hall landline: a modelled base, keypad and coiled cord; the handset is a model too.</summary>
        private static bool DressPhone(Scene scene)
        {
            var phone = Find(scene, "Landline");
            if (phone == null) return false;
            var baseObj = phone.transform.Find("Base");
            var keypad = phone.transform.Find("Keypad");
            var handset = phone.transform.Find("Handset (on cradle)");
            if (baseObj == null || handset == null) return false;
            var handsetAt = Bottom(handset.gameObject);
            if (!Reskin(baseObj.gameObject, Own("Phone_Base"), longest: 0.25f, yaw: 0f)) return false;
            if (keypad != null) keypad.GetComponent<Renderer>().enabled = false;
            // The handset lies across the cradle forks; PhoneCall hides this object while it's off the hook.
            handsetAt.y = phone.transform.position.y + 0.07f;
            Reskin(handset.gameObject, Own("Phone_Handset"), longest: 0.21f, yaw: 0f, at: handsetAt);
            return true;
        }

        /// <summary>
        /// "Someone is upstairs" was a creak plus a thud every 14-32 s, which sounded like a door opening and closing.
        /// Now it's slow, muffled footsteps through the ceiling, less often.
        /// </summary>
        private static bool DressUpstairs(Scene scene)
        {
            var upstairs = Find(scene, "Upstairs Presence");
            var emitter = upstairs != null ? upstairs.GetComponent<RandomSoundEmitter>() : null;
            if (emitter == null) return false;
            var clips = new List<Object>();
            foreach (var n in new[] { "01", "02", "03" })
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundRoot}/sfx_upstairs_steps_{n}.wav");
                if (c != null) clips.Add(c);
            }
            if (clips.Count == 0) return false;
            var so = new SerializedObject(emitter);
            var list = so.FindProperty("clips");
            list.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.FindProperty("intervalSeconds").vector2Value = new Vector2(40f, 90f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>
        /// The hallway light had no source: a bare bulb on a flex from a ceiling rose, glowing, where the light is.
        /// </summary>
        private static bool DressHallBulb(Scene scene, Transform root)
        {
            var bulbLight = Find(scene, "Hallway Bulb");
            if (bulbLight == null) return false;
            var p = bulbLight.transform.position;
            const float ceiling = 2.5f;
            var fixture = GreyboxKit.Group(root, "Hallway Bulb Fixture", Vector3.zero).transform;
            var white = Lit("M_Jack_Bakelite", null, new Color(0.7f, 0.67f, 0.6f), 0.4f);
            var flex = Lit("M_Jack_Flex", null, new Color(0.15f, 0.14f, 0.13f), 0.3f);
            var glow = Lit("M_Jack_BulbGlow", null, new Color(1f, 0.85f, 0.6f), 0.8f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.4f) * 3.5f);
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            float holderTop = p.y + 0.09f;
            Off(GreyboxKit.Primitive(PrimitiveType.Cylinder, fixture, "Ceiling Rose", new Vector3(p.x, ceiling - 0.012f, p.z), new Vector3(0.09f, 0.012f, 0.09f), white, collider: false));
            Off(GreyboxKit.Primitive(PrimitiveType.Cylinder, fixture, "Flex", new Vector3(p.x, (ceiling + holderTop) / 2f, p.z), new Vector3(0.008f, (ceiling - holderTop) / 2f, 0.008f), flex, collider: false));
            Off(GreyboxKit.Primitive(PrimitiveType.Cylinder, fixture, "Holder", new Vector3(p.x, p.y + 0.06f, p.z), new Vector3(0.032f, 0.03f, 0.032f), white, collider: false));
            Off(GreyboxKit.Primitive(PrimitiveType.Sphere, fixture, "Bulb", new Vector3(p.x, p.y, p.z), new Vector3(0.06f, 0.075f, 0.06f), glow, collider: false));
            return true;
        }

        private static void Off(GameObject go) => go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        private static void Newspapers(Transform parent, Vector3 position, float yaw)
        {
            var paper = Lit("M_Jack_Newspaper", LoadTexture(TextureRoot + "/Newspaper"), Color.white, 0.1f);
            var pile = GreyboxKit.Group(parent, "Old Newspapers", position, yaw).transform;
            for (int i = 0; i < 6; i++)
                GreyboxKit.Box(pile, "Paper", new Vector3((i % 3 - 1) * 0.012f, 0.006f + i * 0.011f, (i % 2) * 0.01f),
                    new Vector3(0.3f, 0.01f, 0.4f), paper, new Vector3(0f, (i * 37 % 11) - 5f, 0f), collider: i == 5);
        }

        // ------------------------------------------------------------------ placing models

        private static string PolyHaven(string model) => $"{PolyHavenRoot}/{model}/{model}.fbx";
        private static string Own(string model) => $"{OwnModels}/{model}.fbx";

        /// <summary>
        /// Swaps a greybox primitive's look for a model: the object keeps its components (interactable, pickup, save id)
        /// and gets the model as a child, a unit scale and a box collider around the model.
        /// </summary>
        private static bool Reskin(GameObject target, string model, float height = 0f, float longest = 0f, float yaw = 0f,
            bool upright = true, Vector3? at = null)
        {
            if (target == null) return false;
            var bottom = at ?? Bottom(target);
            float worldYaw = target.transform.eulerAngles.y + yaw;
            var instance = Place(model, null, Path.GetFileNameWithoutExtension(model), bottom, worldYaw, height, longest);
            if (instance == null) return false;

            Object.DestroyImmediate(target.GetComponent<Collider>());
            Object.DestroyImmediate(target.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(target.GetComponent<MeshFilter>());
            // Unit scale and upright, so the model child isn't skewed by the primitive's old non-uniform scale.
            var keep = new List<Transform>();
            foreach (Transform child in target.transform) keep.Add(child);
            foreach (var c in keep) c.SetParent(null, true);
            target.transform.localScale = Vector3.one;
            target.transform.rotation = upright ? Quaternion.Euler(0f, target.transform.eulerAngles.y, 0f) : Quaternion.identity;
            foreach (var c in keep) c.SetParent(target.transform, true);
            instance.transform.SetParent(target.transform, true);
            FitCollider(target, instance);
            return true;
        }

        /// <summary>
        /// Instantiates a model with its bottom centre at <paramref name="bottomCentre"/> (world), turned by
        /// <paramref name="yaw"/> and scaled uniformly to a real-world size: its height, or its longest side.
        /// <paramref name="keepNodes"/> hides every mesh whose name doesn't contain it (models with variants).
        /// </summary>
        private static GameObject Place(string modelPath, Transform parent, string name, Vector3 bottomCentre, float yaw,
            float height = 0f, float longest = 0f, string keepNodes = null, string alignNode = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (asset == null)
            {
                Debug.LogWarning($"[JackRoomProps] Can't load model {modelPath}" +
                                 (File.Exists(modelPath) ? " (the file is there but Unity didn't import it; look for an import error in the Console)." : " (file missing)."));
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation;
            go.transform.localScale = asset.transform.localScale;

            string model = Path.GetFileNameWithoutExtension(modelPath);
            int visible = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (keepNodes != null && !r.name.ToLowerInvariant().Contains(keepNodes)) { r.enabled = false; continue; }
                r.sharedMaterials = MaterialsFor(model, r.sharedMaterials);
                visible++;
            }
            if (visible == 0)
            {
                Debug.LogWarning($"[JackRoomProps] {modelPath} has no visible meshes.");
                Object.DestroyImmediate(go);
                return null;
            }

            // Size and position from one part only when asked (the mattress, not the blanket hanging off it).
            var b = WorldBounds(go, alignNode);
            float size = height > 0f ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            float target = height > 0f ? height : longest;
            if (size > 0.0001f && target > 0f) go.transform.localScale *= target / size;
            b = WorldBounds(go, alignNode);
            go.transform.position += bottomCentre - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        // ------------------------------------------------------------------ materials

        /// <summary>Our URP materials for a model's slots, matched by the FBX material names.</summary>
        private static Material[] MaterialsFor(string model, Material[] slots)
        {
            var result = new Material[slots.Length];
            for (int i = 0; i < slots.Length; i++)
                result[i] = MaterialFor(model, slots[i] != null ? slots[i].name.ToLowerInvariant() : "");
            return result;
        }

        private static Material MaterialFor(string model, string slot)
        {
            if (slot.Contains("artwork")) return Lit("M_Jack_Photo", LoadTexture(TextureRoot + "/Photo_Porch"), Color.white, 0.35f);
            if (slot.Contains("glass")) return Glass();
            if (slot.StartsWith("coat_wool"))
                return Lit("M_Jack_CoatWool", LoadTexture(WoolSet + "_BaseColor"), new Color(0.36f, 0.38f, 0.28f), 0.15f,
                    normal: LoadTexture(WoolSet + "_Normal"), tiling: 2.5f);
            if (slot.StartsWith("blanket"))
                return Lit("M_Jack_Blanket", LoadTexture(WoolSet + "_BaseColor"), new Color(0.55f, 0.5f, 0.44f), 0.1f,
                    normal: LoadTexture(WoolSet + "_Normal"), tiling: 2f);
            if (slot.StartsWith("mattress"))
                return Lit("M_Jack_OldMattress", LoadTexture(TextureRoot + "/OldMattress_BaseColor"), new Color(0.75f, 0.72f, 0.64f), 0.12f);
            if (slot.StartsWith("bottle_plastic")) return Transparent("M_Jack_BottlePlastic", new Color(0.78f, 0.88f, 0.95f, 0.32f));
            if (slot.StartsWith("bottle_label")) return Lit("M_Jack_BottleLabel", LoadTexture(TextureRoot + "/WaterBottle_Label"), Color.white, 0.4f);
            if (slot.StartsWith("bottle_cap")) return Lit("M_Jack_BottleCap", null, new Color(0.12f, 0.3f, 0.62f), 0.5f);
            if (slot.StartsWith("phone_plastic")) return Lit("M_Jack_PhonePlastic", null, new Color(0.64f, 0.58f, 0.47f), 0.55f);
            if (slot.StartsWith("phone_keys")) return Lit("M_Jack_PhoneKeys", null, new Color(0.55f, 0.53f, 0.48f), 0.3f);
            if (slot.StartsWith("phone_cord")) return Lit("M_Jack_PhoneCord", null, new Color(0.6f, 0.55f, 0.45f), 0.5f);
            if (model == "rubber_boots") return PolyHavenMaterial(model, "rubber_boots_dirty", new Color(0.12f, 0.16f, 0.1f));
            return PolyHavenMaterial(model, model, new Color(0.5f, 0.5f, 0.5f));
        }

        /// <summary>A Poly Haven model's own texture set. If a texture didn't import, falls back to a plain colour, never white.</summary>
        private static Material PolyHavenMaterial(string model, string set, Color fallback)
        {
            string prefix = $"{PolyHavenRoot}/{model}/{set}";
            var color = LoadTexture(prefix + "_BaseColor");
            if (color == null) Debug.LogWarning($"[JackRoomProps] No colour texture for {set} ({prefix}_BaseColor.jpg/png).");
            bool clip = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_BaseColor.png") != null;
            return Lit("M_PH_" + set, color, color != null ? Color.white : fallback, 0.5f, normal: LoadTexture(prefix + "_Normal"),
                mask: LoadTexture(prefix + "_MaskMS"), alphaClip: clip);
        }

        private static Material Lit(string name, Texture2D baseMap, Color color, float smoothness, Texture2D normal = null,
            Texture2D mask = null, bool alphaClip = false, float metallic = 0f, float tiling = 1f)
        {
            var material = LoadOrCreate(name);
            material.color = color;
            material.SetTexture("_BaseMap", baseMap);
            material.mainTexture = baseMap;
            material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            SetMap(material, "_BumpMap", normal, "_NORMALMAP");
            SetMap(material, "_MetallicGlossMap", mask, "_METALLICSPECGLOSSMAP");
            SetMap(material, "_OcclusionMap", mask, "_OCCLUSIONMAP");
            if (mask != null) material.SetFloat("_Smoothness", 1f); // the mask's alpha carries the smoothness
            material.SetFloat("_AlphaClip", alphaClip ? 1f : 0f);
            material.SetFloat("_Cutoff", 0.4f);
            if (alphaClip) material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = alphaClip ? (int)RenderQueue.AlphaTest : -1;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Glass() => Transparent("M_Jack_Glass", new Color(0.85f, 0.9f, 0.92f, 0.12f));

        private static Material Transparent(string name, Color color)
        {
            var material = LoadOrCreate(name);
            material.color = color;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_Smoothness", 0.92f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetMap(Material material, string property, Texture2D texture, string keyword)
        {
            if (!material.HasProperty(property)) return;
            material.SetTexture(property, texture);
            if (texture != null) material.EnableKeyword(keyword); else material.DisableKeyword(keyword);
        }

        private static Material LoadOrCreate(string name)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            ProjectPaths.EnsureFolder(MaterialFolder);
            material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Texture2D LoadTexture(string pathWithoutExtension)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(pathWithoutExtension + ext);
                if (t != null) return t;
            }
            return null;
        }

        // ------------------------------------------------------------------ helpers

        private static void Hide(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        /// <summary>Bottom centre of an object's visible bounds.</summary>
        private static Vector3 Bottom(GameObject go)
        {
            var b = WorldBounds(go);
            return new Vector3(b.center.x, b.min.y, b.center.z);
        }

        private static Bounds WorldBounds(GameObject go, string onlyNode = null)
        {
            bool any = false;
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (onlyNode != null && !r.name.Contains(onlyNode)) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        private static void FitCollider(GameObject target, GameObject model)
        {
            var b = WorldBounds(model);
            var box = target.GetComponent<BoxCollider>();
            if (box == null) box = target.AddComponent<BoxCollider>();
            box.center = target.transform.InverseTransformPoint(b.center);
            var size = target.transform.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) + Vector3.one * 0.02f;
        }

        /// <summary>Average world-space normal of the submesh whose material name contains <paramref name="slot"/>.</summary>
        private static Vector3 SubmeshNormal(GameObject model, string slot)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                {
                    if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains(slot)) continue;
                    var normals = mesh.normals;
                    var sum = Vector3.zero;
                    foreach (int index in mesh.GetTriangles(i)) sum += normals[index];
                    return r.transform.TransformDirection(sum).normalized;
                }
            }
            return Vector3.zero;
        }

        private static GameObject Find(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            Debug.LogWarning($"[JackRoomProps] '{name}' not found in {scene.name}.");
            return null;
        }

        private static GameObject FindByPrefix(Scene scene, string prefix)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith(prefix) && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) return t.gameObject;
            Debug.LogWarning($"[JackRoomProps] No {prefix} instance in {scene.name}.");
            return null;
        }
    }
}
