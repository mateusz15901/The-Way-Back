using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The 3D rucksack in front of the camera, shut, with the things carried in its outside places. Everything else is laid out on the blanket (<see cref="BlanketView"/>). No input, no UI: <see cref="BackpackView"/> drives it.
    /// <para>
    /// Models live in <c>Resources/TheWayOut/Backpack</c> (built by <c>Art/Backpack/Source~/build_backpack.py</c>): <c>Rucksack.fbx</c> with a "Flap" object and
    /// marker empties (S_side_*, S_front_*, S_strap_*, C_Min/C_Max, M_*), and <c>Items/&lt;id&gt;.fbx</c> for each item. An item without a model gets a plain grey box,
    /// so a new item added as JSON still shows up. Where an item sits is read from <see cref="ItemDefinition.Carry"/>.
    /// All directions are measured from the marker empties, so it does not matter how the importer rotated the axes.
    /// </para>
    /// </summary>
    public sealed class BackpackRig
    {
        private const string Folder = "TheWayOut/Backpack/";
        private const int SlotsPerPlace = 2;
                private const float TargetHeight = 0.52f;

        private sealed class Shown
        {
            public ItemDefinition Def;
            public Transform T;
            public Vector3 BasePos;
            public Quaternion BaseRot;
            public float Length;
            public Renderer[] Renders;
            public int Slot;
        }

        public readonly Transform Root;
        private readonly Transform _bag;
        private Vector3 _up, _right, _front;      // bag-local directions
        private Vector3 _cMin, _cMax;
        private readonly Dictionary<string, Transform> _marks = new Dictionary<string, Transform>();
        private readonly List<Shown> _outside = new List<Shown>();
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        public bool Ready { get; }
        public IReadOnlyList<ItemDefinition> Outside => Defs(_outside);

        /// <summary>The camera-space position/rotation the bag settles in (front view).</summary>
        public static readonly Vector3 ClosedPos = new Vector3(0f, -0.02f, 0.8f);
        public static readonly Vector3 ClosedEuler = new Vector3(-6f, 0f, 0f);

        public BackpackRig(Transform cameraTransform)
        {
            var prefab = Resources.Load<GameObject>(Folder + "Rucksack");
            Root = new GameObject("Rucksack View").transform;
            Root.SetParent(cameraTransform, false);
            if (prefab == null) { Debug.LogWarning("BackpackRig: Resources/" + Folder + "Rucksack not found (Git LFS pointer?)."); return; }

            _bag = Object.Instantiate(prefab, Root).transform;
            _bag.name = "Rucksack";
            _bag.localPosition = Vector3.zero; _bag.localRotation = Quaternion.identity;
            foreach (var t in _bag.GetComponentsInChildren<Transform>(true)) _marks[t.name] = t;
            if (Find("M_Top") == null || Find("M_Right") == null || Find("M_Front") == null) { Debug.LogWarning("BackpackRig: Rucksack.fbx is missing its markers."); return; }

            Vector3 Local(string n) => _bag.InverseTransformPoint(Find(n).position);
            Vector3 b = Local("M_Base");
            _up = (Local("M_Top") - b).normalized; _right = (Local("M_Right") - b).normalized; _front = (Local("M_Front") - b).normalized;
            _cMin = Local("C_Min"); _cMax = Local("C_Max");

            // Face the pack towards the player (front marker to the camera, top up), centre it and scale it to a fixed height.
            var q = Quaternion.LookRotation(_front, _up);
            _bag.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(q);
            FitToView();

            foreach (var r in _bag.GetComponentsInChildren<Renderer>(true)) { Skin(r); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            // A soft light so the black fabric reads in a dark cellar.
            var lg = new GameObject("Rucksack Light");
            lg.transform.SetParent(Root, false);
            lg.transform.localPosition = new Vector3(0.15f, 0.3f, -0.6f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.range = 3f; l.intensity = 0.55f; l.color = new Color(1f, 0.93f, 0.8f); l.shadows = LightShadows.None;
            Ready = true;
        }

        private void FitToView()
        {
            Bounds bb = default; bool any = false;
            foreach (var r in _bag.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = Root.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p);
                }
            }
            if (!any || bb.size.y < 0.01f) return;
            float s = TargetHeight / bb.size.y;
            _bag.localScale = Vector3.one * s;
            _bag.localPosition = -bb.center * s;
        }

        private Transform Find(string n) => _marks.TryGetValue(n, out var t) ? t : null;
        private static IReadOnlyList<ItemDefinition> Defs(List<Shown> l) { var r = new List<ItemDefinition>(); foreach (var s in l) r.Add(s.Def); return r; }

        // ------------------------------------------------------------------ contents

        /// <summary>Puts what Jack keeps in his quick places (<see cref="QuickSlots"/>) on the outside of the pack. Everything else is only on the blanket.</summary>
        public void Refresh()
        {
            if (!Ready) return;
            foreach (var s in _outside) if (s.T != null) Object.Destroy(s.T.gameObject);
            _outside.Clear();
            Hidden = 0;
            int shown = 0;
            for (int slot = 0; slot < QuickSlots.Count; slot++)
            {
                var def = ItemCatalog.Get(QuickSlots.Get(slot));
                if (def == null) continue;
                string place = QuickSlots.Place(slot); int n = QuickSlots.Number(slot);
                if (Find("S_" + place + "_" + n) == null) continue;
                var sh = Spawn(def, place, n); sh.Slot = slot; _outside.Add(sh); shown++;
            }
            foreach (var def in ItemCatalog.All) if (Backpack.Count(def.Id) > 0) Hidden++;
            Hidden = Mathf.Max(0, Hidden - shown);
        }

        /// <summary>How many kinds of items are carried but not in a quick place (they are on the blanket).</summary>
        public int Hidden { get; private set; }

        private Shown Spawn(ItemDefinition def, string place, int slot)
        {
            var go = LoadModel(def);
            var t = go.transform;
            t.SetParent(_bag, false);
            t.localScale = Vector3.one * Mathf.Max(0.05f, def.ModelScale);
            var rends = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends) { Skin(r); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            float len = Length(go, rends) / Mathf.Max(0.0001f, _bag.lossyScale.y);

            var s = new Shown { Def = def, T = t, Length = len, Renders = rends };
            Quaternion upRot = Quaternion.FromToRotation(Vector3.up, _up);
            if (place != "strap" && len > 0.3f) { float k = 0.3f / len; t.localScale *= k; len = 0.3f; s.Length = len; }   // anything can go in a pocket, so long things are shrunk to stand in it
            {
                Vector3 m = _bag.InverseTransformPoint(Find("S_" + place + "_" + slot).position);
                if (place == "side")
                {
                    s.BasePos = m - _up * 0.035f; s.BaseRot = Quaternion.AngleAxis(slot == 1 ? 6f : -6f, _front) * upRot;   // stands in the pocket with about half showing
                }
                else if (place == "front")
                {
                    s.BasePos = m - _up * Mathf.Min(len * 0.6f, 0.14f); s.BaseRot = Quaternion.AngleAxis(slot == 1 ? -7f : 6f, _front) * upRot;
                }
                else // strap: lying across the webbing, handle towards the left (slot 1) or right (slot 2)
                {
                    float maxLen = Mathf.Abs(Vector3.Dot(_cMax - _cMin, _right)) * 0.85f;
                    if (len > maxLen && maxLen > 0.02f) { float k = maxLen / len; t.localScale *= k; len *= k; s.Length = len; }
                    Quaternion lie = Quaternion.FromToRotation(Vector3.up, slot == 1 ? _right : -_right);
                    s.BasePos = m - (slot == 1 ? _right : -_right) * (len * 0.5f); s.BaseRot = lie;
                }
            }
            t.localPosition = s.BasePos; t.localRotation = s.BaseRot;
            return s;
        }

        internal static GameObject LoadModel(ItemDefinition def)
        {
            string path = string.IsNullOrEmpty(def.Model) ? Folder + "Items/" + def.Id : def.Model;
            var prefab = Resources.Load<GameObject>(path);
            GameObject go;
            if (prefab != null) go = Object.Instantiate(prefab);
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(0.07f, 0.07f, 0.07f);
                var child = new GameObject(def.Id);   // keep origin on the base: wrap the cube
                go.transform.SetParent(child.transform, false); go.transform.localPosition = new Vector3(0, 0.035f, 0);
                go = child;
                go.GetComponentInChildren<Renderer>().sharedMaterial = Material("cloth");
            }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            return go;
        }

        /// <summary>Length of the model along its own up axis, measured without its parent's rotation.</summary>
        private static float Length(GameObject go, Renderer[] rends)
        {
            float max = 0f;
            foreach (var r in rends)
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                Vector3 s = r.transform.lossyScale;
                max = Mathf.Max(max, (b.max.y) * Mathf.Abs(s.y) * 1f, b.size.y * Mathf.Abs(s.y));
            }
            return Mathf.Max(0.04f, max);
        }

        // ------------------------------------------------------------------ pose

        /// <summary>Settles the bag in front of the camera; <paramref name="selectedSlot"/> (a <see cref="QuickSlots"/> index) is shown lifted out.</summary>
        public void Pose(int selectedSlot, float time)
        {
            if (!Ready) return;
            Root.localPosition = ClosedPos;
            Root.localRotation = Quaternion.Euler(ClosedEuler.x, 0f, 0f);
            foreach (var s in _outside) Place(s, s.Slot == selectedSlot, time);
        }

        private void Place(Shown s, bool selected, float time)
        {
            float lift = selected ? 0.13f : 0f;
            Quaternion spin = selected ? Quaternion.AngleAxis(Mathf.Sin(time * 1.4f) * 14f, _up) : Quaternion.identity;
            s.T.localPosition = Vector3.Lerp(s.T.localPosition, s.BasePos + _up * lift + (selected ? _front * 0.06f : Vector3.zero), 0.35f);
            s.T.localRotation = Quaternion.Slerp(s.T.localRotation, spin * s.BaseRot, 0.35f);
        }

        public void SetVisible(bool v) { if (Root != null) Root.gameObject.SetActive(v); }
        public void Destroy() { if (Root != null) Object.Destroy(Root.gameObject); }

        // ------------------------------------------------------------------ materials

        internal static void Skin(Renderer r)
        {
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                string n = src[i] != null ? src[i].name : "black_fabric";
                int p = n.IndexOf(" (", System.StringComparison.Ordinal); if (p > 0) n = n.Substring(0, p);
                dst[i] = Material(n);
            }
            r.sharedMaterials = dst;
        }

        private static Shader LitShader()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            return shader != null ? shader : Shader.Find("Standard");
        }

        /// <summary>Real photographic items (Poly Haven, CC0): a material named like its texture set in <c>Tex/&lt;name&gt;_BaseColor</c>, <c>_Normal</c> and <c>_MaskMS</c> (R metal, G occlusion, A smoothness).</summary>
        private static Material TexturedMaterial(string n)
        {
            var baseMap = Resources.Load<Texture2D>(Folder + "Tex/" + n + "_BaseColor");
            if (baseMap == null) return null;
            var m = new Material(LitShader()) { name = n };
            m.color = Color.white;
            m.mainTexture = baseMap; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", baseMap);
            var normal = Resources.Load<Texture2D>(Folder + "Tex/" + n + "_Normal");
            if (normal != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            var mask = Resources.Load<Texture2D>(Folder + "Tex/" + n + "_MaskMS");
            if (mask != null)
            {
                if (m.HasProperty("_MetallicGlossMap")) { m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                if (m.HasProperty("_OcclusionMap")) m.SetTexture("_OcclusionMap", mask);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);
            }
            return m;
        }

        /// <summary>Turns a URP Lit material into an alpha-blended one (glass, plastic, water).</summary>
        private static void MakeTransparent(Material m, float alpha)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color; c.a = alpha;
            m.color = c; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        internal static Material Material(string n)
        {
            if (Mats.TryGetValue(n, out var m) && m != null) return m;
            m = TexturedMaterial(n);
            if (m != null) { Mats[n] = m; return m; }
            Color c; float smooth = 0.3f, metal = 0f, transparent = -1f; bool fabric = false;
            switch (n)
            {
                case "olive_fabric": c = new Color(0.1f, 0.115f, 0.05f); smooth = 0.2f; fabric = true; break;
                case "olive_webbing": c = new Color(0.07f, 0.08f, 0.04f); smooth = 0.18f; fabric = true; break;
                case "black_fabric": c = new Color(0.012f, 0.012f, 0.014f); smooth = 0.22f; fabric = true; break;
                case "black_webbing": c = new Color(0.008f, 0.008f, 0.009f); smooth = 0.2f; fabric = true; break;
                case "lining": c = new Color(0.2f, 0.2f, 0.21f); smooth = 0.15f; fabric = true; break;
                case "zipper_metal": c = new Color(0.45f, 0.45f, 0.47f); smooth = 0.7f; metal = 0.9f; break;
                case "plastic_black": c = new Color(0.02f, 0.02f, 0.022f); smooth = 0.45f; break;
                case "steel": c = new Color(0.62f, 0.64f, 0.67f); smooth = 0.75f; metal = 0.95f; break;
                case "tin_metal": c = new Color(0.68f, 0.69f, 0.7f); smooth = 0.6f; metal = 0.9f; break;
                case "key_iron": c = new Color(0.16f, 0.15f, 0.14f); smooth = 0.45f; metal = 0.85f; break;
                case "pet_clear": c = new Color(0.82f, 0.9f, 0.95f); smooth = 0.95f; transparent = 0.22f; break;
                case "water": c = new Color(0.55f, 0.75f, 0.9f); smooth = 0.95f; transparent = 0.45f; break;
                case "small_plastic_torch_glass": c = new Color(0.85f, 0.9f, 0.95f); smooth = 0.95f; transparent = 0.3f; break;
                case "rope_tan": c = new Color(0.55f, 0.45f, 0.26f); smooth = 0.05f; break;
                case "wood": c = new Color(0.36f, 0.22f, 0.11f); smooth = 0.3f; break;
                case "bark": c = new Color(0.24f, 0.15f, 0.09f); smooth = 0.1f; break;
                case "rubber": c = new Color(0.025f, 0.025f, 0.025f); smooth = 0.15f; break;
                case "rock": c = new Color(0.4f, 0.39f, 0.37f); smooth = 0.1f; break;
                case "bottle_plastic": c = new Color(0.72f, 0.86f, 0.94f); smooth = 0.85f; break;
                case "cap_blue": c = new Color(0.1f, 0.35f, 0.75f); smooth = 0.5f; break;
                case "label_white": c = new Color(0.88f, 0.88f, 0.85f); smooth = 0.3f; break;
                case "torch_yellow": c = new Color(0.9f, 0.7f, 0.05f); smooth = 0.4f; break;
                case "lens": c = new Color(0.8f, 0.86f, 0.9f); smooth = 0.9f; break;
                case "tin_red": c = new Color(0.6f, 0.06f, 0.05f); smooth = 0.4f; break;
                case "tin_orange": c = new Color(0.82f, 0.36f, 0.06f); smooth = 0.4f; break;
                case "cloth": c = new Color(0.62f, 0.58f, 0.5f); smooth = 0.05f; break;
                case "bandage_white": c = new Color(0.85f, 0.84f, 0.8f); smooth = 0.1f; break;
                case "iron": c = new Color(0.14f, 0.13f, 0.12f); smooth = 0.4f; metal = 0.7f; break;
                case "micarta": c = new Color(0.05f, 0.045f, 0.04f); smooth = 0.35f; break;
                default: c = new Color(0.3f, 0.3f, 0.3f); Debug.LogWarning("[BackpackRig] unknown material name: " + n); break;
            }
            m = new Material(LitShader()) { name = n };
            m.color = c; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (n.StartsWith("black_") || n.StartsWith("olive_") || n == "plastic_black" || n == "rubber")
            {
                // black means black: no sky reflections or specular sheen washing it grey
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.04f);
            }
            if (fabric)
            {
                var albedo = Resources.Load<Texture2D>(Folder + "fabric_albedo");
                var normal = Resources.Load<Texture2D>(Folder + "fabric_normal");
                if (albedo != null && !n.StartsWith("black_") && !n.StartsWith("olive_")) { m.mainTexture = albedo; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo); m.mainTextureScale = new Vector2(6f, 6f); if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(6f, 6f)); }
                if (normal != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BumpMap", new Vector2(6f, 6f)); }
            }
            if (transparent >= 0f) MakeTransparent(m, transparent);
            Mats[n] = m;
            return m;
        }
    }
}
