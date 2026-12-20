using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayBack.Chapter01;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Generates the 01_TheDrive environment: a winding two-lane road through dense conifer forest at night.
    /// Road centre line with real bends and gentle hills (<see cref="RoadPath"/>), wet asphalt with lines,
    /// puddles and a muddy ditch, forest floor rising into banks, spruce and dead trees, ferns, grass, bushes,
    /// rocks and logs, roadside marker posts and bend chevrons. Road and ground are chunked meshes; plants are a few
    /// template meshes drawn thousands of times by <see cref="InstancedScatter"/>. All meshes are saved in one asset
    /// (Art/Generated/01_TheDrive/ForestRoad.asset, regenerated with the scene) so the scene file stays small.
    /// Deterministic: the same seed and crash distance give the same road.
    /// </summary>
    public static class ForestRoadBuilder
    {
        public const float RoadHalfWidth = 3.5f;
        public const float LaneOffset = 1.75f;
        public const string AssetFolder = ProjectPaths.Root + "/Art/Generated/01_TheDrive";
        public const string AssetPath = AssetFolder + "/ForestRoad.asset";

        private const float Spacing = 1f;
        private const float ChunkLength = 40f;
        private const float ForestDepth = 48f;

        // Scatter material slots.
        private const int Bark = 0, Needles = 1, Undergrowth = 2, Fern = 3, Grass = 4, Rock = 5, Branch = 6, ScatterSlots = 7;
        // Road material slots.
        private const int Asphalt = 0, Shoulder = 1, Lines = 2, Puddle = 3, Post = 4, Reflector = 5, Chevron = 6, RoadSlots = 7;
        // Ground material slots.
        private const int Mud = 0, Floor = 1, GroundSlots = 2;

        /// <summary>The bend where the car leaves the road, and what to keep clear for the slide.</summary>
        public class CrashSite
        {
            /// <summary>Distance along the road where the crash bend begins.</summary>
            public float bendStart;
            public float bendRadius = 52f;
            public float bendDegrees = 75f;
            /// <summary>Ground is kept level on the outside (right) of the road between these distances, so the slide is predictable.</summary>
            public float flatFrom, flatTo;
            /// <summary>World points along the slide; trees, bushes and rocks are kept 'clearRadius' away from them.</summary>
            public List<Vector3> slide = new List<Vector3>();
            public float clearRadius = 2.8f;
            /// <summary>World position of the tree the car hits (on the ground).</summary>
            public Vector3? impactTree;
        }

        // ------------------------------------------------------------------ road centre line

        /// <summary>
        /// Lays out a winding road: a straight start, then alternating gentle and medium bends (eased in and out),
        /// kept heading roughly the same way overall, then a straight run-up to a sharp left bend at 'crashBendStart',
        /// then 'runOut' metres beyond. Returns world points every metre.
        /// </summary>
        public static Vector3[] GeneratePath(float crashBendStart, CrashSite site, int seed, float runOut = 220f)
        {
            var rng = new System.Random(seed);
            var curvature = new List<float>(); // per metre, + right
            void Straight(float length) { for (int i = 0; i < length; i++) curvature.Add(0f); }
            void Bend(float radius, float degrees, float sign)
            {
                float length = radius * degrees * Mathf.Deg2Rad;
                float ease = Mathf.Min(14f, length * 0.3f);
                // Eased ends lose some turn; lengthen to compensate so the bend still turns about 'degrees'.
                length += ease;
                for (int i = 0; i < length; i++)
                {
                    float k = Mathf.Min(1f, Mathf.Min(i / ease, (length - i) / ease));
                    curvature.Add(sign * k / radius);
                }
            }

            Straight(70f);
            float heading = 0f; // degrees, + right
            float sideLast = 1f;
            while (curvature.Count < crashBendStart - 110f)
            {
                float radius = Mathf.Lerp(85f, 240f, (float)rng.NextDouble());
                float degrees = Mathf.Lerp(18f, 55f, (float)rng.NextDouble());
                float sign;
                if (heading > 35f) sign = -1f;
                else if (heading < -35f) sign = 1f;
                else sign = rng.NextDouble() < 0.75 ? -sideLast : sideLast;
                if (curvature.Count + radius * degrees * Mathf.Deg2Rad + 40f > crashBendStart - 110f) break;
                Bend(radius, degrees, sign);
                heading += sign * degrees;
                sideLast = sign;
                Straight(Mathf.Lerp(15f, 60f, (float)rng.NextDouble()));
            }
            // A gentle right before the run-up, so the left-hander comes after a slight crest and catches them out.
            if (curvature.Count < crashBendStart - 75f) Bend(160f, Mathf.Clamp(-heading, 10f, 25f), 1f);
            Straight(Mathf.Max(5f, crashBendStart - curvature.Count));
            site.bendStart = curvature.Count;
            Bend(site.bendRadius, site.bendDegrees, -1f);
            Straight(runOut);

            var points = new Vector3[curvature.Count + 1];
            Vector3 p = Vector3.zero;
            float yaw = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                float d = i * Spacing;
                p.y = Elevation(d);
                points[i] = p;
                if (i < curvature.Count) yaw += curvature[i] * Spacing;
                p += new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * Spacing;
            }
            return points;
        }

        private static float Elevation(float d) => 2.6f * Mathf.Sin(d / 190f) + 1.3f * Mathf.Sin(d / 71f + 1.3f);

        // ------------------------------------------------------------------ ground shape

        /// <summary>Height of the road surface above the centre line at 'x' metres across (crowned for drainage).</summary>
        public static float RoadSurface(float x) => 0.06f * (1f - Mathf.Clamp01(Mathf.Abs(x) / RoadHalfWidth));

        /// <summary>
        /// Ground height relative to the road centre line, at 'lateral' metres across (+ right). Shoulder, ditch,
        /// then forest floor rising (or falling) into the trees, with bumps.
        /// </summary>
        public static float GroundOffset(float distance, float lateral, CrashSite site)
        {
            float a = Mathf.Abs(lateral);
            if (a <= RoadHalfWidth) return -0.12f;
            float h = Profile(a);
            float far = Mathf.Clamp01((a - 9f) / 10f);
            bool flat = site != null && lateral > 0f && distance > site.flatFrom && distance < site.flatTo;
            if (!flat)
            {
                float side = lateral > 0f ? 1f : -1f;
                float bank = Mathf.Lerp(-0.08f, 0.22f, Mathf.PerlinNoise(distance * 0.006f + 11f, side * 7.3f + 3f));
                h += Mathf.Max(0f, a - 9f) * bank;
                h += (Mathf.PerlinNoise(distance * 0.09f + 5f, lateral * 0.09f + 5f) - 0.5f) * 1.4f * far;
            }
            else
            {
                h += (Mathf.PerlinNoise(distance * 0.09f + 5f, lateral * 0.09f + 5f) - 0.5f) * 0.25f * far;
            }
            return h;
        }

        private static float Profile(float a)
        {
            // (lateral, height) pairs: road edge, gravel, ditch, back up onto the forest floor.
            float[] x = { 3.5f, 3.95f, 4.7f, 5.3f, 6.0f, 7.2f, 9.0f };
            float[] y = { -0.03f, -0.08f, -0.35f, -0.55f, -0.38f, 0.0f, 0.25f };
            if (a >= x[x.Length - 1]) return y[y.Length - 1];
            for (int i = 1; i < x.Length; i++)
                if (a <= x[i]) return Mathf.Lerp(y[i - 1], y[i], Mathf.SmoothStep(0f, 1f, (a - x[i - 1]) / (x[i] - x[i - 1])));
            return y[y.Length - 1];
        }

        /// <summary>World point at 'distance' along the road and 'lateral' metres across, on the ground.</summary>
        public static Vector3 GroundPoint(RoadPath road, float distance, float lateral, CrashSite site)
        {
            Vector3 p = road.Position(distance) + road.Right(distance) * lateral;
            p.y = road.Position(distance).y + GroundOffset(distance, lateral, site);
            return p;
        }

        // ------------------------------------------------------------------ build

        /// <param name="assetPath">Where the generated meshes are saved; scenes sharing the default path would overwrite each other.</param>
        public static void Build(Transform parent, RoadPath road, CrashSite site, int seed, string assetPath = null,
            List<(Vector3 position, Quaternion rotation, float scale, bool dead)> treeSpots = null)
        {
            _treeSpots = treeSpots;
            assetPath = string.IsNullOrEmpty(assetPath) ? AssetPath : assetPath;
            ProjectPaths.EnsureFolder(assetPath.Substring(0, assetPath.LastIndexOf('/')));
            AssetDatabase.DeleteAsset(assetPath);
            var meshes = new List<Mesh>();
            var index = new RoadIndex(road);

            var groundRoot = new GameObject("Ground").transform;
            groundRoot.SetParent(parent, false);
            var roadRoot = new GameObject("Road").transform;
            roadRoot.SetParent(parent, false);
            var forestRoot = new GameObject("Forest").transform;
            forestRoot.SetParent(parent, false);

            Material[] groundMats = { M("M_Mud"), M("M_ForestFloor") };
            Material[] roadMats = { M("M_WetAsphalt"), M("M_Mud"), M("M_RoadLine"), M("M_Puddle"), M("M_PostWhite"), M("M_Reflector"), M("M_Chevron") };
            Material[] scatterMats = { M("M_Bark"), M("M_Needles"), M("M_Undergrowth"), M("M_Fern"), M("M_GrassBlades"), M("M_Rock"), M("M_SpruceBranch") };

            var templates = BuildTemplates(scatterMats, meshes, seed);
            var placed = new List<InstancedScatter.Instance>[templates.Count];
            for (int i = 0; i < placed.Length; i++) placed[i] = new List<InstancedScatter.Instance>();

            int chunks = Mathf.CeilToInt(road.Length / ChunkLength);
            var rng = new System.Random(seed);
            for (int c = 0; c < chunks; c++)
            {
                float d0 = c * ChunkLength, d1 = Mathf.Min(road.Length, d0 + ChunkLength);

                var ground = new ForestMeshBuilder(GroundSlots);
                BuildGround(ground, road, index, site, d0, d1);
                Emit(ground, $"Ground_{c:000}", groundRoot, groundMats, meshes, true, ShadowCastingMode.Off);

                var roadMesh = new ForestMeshBuilder(RoadSlots);
                BuildRoad(roadMesh, road, site, d0, d1, rng);
                Emit(roadMesh, $"Road_{c:000}", roadRoot, roadMats, meshes, false, ShadowCastingMode.Off);

                foreach (float side in new[] { -1f, 1f })
                    Scatter(placed, road, index, site, d0, d1, side, rng);
            }

            var batches = new List<InstancedScatter.Batch>();
            for (int i = 0; i < templates.Count; i++)
            {
                if (placed[i].Count == 0) continue;
                templates[i].instances = placed[i];
                batches.Add(templates[i]);
            }
            forestRoot.gameObject.AddComponent<InstancedScatter>().SetBatches(batches);

            // With model trees (treeSpots given) the caller places the impact tree as a model too.
            if (site?.impactTree != null && treeSpots == null)
            {
                var tree = new ForestMeshBuilder(ScatterSlots);
                Vector3 at = site.impactTree.Value;
                tree.Transform = Matrix4x4.TRS(at, Quaternion.Euler(0f, 40f, 0f), Vector3.one);
                Spruce(tree, 19f, 0.42f, new System.Random(seed + 99));
                Emit(tree, "ImpactTree", forestRoot, scatterMats, meshes, false, ShadowCastingMode.On);
            }

            // Save every mesh into one asset so the scene references them.
            if (meshes.Count > 0)
            {
                AssetDatabase.CreateAsset(meshes[0], assetPath);
                for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary>
        /// A few individual trees from the same spruce / dead-tree generators the road forest uses, for scenes that are not
        /// on the road (the yard round the cottage in 07). Each tree is its own mesh, all saved into <paramref name="assetPath"/>.
        /// </summary>
        /// <param name="trees">World position (on the ground), height in metres, seed, and whether it is a dead tree.</param>
        public static void BuildTrees(Transform parent, IList<(Vector3 position, float height, int seed, bool dead)> trees, string assetPath)
        {
            ProjectPaths.EnsureFolder(assetPath.Substring(0, assetPath.LastIndexOf('/')));
            AssetDatabase.DeleteAsset(assetPath);
            Material[] scatterMats = { M("M_Bark"), M("M_Needles"), M("M_Undergrowth"), M("M_Fern"), M("M_GrassBlades"), M("M_Rock"), M("M_SpruceBranch") };
            var meshes = new List<Mesh>();
            int n = 0;
            foreach (var t in trees)
            {
                var b = new ForestMeshBuilder(ScatterSlots);
                b.Transform = Matrix4x4.TRS(t.position, Quaternion.Euler(0f, (t.seed * 53) % 360, 0f), Vector3.one);
                var rng = new System.Random(t.seed);
                if (t.dead) DeadTree(b, t.height, rng);
                else Spruce(b, t.height, Mathf.Lerp(0.16f, 0.3f, t.height / 22f), rng);
                Emit(b, $"Tree_{n++:00}", parent, scatterMats, meshes, false, ShadowCastingMode.On);
            }
            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.SaveAssets();
        }

        private static Material M(string name) => PlaceholderArtGenerator.Load(name);

        private static void Emit(ForestMeshBuilder builder, string name, Transform parent, Material[] materials,
            List<Mesh> meshes, bool recalcNormals, ShadowCastingMode shadows)
        {
            if (builder.IsEmpty) return;
            var mesh = builder.ToMesh(name, out var slots, recalcNormals);
            meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var mats = new Material[slots.Count];
            for (int i = 0; i < slots.Count; i++) mats[i] = materials[slots[i]];
            renderer.sharedMaterials = mats;
            renderer.shadowCastingMode = shadows;
            // Not batching-static: these are already merged, big meshes.
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        }

        // ------------------------------------------------------------------ ground ribbons

        private static readonly float[] GroundColumns = { 3.3f, 3.95f, 4.7f, 5.3f, 6.0f, 7.2f, 9f, 11.5f, 14.5f, 18f, 23f, 29f, 36f, 45f, 56f, 68f };

        private static void BuildGround(ForestMeshBuilder b, RoadPath road, RoadIndex index, CrashSite site, float d0, float d1)
        {
            const float step = 2f;
            int rows = Mathf.Max(1, Mathf.CeilToInt((d1 - d0) / step));
            foreach (float side in new[] { -1f, 1f })
            {
                int cols = GroundColumns.Length;
                var ids = new int[rows + 1, cols];
                for (int r = 0; r <= rows; r++)
                {
                    float d = Mathf.Min(d1, d0 + r * step);
                    int own = Mathf.RoundToInt(d / road.Spacing);
                    float bendLimit = InsideLimit(road, d, side);
                    float lastOk = GroundColumns[0];
                    for (int c = 0; c < cols; c++)
                    {
                        float a = Mathf.Min(GroundColumns[c], bendLimit);
                        Vector3 p = GroundPoint(road, d, side * a, site);
                        // Stop short of other parts of the road that loop back nearby.
                        if (c > 0 && index.ClosestOther(p, own, a + 6f, out float otherDist) && otherDist < a + 2f)
                            a = lastOk;
                        else lastOk = a;
                        p = GroundPoint(road, d, side * a, site);
                        ids[r, c] = b.Vert(p, Vector3.up, new Vector2(side * a * 0.25f, d * 0.25f));
                    }
                }
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c + 1 < cols; c++)
                        b.Quad(GroundColumns[c] < 6.0f ? Mud : Floor, ids[r, c], ids[r + 1, c], ids[r + 1, c + 1], ids[r, c + 1]);
            }
        }

        /// <summary>On the inside of a bend the ground strip has to stop before its edges cross.</summary>
        private static float InsideLimit(RoadPath road, float d, float side)
        {
            float k = road.Curvature(d, 20f);
            if (Mathf.Abs(k) < 1e-4f || Mathf.Sign(k) != side) return float.MaxValue;
            return Mathf.Max(GroundColumns[0] + 1f, 0.85f / Mathf.Abs(k));
        }

        // ------------------------------------------------------------------ road surface, markings, furniture

        private static void BuildRoad(ForestMeshBuilder b, RoadPath road, CrashSite site, float d0, float d1, System.Random rng)
        {
            float[] xs = { -RoadHalfWidth - 0.45f, -RoadHalfWidth, 0f, RoadHalfWidth, RoadHalfWidth + 0.45f };
            int rows = Mathf.Max(1, Mathf.CeilToInt(d1 - d0));
            var ids = new int[rows + 1, xs.Length];
            for (int r = 0; r <= rows; r++)
            {
                float d = Mathf.Min(d1, d0 + r);
                for (int c = 0; c < xs.Length; c++)
                {
                    float x = xs[c];
                    Vector3 p = road.Position(d) + road.Right(d) * x;
                    p.y += Mathf.Abs(x) > RoadHalfWidth ? -0.07f : RoadSurface(x);
                    float u = Mathf.Abs(x) > RoadHalfWidth ? x * 0.5f : (x + RoadHalfWidth) / (RoadHalfWidth * 2f);
                    ids[r, c] = b.Vert(p, Vector3.up, new Vector2(u, d / 7f));
                }
            }
            for (int r = 0; r < rows; r++)
            {
                b.Quad(Shoulder, ids[r, 0], ids[r + 1, 0], ids[r + 1, 1], ids[r, 1]);
                b.Quad(Asphalt, ids[r, 1], ids[r + 1, 1], ids[r + 1, 2], ids[r, 2]);
                b.Quad(Asphalt, ids[r, 2], ids[r + 1, 2], ids[r + 1, 3], ids[r, 3]);
                b.Quad(Shoulder, ids[r, 3], ids[r + 1, 3], ids[r + 1, 4], ids[r, 4]);
            }

            // Edge lines (solid) and centre line: dashed, solid on the approach to the crash bend (no overtaking).
            Stripe(b, road, d0, d1, -RoadHalfWidth + 0.25f, 0.12f);
            Stripe(b, road, d0, d1, RoadHalfWidth - 0.25f, 0.12f);
            float solidFrom = site != null ? site.bendStart - 160f : float.MaxValue;
            float solidTo = site != null ? site.bendStart + site.bendRadius * site.bendDegrees * Mathf.Deg2Rad + 30f : float.MinValue;
            for (float d = Mathf.Ceil(d0 / 9f) * 9f; d < d1; d += 9f)
            {
                if (d + 9f > solidFrom && d < solidTo) continue;
                Stripe(b, road, d, Mathf.Min(d + 3f, d1), 0f, 0.1f);
            }
            if (solidFrom < d1 && solidTo > d0)
            {
                Stripe(b, road, Mathf.Max(d0, solidFrom), Mathf.Min(d1, solidTo), -0.09f, 0.1f);
                Stripe(b, road, Mathf.Max(d0, solidFrom), Mathf.Min(d1, solidTo), 0.09f, 0.1f);
            }

            // Puddles along the low edges, and standing water across the lane where the car loses grip.
            for (float d = Mathf.Ceil(d0 / 13f) * 13f; d < d1; d += 13f)
            {
                if (rng.NextDouble() > 0.45) continue;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                PuddleAt(b, road, d + (float)rng.NextDouble() * 6f, side * (RoadHalfWidth - 0.55f - (float)rng.NextDouble() * 0.6f),
                    1.2f + (float)rng.NextDouble() * 2.5f, 0.35f + (float)rng.NextDouble() * 0.35f, rng);
            }
            if (site != null && site.bendStart - 12f >= d0 && site.bendStart - 12f < d1)
            {
                PuddleAt(b, road, site.bendStart - 4f, 1.6f, 9f, 1.5f, rng);
                PuddleAt(b, road, site.bendStart + 3f, 2.4f, 6f, 1.0f, rng);
            }

            // Marker posts every 50 m on both verges.
            for (float d = Mathf.Ceil(d0 / 50f) * 50f; d < d1; d += 50f)
                foreach (float side in new[] { -1f, 1f })
                    MarkerPost(b, road, d + (side > 0 ? 0f : 25f), side, site);

            // Chevron boards on the outside of the crash bend, facing the oncoming car.
            if (site != null)
            {
                float bendLength = site.bendRadius * site.bendDegrees * Mathf.Deg2Rad;
                for (int i = 0; i < 4; i++)
                {
                    float d = site.bendStart + 8f + i * (bendLength * 0.22f);
                    if (d < d0 || d >= d1) continue;
                    // The outside of a left-hander is on the right.
                    ChevronBoard(b, road, d, RoadHalfWidth + 2.2f, site);
                }
            }
        }

        private static void Stripe(ForestMeshBuilder b, RoadPath road, float from, float to, float x, float width)
        {
            if (to - from < 0.05f) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(to - from));
            int prevL = -1, prevR = -1;
            for (int i = 0; i <= steps; i++)
            {
                float d = Mathf.Lerp(from, to, i / (float)steps);
                Vector3 c = road.Position(d), r = road.Right(d);
                Vector3 l = c + r * (x - width * 0.5f), rr = c + r * (x + width * 0.5f);
                l.y = c.y + RoadSurface(x - width * 0.5f) + 0.008f;
                rr.y = c.y + RoadSurface(x + width * 0.5f) + 0.008f;
                int il = b.Vert(l, Vector3.up, new Vector2(0f, d));
                int ir = b.Vert(rr, Vector3.up, new Vector2(1f, d));
                if (i > 0) b.Quad(Lines, prevL, il, ir, prevR);
                prevL = il; prevR = ir;
            }
        }

        /// <summary>A flat irregular puddle hugging the road surface, centred at (distance, x).</summary>
        private static void PuddleAt(ForestMeshBuilder b, RoadPath road, float distance, float x, float length, float width, System.Random rng)
        {
            const int n = 14;
            float maxX = RoadHalfWidth - 0.05f;
            Vector3 Point(float dd, float xx)
            {
                xx = Mathf.Clamp(xx, -maxX, maxX);
                Vector3 p = road.Position(dd) + road.Right(dd) * xx;
                p.y = road.Position(dd).y + RoadSurface(xx) + 0.012f;
                return p;
            }
            int centre = b.Vert(Point(distance, x), Vector3.up, new Vector2(0.5f, 0.5f));
            int first = -1, prev = -1;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                float k = 0.75f + 0.25f * (float)rng.NextDouble();
                int v = b.Vert(Point(distance + Mathf.Cos(a) * length * 0.5f * k, x + Mathf.Sin(a) * width * 0.5f * k), Vector3.up,
                    new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                if (prev >= 0) b.Tri(Puddle, centre, prev, v);
                else first = v;
                prev = v;
            }
            b.Tri(Puddle, centre, prev, first);
        }

        private static void MarkerPost(ForestMeshBuilder b, RoadPath road, float d, float side, CrashSite site)
        {
            if (d >= road.Length) return;
            float lateral = side * (RoadHalfWidth + 0.9f);
            Vector3 g = GroundPoint(road, d, lateral, site);
            Quaternion rot = Quaternion.LookRotation(road.Tangent(d), Vector3.up);
            b.Transform = Matrix4x4.identity;
            b.Box(Post, g + Vector3.up * 0.45f, rot, new Vector3(0.1f, 1.1f, 0.1f));
            // Reflector on the face towards oncoming traffic (amber on the right of the road, as on many rural roads).
            b.Box(Reflector, g + Vector3.up * 0.85f - road.Tangent(d) * 0.055f, rot, new Vector3(0.06f, 0.14f, 0.012f));
        }

        private static void ChevronBoard(ForestMeshBuilder b, RoadPath road, float d, float lateral, CrashSite site)
        {
            Vector3 g = GroundPoint(road, d, lateral, site);
            Vector3 f = road.Tangent(d);
            f.y = 0f;
            f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Quaternion rot = Quaternion.LookRotation(f, Vector3.up);
            b.Transform = Matrix4x4.identity;
            b.Box(Post, g + Vector3.up * 0.6f, rot, new Vector3(0.08f, 1.3f, 0.08f));
            b.Box(Post, g + Vector3.up * 1.05f + f * 0.03f, rot, new Vector3(0.62f, 0.62f, 0.02f)); // back of the board
            b.Card(Chevron, g + Vector3.up * 0.75f - f * 0.012f, r * 0.6f, Vector3.up * 0.6f, -f);
        }

        // ------------------------------------------------------------------ forest scatter

        private static List<(Vector3 position, Quaternion rotation, float scale, bool dead)> _treeSpots;

        // Template kinds; each has a few variants (see BuildTemplates).
        private enum Kind { Spruce, Dead, Bush, Fern, Grass, Rock, Log, Stump }
        private static readonly (Kind kind, int variants, ShadowCastingMode shadows)[] Kinds =
        {
            (Kind.Spruce, 6, ShadowCastingMode.On), (Kind.Dead, 3, ShadowCastingMode.On), (Kind.Bush, 3, ShadowCastingMode.On),
            (Kind.Fern, 3, ShadowCastingMode.Off), (Kind.Grass, 2, ShadowCastingMode.Off), (Kind.Rock, 3, ShadowCastingMode.On),
            (Kind.Log, 2, ShadowCastingMode.On), (Kind.Stump, 1, ShadowCastingMode.On),
        };
        private const float SpruceTemplateHeight = 16f, DeadTemplateHeight = 11f;

        private static int FirstTemplate(Kind kind)
        {
            int index = 0;
            foreach (var k in Kinds)
            {
                if (k.kind == kind) return index;
                index += k.variants;
            }
            return 0;
        }

        private static int VariantCount(Kind kind)
        {
            foreach (var k in Kinds) if (k.kind == kind) return k.variants;
            return 1;
        }

        private static List<InstancedScatter.Batch> BuildTemplates(Material[] materials, List<Mesh> meshes, int seed)
        {
            var list = new List<InstancedScatter.Batch>();
            var rng = new System.Random(seed + 7);
            foreach (var (kind, variants, shadows) in Kinds)
                for (int v = 0; v < variants; v++)
                {
                    var b = new ForestMeshBuilder(ScatterSlots);
                    switch (kind)
                    {
                        case Kind.Spruce: Spruce(b, SpruceTemplateHeight, 0.26f, rng); break;
                        case Kind.Dead: DeadTree(b, DeadTemplateHeight, rng); break;
                        case Kind.Bush: Bush(b, rng); break;
                        case Kind.Fern: FernClump(b, rng); break;
                        case Kind.Grass: GrassTuft(b); break;
                        case Kind.Rock:
                            b.Blob(Rock, Vector3.zero, new Vector3(0.7f + v * 0.25f, 0.45f, 0.6f + v * 0.15f), 4, 7, rng, 0.25f);
                            break;
                        case Kind.Log:
                            float length = 4f + v * 1.5f, r = 0.2f + v * 0.05f;
                            b.Cylinder(Bark, new Vector3(-length * 0.5f, r * 0.8f, 0f), new Vector3(length * 0.5f, r * 0.7f, 0f), r, r * 0.8f, 7, 0.5f, true);
                            break;
                        case Kind.Stump:
                            b.Cylinder(Bark, Vector3.down * 0.2f, Vector3.up * 0.5f, 0.32f, 0.28f, 8, 0.5f, true);
                            break;
                    }
                    var mesh = b.ToMesh($"T_{kind}_{v}", out var slots);
                    meshes.Add(mesh);
                    var mats = new Material[slots.Count];
                    for (int i = 0; i < slots.Count; i++) mats[i] = materials[slots[i]];
                    list.Add(new InstancedScatter.Batch { name = $"{kind} {v}", mesh = mesh, materials = mats, shadows = shadows });
                }
            return list;
        }

        private static void Scatter(List<InstancedScatter.Instance>[] placed, RoadPath road, RoadIndex index, CrashSite site,
            float d0, float d1, float side, System.Random rng)
        {
            float R() => (float)rng.NextDouble();

            bool Clear(Vector3 p, float minFromRoad, float slideClear)
            {
                if (index.Distance(p) < minFromRoad) return false;
                if (site != null && slideClear > 0f)
                {
                    foreach (var s in site.slide)
                        if ((s - p).sqrMagnitude < slideClear * slideClear) return false;
                    if (site.impactTree.HasValue && (site.impactTree.Value - p).sqrMagnitude < 4f * 4f) return false;
                }
                return true;
            }

            void Put(Kind kind, Vector3 p, Quaternion rotation, float scale)
            {
                int t = FirstTemplate(kind) + rng.Next(VariantCount(kind));
                placed[t].Add(new InstancedScatter.Instance { position = p, rotation = rotation, scale = scale });
            }

            Vector3 Ground(float d, float a) => GroundPoint(road, d, side * a, site) + Vector3.down * 0.05f;
            Quaternion Yaw() => Quaternion.Euler(0f, R() * 360f, 0f);
            float slideClearance = site != null ? site.clearRadius : 0f;

            // Trees: jittered grid, dense. Nearest row thinner so headlights catch trunks rather than a wall.
            for (float d = d0; d < d1; d += 3.4f)
                for (float a = 8f; a < ForestDepth; a += 3.3f)
                {
                    float dd = d + R() * 3f, aa = a + R() * 2.8f;
                    if (dd >= road.Length || aa > InsideLimit(road, dd, side)) continue;
                    float chance = a < 10f ? 0.35f : 0.62f;
                    if (R() > chance) continue;
                    Vector3 p = Ground(dd, aa);
                    if (!Clear(p, 7.5f, slideClearance)) continue;
                    var lean = Quaternion.Euler((R() - 0.5f) * 6f, R() * 360f, (R() - 0.5f) * 6f);
                    bool spruce = R() < 0.86f;
                    float treeScale = spruce ? Mathf.Lerp(11f, 24f, R() * R() + 0.2f * R()) / SpruceTemplateHeight : Mathf.Lerp(7f, 15f, R()) / DeadTemplateHeight;
                    // When the caller asked for the tree positions (main menu), it places real models there instead.
                    if (_treeSpots != null) _treeSpots.Add((p, lean, treeScale, !spruce));
                    else if (spruce) Put(Kind.Spruce, p, lean, treeScale);
                    else Put(Kind.Dead, p, lean, treeScale);
                }

            // Bushes, ferns, grass, rocks, logs.
            for (float d = d0; d < d1; d += 1.6f)
                for (float a = 4.4f; a < 30f; a += 1.7f)
                {
                    float dd = d + R() * 1.5f, aa = a + R() * 1.5f;
                    if (dd >= road.Length || aa > InsideLimit(road, dd, side)) continue;
                    float roll = R();
                    Vector3 p = Ground(dd, aa);
                    if (aa < 8f)
                    {
                        // Verge: rough grass and the odd fern in the ditch.
                        if (roll < 0.55f && Clear(p, 4.2f, 0f)) Put(Kind.Grass, p, Yaw(), Mathf.Lerp(0.7f, 1.3f, R()));
                        else if (roll < 0.62f && aa > 5.5f && Clear(p, 5f, 0f)) Put(Kind.Fern, p, Yaw(), Mathf.Lerp(0.6f, 1f, R()));
                        continue;
                    }
                    if (roll < 0.30f) { if (Clear(p, 6f, 0f)) Put(Kind.Fern, p, Yaw(), Mathf.Lerp(0.7f, 1.35f, R())); }
                    else if (roll < 0.40f) { if (Clear(p, 6.5f, slideClearance)) Put(Kind.Bush, p, Yaw(), Mathf.Lerp(0.6f, 1.4f, R())); }
                    else if (roll < 0.52f) { if (Clear(p, 5f, 0f)) Put(Kind.Grass, p, Yaw(), Mathf.Lerp(0.8f, 1.2f, R())); }
                    else if (roll < 0.535f) { if (Clear(p, 6.5f, slideClearance)) Put(Kind.Rock, p + Vector3.down * 0.15f, Yaw(), Mathf.Lerp(0.6f, 1.5f, R())); }
                    else if (roll < 0.545f) { if (Clear(p, 8f, slideClearance)) Put(Kind.Log, p, Yaw(), Mathf.Lerp(0.8f, 1.2f, R())); }
                    else if (roll < 0.555f) { if (Clear(p, 7f, slideClearance)) Put(Kind.Stump, p, Yaw(), Mathf.Lerp(0.7f, 1.2f, R())); }
                }
        }

        // ------------------------------------------------------------------ plants (local space, origin on the ground)

        // Cells of the spruce sprig atlas (Foliage/SpruceBranch, 2 x 2, stem at the bottom of each cell).
        private static readonly Rect[] BranchCells =
        {
            new Rect(0f, 0.5f, 0.5f, 0.5f), new Rect(0.5f, 0.5f, 0.5f, 0.5f), new Rect(0f, 0f, 0.5f, 0.5f), new Rect(0.5f, 0f, 0.5f, 0.5f),
        };

        /// <summary>
        /// A Norway-spruce-like conifer: bark trunk, a dark solid core (so the crown never looks see-through), and
        /// whorls of drooping branches built from alpha-cut sprig cards (real photo-scanned needles), several sprigs
        /// per branch, longer and droopier towards the bottom.
        /// </summary>
        private static void Spruce(ForestMeshBuilder b, float height, float trunkRadius, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            b.Cylinder(Bark, Vector3.down * 0.4f, Vector3.up * height * 0.96f, trunkRadius, trunkRadius * 0.15f, 7, 0.35f);
            float start = height * Mathf.Lerp(0.1f, 0.28f, R());   // bare lower trunk
            float maxRadius = height * Mathf.Lerp(0.16f, 0.22f, R());

            // Core: a few narrow, dark needle skirts inside the branches.
            const int coreTiers = 4;
            float coreTop = height * 0.86f;
            for (int i = 0; i < coreTiers; i++)
            {
                float t = i / (float)(coreTiers - 1);
                float y = Mathf.Lerp(start + 0.3f, coreTop, t);
                float r = maxRadius * 0.5f * (1f - t) + 0.25f;
                float gap = (coreTop - start) / coreTiers;
                b.Skirt(Needles, Vector3.up * y, r, gap * 1.7f, r * 0.3f, 7, rng, 0.2f);
            }

            // Branch whorls.
            int whorls = Mathf.Clamp(Mathf.RoundToInt((height - start) / 0.9f), 5, 18);
            for (int w = 0; w < whorls; w++)
            {
                float t = w / (whorls - 1f);
                float y = Mathf.Lerp(start, height * 0.95f, t);
                float length = maxRadius * Mathf.Pow(1f - t, 0.9f) * 1.15f + 0.3f;
                int count = t > 0.85f ? 3 : 5 + rng.Next(3);
                float phase = R() * Mathf.PI * 2f;
                for (int k = 0; k < count; k++)
                {
                    float ang = phase + (k + (R() - 0.5f) * 0.5f) / count * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    float droop = Mathf.Lerp(0.55f, 0.12f, t) + (R() - 0.5f) * 0.2f;   // lower branches hang more
                    Vector3 dir = (outward + Vector3.down * droop).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
                    Vector3 shade = (Vector3.up * 0.65f + outward * 0.55f).normalized; // soft, crown-like lighting
                    Vector3 origin = Vector3.up * y + outward * trunkRadius * (1f - t);

                    int sprigs = Mathf.Max(1, Mathf.CeilToInt(length / 1.4f));
                    float sprigLength = length / sprigs * 1.45f;                    // overlap so the branch reads as one
                    for (int j = 0; j < sprigs; j++)
                    {
                        Vector3 at = origin + dir * (length * j / sprigs * 0.85f);
                        float lengthJ = sprigLength * Mathf.Lerp(1f, 0.8f, j / (float)sprigs);
                        Rect cell = BranchCells[rng.Next(BranchCells.Length)];
                        // Flat sprig, tilted a little around the branch so whorls don't look stamped.
                        Vector3 flatSide = Quaternion.AngleAxis((R() - 0.5f) * 30f, dir) * side;
                        b.Card(Branch, at, flatSide * lengthJ * 0.95f, dir * lengthJ, shade, cell);
                        // A second, steeper sprig on the first piece of each branch for volume.
                        if (j == 0)
                        {
                            Vector3 steepSide = Quaternion.AngleAxis(65f + (R() - 0.5f) * 20f, dir) * side;
                            b.Card(Branch, at, steepSide * lengthJ * 0.75f, dir * lengthJ * 0.9f, shade, BranchCells[rng.Next(BranchCells.Length)]);
                        }
                    }
                }
            }

            // Leader: two crossed upright sprigs at the very top.
            Vector3 top = Vector3.up * height * 0.9f;
            float leader = Mathf.Max(0.6f, height * 0.09f);
            b.Card(Branch, top, Vector3.right * leader * 0.6f, Vector3.up * leader, Vector3.up, BranchCells[0]);
            b.Card(Branch, top, Vector3.forward * leader * 0.6f, Vector3.up * leader, Vector3.up, BranchCells[1]);

            // A few dead lower branches on the bare trunk.
            int stubs = rng.Next(4);
            for (int i = 0; i < stubs; i++)
            {
                float y = Mathf.Lerp(1.5f, start, R());
                float ang = R() * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), -0.15f + R() * 0.2f, Mathf.Sin(ang)).normalized;
                Vector3 from = Vector3.up * y;
                b.Cylinder(Bark, from, from + dir * Mathf.Lerp(0.6f, 1.6f, R()), 0.04f, 0.01f, 4, 0.5f);
            }
        }

        private static void DeadTree(ForestMeshBuilder b, float height, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            float radius = Mathf.Lerp(0.14f, 0.26f, R());
            b.Cylinder(Bark, Vector3.down * 0.3f, Vector3.up * height, radius, radius * 0.35f, 7, 0.35f, true);
            int branches = 4 + rng.Next(4);
            for (int i = 0; i < branches; i++)
            {
                float y = height * Mathf.Lerp(0.35f, 0.9f, R());
                float ang = R() * Mathf.PI * 2f;
                float up = Mathf.Lerp(0.2f, 1.1f, R());
                Vector3 dir = new Vector3(Mathf.Cos(ang), up, Mathf.Sin(ang)).normalized;
                Vector3 from = Vector3.up * y;
                Vector3 to = from + dir * height * Mathf.Lerp(0.12f, 0.3f, R());
                b.Cylinder(Bark, from, to, radius * 0.3f, 0.015f, 5, 0.5f);
                if (R() < 0.6f)
                {
                    Vector3 twig = (dir + new Vector3(R() - 0.5f, 0.3f, R() - 0.5f)).normalized;
                    b.Cylinder(Bark, Vector3.Lerp(from, to, 0.6f), Vector3.Lerp(from, to, 0.6f) + twig * height * 0.08f, 0.025f, 0.008f, 4, 0.5f);
                }
            }
        }

        /// <summary>Undergrowth: a young spruce, 1.3 to 2.6 m, built like the big ones.</summary>
        private static void Bush(ForestMeshBuilder b, System.Random rng)
        {
            Spruce(b, Mathf.Lerp(1.3f, 2.6f, (float)rng.NextDouble()), 0.045f, rng);
        }

        private static void FernClump(ForestMeshBuilder b, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            int fronds = 5 + rng.Next(4);
            for (int i = 0; i < fronds; i++)
            {
                float ang = (i + R() * 0.6f) / fronds * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                b.Frond(Fern, Vector3.up * 0.03f, dir, Mathf.Lerp(0.55f, 1.0f, R()), Mathf.Lerp(0.28f, 0.4f, R()), Mathf.Lerp(0.25f, 0.45f, R()), 4);
            }
        }

        private static void GrassTuft(ForestMeshBuilder b)
        {
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                var right = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.55f;
                // Lit as if facing up, so the cards don't go black from behind.
                b.Card(Grass, Vector3.zero, right, Vector3.up * 0.5f, Vector3.up);
            }
        }

        // ------------------------------------------------------------------ spatial lookup of the road

        /// <summary>Grid of road samples for "how far is this point from any road" queries.</summary>
        private class RoadIndex
        {
            private const float Cell = 12f;
            private const int Stride = 2;
            private readonly RoadPath _road;
            private readonly Dictionary<Vector2Int, List<int>> _cells = new Dictionary<Vector2Int, List<int>>();

            public RoadIndex(RoadPath road)
            {
                _road = road;
                for (int i = 0; i < road.Count; i += Stride)
                {
                    var key = Key(road[i]);
                    if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<int>();
                    list.Add(i);
                }
            }

            private static Vector2Int Key(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

            /// <summary>Horizontal distance to the nearest road centre-line sample (capped at 3 cells).</summary>
            public float Distance(Vector3 p) => Nearest(p, -1, 0f, out _);

            /// <summary>Is there a part of the road (not the samples near 'ownIndex') within 'radius'?</summary>
            public bool ClosestOther(Vector3 p, int ownIndex, float exclude, out float distance)
            {
                distance = Nearest(p, ownIndex, exclude, out int found);
                return found >= 0;
            }

            private float Nearest(Vector3 p, int ownIndex, float exclude, out int found)
            {
                found = -1;
                float best = float.MaxValue;
                var k = Key(p);
                int excludeSamples = Mathf.CeilToInt(exclude / _road.Spacing);
                for (int x = -3; x <= 3; x++)
                    for (int z = -3; z <= 3; z++)
                    {
                        if (!_cells.TryGetValue(new Vector2Int(k.x + x, k.y + z), out var list)) continue;
                        foreach (int i in list)
                        {
                            if (ownIndex >= 0 && Mathf.Abs(i - ownIndex) <= excludeSamples) continue;
                            Vector3 s = _road[i];
                            float dx = s.x - p.x, dz = s.z - p.z;
                            float dist = dx * dx + dz * dz;
                            if (dist < best) { best = dist; found = i; }
                        }
                    }
                return found >= 0 ? Mathf.Sqrt(best) : float.MaxValue;
            }
        }
    }
}
