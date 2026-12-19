using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The 3D rucksack in front of the camera and everything laid out on and in it. No input, no UI: <see cref="BackpackView"/> drives it.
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
        private const float OpenAngle = 118f;
        private const int InsideCols = 4;
        private const float TargetHeight = 0.52f;

        private sealed class Shown
        {
            public ItemDefinition Def;
            public Transform T;
            public Vector3 BasePos;
            public Quaternion BaseRot;
            public float Length;
            public bool Inside;
            public Renderer[] Renders;
        }

        public readonly Transform Root;
        private readonly Transform _bag;
        private Transform _flap;
        private Vector3 _up, _right, _front;      // bag-local directions
        private Quaternion _flapClosed, _flapOpen;
        private Light _fill;
        private int _insideTotal;
        private Vector3 _cMin, _cMax;
        private readonly Dictionary<string, Transform> _marks = new Dictionary<string, Transform>();
        private readonly List<Shown> _outside = new List<Shown>(), _inside = new List<Shown>();
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        public bool Ready { get; }
        public IReadOnlyList<ItemDefinition> Outside => Defs(_outside);
        public IReadOnlyList<ItemDefinition> Inside => Defs(_inside);

        /// <summary>The camera-space position/rotation the bag settles in when shut (front view) and when open and tilted towards the player.</summary>
        public static readonly Vector3 ClosedPos = new Vector3(0f, -0.02f, 0.8f), OpenPos = new Vector3(0f, -0.04f, 0.66f);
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
            _flap = Find("Flap");
            if (_flap == null || Find("M_Top") == null || Find("M_Right") == null || Find("M_Front") == null) { Debug.LogWarning("BackpackRig: Rucksack.fbx is missing its markers."); return; }

            Vector3 Local(string n) => _bag.InverseTransformPoint(Find(n).position);
            Vector3 b = Local("M_Base");
            _up = (Local("M_Top") - b).normalized; _right = (Local("M_Right") - b).normalized; _front = (Local("M_Front") - b).normalized;
            _cMin = Local("C_Min"); _cMax = Local("C_Max");

            // Face the pack towards the player (front marker to the camera, top up), centre it and scale it to a fixed height.
            var q = Quaternion.LookRotation(_front, _up);
            _bag.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(q);
            FitToView();

            // open the lid the way that swings its front edge up and over the back
            _flapClosed = _flap.localRotation;
            Vector3 probe = _front * 0.2f;
            Quaternion pos = Quaternion.AngleAxis(OpenAngle, _right), neg = Quaternion.AngleAxis(-OpenAngle, _right);
            _flapOpen = Vector3.Dot(pos * probe, _up) >= Vector3.Dot(neg * probe, _up) ? _flapClosed * pos : _flapClosed * neg;

            foreach (var r in _bag.GetComponentsInChildren<Renderer>(true)) { Skin(r); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            // A soft light so the black fabric reads in a dark cellar.
            var lg = new GameObject("Rucksack Light");
            lg.transform.SetParent(Root, false);
            lg.transform.localPosition = new Vector3(0.15f, 0.3f, -0.6f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.range = 3f; l.intensity = 0.55f; l.color = new Color(1f, 0.93f, 0.8f); l.shadows = LightShadows.None;
            var fg = new GameObject("Rucksack Fill");
            fg.transform.SetParent(Root, false);
            fg.transform.localPosition = new Vector3(0f, 0.4f, -0.35f);   // above and in front of the opening once the pack tilts
            _fill = fg.AddComponent<Light>();
            _fill.type = LightType.Point; _fill.range = 1.5f; _fill.intensity = 0f; _fill.color = new Color(1f, 0.97f, 0.9f); _fill.shadows = LightShadows.None;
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

        /// <summary>Lays out whatever Jack carries: outside places first (2 per kind), the rest inside.</summary>
        public void Refresh(IReadOnlyList<ItemDefinition> carried)
        {
            if (!Ready) return;
            foreach (var s in _outside) if (s.T != null) Object.Destroy(s.T.gameObject);
            foreach (var s in _inside) if (s.T != null) Object.Destroy(s.T.gameObject);
            _outside.Clear(); _inside.Clear();

            var used = new Dictionary<string, int>();
            _insideTotal = 0;
            { var pre = new Dictionary<string, int>(); foreach (var d in carried) { string pl = d.Carry ?? string.Empty; pre.TryGetValue(pl, out int pn); if (pl.Length > 0 && pn < SlotsPerPlace && Find("S_" + pl + "_" + (pn + 1)) != null) pre[pl] = pn + 1; else _insideTotal++; } }
            foreach (var def in carried)
            {
                string place = def.Carry ?? string.Empty;
                used.TryGetValue(place, out int n);
                bool outside = place.Length > 0 && n < SlotsPerPlace && Find("S_" + place + "_" + (n + 1)) != null;
                if (outside) { used[place] = n + 1; _outside.Add(Spawn(def, place, n + 1, -1)); }
                else _inside.Add(Spawn(def, null, 0, _inside.Count));
            }
        }

        private Shown Spawn(ItemDefinition def, string place, int slot, int insideIndex)
        {
            var go = LoadModel(def);
            var t = go.transform;
            t.SetParent(_bag, false);
            t.localScale = Vector3.one * Mathf.Max(0.05f, def.ModelScale);
            var rends = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends) { Skin(r); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            float len = Length(go, rends) / Mathf.Max(0.0001f, _bag.lossyScale.y);

            var s = new Shown { Def = def, T = t, Length = len, Inside = insideIndex >= 0, Renders = rends };
            Quaternion upRot = Quaternion.FromToRotation(Vector3.up, _up);
            if (insideIndex >= 0)
            {
                int perLayer = InsideCols * 3;
                int layer = insideIndex / perLayer, k = insideIndex % perLayer;
                int cols = Mathf.Clamp(_insideTotal, 1, InsideCols), rows = Mathf.Clamp(Mathf.CeilToInt(_insideTotal / (float)cols), 1, 3);
                int col = k % cols, row = (k / cols) % rows;
                float fx = (col + 0.5f) / cols, fy = (row + 0.5f) / rows;
                // inside the opening: x along _right, depth along _front (rows run back to front)
                Vector3 span = _cMax - _cMin;
                float sx = Vector3.Dot(span, _right), sf = Vector3.Dot(span, _front);
                float x0 = Vector3.Dot(_cMin, _right), f0 = Vector3.Dot(_cMin, _front), z = Vector3.Dot(_cMin, _up);
                float x = x0 + sx * fx, f = f0 + sf * fy;
                float poke = Mathf.Min(len, 0.11f) * (layer == 0 ? 1f : 0.55f);
                Vector3 pos = _right * x + _front * f + _up * (z - (len - poke));
                float jitter = (Mathf.Abs(def.Id.GetHashCode()) % 100) / 100f;
                Quaternion lean = Quaternion.AngleAxis((jitter - 0.5f) * 26f, _front) * Quaternion.AngleAxis(((jitter * 7f) % 1f - 0.5f) * 18f, _right);
                s.BasePos = pos; s.BaseRot = lean * upRot;
            }
            else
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

        private static GameObject LoadModel(ItemDefinition def)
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

        /// <summary>0 = shut, front view; 1 = lid back and the bag tilted towards the player. <paramref name="selected"/> is shown lifted out.</summary>
        public void Pose(float open, int selectedOutside, int selectedInside, float time)
        {
            if (!Ready) return;
            float e = open * open * (3f - 2f * open);
            Root.localPosition = Vector3.Lerp(ClosedPos, OpenPos, e);
            // tilt the top of the bag towards the camera (about the camera's x axis) as it opens
            Root.localRotation = Quaternion.Euler(Mathf.Lerp(ClosedEuler.x, -52f, e), 0f, 0f);
            _flap.localRotation = Quaternion.Slerp(_flapClosed, _flapOpen, Mathf.Clamp01(e * 1.3f));
            if (_fill != null) _fill.intensity = Mathf.Lerp(0f, 0.7f, e);
            for (int i = 0; i < _outside.Count; i++) Place(_outside[i], i == selectedOutside, time, 1f - e);
            for (int i = 0; i < _inside.Count; i++) Place(_inside[i], i == selectedInside, time, e);
        }

        private void Place(Shown s, bool selected, float time, float visible)
        {
            // outside items stay put while the bag opens; inside ones appear once the lid is mostly back
            bool show = !s.Inside || visible > 0.3f;
            foreach (var r in s.Renders) r.enabled = show;
            if (!show) return;
            float lift = selected ? (s.Inside ? 0.07f : 0.13f) : 0f;
            Quaternion spin = selected ? Quaternion.AngleAxis(Mathf.Sin(time * 1.4f) * 14f, _up) : Quaternion.identity;
            s.T.localPosition = Vector3.Lerp(s.T.localPosition, s.BasePos + _up * lift + (selected ? _front * (s.Inside ? 0.0f : 0.06f) : Vector3.zero), 0.35f);
            s.T.localRotation = Quaternion.Slerp(s.T.localRotation, spin * s.BaseRot, 0.35f);
        }

        /// <summary>Camera-space position just above the selected item, for its name label.</summary>
        public bool TryItemWorld(bool inside, int index, out Vector3 world)
        {
            var l = inside ? _inside : _outside;
            world = Vector3.zero;
            if (index < 0 || index >= l.Count) return false;
            var s = l[index];
            world = s.T.TransformPoint(Vector3.up * s.Length * 0.5f);
            return true;
        }

        public void SetVisible(bool v) { if (Root != null) Root.gameObject.SetActive(v); }
        public void Destroy() { if (Root != null) Object.Destroy(Root.gameObject); }

        // ------------------------------------------------------------------ materials

        private static void Skin(Renderer r)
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

        private static Material Material(string n)
        {
            if (Mats.TryGetValue(n, out var m) && m != null) return m;
            Color c; float smooth = 0.3f, metal = 0f; bool fabric = false;
            switch (n)
            {
                case "black_fabric": c = new Color(0.012f, 0.012f, 0.014f); smooth = 0.22f; fabric = true; break;
                case "black_webbing": c = new Color(0.008f, 0.008f, 0.009f); smooth = 0.2f; fabric = true; break;
                case "lining": c = new Color(0.2f, 0.2f, 0.21f); smooth = 0.15f; fabric = true; break;
                case "zipper_metal": c = new Color(0.45f, 0.45f, 0.47f); smooth = 0.7f; metal = 0.9f; break;
                case "plastic_black": c = new Color(0.02f, 0.02f, 0.022f); smooth = 0.45f; break;
                case "steel": c = new Color(0.62f, 0.64f, 0.67f); smooth = 0.75f; metal = 0.95f; break;
                case "tin_metal": c = new Color(0.68f, 0.69f, 0.7f); smooth = 0.6f; metal = 0.9f; break;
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
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader) { name = n };
            m.color = c; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (n.StartsWith("black_") || n == "plastic_black" || n == "rubber")
            {
                // black means black: no sky reflections or specular sheen washing it grey
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.04f);
            }
            if (fabric)
            {
                var albedo = Resources.Load<Texture2D>(Folder + "fabric_albedo");
                var normal = Resources.Load<Texture2D>(Folder + "fabric_normal");
                if (albedo != null && !n.StartsWith("black_")) { m.mainTexture = albedo; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo); m.mainTextureScale = new Vector2(6f, 6f); if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(6f, 6f)); }
                if (normal != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BumpMap", new Vector2(6f, 6f)); }
            }
            Mats[n] = m;
            return m;
        }
    }
}
