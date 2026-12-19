using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// A faint outline round whatever the player is looking at and can use. For each mesh of the focused object a hidden copy is added that draws only a thin
    /// inflated rim (shader <c>TheWayOut/InteractOutline</c>, loaded from Resources). Set it when focus changes; Set(null) removes it. Cheap: a few extra
    /// draws for one object at a time, no post-processing.
    /// </summary>
    public static class InteractOutline
    {
        private const string ShaderPath = "TheWayOut/Shaders/InteractOutline";
        private const float WorldWidth = 0.007f;       // rim thickness in metres
        private const int MaxMeshes = 14;              // do not outline huge composite objects

        private static readonly List<GameObject> Hulls = new List<GameObject>();
        private static Shader _shader;
        private static GameObject _current;

        public static void Set(GameObject target)
        {
            if (_current == target && (target == null || Hulls.Count > 0)) return;
            Clear();
            _current = target;
            if (target == null) return;
            if (_shader == null) _shader = Resources.Load<Shader>(ShaderPath);
            if (_shader == null || !_shader.isSupported) return;

            var filters = target.GetComponentsInChildren<MeshFilter>(false);
            if (filters.Length == 0 || filters.Length > MaxMeshes) return;
            foreach (var mf in filters)
            {
                if (mf.sharedMesh == null || mf.name == "Outline Hull") continue;
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled) continue;
                var go = new GameObject("Outline Hull") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(mf.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var hull = go.AddComponent<MeshRenderer>();
                hull.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                hull.receiveShadows = false;
                Vector3 s = mf.transform.lossyScale;
                float avg = Mathf.Max(0.0001f, (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f);
                var mats = new Material[mf.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = new Material(_shader) { hideFlags = HideFlags.DontSave };
                    m.SetFloat("_Width", WorldWidth / avg);
                    m.SetColor("_Color", new Color(0.95f, 0.9f, 0.78f, 0.4f));
                    mats[i] = m;
                }
                hull.sharedMaterials = mats;
                Hulls.Add(go);
            }
        }

        public static void Clear()
        {
            foreach (var go in Hulls)
            {
                if (go == null) continue;
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) foreach (var m in r.sharedMaterials) if (m != null) Object.Destroy(m);
                Object.Destroy(go);
            }
            Hulls.Clear();
            _current = null;
        }
    }
}
