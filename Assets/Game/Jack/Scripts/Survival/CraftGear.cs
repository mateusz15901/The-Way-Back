using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The crafting gear lying on the blanket: a dark metal cog that glows amber and turns slowly while what is laid out on the mat completes a recipe, and goes quiet
    /// otherwise. Built in code (a toothed disc with a hole); <see cref="Lit"/> switches the glow.
    /// </summary>
    public sealed class CraftGear : MonoBehaviour
    {
        private const int Teeth = 12;
        private Material _mat;
        private Light _light;
        private float _glow, _spin;
        public bool Lit { get; set; }
        public bool Hot { get; set; }

        public static CraftGear Create(Transform parent, Vector3 localPos, float size)
        {
            var go = new GameObject("Crafting Gear", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var gear = go.AddComponent<CraftGear>();
            go.GetComponent<MeshFilter>().sharedMesh = BuildMesh(size * 0.5f);
            var shader = Shader.Find("Universal Render Pipeline/Lit"); if (shader == null) shader = Shader.Find("Standard");
            gear._mat = new Material(shader) { name = "craft_gear" };
            var c = new Color(0.2f, 0.19f, 0.18f); gear._mat.color = c; if (gear._mat.HasProperty("_BaseColor")) gear._mat.SetColor("_BaseColor", c);
            if (gear._mat.HasProperty("_Metallic")) gear._mat.SetFloat("_Metallic", 0.85f);
            if (gear._mat.HasProperty("_Smoothness")) gear._mat.SetFloat("_Smoothness", 0.55f);
            gear._mat.EnableKeyword("_EMISSION");
            go.GetComponent<MeshRenderer>().sharedMaterial = gear._mat;
            var lg = new GameObject("Gear Light"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            gear._light = lg.AddComponent<Light>();
            gear._light.type = LightType.Point; gear._light.range = 0.55f; gear._light.intensity = 0f; gear._light.color = new Color(1f, 0.7f, 0.25f); gear._light.shadows = LightShadows.None;
            return gear;
        }

        private void Update()
        {
            _glow = Mathf.MoveTowards(_glow, Lit ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (_glow > 0.01f) _spin += Time.unscaledDeltaTime * 22f * _glow;
            transform.localRotation = Quaternion.Euler(0f, _spin, 0f);
            float pulse = Lit ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f) : 0f;
            float e = (_glow * 0.85f * pulse) + (Hot ? 0.35f : 0f);
            _mat.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.15f) * e);
            if (_light != null) _light.intensity = _glow * 0.45f * pulse;
        }

        private static Mesh BuildMesh(float r)
        {
            const int n = Teeth * 4, hole = 28; float t = 0.03f, inner = r * 0.8f, h = r * 0.3f;
            var outline = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                int k = i % 4; float a = i / (float)n * Mathf.PI * 2f, rad = (k == 1 || k == 2) ? r : inner;
                outline[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
            }
            var v = new List<Vector3>(); var tri = new List<int>();
            // top face: outline ring to hole ring
            int top0 = v.Count;
            for (int i = 0; i < n; i++) v.Add(new Vector3(outline[i].x, t, outline[i].y));
            int topH = v.Count;
            for (int i = 0; i < hole; i++) { float a = i / (float)hole * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Cos(a) * h, t, Mathf.Sin(a) * h)); }
            for (int i = 0; i < n; i++)
            {
                float f = i / (float)n * hole; int h0 = topH + Mathf.FloorToInt(f) % hole, h1 = topH + (Mathf.FloorToInt(f) + 1) % hole;
                int o0 = top0 + i, o1 = top0 + (i + 1) % n;
                tri.AddRange(new[] { o0, h0, o1 });
                tri.AddRange(new[] { o1, h0, h1 });
            }
            // outer wall
            int w0 = v.Count;
            for (int i = 0; i < n; i++) { v.Add(new Vector3(outline[i].x, t, outline[i].y)); v.Add(new Vector3(outline[i].x, 0f, outline[i].y)); }
            for (int i = 0; i < n; i++) { int a = w0 + i * 2, b = w0 + ((i + 1) % n) * 2; tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
            var m = new Mesh { name = "Craft Gear" };
            m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            // make sure the top faces up
            if (m.normals[0].y < 0f) { var tr = m.triangles; for (int i = 0; i < tr.Length; i += 3) { int q = tr[i]; tr[i] = tr[i + 1]; tr[i + 1] = q; } m.triangles = tr; m.RecalculateNormals(); }
            return m;
        }
    }
}
