using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayBack.Audio;
using TheWayBack.Core.Environment;
using TheWayBack.Core.Save;
using TheWayBack.EditorTools;
using TheWayBack.Interaction;
using TheWayBack.Narrative;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Building blocks for the rebuilt scene 07 (<see cref="JackBasementHouseBuilder"/>): materials from the Poly Haven
    /// surface sets, walls with real openings, floors with holes, Poly Haven and Blender-built models placed on the
    /// floor and fitted to a size, and lamps whose light sits exactly at the bulb.
    /// <para>
    /// Everything that is not a model is architecture (walls, floors, stair treads), built from slabs whose UVs are in
    /// metres, so a texture keeps its scale on any wall. Furniture, tools and fittings are never boxes: they are models.
    /// </para>
    /// </summary>
    internal static class HouseKit
    {
        public const string PolyRoot = "Assets/Game/Shared/Art/ThirdParty/PolyHaven";
        public const string OwnModels = "Assets/Game/Jack/Art/House/Models";
        public const string OwnTextures = "Assets/Game/Jack/Art/House/Textures";
        public const string JackPropTextures = "Assets/Game/Jack/Art/Props/Textures";
        public const string JackPropModels = "Assets/Game/Jack/Art/Props/Models";
        private const string WoolSet = PolyRoot + "/Surfaces/poly_wool_herringbone/poly_wool_herringbone";
        private const string GeneratedRoot = "Assets/Game/Jack/Art/Generated/House07";
        private const string MaterialFolder = GeneratedRoot + "/Materials";
        private const string MeshAsset = GeneratedRoot + "/Slabs.asset";

        public static readonly Vector3 North = Vector3.forward, South = Vector3.back, East = Vector3.right, West = Vector3.left;

        // ------------------------------------------------------------------ build lifecycle

        private static readonly Dictionary<Vector3Int, Mesh> SlabMeshes = new Dictionary<Vector3Int, Mesh>();
        private static readonly Dictionary<string, string> TextureSetCache = new Dictionary<string, string>();
        public static int ModelsPlaced, ModelsMissing;

        /// <summary>
        /// Stretches of X and Z that must not be stretched when the house is enlarged after it is built: wall thicknesses and
        /// door/window openings (so doors, windows, skirting and linings keep their real sizes). Filled by <see cref="Wall"/>.
        /// </summary>
        public static readonly List<Vector2> KeepX = new List<Vector2>(), KeepZ = new List<Vector2>();

        /// <summary>Call before building a scene.</summary>
        public static void Begin()
        {
            SlabMeshes.Clear();
            TextureSetCache.Clear();
            ModelsPlaced = ModelsMissing = 0;
            KeepX.Clear();
            KeepZ.Clear();
            ProjectPaths.EnsureFolder(MaterialFolder);
        }

        /// <summary>Saves the slab meshes so the scene can reference them. Call before the scene is saved.</summary>
        public static void Finish()
        {
            if (SlabMeshes.Count == 0) return;
            AssetDatabase.DeleteAsset(MeshAsset);
            bool first = true;
            foreach (var mesh in SlabMeshes.Values)
            {
                if (first) { AssetDatabase.CreateAsset(mesh, MeshAsset); first = false; }
                else AssetDatabase.AddObjectToAsset(mesh, MeshAsset);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ materials

        /// <summary>A Poly Haven surface set (Surfaces/NAME) as a URP Lit material. Tiling is repeats per metre.</summary>
        public static Material Surface(string set, float tiling, Color? tint = null, float smoothness = 1f, float bump = 1f)
        {
            var color = tint ?? Color.white;
            string folder = $"{PolyRoot}/Surfaces/{set}/{set}";
            string name = $"M_H_{set}_{tiling:0.##}_{ColorUtility.ToHtmlStringRGB(color)}_{smoothness:0.##}";
            var baseMap = LoadTexture(folder + "_BaseColor");
            if (baseMap == null) Debug.LogWarning($"[JackHouse] No colour texture for surface '{set}' ({folder}_BaseColor). Is Git LFS set up (git lfs pull)?");
            var m = Lit(name, baseMap, baseMap != null ? color : color * 0.5f, smoothness, LoadTexture(folder + "_Normal"), LoadTexture(folder + "_MaskMS"), tiling: tiling);
            m.SetFloat("_BumpScale", bump);
            TheWayBack.EditorTools.ThirdPartyArt.ApplyHeight(m, $"{PolyRoot}/Surfaces/{set}", set, tiling); // parallax relief if the set has a _Height map
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Flat(string name, Color color, float smoothness = 0.3f, float metallic = 0f)
        {
            var m = Lit("M_H_" + name, null, color, smoothness, metallic: metallic);
            return m;
        }

        /// <summary>A bulb or lamp-shade material that glows (HDR emission) and doesn't bake into lightmaps.</summary>
        public static Material Glow(string name, Color baseColor, Color emission)
        {
            var m = Lit("M_H_" + name, null, baseColor, 0.6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            // Two-sided: the lathed bulb and shade meshes can come out with inward-facing triangles, which Unity culls from outside,
            // leaving a dark back face. Emission doesn't depend on the normal, so showing both sides makes the glow read either way.
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// A self-lit material on URP's Unlit shader, colour in HDR. Used for bulbs and lit shades: it glows whatever the
        /// lighting, keywords or mesh normals do (the Lit + emission version rendered dark in testing).
        /// </summary>
        public static Material UnlitGlow(string name, Color hdrColor)
        {
            var m = LoadOrCreate("M_H_" + name);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null) m.shader = unlit;
            m.SetColor("_BaseColor", hdrColor);
            m.color = hdrColor;
            m.SetTexture("_BaseMap", null);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_Surface", 0f);
            m.renderQueue = -1;
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static readonly Color BulbEmission = new Color(1f, 0.78f, 0.45f) * 5f;
        public static readonly Color ShadeEmission = new Color(1f, 0.72f, 0.4f) * 0.9f;

        public static Material Decal(string name, string texture, Color tint)
        {
            var m = Transparent("M_H_" + name, tint);
            var tex = LoadTexture(texture.Contains("/") ? texture : $"{OwnTextures}/{texture}");
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_ZWrite", 0f);
            return m;
        }

        public static Material Glass() => Transparent("M_H_Glass", new Color(0.8f, 0.88f, 0.9f, 0.12f));

        public static Material Lit(string name, Texture2D baseMap, Color color, float smoothness, Texture2D normal = null,
            Texture2D mask = null, float metallic = 0f, float tiling = 1f)
        {
            var material = LoadOrCreate(name);
            material.color = color;
            material.SetTexture("_BaseMap", baseMap);
            material.mainTexture = baseMap;
            material.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            SetMap(material, "_BumpMap", normal, "_NORMALMAP");
            if (normal != null) material.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
            SetMap(material, "_MetallicGlossMap", mask, "_METALLICSPECGLOSSMAP");
            SetMap(material, "_OcclusionMap", mask, "_OCCLUSIONMAP");
            if (mask != null)
            {
                material.SetTextureScale("_MetallicGlossMap", new Vector2(tiling, tiling));
                material.SetTextureScale("_OcclusionMap", new Vector2(tiling, tiling));
            }
            EditorUtility.SetDirty(material);
            return material;
        }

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
            material = new Material(Shader.Find("Universal Render Pipeline/Lit") != null ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard")) { enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        public static Texture2D LoadTexture(string pathWithoutExtension)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(pathWithoutExtension + ext);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>
        /// Model and texture files arrive through Git LFS. Without it they are small text pointers that Unity can't import.
        /// Returns true (and logs why) if a sample file is a pointer.
        /// </summary>
        public static bool LfsMissing()
        {
            foreach (var path in new[] { $"{PolyRoot}/Props/Sofa_01/Sofa_01.fbx", $"{OwnModels}/PanelDoor.fbx" })
            {
                if (!File.Exists(path)) { Debug.LogError($"[JackHouse] Missing file {path}."); return true; }
                var head = new byte[24];
                using (var f = File.OpenRead(path)) f.Read(head, 0, head.Length);
                if (System.Text.Encoding.ASCII.GetString(head).StartsWith("version https://git-lfs"))
                {
                    Debug.LogError($"[JackHouse] Model and texture files are Git LFS pointers, not real files ({path}). " +
                                   "Run 'git lfs install' then 'git lfs pull' (or pull again in GitHub Desktop), then Rebuild again.");
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ slabs: architecture with world-scale UVs

        /// <summary>A box whose UVs are in metres (so tiling is repeats per metre on every face), with a collider.</summary>
        public static GameObject Slab(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collider = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = SlabMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider)
            {
                var box = go.AddComponent<BoxCollider>();
                box.size = size;
            }
            return go;
        }

        /// <summary>A slab from min and max corners.</summary>
        public static GameObject SlabBox(Transform parent, string name, Vector3 min, Vector3 max, Material material, bool collider = true) =>
            Slab(parent, name, (min + max) * 0.5f, max - min, material, collider);

        /// <summary>True if <paramref name="go"/> is an unrotated, unscaled slab made by <see cref="Slab"/>.</summary>
        public static bool IsSlab(GameObject go)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.name.StartsWith("Slab_")) return false;
            if (Quaternion.Angle(go.transform.rotation, Quaternion.identity) > 0.01f) return false;
            return (go.transform.lossyScale - Vector3.one).sqrMagnitude < 1e-6f;
        }

        /// <summary>Gives a slab a new world-space box (mesh, collider and position).</summary>
        public static void ResizeSlab(GameObject go, Vector3 center, Vector3 size)
        {
            go.transform.position = center;
            go.GetComponent<MeshFilter>().sharedMesh = SlabMesh(size);
            var box = go.GetComponent<BoxCollider>();
            if (box != null) { box.center = Vector3.zero; box.size = size; }
        }

        private static Mesh SlabMesh(Vector3 size)
        {
            var key = new Vector3Int(Mathf.RoundToInt(size.x * 1000f), Mathf.RoundToInt(size.y * 1000f), Mathf.RoundToInt(size.z * 1000f));
            if (SlabMeshes.TryGetValue(key, out var existing)) return existing;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Face(Vector3 normal, Vector3 right, Vector3 up, float width, float height)
            {
                int i = v.Count;
                Vector3 c = Vector3.Scale(normal, size) * 0.5f;
                Vector3 r = Vector3.Scale(right, size) * 0.5f, u = Vector3.Scale(up, size) * 0.5f;
                v.Add(c - r - u); uv.Add(new Vector2(0f, 0f));
                v.Add(c + r - u); uv.Add(new Vector2(width, 0f));
                v.Add(c + r + u); uv.Add(new Vector2(width, height));
                v.Add(c - r + u); uv.Add(new Vector2(0f, height));
                for (int k = 0; k < 4; k++) n.Add(normal);
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.down, Vector3.right, Vector3.back, size.x, size.z);

            var mesh = new Mesh { name = $"Slab_{size.x:0.###}x{size.y:0.###}x{size.z:0.###}" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            SlabMeshes[key] = mesh;
            return mesh;
        }

        /// <summary>A horizontal slab (floor or ceiling) covering x0..x1, z0..z1 with an optional rectangular hole.</summary>
        public static void FloorSlab(Transform parent, string name, float x0, float x1, float z0, float z1, float y0, float y1,
            Material material, Rect? hole = null, FootstepSet footsteps = null)
        {
            var group = Group(parent, name).transform;
            void Piece(string n, float ax, float bx, float az, float bz)
            {
                if (bx - ax < 0.005f || bz - az < 0.005f) return;
                var go = SlabBox(group, n, new Vector3(ax, y0, az), new Vector3(bx, y1, bz), material);
                if (footsteps != null) go.AddComponent<SurfaceIdentifier>().footsteps = footsteps;
            }
            if (hole == null) { Piece("Slab", x0, x1, z0, z1); return; }
            var h = hole.Value;
            Piece("Slab_W", x0, h.xMin, z0, z1);
            Piece("Slab_E", h.xMax, x1, z0, z1);
            Piece("Slab_S", h.xMin, h.xMax, z0, h.yMin);   // Rect.y is used as z here
            Piece("Slab_N", h.xMin, h.xMax, h.yMax, z1);
        }

        /// <summary>
        /// An invisible ramp collider just above the nosings of a flight of stairs (from <paramref name="foot"/> to <paramref name="head"/>,
        /// both on the nosing line). The CharacterController glides up this instead of snagging on each tread; the treads stay as the visuals.
        /// </summary>
        public static void StairRamp(Transform parent, string name, Vector3 foot, Vector3 head, float width, Vector3 across)
        {
            Vector3 dir = (head - foot).normalized;
            Vector3 normal = Vector3.Cross(across.normalized, dir);
            if (normal.y < 0f) normal = -normal;
            float length = (head - foot).magnitude;
            var go = Group(parent, name, (foot + head) * 0.5f + normal * (0.02f - 0.15f));
            go.transform.rotation = Quaternion.LookRotation(across.normalized, normal);
            var box = go.AddComponent<BoxCollider>();
            // local x is along the flight (up to sign), local y is the thickness, local z is across the flight
            box.size = new Vector3(length, 0.3f, width);
        }

        // ------------------------------------------------------------------ walls

        public struct Opening
        {
            public float Centre, Width, Sill, Top;
            public bool IsDoor;
            // Sized to our PanelDoor leaf (0.86 x 2.02 m) with a 1 cm gap at each side and at the head, like a hung door.
            public static Opening Door(float centre, float width = 0.88f, float top = 2.035f) =>
                new Opening { Centre = centre, Width = width, Sill = 0f, Top = top, IsDoor = true };
            public static Opening Window(float centre, float width = 1.04f, float sill = 0.9f, float top = 2.15f) =>
                new Opening { Centre = centre, Width = width, Sill = sill, Top = top, IsDoor = false };
        }

        /// <summary>
        /// A straight wall along X or Z from <paramref name="a"/> to <paramref name="b"/> (same height, centre line), with
        /// door and window openings given as distances along the wall's own axis (world coordinates). Skirting boards
        /// run along both faces; door openings get a timber lining. "outer" adds a cladding layer on one face
        /// (outerSide = +1 or -1 along the wall's normal axis, X or Z).
        /// </summary>
        public static Transform Wall(Transform parent, string name, Vector3 a, Vector3 b, float height, float thickness, Material material,
            IList<Opening> openings = null, Material skirting = null, Material trim = null, Material outer = null, int outerSide = 0)
        {
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            float s0 = alongX ? Mathf.Min(a.x, b.x) : Mathf.Min(a.z, b.z);
            float s1 = alongX ? Mathf.Max(a.x, b.x) : Mathf.Max(a.z, b.z);
            float line = alongX ? a.z : a.x;
            float y0 = a.y;
            var root = Group(parent, name).transform;

            var sorted = new List<Opening>(openings ?? new Opening[0]);
            sorted.Sort((p, q) => p.Centre.CompareTo(q.Centre));
            (alongX ? KeepZ : KeepX).Add(new Vector2(line - thickness / 2f - 0.05f, line + thickness / 2f + 0.05f));
            foreach (var o in sorted)
                (alongX ? KeepX : KeepZ).Add(new Vector2(o.Centre - o.Width / 2f - 0.06f, o.Centre + o.Width / 2f + 0.06f));

            void Piece(float from, float to, float yFrom, float yTo)
            {
                if (to - from < 0.01f || yTo - yFrom < 0.01f) return;
                float span = to - from, h = yTo - yFrom;
                Vector3 c = alongX ? new Vector3((from + to) / 2f, yFrom + h / 2f, line) : new Vector3(line, yFrom + h / 2f, (from + to) / 2f);
                Vector3 size = alongX ? new Vector3(span, h, thickness) : new Vector3(thickness, h, span);
                Slab(root, "Wall", c, size, material);
                if (outer != null && outerSide != 0)
                {
                    float off = outerSide * (thickness / 2f + 0.025f);
                    Vector3 oc = alongX ? c + new Vector3(0f, 0f, off) : c + new Vector3(off, 0f, 0f);
                    Vector3 os = alongX ? new Vector3(span, h, 0.05f) : new Vector3(0.05f, h, span);
                    Slab(root, "Cladding", oc, os, outer, collider: false);
                }
                if (skirting != null && Mathf.Approximately(yFrom, y0) && h > 0.3f)
                    foreach (int side in new[] { -1, 1 })
                    {
                        float off = side * (thickness / 2f + 0.012f);
                        Vector3 sc = alongX ? new Vector3((from + to) / 2f, y0 + 0.07f, line + off) : new Vector3(line + off, y0 + 0.07f, (from + to) / 2f);
                        Vector3 ss = alongX ? new Vector3(span, 0.14f, 0.024f) : new Vector3(0.024f, 0.14f, span);
                        Slab(root, "Skirting", sc, ss, skirting, collider: false);
                    }
            }

            float cursor = s0;
            foreach (var o in sorted)
            {
                float from = o.Centre - o.Width / 2f, to = o.Centre + o.Width / 2f;
                Piece(cursor, from, y0, y0 + height);
                Piece(from, to, y0, y0 + o.Sill);
                Piece(from, to, y0 + o.Top, y0 + height);
                cursor = to;

                if (trim != null)
                {
                    // Lining: two jambs and a head, standing a little proud of the wall on both faces.
                    float depth = thickness + 0.04f;
                    float yBottom = y0 + o.Sill, yTop = y0 + o.Top;
                    void Lining(string n, float sFrom, float sTo, float yFrom, float yTo)
                    {
                        Vector3 c = alongX ? new Vector3((sFrom + sTo) / 2f, (yFrom + yTo) / 2f, line) : new Vector3(line, (yFrom + yTo) / 2f, (sFrom + sTo) / 2f);
                        Vector3 sz = alongX ? new Vector3(sTo - sFrom, yTo - yFrom, depth) : new Vector3(depth, yTo - yFrom, sTo - sFrom);
                        Slab(root, n, c, sz, trim, collider: false);
                    }
                    Lining("Jamb", from - 0.045f, from, yBottom, yTop + 0.045f);
                    Lining("Jamb", to, to + 0.045f, yBottom, yTop + 0.045f);
                    Lining("Head", from - 0.045f, to + 0.045f, yTop, yTop + 0.045f);
                    if (!o.IsDoor) Lining("Sill", from - 0.045f, to + 0.045f, yBottom - 0.035f, yBottom);
                }
            }
            Piece(cursor, s1, y0, y0 + height);
            return root;
        }

        // ------------------------------------------------------------------ models

        public static string Poly(string model) => $"{PolyRoot}/Props/{model}/{model}.fbx";
        public static string Own(string model) => $"{OwnModels}/{model}.fbx";

        public static float YawFacing(Vector3 facing) => Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

        /// <summary>
        /// A Poly Haven model standing on the floor at <paramref name="floorPoint"/> (bottom centre), its front towards
        /// <paramref name="facing"/> (Poly Haven models face +Z in Unity), scaled to <paramref name="height"/> or
        /// <paramref name="longest"/> metres when given. Returns null (and warns) if the model can't be loaded.
        /// </summary>
        public static GameObject Prop(string model, Transform parent, string name, Vector3 floorPoint, Vector3 facing,
            float height = 0f, float longest = 0f, bool collider = true, float extraYaw = 0f,
            Dictionary<string, Material> slotOverrides = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Poly(model));
            if (asset == null) { ModelsMissing++; Debug.LogWarning($"[JackHouse] Can't load model {Poly(model)}."); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);   // plain objects: parts can be re-parented
            go.name = name ?? model;
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0f, YawFacing(facing) + extraYaw, 0f) * asset.transform.rotation;
            go.transform.localScale = asset.transform.localScale;

            var material = PolyMaterial(model);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var slots = new Material[r.sharedMaterials.Length];
                var original = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string slot = original[i] != null ? original[i].name.ToLowerInvariant() : "";
                    slots[i] = slotOverrides != null && TryOverride(slotOverrides, slot, out var o) ? o : material;
                }
                r.sharedMaterials = slots;
            }
            FitAndPlace(go, floorPoint, height, longest);
            if (collider) FitBox(go);
            ModelsPlaced++;
            return go;
        }

        /// <summary>One of our own Blender models, origin at <paramref name="position"/>, materials chosen by slot name.</summary>
        /// <param name="legacy">True for the models from the earlier room pass (Art/Props/Models: mattress, coat, phone, water bottle).</param>
        /// <param name="height">If above 0 (or <paramref name="longest"/>), the model is scaled to that size and <paramref name="position"/> is where its bottom centre stands.</param>
        public static GameObject Own(string model, Transform parent, string name, Vector3 position, float yaw, float scale = 1f,
            Dictionary<string, Material> overrides = null, bool legacy = false, float height = 0f, float longest = 0f)
        {
            string path = legacy ? $"{JackPropModels}/{model}.fbx" : Own(model);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) { ModelsMissing++; Debug.LogWarning($"[JackHouse] Can't load model {path}."); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name ?? model;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation;
            go.transform.localScale = asset.transform.localScale * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var current = r.sharedMaterials;
                var slots = new Material[current.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    string slot = current[i] != null ? current[i].name.ToLowerInvariant() : "";
                    slots[i] = overrides != null && TryOverride(overrides, slot, out var o) ? o : SlotMaterial(slot);
                }
                r.sharedMaterials = slots;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("bulb") || n.Contains("shade") || n.Contains("filament") || n.Contains("cap"))
                    r.shadowCastingMode = ShadowCastingMode.Off;   // so a lamp's own shade never blocks its light
            }
            if (height > 0f || longest > 0f) FitAndPlace(go, position, height, longest);
            ModelsPlaced++;
            return go;
        }

        private static bool TryOverride(Dictionary<string, Material> overrides, string slot, out Material material)
        {
            foreach (var pair in overrides)
                if (slot.StartsWith(pair.Key)) { material = pair.Value; return true; }
            material = null;
            return false;
        }

        /// <summary>Our URP material for a Blender material slot name (see Source~/build_house_props.py).</summary>
        public static Material SlotMaterial(string slot)
        {
            if (slot.StartsWith("key_brass")) return Flat("KeyBrass", new Color(0.62f, 0.5f, 0.2f), 0.6f, 0.9f);
            if (slot.StartsWith("brass")) return Flat("Brass", new Color(0.55f, 0.42f, 0.18f), 0.55f, 0.85f);
            if (slot.StartsWith("iron_pin")) return Flat("IronPin", new Color(0.3f, 0.2f, 0.14f), 0.25f, 0.8f);
            if (slot.StartsWith("iron")) return Flat("Iron", new Color(0.12f, 0.12f, 0.12f), 0.35f, 0.8f);
            if (slot.StartsWith("chrome")) return Flat("Chrome", new Color(0.7f, 0.7f, 0.72f), 0.8f, 1f);
            if (slot.StartsWith("steel")) return Flat("Steel", new Color(0.6f, 0.6f, 0.62f), 0.7f, 0.9f);
            if (slot.StartsWith("cord_black")) return Flat("Cord", new Color(0.07f, 0.065f, 0.06f), 0.3f);
            if (slot.StartsWith("plastic_white")) return Flat("PlasticWhite", new Color(0.72f, 0.7f, 0.63f), 0.35f);
            if (slot.StartsWith("bulb_filament")) return UnlitGlow("BulbFilamentUnlit", new Color(1f, 0.7f, 0.35f) * 6f);
            if (slot.StartsWith("bulb")) return UnlitGlow("BulbUnlit", BulbEmission);
            if (slot.StartsWith("shade_glass")) return UnlitGlow("OpalGlassUnlit", new Color(1f, 0.85f, 0.62f) * 1.6f);
            if (slot.StartsWith("lamp_shade")) return UnlitGlow("LampShadeUnlit", new Color(0.95f, 0.72f, 0.45f) * 1.3f);
            if (slot.StartsWith("ceramic")) return Flat("Ceramic", new Color(0.5f, 0.55f, 0.5f), 0.7f);
            if (slot.StartsWith("door_paint")) return Surface("plastered_wall_03", 0.5f, new Color(0.72f, 0.7f, 0.62f), 0.35f);
            if (slot.StartsWith("window_paint")) return Surface("plastered_wall_03", 0.5f, new Color(0.78f, 0.77f, 0.72f), 0.35f);
            if (slot.StartsWith("bench_wood_dark") || slot.StartsWith("chest_wood_dark")) return Surface("dark_wooden_planks", 0.6f, new Color(0.8f, 0.78f, 0.74f));
            if (slot.StartsWith("bench_wood")) return Surface("brown_planks_04", 0.6f, new Color(0.62f, 0.58f, 0.52f));
            if (slot.StartsWith("chest_wood")) return Surface("brown_planks_04", 0.6f, new Color(0.7f, 0.62f, 0.52f));
            if (slot.StartsWith("glass")) return Glass();
            if (slot.StartsWith("cabinet_paint")) return Surface("plastered_wall_03", 0.5f, new Color(0.55f, 0.6f, 0.55f), 0.4f);
            if (slot.StartsWith("cabinet_door")) return Surface("plastered_wall_03", 0.5f, new Color(0.6f, 0.65f, 0.58f), 0.45f);
            if (slot.StartsWith("worktop")) return Surface("dark_wooden_planks", 0.7f, new Color(0.5f, 0.47f, 0.43f), 0.5f);
            if (slot.StartsWith("appliance_paint")) return Flat("Appliance", new Color(0.78f, 0.78f, 0.74f), 0.55f);
            if (slot.StartsWith("radiator_paint")) return Flat("Radiator", new Color(0.75f, 0.74f, 0.7f), 0.4f);
            if (slot.StartsWith("notebook_cover")) return Flat("NotebookCover", new Color(0.18f, 0.2f, 0.24f), 0.25f);
            if (slot.StartsWith("mattress")) return Lit("M_H_OldMattress", LoadTexture(JackPropTextures + "/OldMattress_BaseColor"), new Color(0.75f, 0.72f, 0.64f), 0.12f);
            if (slot.StartsWith("blanket")) return Lit("M_H_Blanket", LoadTexture(WoolSet + "_BaseColor"), new Color(0.55f, 0.5f, 0.44f), 0.1f, LoadTexture(WoolSet + "_Normal"), tiling: 2f);
            if (slot.StartsWith("coat_wool")) return Lit("M_H_CoatWool", LoadTexture(WoolSet + "_BaseColor"), new Color(0.36f, 0.38f, 0.28f), 0.15f, LoadTexture(WoolSet + "_Normal"), tiling: 2.5f);
            if (slot.StartsWith("bottle_plastic")) return Transparent("M_H_BottlePlastic", new Color(0.78f, 0.88f, 0.95f, 0.32f));
            if (slot.StartsWith("bottle_label")) return Lit("M_H_BottleLabel", LoadTexture(JackPropTextures + "/WaterBottle_Label"), Color.white, 0.4f);
            if (slot.StartsWith("bottle_cap")) return Flat("BottleCap", new Color(0.12f, 0.3f, 0.62f), 0.5f);
            if (slot.StartsWith("phone_plastic")) return Flat("PhonePlastic", new Color(0.64f, 0.58f, 0.47f), 0.55f);
            if (slot.StartsWith("phone_keys")) return Flat("PhoneKeys", new Color(0.55f, 0.53f, 0.48f), 0.3f);
            if (slot.StartsWith("phone_cord")) return Flat("PhoneCord", new Color(0.6f, 0.55f, 0.45f), 0.5f);
            if (slot.StartsWith("artwork")) return Lit("M_H_Photo", LoadTexture(JackPropTextures + "/Photo_Porch"), Color.white, 0.35f);
            if (slot.StartsWith("paper")) return Flat("PaperPages", new Color(0.82f, 0.78f, 0.66f), 0.1f);
            Debug.LogWarning($"[JackHouse] No material for slot '{slot}'; using grey.");
            return Flat("Fallback", new Color(0.5f, 0.5f, 0.5f), 0.3f);
        }

        /// <summary>The model's own Poly Haven texture set (the first *_BaseColor file in its folder).</summary>
        private static Material PolyMaterial(string model)
        {
            if (!TextureSetCache.TryGetValue(model, out var prefix))
            {
                prefix = null;
                string dir = $"{PolyRoot}/Props/{model}";
                if (Directory.Exists(dir))
                    foreach (var file in Directory.GetFiles(dir))
                    {
                        string f = Path.GetFileName(file);
                        if (f.Contains("_BaseColor.") && !f.EndsWith(".meta")) { prefix = $"{dir}/{f.Substring(0, f.IndexOf("_BaseColor."))}"; break; }
                    }
                TextureSetCache[model] = prefix;
            }
            if (prefix == null)
            {
                Debug.LogWarning($"[JackHouse] No texture set for {model}; using grey.");
                return Flat("Fallback", new Color(0.5f, 0.5f, 0.5f), 0.3f);
            }
            var colour = LoadTexture(prefix + "_BaseColor");
            string set = Path.GetFileName(prefix);
            return Lit("M_PH_" + set, colour, colour != null ? Color.white : new Color(0.5f, 0.5f, 0.5f), 1f, LoadTexture(prefix + "_Normal"), LoadTexture(prefix + "_MaskMS"));
        }

        // ------------------------------------------------------------------ sizing and colliders

        public static Bounds WorldBounds(GameObject go, string nameContains = null)
        {
            bool any = false;
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (nameContains != null && !r.name.ToLowerInvariant().Contains(nameContains)) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        private static void FitAndPlace(GameObject go, Vector3 floorPoint, float height, float longest)
        {
            var b = WorldBounds(go);
            float size = height > 0f ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            float target = height > 0f ? height : longest;
            if (size > 0.0001f && target > 0f) go.transform.localScale *= target / size;
            b = WorldBounds(go);
            go.transform.position += floorPoint - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        /// <summary>
        /// Grows a box collider by <paramref name="metres"/> in world units. BoxCollider.size is in the object's local units,
        /// and imported models often carry a large scale (FBX centimetres, or scaled up to fit), so adding to size directly
        /// can blow a 3 cm margin up to metres.
        /// </summary>
        public static void Pad(BoxCollider box, float metres)
        {
            Vector3 s = box.transform.lossyScale;
            box.size += new Vector3(metres / Mathf.Max(Mathf.Abs(s.x), 1e-4f), metres / Mathf.Max(Mathf.Abs(s.y), 1e-4f), metres / Mathf.Max(Mathf.Abs(s.z), 1e-4f));
        }

        /// <summary>One box collider around all renderers, measured in the object's own space (so it stays tight when turned).</summary>
        public static BoxCollider FitBox(GameObject go)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                var lb = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = go.transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            if (any) { box.center = b.center; box.size = b.size; }
            return box;
        }

        // ------------------------------------------------------------------ lamps

        /// <summary>
        /// Puts a point light exactly at the "Bulb" mesh of a lamp model, so the light comes from the glowing bulb and not
        /// from the lamp's base. The shade and bulb never cast a shadow, so the shade can't block its own light.
        /// </summary>
        public static Light Lamp(GameObject fixture, Color color, float intensity, float range, bool shadows = true, float flicker = 0f)
        {
            if (fixture == null) return null;
            Renderer bulb = null;
            foreach (var r in fixture.GetComponentsInChildren<Renderer>())
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("bulb") && !n.Contains("filament")) { bulb = r; break; }
            }
            Vector3 at = bulb != null ? bulb.bounds.center : fixture.transform.position;
            if (bulb == null) Debug.LogWarning($"[JackHouse] {fixture.name} has no Bulb mesh; its light is at the model origin.");

            var go = new GameObject("Light (at bulb)");
            go.transform.SetParent(fixture.transform, false);
            go.transform.position = at;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.3f;

            if (flicker > 0f)
            {
                var f = go.AddComponent<LightFlicker>();
                Set(f, "instability", flicker);
                if (bulb != null) { Set(f, "emissiveRenderer", bulb); Set(f, "emissionColor", BulbEmission); }
            }
            return light;
        }

        // ------------------------------------------------------------------ decals, interactables, dialogue

        /// <summary>A textured quad lying on a wall or floor, facing <paramref name="normal"/>, 5 mm off the surface.</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 position, Vector3 normal, Vector2 size, Material material, float roll = 0f)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.position = position + normal.normalized * 0.005f;
            // A Unity quad shows its face towards -Z, so aim its +Z away from the viewer.
            Vector3 up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            quad.transform.rotation = Quaternion.LookRotation(-normal, up) * Quaternion.Euler(0f, 0f, roll);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            quad.GetComponent<Renderer>().sharedMaterial = material;
            quad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            return quad;
        }

        public static Interactable Examine(GameObject target, string prompt, string hint, string flag = null, bool save = true)
        {
            var interactable = target.AddComponent<Interactable>();
            Set(interactable, "prompt", prompt);
            if (!string.IsNullOrEmpty(hint)) Set(interactable, "hintOnUse", hint);
            if (!string.IsNullOrEmpty(flag)) Set(interactable, "setFlagOnUse", flag);
            if (save && target.GetComponent<SaveableEntity>() == null) target.AddComponent<SaveableEntity>();
            return interactable;
        }

        public static ReadableNote Note(GameObject target, string title, string body, string flag = null)
        {
            var note = target.AddComponent<ReadableNote>();
            Set(note, "title", title);
            Set(note, "body", body);
            if (!string.IsNullOrEmpty(flag)) Set(note, "setFlagOnUse", flag);
            if (target.GetComponent<SaveableEntity>() == null) target.AddComponent<SaveableEntity>();
            return note;
        }

        /// <summary>Plays the lines once, the first time the object is used.</summary>
        public static void Say(GameObject target, Interactable source, DialogueAsset lines, float delay)
        {
            if (lines == null) return;
            var trigger = target.AddComponent<DialogueTrigger>();
            Set(trigger, "dialogue", lines);
            Set(trigger, "delaySeconds", delay);
            Set(trigger, "playOnce", true);
            AddListener(source, "onInteract", trigger.Play);
        }

        /// <summary>Sets a serialized string array field (GreyboxKit.Set only handles single values).</summary>
        public static void SetStrings(Object target, string field, params string[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) { Debug.LogError($"[JackHouse] {target.GetType().Name} has no field '{field}'."); return; }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).stringValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static BoxCollider TriggerBox(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var go = Group(parent, name, position);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            return box;
        }

        public static Vector3 Horizontal(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Centre of the renderer called <paramref name="node"/> inside a model (world space).</summary>
        public static Vector3 NodeCentre(GameObject model, string node)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.name == node) return r.bounds.center;
            Debug.LogWarning($"[JackHouse] {model.name} has no node '{node}'.");
            return model.transform.position;
        }

        public static Transform FindNode(GameObject model, string node)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == node) return t;
            return null;
        }

        public static AudioClip Sfx(string name) => PlaceholderAudioGenerator.Load(name);
    }
}
