using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Builds the camo blanket: a quilted, rounded-corner rectangle (<see cref="BlanketLayout.Width"/> x <see cref="BlanketLayout.Depth"/>) with soft puffs between
    /// the stitched seams and a thin rolled edge. The multicam pattern and the seams come from <c>Resources/TheWayOut/Blanket/camo_albedo.png</c> and
    /// <c>camo_normal.png</c> (made by <c>Art/Blanket/Source~/build_camo.py</c>); the mesh puffs follow the same wave grid so the light catches them.
    /// Local space: x right, z away from the player, the top of the cloth at y = <see cref="Thickness"/>.
    /// </summary>
    public static class BlanketMesh
    {
        public const float Thickness = 0.02f, Radius = 0.17f;
        private const int Rings = 70, Outline = 220;
        
        public static GameObject Create(Transform parent)
        {
            var go = new GameObject("Camo Blanket", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = BuildMesh();
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = MakeMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            return go;
        }

        /// <summary>The forest floor round the blanket, a big flat quad a little below it.</summary>
        public static GameObject CreateGround(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Forest Floor"; Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -0.001f, 0f); go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); go.transform.localScale = new Vector3(14f, 14f, 1f);
            var shader = Shader.Find("Universal Render Pipeline/Lit"); if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = "blanket_ground" };
            var albedo = Resources.Load<Texture2D>("TheWayOut/Blanket/ground_BaseColor"); var normal = Resources.Load<Texture2D>("TheWayOut/Blanket/ground_Normal");
            var tint = new Color(0.55f, 0.5f, 0.45f);
            m.color = tint; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (albedo != null) { m.mainTexture = albedo; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo); m.mainTextureScale = new Vector2(10f, 10f); if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(10f, 10f)); }
            if (normal != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BumpMap", new Vector2(10f, 10f)); }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        private static Material MakeMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = "camo_blanket" };
            var albedo = Resources.Load<Texture2D>("TheWayOut/Blanket/camo_albedo");
            var normal = Resources.Load<Texture2D>("TheWayOut/Blanket/camo_normal");
            var tintC = new Color(0.8f, 0.78f, 0.72f); m.color = tintC; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tintC);
            if (albedo != null) { m.mainTexture = albedo; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo); }
            else { var c = new Color(0.55f, 0.5f, 0.33f); m.color = c; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); Debug.LogWarning("Blanket: camo_albedo missing (Git LFS pointer?)."); }
            if (normal != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.0f); }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f);   // ripstop nylon has a faint sheen
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        /// <summary>
        /// Height of the cloth's surface above its flat top: soft quilted pillows about 22 cm across with slightly wandering seams, a few long drape wrinkles, and a
        /// little fine noise, so the light rakes across it like real padded cloth. Metres.
        /// </summary>
        private static float Puff(float x, float z)
        {
            float u = (x + 0.018f * Mathf.Sin(z * 9f)) / 0.22f, v = (z + 0.018f * Mathf.Sin(x * 7f)) / 0.21f;
            float a = Mathf.Sin(Mathf.PI * u), b = Mathf.Sin(Mathf.PI * v);
            float pillow = Mathf.Pow(Mathf.Clamp01(a * a * b * b), 0.65f) * 0.0085f;
            float wrinkle = 0.0035f * Mathf.Sin(x * 3.1f + 1.3f * Mathf.Sin(z * 1.7f)) * Mathf.Sin(z * 2.3f + 0.5f) + 0.0018f * Mathf.Sin((x * 1.7f - z * 2.9f) * 4f);
            float noise = 0.0008f * (Mathf.PerlinNoise(x * 23f + 4f, z * 23f + 9f) - 0.5f);
            return pillow + wrinkle + noise;
        }

        private static Mesh BuildMesh()
        {
            float hw = BlanketLayout.Width * 0.5f, hd = BlanketLayout.Depth * 0.5f;
            var outline = new Vector2[Outline];
            for (int i = 0; i < Outline; i++) outline[i] = RoundedRect(i / (float)Outline, hw, hd, Radius);

            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector2 UV(float x, float z) => new Vector2(x / BlanketLayout.Width + 0.5f, z / BlanketLayout.Depth + 0.5f);
            void Add(float x, float y, float z) { verts.Add(new Vector3(x, y, z)); uvs.Add(UV(x, z)); }

            // side wall: the ground edge, then the top edge, rolled slightly down
            for (int i = 0; i < Outline; i++) Add(outline[i].x, 0f, outline[i].y);
            // top rings from the edge (ring 0) to the middle
            for (int k = 0; k <= Rings; k++)
            {
                float t = 1f - k / (float)Rings * 0.97f;
                for (int i = 0; i < Outline; i++)
                {
                    float x = outline[i].x * t, z = outline[i].y * t;
                    float edge = Mathf.Clamp01(k / 2f);   // the outer two rings roll down to the edge
                    Add(x, Thickness - 0.006f * (1f - edge) + Puff(x, z) * edge, z);
                }
            }
            int centre = verts.Count; Add(0f, Thickness + Puff(0f, 0f), 0f);

            // wall (ring -1 = ground edge) to ring 0
            for (int i = 0; i < Outline; i++)
            {
                int a = i, b = (i + 1) % Outline, c = Outline + i, d = Outline + (i + 1) % Outline;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            for (int k = 0; k < Rings; k++)
                for (int i = 0; i < Outline; i++)
                {
                    int r0 = Outline * (1 + k), r1 = Outline * (2 + k), j = (i + 1) % Outline;
                    tris.AddRange(new[] { r0 + i, r1 + i, r0 + j, r0 + j, r1 + i, r1 + j });
                }
            int last = Outline * (1 + Rings);
            for (int i = 0; i < Outline; i++) tris.AddRange(new[] { last + i, centre, last + (i + 1) % Outline });

            var mesh = new Mesh { name = "Camo Blanket" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            // if the winding came out downwards, flip it
            if (mesh.normals[Outline + Outline * 4].y < 0f) { var t = mesh.triangles; for (int i = 0; i < t.Length; i += 3) { int q = t[i]; t[i] = t[i + 1]; t[i + 1] = q; } mesh.triangles = t; mesh.RecalculateNormals(); mesh.RecalculateTangents(); }
            return mesh;
        }

        /// <summary>Point on the rounded rectangle's outline, <paramref name="f"/> = 0..1 once round, starting at the right-hand end of the near edge.</summary>
        private static Vector2 RoundedRect(float f, float hw, float hd, float r)
        {
            float sx = hw - r, sz = hd - r;
            float arc = Mathf.PI * 0.5f * r, lx = 2f * sx, lz = 2f * sz;
            float total = 2f * lx + 2f * lz + 4f * arc, s = f * total;
            // walk: near edge (right to left), bottom-left arc... we simply go anticlockwise viewed from above
            // 1. near edge from the middle going left is not needed: start at (sx, -hd) and go along +x
            float[] seg = { lx, arc, lz, arc, lx, arc, lz, arc };
            for (int i = 0; i < seg.Length; i++)
            {
                if (s <= seg[i] || i == seg.Length - 1)
                {
                    float u = seg[i] > 0f ? Mathf.Clamp01(s / seg[i]) : 0f;
                    switch (i)
                    {
                        case 0: return new Vector2(-sx + lx * u, -hd);                         // near edge, left to right
                        case 1: { float a = -Mathf.PI * 0.5f + u * Mathf.PI * 0.5f; return new Vector2(sx + Mathf.Cos(a) * r, -sz + Mathf.Sin(a) * r); }
                        case 2: return new Vector2(hw, -sz + lz * u);                           // right edge, near to far
                        case 3: { float a = u * Mathf.PI * 0.5f; return new Vector2(sx + Mathf.Cos(a) * r, sz + Mathf.Sin(a) * r); }
                        case 4: return new Vector2(sx - lx * u, hd);                            // far edge, right to left
                        case 5: { float a = Mathf.PI * 0.5f + u * Mathf.PI * 0.5f; return new Vector2(-sx + Mathf.Cos(a) * r, sz + Mathf.Sin(a) * r); }
                        case 6: return new Vector2(-hw, sz - lz * u);                           // left edge, far to near
                        default: { float a = Mathf.PI + u * Mathf.PI * 0.5f; return new Vector2(-sx + Mathf.Cos(a) * r, -sz + Mathf.Sin(a) * r); }
                    }
                }
                s -= seg[i];
            }
            return Vector2.zero;
        }
    }
}
