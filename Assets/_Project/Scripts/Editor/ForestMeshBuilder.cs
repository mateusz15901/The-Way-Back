using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Small procedural mesh writer used by <see cref="ForestRoadBuilder"/>: collects vertices with explicit
    /// normals and UVs into one submesh per material slot, under a movable local-to-world matrix, so many
    /// low-poly trees, plants and road parts can be merged into a few big static meshes.
    /// </summary>
    public class ForestMeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int>[] _tris;
        private Matrix4x4 _m = Matrix4x4.identity;

        public ForestMeshBuilder(int slots)
        {
            _tris = new List<int>[slots];
            for (int i = 0; i < slots; i++) _tris[i] = new List<int>();
        }

        public int VertexCount => _v.Count;
        public bool IsEmpty => _v.Count == 0;

        /// <summary>Local-to-world transform applied to everything added from now on.</summary>
        public Matrix4x4 Transform { get => _m; set => _m = value; }

        public int Vert(Vector3 p, Vector3 normal, Vector2 uv)
        {
            _v.Add(_m.MultiplyPoint3x4(p));
            _n.Add(_m.MultiplyVector(normal).normalized);
            _uv.Add(uv);
            return _v.Count - 1;
        }

        /// <summary>
        /// Adds a triangle. Winding is fixed up from the vertex normals, so callers don't have to get it right:
        /// Unity draws a face when its corners run clockwise as seen from the front, i.e. cross(b-a, c-a) faces the viewer.
        /// </summary>
        public void Tri(int slot, int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (Vector3.Dot(face, _n[a] + _n[b] + _n[c]) < 0f) { int t0 = b; b = c; c = t0; }
            var t = _tris[slot];
            t.Add(a); t.Add(b); t.Add(c);
        }

        public void Quad(int slot, int a, int b, int c, int d)
        {
            Tri(slot, a, b, c);
            Tri(slot, a, c, d);
        }

        /// <summary>
        /// Builds the mesh. Only slots that received triangles become submeshes; 'usedSlots' lists them in order,
        /// so the renderer's material array can be built to match.
        /// </summary>
        public Mesh ToMesh(string name, out List<int> usedSlots, bool recalculateNormals = false)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            usedSlots = new List<int>();
            for (int s = 0; s < _tris.Length; s++) if (_tris[s].Count > 0) usedSlots.Add(s);
            mesh.subMeshCount = usedSlots.Count;
            for (int i = 0; i < usedSlots.Count; i++) mesh.SetTriangles(_tris[usedSlots[i]], i, false);
            if (recalculateNormals) mesh.RecalculateNormals();
            mesh.RecalculateTangents(); // the real textures have normal maps, which need tangents
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ primitives (local space)

        private static void Basis(Vector3 axis, out Vector3 u, out Vector3 w)
        {
            Vector3 helper = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
            u = Vector3.Cross(axis, helper).normalized;
            w = Vector3.Cross(axis, u).normalized;
        }

        /// <summary>Tapered tube from a to b (no caps unless 'capTop').</summary>
        public void Cylinder(int slot, Vector3 a, Vector3 b, float ra, float rb, int sides, float vScale = 0.5f, bool capTop = false)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-4f) return;
            axis /= length;
            Basis(axis, out var u, out var w);
            int start = _v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float ang = i / (float)sides * Mathf.PI * 2f;
                Vector3 radial = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                Vert(a + radial * ra, radial, new Vector2(i / (float)sides, 0f));
                Vert(b + radial * rb, radial, new Vector2(i / (float)sides, length * vScale));
            }
            for (int i = 0; i < sides; i++)
            {
                int i0 = start + i * 2, i1 = i0 + 2;
                Quad(slot, i0, i0 + 1, i1 + 1, i1);
            }
            if (!capTop) return;
            int centre = Vert(b, axis, new Vector2(0.5f, 0.5f));
            int ring = _v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float ang = i / (float)sides * Mathf.PI * 2f;
                Vector3 radial = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                Vert(b + radial * rb, axis, new Vector2(0.5f + Mathf.Cos(ang) * 0.5f, 0.5f + Mathf.Sin(ang) * 0.5f));
            }
            for (int i = 0; i < sides; i++) Tri(slot, centre, ring + i + 1, ring + i);
        }

        /// <summary>A drooping conifer branch tier: cone from a jagged ring up to an apex, with an underside.</summary>
        public void Skirt(int slot, Vector3 centre, float radius, float height, float droop, int sides, System.Random rng, float jitter)
        {
            Vector3 apex = centre + Vector3.up * height;
            int ringStart = _v.Count;
            var ring = new Vector3[sides + 1];
            for (int i = 0; i <= sides; i++)
            {
                int k = i % sides;
                float ang = (k + (float)rng.NextDouble() * 0.3f) / sides * Mathf.PI * 2f;
                float r = radius * (1f + ((float)rng.NextDouble() * 2f - 1f) * jitter);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                ring[i] = i == sides ? ring[0] : centre + dir * r - Vector3.up * droop * (0.8f + 0.4f * (float)rng.NextDouble());
                Vector3 normal = (dir * height + Vector3.up * r).normalized;
                Vert(ring[i], normal, new Vector2(i / (float)sides * 2f, 0f));
            }
            int apexStart = _v.Count;
            for (int i = 0; i < sides; i++)
            {
                float ang = (i + 0.5f) / sides * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vert(apex, (dir * 0.4f + Vector3.up).normalized, new Vector2((i + 0.5f) / sides * 2f, 1f));
            }
            for (int i = 0; i < sides; i++) Tri(slot, ringStart + i, apexStart + i, ringStart + i + 1);

            // Underside, so the tier doesn't look hollow from below.
            int under = Vert(centre - Vector3.up * droop * 0.4f, Vector3.down, new Vector2(0.5f, 0.5f));
            int underRing = _v.Count;
            for (int i = 0; i <= sides; i++) Vert(ring[i], Vector3.down, new Vector2(i / (float)sides, 0f));
            for (int i = 0; i < sides; i++) Tri(slot, under, underRing + i, underRing + i + 1);
        }

        /// <summary>Lumpy ellipsoid (bushes, rocks).</summary>
        public void Blob(int slot, Vector3 centre, Vector3 radii, int rings, int segments, System.Random rng, float jitter)
        {
            int start = _v.Count;
            var noise = new float[(rings + 1) * (segments + 1)];
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s <= segments; s++)
                    noise[r * (segments + 1) + s] = s == segments ? noise[r * (segments + 1)] : 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter;
            for (int r = 0; r <= rings; r++)
            {
                float phi = r / (float)rings * Mathf.PI;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = s / (float)segments * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    float k = r == 0 || r == rings ? 1f : noise[r * (segments + 1) + s];
                    Vector3 p = centre + Vector3.Scale(dir, radii) * k;
                    Vert(p, dir, new Vector2(s / (float)segments * 2f, r / (float)rings));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    int a = start + r * (segments + 1) + s;
                    int b = a + segments + 1;
                    Quad(slot, a, a + 1, b + 1, b);
                }
        }

        /// <summary>Box with its own face normals and 0..1 UVs on each face.</summary>
        public void Box(int slot, Vector3 centre, Quaternion rotation, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 n = axes[a] * sign;
                    Vector3 u = axes[(a + 1) % 3], v = axes[(a + 2) % 3];
                    if (sign < 0) { var t = u; u = v; v = t; }
                    Vector3 c = centre + rotation * Vector3.Scale(n, h);
                    Vector3 du = rotation * Vector3.Scale(u, h), dv = rotation * Vector3.Scale(v, h);
                    Vector3 rn = rotation * n;
                    int i0 = Vert(c - du - dv, rn, new Vector2(0, 0));
                    int i1 = Vert(c + du - dv, rn, new Vector2(1, 0));
                    int i2 = Vert(c + du + dv, rn, new Vector2(1, 1));
                    int i3 = Vert(c - du + dv, rn, new Vector2(0, 1));
                    Quad(slot, i0, i3, i2, i1);
                }
        }

        /// <summary>
        /// Flat card, 'right' x 'up' around its bottom-centre 'origin', UV (0,0) bottom-left to (1,1) top-right,
        /// front face on the side 'normal' points to.
        /// </summary>
        public void Card(int slot, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal) =>
            Card(slot, origin, right, up, normal, new Rect(0f, 0f, 1f, 1f));

        /// <summary>Flat card as above, showing only the 'uv' part of the texture (one cell of an atlas).</summary>
        public void Card(int slot, Vector3 origin, Vector3 right, Vector3 up, Vector3 normal, Rect uv)
        {
            int a = Vert(origin - right * 0.5f, normal, new Vector2(uv.xMin, uv.yMin));
            int b = Vert(origin + right * 0.5f, normal, new Vector2(uv.xMax, uv.yMin));
            int c = Vert(origin + right * 0.5f + up, normal, new Vector2(uv.xMax, uv.yMax));
            int d = Vert(origin - right * 0.5f + up, normal, new Vector2(uv.xMin, uv.yMax));
            Quad(slot, a, b, c, d);
        }

        /// <summary>An arching frond strip from 'origin' along 'dir' (horizontal), 'segments' long pieces, lit as if facing up.</summary>
        public void Frond(int slot, Vector3 origin, Vector3 dir, float length, float width, float arch, int segments)
        {
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * (width * 0.5f);
            int prevL = -1, prevR = -1;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                // Rises, then droops towards the tip.
                Vector3 p = origin + dir * (length * t) + Vector3.up * (arch * Mathf.Sin(t * Mathf.PI * 0.85f) - arch * 0.35f * t * t);
                int l = Vert(p - side, Vector3.up, new Vector2(0f, t));
                int r = Vert(p + side, Vector3.up, new Vector2(1f, t));
                if (i > 0)
                {
                    Quad(slot, prevL, l, r, prevR); // one face; the material is two-sided
                }
                prevL = l; prevR = r;
            }
        }
    }
}
