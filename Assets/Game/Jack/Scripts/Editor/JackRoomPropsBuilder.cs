using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using TheWayBack.EditorTools;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Art pass on 07_JackWakes: swaps the greybox stand-ins in Jack's room and the hallway for real CC0 models from
    /// Poly Haven (table, chair, torch, water jugs, framed photo, rubber boots) and adds lived-in clutter (bleach,
    /// bucket, cardboard box, bin bag, old newspapers). Tins get printed labels, the shopping list becomes a torn
    /// notebook page, the coats get wool fabric and sleeves, and the photo frame finally shows a photo.
    /// <para>
    /// Gameplay is untouched: every interactable keeps its components, name and save id; only what it looks like
    /// (and its collider, fitted to the new model) changes. Models live in
    /// <c>Assets/Game/Shared/Art/ThirdParty/PolyHaven/Props</c>; our own textures in <c>Assets/Game/Jack/Art/Props</c>.
    /// Materials are generated into <c>Assets/Game/Jack/Art/Generated</c> (not committed).
    /// </para>
    /// <para>
    /// Runs automatically at the end of every 07_JackWakes rebuild, after the other scene 07 additions (bark props,
    /// Fold hints), so it can dress what they built. "Tools > The Way Back > Chapter 1 > Dress Jack's Room (07)"
    /// applies it to the existing scene.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class JackRoomPropsBuilder
    {
        public const string RootName = "Jack Room Dressing";
        private const string ModelRoot = "Assets/Game/Shared/Art/ThirdParty/PolyHaven/Props";
        private const string TextureRoot = "Assets/Game/Jack/Art/Props/Textures";
        private const string MaterialFolder = "Assets/Game/Jack/Art/Generated/Materials";
        private const string WoolSet = "Assets/Game/Shared/Art/ThirdParty/PolyHaven/Surfaces/poly_wool_herringbone/poly_wool_herringbone";

        // Bedroom inner x -1.8..1.8, z -2.1..2.1, floor y 0 (see Chapter01SceneBuilder.BuildJack). Door: east wall, z 1.2.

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

        /// <summary>Dresses the open 07_JackWakes scene. Anything it can't find is skipped with a warning.</summary>
        public static void AddToOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            var root = new GameObject(RootName).transform;
            int missing = 0;

            // --- Furniture: the greybox table and chair stay for their colliders, the models replace their look.
            var table = FindByPrefix(scene, "PH_Table");
            if (table != null)
            {
                var at = Bottom(table, 0f);
                Hide(table);
                Place("wooden_table_02", root, "Table", at, table.transform.eulerAngles.y, height: 0.76f);
            }
            else missing++;

            var chair = FindByPrefix(scene, "PH_Chair");
            if (chair != null)
            {
                var at = Bottom(chair, 0f);
                Hide(chair);
                Place("painted_wooden_chair_02", root, "Chair", at, chair.transform.eulerAngles.y + 180f, height: 0.92f);
            }
            else missing++;

            // --- Interactables: keep the object (components, save id), swap what it looks like.
            missing += Reskin(scene, "Water_Bottle", "plastic_bottle_gallon", longest: 0.27f, yaw: 25f) ? 0 : 1;
            missing += Reskin(scene, "Pickup_Torch", "small_plastic_torch", longest: 0.2f, yaw: 30f, standUpright: false) ? 0 : 1;
            missing += DressPhoto(scene) ? 0 : 1;
            missing += DressNote(scene) ? 0 : 1;
            missing += DressTins(scene) ? 0 : 1;
            missing += DressCoatsAndBoots(scene) ? 0 : 1;

            // --- Clutter. Everything a person keeping someone in this room for a while would leave behind.
            // The rest of the six-pack of water from the list, by the mattress.
            Place("plastic_bottle_gallon", root, "Water Jug (spare)", new Vector3(-0.1f, 0f, -1.9f), 200f, longest: 0.27f);
            Place("plastic_bottle_gallon", root, "Water Jug (spare)", new Vector3(-0.02f, 0f, -1.62f), 160f, longest: 0.27f);
            // "bleach" is on the shopping list; here it is, on the table.
            Place("bleach_bottle", root, "Bleach", new Vector3(0.38f, 0.76f, -1.85f), 200f, height: 0.29f);
            // A bucket in the corner. No one says what it's for.
            Place("wooden_bucket_01", root, "Bucket", new Vector3(1.52f, 0f, -1.78f), 30f, height: 0.33f);
            // North wall, beside the dresser: a box of stuff and a pile of old local papers.
            Place("cardboard_box_01", root, "Cardboard Box", new Vector3(0.2f, 0f, 1.76f), 8f, height: 0.34f);
            Newspapers(root, new Vector3(0.68f, 0f, 1.78f), -14f);
            // A full bin bag by the window wall.
            Place("trashbag", root, "Bin Bag", new Vector3(-1.48f, 0f, 0.9f), 70f, height: 0.5f);

            if (missing > 0)
                Debug.LogWarning($"[JackRoomProps] {missing} item(s) in 07_JackWakes weren't found and were left as greybox.");
            else
                Debug.Log("[JackRoomProps] Jack's room dressed with CC0 models (Poly Haven).");
        }

        // ------------------------------------------------------------------ individual items

        private static bool DressPhoto(Scene scene)
        {
            var photo = Find(scene, "Photo_Frame");
            if (photo == null) return false;
            var model = Reskin(photo, "standing_picture_frame_01", longest: 0.25f, yaw: 0f);
            if (model == null) return false;

            // Turn the frame so the picture faces into the room (towards the mattress), whatever the model's axes.
            var facing = new Vector3(-0.15f, 0f, -1f).normalized;
            var normal = SubmeshNormal(model, "artwork");
            if (normal.sqrMagnitude > 0.01f)
            {
                normal.y = 0f;
                float turn = Vector3.SignedAngle(normal.normalized, facing, Vector3.up);
                var bottom = WorldBounds(model).center;
                model.transform.RotateAround(bottom, Vector3.up, turn);
                FitCollider(photo, model);
            }
            return true;
        }

        private static bool DressNote(Scene scene)
        {
            var note = Find(scene, "Note_ShoppingList");
            if (note == null) return false;
            var tex = LoadTexture(TextureRoot + "/Note_Page");
            if (tex == null) return false;
            var material = Lit("M_Jack_NotePage", tex, Color.white, 0.15f, alphaClip: true);
            note.GetComponent<Renderer>().sharedMaterial = material;
            return true;
        }

        private static bool DressTins(Scene scene)
        {
            var tins = Find(scene, "Tins");
            if (tins == null) return false;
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

        private static bool DressCoatsAndBoots(Scene scene)
        {
            var coats = Find(scene, "Fold Coats and Boots");
            if (coats == null) return false;
            var wool = Lit("M_Jack_CoatWool", LoadTexture(WoolSet + "_BaseColor"), new Color(0.34f, 0.37f, 0.27f), 0.2f,
                normal: LoadTexture(WoolSet + "_Normal"), tiling: 3f);

            var jackets = new List<Transform>();
            foreach (Transform child in coats.transform)
                if (child.name == "Jacket") jackets.Add(child);
            foreach (var jacket in jackets)
            {
                var boots = new List<GameObject>();
                foreach (Transform part in jacket)
                {
                    if (part.name == "Boot") boots.Add(part.gameObject);
                    else if (part.name == "Body" || part.name == "Collar") part.GetComponent<Renderer>().sharedMaterial = wool;
                }
                // Sleeves hanging down the front of the coat, and a hood bunched behind the collar.
                foreach (float side in new[] { -1f, 1f })
                    GreyboxKit.Box(jacket, "Sleeve", new Vector3(-0.06f, 1.3f, side * 0.15f), new Vector3(0.09f, 0.66f, 0.1f), wool,
                        new Vector3(side * 4f, 0f, 3f), collider: false);
                GreyboxKit.Box(jacket, "Hood", new Vector3(0.05f, 1.66f, 0f), new Vector3(0.1f, 0.16f, 0.28f), wool,
                    new Vector3(0f, 0f, -12f), collider: false);

                // The same pair of muddy wellies under every coat.
                if (boots.Count == 0) continue;
                var at = Bottom(boots[0], 0f);
                at.z = jacket.position.z;
                foreach (var b in boots) b.GetComponent<Renderer>().enabled = false;
                var pair = Place("rubber_boots", jacket, "Rubber Boots", at, coats.transform.eulerAngles.y + 90f, height: 0.36f,
                    keepNodes: "dirt");
                if (pair == null) foreach (var b in boots) b.GetComponent<Renderer>().enabled = true;
            }
            return jackets.Count > 0;
        }

        private static void Newspapers(Transform parent, Vector3 position, float yaw)
        {
            var paper = Lit("M_Jack_Newspaper", LoadTexture(TextureRoot + "/Newspaper"), Color.white, 0.1f);
            var pile = GreyboxKit.Group(parent, "Old Newspapers", position, yaw).transform;
            for (int i = 0; i < 6; i++)
                GreyboxKit.Box(pile, "Paper", new Vector3((i % 3 - 1) * 0.012f, 0.006f + i * 0.011f, (i % 2) * 0.01f),
                    new Vector3(0.3f, 0.01f, 0.4f), paper, new Vector3(0f, (i * 37 % 11) - 5f, 0f), collider: i == 5);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Swaps a greybox primitive's look for a model: the object keeps its components (interactable, pickup, save id)
        /// and gets the model as a child, a unit scale and a box collider around the model.
        /// </summary>
        private static bool Reskin(Scene scene, string name, string model, float longest, float yaw, bool standUpright = true)
        {
            var go = Find(scene, name);
            return go != null && Reskin(go, model, longest, yaw, standUpright) != null;
        }

        private static GameObject Reskin(GameObject target, string model, float longest, float yaw, bool standUpright = true)
        {
            var bottom = Bottom(target, 0f);
            float worldYaw = target.transform.eulerAngles.y + yaw;
            var instance = Place(model, null, model, bottom, worldYaw, longest: longest);
            if (instance == null) return null;

            Object.DestroyImmediate(target.GetComponent<Collider>());
            Object.DestroyImmediate(target.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(target.GetComponent<MeshFilter>());
            // Unit scale and upright, so the model child isn't skewed by the primitive's old non-uniform scale.
            target.transform.localScale = Vector3.one;
            if (standUpright) target.transform.rotation = Quaternion.Euler(0f, target.transform.eulerAngles.y, 0f);
            else target.transform.rotation = Quaternion.identity;
            instance.transform.SetParent(target.transform, true);
            FitCollider(target, instance);
            return instance;
        }

        /// <summary>
        /// Instantiates a Poly Haven model with its bottom centre at <paramref name="bottomCentre"/> (world), turned by
        /// <paramref name="yaw"/> and scaled uniformly to a real-world size: its height, or its longest side.
        /// <paramref name="keepNodes"/> hides every mesh whose name doesn't contain it (models with variants).
        /// </summary>
        private static GameObject Place(string model, Transform parent, string name, Vector3 bottomCentre, float yaw,
            float height = 0f, float longest = 0f, string keepNodes = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{model}/{model}.fbx");
            if (asset == null)
            {
                Debug.LogWarning($"[JackRoomProps] Model {model} not found (is Git LFS installed and pulled?).");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            go.transform.localScale = Vector3.one;

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (keepNodes != null && !r.name.ToLowerInvariant().Contains(keepNodes)) { r.enabled = false; continue; }
                r.sharedMaterials = MaterialsFor(model, r.sharedMaterials);
            }

            var b = WorldBounds(go);
            if (b.size == Vector3.zero) return go;
            float size = height > 0f ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            float target = height > 0f ? height : longest;
            if (size > 0.0001f && target > 0f) go.transform.localScale *= target / size;
            b = WorldBounds(go);
            go.transform.position += bottomCentre - new Vector3(b.center.x, b.min.y, b.center.z);
            return go;
        }

        /// <summary>Our URP materials for a model's slots, matched by the FBX material names.</summary>
        private static Material[] MaterialsFor(string model, Material[] slots)
        {
            var result = new Material[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                string slot = slots[i] != null ? slots[i].name.ToLowerInvariant() : "";
                if (slot.Contains("glass")) result[i] = Glass();
                else if (slot.Contains("artwork")) result[i] = Lit("M_Jack_PhotoPorch", LoadTexture(TextureRoot + "/Photo_Porch"), Color.white, 0.35f);
                else if (model == "rubber_boots") result[i] = ModelMaterial(model, "rubber_boots_dirty");
                else result[i] = ModelMaterial(model, model);
            }
            return result;
        }

        private static Material ModelMaterial(string model, string set)
        {
            string prefix = $"{ModelRoot}/{model}/{set}";
            var color = LoadTexture(prefix + "_BaseColor");
            bool clip = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_BaseColor.png") != null;
            return Lit("M_PH_" + set, color, Color.white, 0.5f, normal: LoadTexture(prefix + "_Normal"),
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

        private static Material Glass()
        {
            var material = LoadOrCreate("M_Jack_Glass");
            material.color = new Color(0.85f, 0.9f, 0.92f, 0.12f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_Smoothness", 0.95f);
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

        private static void Hide(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        /// <summary>Bottom centre of an object's visible bounds, raised by <paramref name="lift"/>.</summary>
        private static Vector3 Bottom(GameObject go, float lift)
        {
            var b = WorldBounds(go);
            return new Vector3(b.center.x, b.min.y + lift, b.center.z);
        }

        private static Bounds WorldBounds(GameObject go)
        {
            bool any = false;
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled && r.gameObject != go) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        private static void FitCollider(GameObject target, GameObject model)
        {
            var b = WorldBounds(model);
            var box = target.GetComponent<BoxCollider>() ?? target.AddComponent<BoxCollider>();
            box.center = target.transform.InverseTransformPoint(b.center);
            var size = target.transform.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) + Vector3.one * 0.02f;
        }

        /// <summary>Average world-space normal of the submesh whose material name contains <paramref name="slot"/>.</summary>
        private static Vector3 SubmeshNormal(GameObject model, string slot)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && i < mesh.subMeshCount; i++)
                {
                    if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains(slot == "artwork" ? "photoporch" : slot)) continue;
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
