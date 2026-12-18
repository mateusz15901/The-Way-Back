using System.Collections.Generic;
using UnityEngine;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        /// <summary>How much bigger (in plan) the built house is than the layout numbers in this builder.</summary>
        public const float Grow = 1.3f;

        private static Warp1D _wx = Warp1D.Identity, _wz = Warp1D.Identity;

        /// <summary>
        /// Maps a point from the layout coordinates used in this builder to where it ended up after the house was enlarged.
        /// Other builders that place things in scene 07 by position (the bark triggers, the inspection cameras) go through this.
        /// </summary>
        public static Vector3 Warp(Vector3 p) => new Vector3(_wx.Eval(p.x), p.y, _wz.Eval(p.z));

        private static float Wx(float x) => _wx.Eval(x);
        private static float Wz(float z) => _wz.Eval(z);

        /// <summary>
        /// A 1-D stretch of the house: wall thicknesses and door/window openings keep their size (slope 1) and everything
        /// between them stretches so that the whole range lo..hi becomes <see cref="Grow"/> times as long. Outside the range
        /// it is a plain shift, so the yard keeps its distance from the walls.
        /// </summary>
        private readonly struct Warp1D
        {
            private readonly float _lo, _hi, _k;
            private readonly Vector2[] _keep;

            public static readonly Warp1D Identity = new Warp1D(0f, 0f, 0f, new Vector2[0]);

            private Warp1D(float lo, float hi, float k, Vector2[] keep) { _lo = lo; _hi = hi; _k = k; _keep = keep; }

            public static Warp1D Build(float lo, float hi, IEnumerable<Vector2> zones, float grow)
            {
                var list = new List<Vector2>();
                foreach (var z in zones)
                {
                    float a = Mathf.Max(lo, z.x), b = Mathf.Min(hi, z.y);
                    if (b > a) list.Add(new Vector2(a, b));
                }
                list.Sort((p, q) => p.x.CompareTo(q.x));
                var merged = new List<Vector2>();
                foreach (var z in list)
                {
                    if (merged.Count > 0 && z.x <= merged[merged.Count - 1].y)
                        merged[merged.Count - 1] = new Vector2(merged[merged.Count - 1].x, Mathf.Max(merged[merged.Count - 1].y, z.y));
                    else merged.Add(z);
                }
                float kept = 0f;
                foreach (var z in merged) kept += z.y - z.x;
                float stretchable = Mathf.Max(0.1f, hi - lo - kept);
                return new Warp1D(lo, hi, (grow - 1f) * (hi - lo) / stretchable, merged.ToArray());
            }

            public float Eval(float x)
            {
                if (_k == 0f || x <= _lo) return x;
                float xc = Mathf.Min(x, _hi);
                float kept = 0f;
                foreach (var z in _keep)
                {
                    if (z.x >= xc) break;
                    kept += Mathf.Min(z.y, xc) - z.x;
                }
                return x + _k * (xc - _lo - kept);
            }

            /// <summary>The shift inside the keep zone that overlaps [a, b] (grown by <paramref name="near"/>) closest to <paramref name="c"/>, if any.</summary>
            public bool ZoneShift(float a, float b, float c, float near, out float shift)
            {
                shift = 0f;
                float best = float.MaxValue;
                bool found = false;
                if (_keep == null) return false;
                foreach (var z in _keep)
                {
                    if (b < z.x - near || a > z.y + near) continue;
                    float d = Mathf.Abs((z.x + z.y) * 0.5f - c);
                    if (d >= best) continue;
                    best = d;
                    float mid = (z.x + z.y) * 0.5f;
                    shift = Eval(mid) - mid;
                    found = true;
                }
                return found;
            }
        }

        // ------------------------------------------------------------------ the enlarging pass

        /// <summary>
        /// Enlarges everything built so far under <paramref name="roots"/> in plan (x and z; heights stay). Slabs (walls, floors,
        /// treads, skirting) and plain box colliders (triggers, checkpoints) are re-cut so their edges land on the warped
        /// coordinates; rails are re-stretched between their warped ends; every other object (models, doors, lamps, pickups,
        /// the player) is moved, never resized. Objects standing on or touching each other move together, and anything
        /// against a wall or in an opening keeps its distance to it.
        /// </summary>
        private static void EnlargeHouse(params Transform[] roots)
        {
            float lo = X0 - Out, hiX = X1 + Out, loZ = Z0 - Out, hiZ = Z1 + Out;
            _wx = Warp1D.Build(lo, hiX, KeepX, Grow);
            _wz = Warp1D.Build(loZ, hiZ, KeepZ, Grow);

            Physics.SyncTransforms();
            var slabs = new List<GameObject>();
            var boxes = new List<GameObject>();
            var rails = new List<GameObject>();
            var rigid = new List<GameObject>();
            foreach (var r in roots)
                for (int i = 0; i < r.childCount; i++) Classify(r.GetChild(i).gameObject, slabs, boxes, rails, rigid);

            // Rigid objects: work out the shift of each cluster first (from the old positions), then move.
            var bounds = new Bounds[rigid.Count];
            var solid = new bool[rigid.Count];
            for (int i = 0; i < rigid.Count; i++)
            {
                bounds[i] = BoundsOf(rigid[i], out bool has);
                solid[i] = has && bounds[i].size.y > 0.05f;
            }
            var parent = new int[rigid.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int i = 0; i < rigid.Count; i++)
            {
                if (!solid[i]) continue;
                var bi = bounds[i];
                bi.Expand(0.02f);
                for (int j = i + 1; j < rigid.Count; j++)
                    if (solid[j] && bi.Intersects(bounds[j])) parent[Find(i)] = Find(j);
            }
            var cluster = new Dictionary<int, Bounds>();
            for (int i = 0; i < rigid.Count; i++)
            {
                int c = Find(i);
                if (cluster.TryGetValue(c, out var b)) { b.Encapsulate(bounds[i]); cluster[c] = b; }
                else cluster[c] = bounds[i];
            }
            var shifts = new Vector3[rigid.Count];
            for (int i = 0; i < rigid.Count; i++)
            {
                var b = cluster[Find(i)];
                shifts[i] = new Vector3(AxisShift(_wx, b.min.x, b.max.x, b.center.x), 0f, AxisShift(_wz, b.min.z, b.max.z, b.center.z));
            }

            foreach (var go in slabs)
            {
                var b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 c = go.transform.position, min = c + b.min, max = c + b.max;
                Vector3 nMin = new Vector3(Wx(min.x), min.y, Wz(min.z)), nMax = new Vector3(Wx(max.x), max.y, Wz(max.z));
                ResizeSlab(go, (nMin + nMax) * 0.5f, nMax - nMin);
            }
            foreach (var go in boxes)
            {
                var t = go.transform;
                var box = go.GetComponent<BoxCollider>();
                Vector3 c = t.TransformPoint(box.center);
                Vector3 half = Vector3.Scale(box.size, t.lossyScale) * 0.5f;
                Vector3 min = c - half, max = c + half;
                Vector3 nMin = new Vector3(Wx(min.x), min.y, Wz(min.z)), nMax = new Vector3(Wx(max.x), max.y, Wz(max.z));
                t.position += (nMin + nMax) * 0.5f - c;
                var s = t.lossyScale;
                box.size = new Vector3((nMax.x - nMin.x) / s.x, box.size.y, (nMax.z - nMin.z) / s.z);
            }
            foreach (var go in rails)
            {
                var t = go.transform;
                Vector3 up = t.up * t.localScale.y;
                Vector3 a = Warp(t.position - up), b = Warp(t.position + up);
                t.position = (a + b) * 0.5f;
                t.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                t.localScale = new Vector3(t.localScale.x, (b - a).magnitude * 0.5f, t.localScale.z);
            }
            for (int i = 0; i < rigid.Count; i++)
            {
                rigid[i].transform.position += shifts[i];
                foreach (var l in rigid[i].GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Point) l.range *= 1.15f;
            }
            Physics.SyncTransforms();
            Debug.Log($"[JackHouse] House enlarged x{Grow}: {slabs.Count} slabs, {boxes.Count} boxes, {rails.Count} rails, {rigid.Count} objects ({cluster.Count} groups) moved.");
        }

        /// <summary>Invisible ramps over both flights (from the warped tread ends), so the player glides up instead of snagging.</summary>
        private static void BuildStairRamps()
        {
            var cellar = GameObject.Find("Cellar Stairs");
            if (cellar != null)
            {
                // Nosing line: from the floor one run before the first riser up to the last tread's nosing (y -0.2), centre of the flight.
                Vector3 foot = Warp(new Vector3(CellarStairFoot - CellarRun, BY, 6.7f));
                Vector3 head = Warp(new Vector3(CellarStairTop - CellarRun, BY + CellarRise * (CellarSteps - 1), 6.7f));
                StairRamp(cellar.transform, "Cellar Stair Ramp", foot, head, Wz(7.2f) - Wz(6.2f), Vector3.forward);
            }
            var house = GameObject.Find("House Stairs");
            if (house != null)
            {
                float xc = HouseStairHole.center.x, z0 = HouseStairHole.yMin, z1 = HouseStairHole.yMax;
                Vector3 foot = Warp(new Vector3(xc, 0f, z0)), head = Warp(new Vector3(xc, 15 * 0.175f, z1));
                StairRamp(house.transform, "House Stair Ramp", foot, head, Wx(HouseStairHole.xMax) - Wx(HouseStairHole.xMin), Vector3.right);
            }
        }

        private static float AxisShift(Warp1D w, float a, float b, float c)
        {
            // Against a wall or in an opening: keep the distance to it. Otherwise follow the centre.
            if (w.ZoneShift(a, b, c, 0.35f, out float s)) return s;
            return w.Eval(c) - c;
        }

        private static void Classify(GameObject go, List<GameObject> slabs, List<GameObject> boxes, List<GameObject> rails, List<GameObject> rigid)
        {
            var t = go.transform;
            var comps = go.GetComponents<Component>();
            bool pureGroup = comps.Length == 1 && t.childCount > 0 && t.localPosition.sqrMagnitude < 1e-8f
                             && Quaternion.Angle(t.localRotation, Quaternion.identity) < 0.01f && (t.localScale - Vector3.one).sqrMagnitude < 1e-8f;
            if (pureGroup)
            {
                for (int i = 0; i < t.childCount; i++) Classify(t.GetChild(i).gameObject, slabs, boxes, rails, rigid);
                return;
            }
            if (IsSlab(go) && t.childCount == 0) { slabs.Add(go); return; }
            var mf = go.GetComponent<MeshFilter>();
            if (go.name.Contains("Rail") && !go.name.Contains("Post") && mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Cylinder")
                && t.childCount == 0) { rails.Add(go); return; }
            if (t.childCount == 0 && go.GetComponent<Renderer>() == null && go.GetComponents<Collider>().Length == 1 && go.GetComponent<BoxCollider>() != null
                && Quaternion.Angle(t.rotation, Quaternion.identity) < 0.01f) { boxes.Add(go); return; }
            rigid.Add(go);
        }

        private static Bounds BoundsOf(GameObject go, out bool has)
        {
            has = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }
            if (has) return b;
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (!has) { b = c.bounds; has = true; } else b.Encapsulate(c.bounds);
            }
            return b;
        }
    }
}
