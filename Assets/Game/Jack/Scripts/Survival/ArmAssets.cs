using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Loads Jack's first-person arms, the smartwatch and the open book from <c>Resources/TheWayOut/Arms</c> and puts them in
    /// front of the camera. The arms are cut from our Jack character model (forearm and hand, posed in Blender); the smartwatch is our own Blender model, strap bent round the wrist. Models carry small marker objects (WristPt, FingerPt,
    /// BackPt, Face*, Page*) so placement never depends on how the importer converted the axes.
    /// Credits: <c>Shared/Art/ThirdParty/CREDITS.md</c> and the in-game Credits screen.
    /// </summary>
    internal static class ArmAssets
    {
        private const string Folder = "TheWayOut/Arms/";
        private static Material _skin, _cloth, _watch, _glass, _screen, _leather, _paper;

        /// <summary>Instantiates a model from the Arms folder with our materials, parented to <paramref name="parent"/>.</summary>
        public static GameObject Spawn(string model, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(Folder + model);
            if (prefab == null) { Debug.LogWarning("Missing model Resources/" + Folder + model); return null; }
            var go = Object.Instantiate(prefab, parent, false);
            go.name = model;
            ViewModelLayer.Adopt(go, parent != null ? parent.GetComponentInParent<Camera>() : null);   // drawn over the world, never clipped by walls
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;   // posed fingers can leave the rest-pose bounds
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (n.StartsWith("Skin")) r.sharedMaterial = Skin();
                else if (n.StartsWith("Sleeve")) r.sharedMaterial = Cloth();
                else if (n.StartsWith("Watch_strap")) r.sharedMaterial = Strap();
                else if (n.StartsWith("Watch_screen")) r.sharedMaterial = Screen();
                else if (n.StartsWith("Watch")) r.sharedMaterial = Watch();
                else if (n.StartsWith("Cover") || n.StartsWith("Spine")) r.sharedMaterial = Leather();
                else if (n.StartsWith("Pages")) r.sharedMaterial = Paper();
            }
            return go;
        }

        public static Transform Anchor(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>
        /// Rotates and moves <paramref name="root"/> (already a child of the camera, identity) so the wrist sits at
        /// <paramref name="wrist"/>, the fingers point along <paramref name="forward"/> and the back of the hand faces
        /// <paramref name="up"/>. All three are in the parent's space.
        /// </summary>
        public static void PlaceArm(GameObject root, Vector3 wrist, Vector3 forward, Vector3 up)
        {
            var p = root.transform.parent;
            root.transform.localPosition = Vector3.zero; root.transform.localRotation = Quaternion.identity;
            Transform w = Anchor(root, "WristPt"), f = Anchor(root, "FingerPt"), b = Anchor(root, "BackPt");
            if (w == null || f == null || b == null) { root.transform.localPosition = wrist; return; }
            Vector3 w0 = p.InverseTransformPoint(w.position);
            Vector3 fwd0 = p.InverseTransformPoint(f.position) - w0;
            Vector3 up0 = p.InverseTransformPoint(b.position) - w0;
            Quaternion rot = Quaternion.LookRotation(forward, up) * Quaternion.Inverse(Quaternion.LookRotation(fwd0, up0));
            root.transform.localRotation = rot;
            root.transform.localPosition = wrist - rot * w0;
        }

        // ------------------------------------------------------------ materials

        private static Material Make(Color colour, float smooth, float metal, string baseMap, string normalMap, bool transparent = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader);
            m.SetColor("_BaseColor", colour); m.color = colour;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (baseMap != null)
            {
                var t = Resources.Load<Texture2D>(Folder + baseMap);
                if (t != null) { m.mainTexture = t; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); }
            }
            if (normalMap != null)
            {
                var n = Resources.Load<Texture2D>(Folder + normalMap);
                if (n != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            }
            if (transparent && m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
                m.SetOverrideTag("RenderType", "Transparent");
            }
            return m;
        }

        internal static Material SkinMat() => Skin();
        internal static Material ClothMat() => Cloth();

        private static Material Skin() => _skin != null ? _skin : _skin = Make(Color.white, 0.25f, 0f, "jack_skin", null);
        private static Material Cloth() => _cloth != null ? _cloth : _cloth = Make(new Color(0.16f, 0.17f, 0.15f), 0.1f, 0f, null, null);
        private static Material Watch() => _watch != null ? _watch : _watch = Make(new Color(0.6f, 0.61f, 0.63f), 0.7f, 0.9f, null, null);
        private static Material Strap() => _glass != null ? _glass : _glass = Make(new Color(0.05f, 0.05f, 0.055f), 0.25f, 0f, null, null);
        private static Material Screen() => _screen != null ? _screen : _screen = Make(new Color(0.01f, 0.01f, 0.012f), 0.95f, 0f, null, null);
        private static Material Leather() => _leather != null ? _leather : _leather = Make(new Color(0.35f, 0.5f, 0.52f), 0.3f, 0f, "book_leather", null);
        private static Material Paper() => _paper != null ? _paper : _paper = Make(new Color(0.78f, 0.84f, 0.86f), 0.05f, 0f, null, null);
    }
}
