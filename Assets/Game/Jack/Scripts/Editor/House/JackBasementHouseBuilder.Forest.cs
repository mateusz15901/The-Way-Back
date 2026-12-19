using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TheWayBack.EditorTools;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// The forest round the house in scene 07: a Unity Terrain with low hills and small bumps (flat only where the house
    /// and the yard are, with a hole under the house so the cellar stairs and floors are free), forest-floor textures,
    /// grass, our own spruce trees (Art/Forest, built by Source~/build_forest.py) with LODs, saplings, and CC0 Poly Haven
    /// ferns, fallen branches, logs, stumps and rocks on the ground. Placement is seeded, so every rebuild is the same.
    /// </summary>
    public static partial class JackBasementHouseBuilder
    {
        private const string ForestRoot = "Assets/Game/Jack/Art/Forest";
        private const float TerrainSize = 240f, TerrainHeight = 30f, TerrainBase = -12f;

        private static Terrain _terrain;
        private static Rect _houseRect;
        private static float _trackX;

        // ------------------------------------------------------------------ shape of the ground

        /// <summary>x of the track's centre line at z (it leaves the front door and wanders a little).</summary>
        private static float TrackX(float z) => _trackX + (z < -6f ? 2.2f * Mathf.Sin((z + 6f) / 23f) : 0f);

        private static float DistanceToHouse(float x, float z)
        {
            float dx = Mathf.Max(_houseRect.xMin - x, 0f, x - _houseRect.xMax);
            float dz = Mathf.Max(_houseRect.yMin - z, 0f, z - _houseRect.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float DistanceToTrack(float x, float z) => z > _houseRect.yMin ? 999f : Mathf.Abs(x - TrackX(z));

        private static float Noise(float x, float z, float scale, float seed) => (Mathf.PerlinNoise(x / scale + seed, z / scale + seed * 1.7f) - 0.5f) * 2f;

        private static float Fbm(float x, float z, float scale, float seed) =>
            Noise(x, z, scale, seed) * 0.6f + Noise(x, z, scale * 0.5f, seed + 11f) * 0.28f + Noise(x, z, scale * 0.25f, seed + 23f) * 0.12f;

        /// <summary>Ground height (world y) at x, z.</summary>
        private static float GroundHeight(float x, float z)
        {
            float d = DistanceToHouse(x, z);
            float track = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.4f, 3.4f, DistanceToTrack(x, z)));
            float hills = 2.6f * Fbm(x, z, 55f, 3.1f) + 0.8f * Fbm(x, z, 16f, 7.3f);
            float bumps = 0.22f * Noise(x, z, 2.3f, 1.9f) + 0.1f * Noise(x, z, 0.9f, 5.5f);
            float wHills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 30f, d));
            float wBumps = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.8f, 5f, d)) * (1f - 0.85f * track);
            // The yard falls away very slightly from the walls, like ground that drains.
            float fall = -0.12f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 6f, d));
            return -0.04f + fall + wHills * hills + wBumps * bumps;
        }

        // ------------------------------------------------------------------ build

        private static void BuildForest()
        {
            float X0w = Wx(X0) - Out, X1w = Wx(X1) + Out, Z0w = Wz(Z0) - Out, Z1w = Wz(Z1) + Out;
            _houseRect = Rect.MinMaxRect(X0w, Z0w, X1w, Z1w);
            _trackX = Wx(5.2f);
            var root = Group(_outside, "Forest").transform;
            BuildTerrain(root);
            var rng = new System.Random(707);
            PlaceTrees(root, rng);
            PlaceGroundClutter(root, rng);
            PlaceUndergrowth(root, rng);
        }

        private static void BuildTerrain(Transform parent)
        {
            var data = new TerrainData { heightmapResolution = 513 };
            data.alphamapResolution = 512;
            data.baseMapResolution = 512;
            data.SetDetailResolution(512, 16);
            // A slow night breeze through the grass (terrain grass sways on its own; cheap).
            data.wavingGrassStrength = 0.25f;
            data.wavingGrassSpeed = 0.18f;
            data.wavingGrassAmount = 0.35f;
            data.wavingGrassTint = new Color(0.62f, 0.66f, 0.6f);
            data.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            Vector3 origin = new Vector3(_houseRect.center.x - TerrainSize / 2f, TerrainBase, _houseRect.center.y - TerrainSize / 2f);

            // Heights.
            int res = data.heightmapResolution;
            var heights = new float[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float x = origin.x + TerrainSize * i / (res - 1), z = origin.z + TerrainSize * j / (res - 1);
                    heights[j, i] = Mathf.Clamp01((GroundHeight(x, z) - TerrainBase) / TerrainHeight);
                }
            data.SetHeights(0, 0, heights);

            // A hole under the house: its own floors and cellar are the ground there.
            int hr = data.holesResolution;
            var holes = new bool[hr, hr];
            float cell = TerrainSize / hr;
            for (int j = 0; j < hr; j++)
                for (int i = 0; i < hr; i++)
                {
                    float x0 = origin.x + cell * i, z0 = origin.z + cell * j;
                    bool inside = x0 > _houseRect.xMin + 0.15f && x0 + cell < _houseRect.xMax - 0.15f && z0 > _houseRect.yMin + 0.15f && z0 + cell < _houseRect.yMax - 0.15f;
                    holes[j, i] = !inside;     // true = solid
                }
            data.SetHoles(0, 0, holes);

            // Textures: forest ground, dead leaves, needles and moss, and mud on the track and round the house.
            var layers = new[]
            {
                Layer("forrest_ground_01", 3.2f),
                Layer("forest_leaves_04", 2.6f),
                Layer("forest_floor", 2.8f),
                Layer("brown_mud_02", 2.4f),
            };
            data.terrainLayers = layers;
            int ar = data.alphamapResolution;
            var alpha = new float[ar, ar, layers.Length];
            for (int j = 0; j < ar; j++)
                for (int i = 0; i < ar; i++)
                {
                    float x = origin.x + TerrainSize * (i + 0.5f) / ar, z = origin.z + TerrainSize * (j + 0.5f) / ar;
                    float d = DistanceToHouse(x, z);
                    float leaves = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.35f, Noise(x, z, 9f, 2.2f)));
                    float needles = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0f, 0.4f, Noise(x, z, 14f, 8.8f)));
                    float track = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.2f, DistanceToTrack(x, z)));
                    float yard = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 3.5f, d))) * Mathf.Lerp(0.5f, 1f, Noise(x, z, 3f, 4.4f) * 0.5f + 0.5f);
                    float mud = Mathf.Max(track, yard);
                    float w0 = 1f, w1 = leaves * 0.9f, w2 = needles * 0.8f;
                    float rest = 1f - mud;
                    float sum = w0 + w1 + w2;
                    alpha[j, i, 0] = rest * w0 / sum;
                    alpha[j, i, 1] = rest * w1 / sum;
                    alpha[j, i, 2] = rest * w2 / sum;
                    alpha[j, i, 3] = mud;
                }
            data.SetAlphamaps(0, 0, alpha);

            // Grass: patchy, more in the open round the house than under the trees, none on the track or under the house.
            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ForestRoot + "/Textures/Grass_BaseColor.png");
            // Off: Unity's terrain grass billboards rendered as solid black patches in the moonlight (seen in test renders
            // with every other plant, fern and shadow ruled out). The 3D grass clumps in Undergrowth cover the ground instead.
            if (TerrainGrass && grassTex != null)
            {
                data.detailPrototypes = new[]
                {
                    new DetailPrototype
                    {
                        prototypeTexture = grassTex, renderMode = DetailRenderMode.Grass, usePrototypeMesh = false,
                        healthyColor = new Color(0.42f, 0.46f, 0.32f), dryColor = new Color(0.46f, 0.42f, 0.3f),
                        minWidth = 0.45f, maxWidth = 0.85f, minHeight = 0.22f, maxHeight = 0.5f, noiseSpread = 0.35f,
                    },
                };
                data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
                int dr = data.detailResolution;
                var grass = new int[dr, dr];
                for (int j = 0; j < dr; j++)
                    for (int i = 0; i < dr; i++)
                    {
                        float x = origin.x + TerrainSize * (i + 0.5f) / dr, z = origin.z + TerrainSize * (j + 0.5f) / dr;
                        float d = DistanceToHouse(x, z);
                        if (d < 0.8f || DistanceToTrack(x, z) < 1.2f) continue;
                        float patch = Mathf.InverseLerp(0.0f, 0.45f, Noise(x, z, 6f, 12.3f));
                        float open = d < 22f ? 1f : 0.35f;
                        grass[j, i] = Mathf.RoundToInt(5f * patch * open);
                    }
                data.SetDetailLayer(0, 0, 0, grass);
            }

            string dataPath = $"{GeneratedFolder}/Terrain07.asset";
            ProjectPaths.EnsureFolder(GeneratedFolder);
            AssetDatabase.DeleteAsset(dataPath);
            AssetDatabase.CreateAsset(data, dataPath);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            _terrain = go.GetComponent<Terrain>();
            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (shader != null)
            {
                string matPath = $"{GeneratedFolder}/M_Terrain07.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
                _terrain.materialTemplate = mat;
            }
            _terrain.detailObjectDistance = 70f;
            _terrain.detailObjectDensity = 1f;
            _terrain.treeDistance = 0f;
            _terrain.heightmapPixelError = 4f;
            _terrain.basemapDistance = 60f;
            _terrain.drawInstanced = true;
            go.isStatic = true;
        }

        private static readonly bool TerrainGrass = false;

        private static TerrainLayer Layer(string set, float tileMetres)
        {
            string folder = $"{PolyRoot}/Surfaces/{set}/{set}";
            string path = $"{GeneratedFolder}/TL_{set}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null) { layer = new TerrainLayer(); AssetDatabase.CreateAsset(layer, path); }
            layer.diffuseTexture = LoadTexture(folder + "_BaseColor");
            layer.normalMapTexture = LoadTexture(folder + "_Normal");
            layer.maskMapTexture = LoadTexture(folder + "_MaskMS");
            layer.tileSize = new Vector2(tileMetres, tileMetres);
            layer.normalScale = 1f;
            layer.smoothness = 0.1f;
            if (layer.diffuseTexture == null) Debug.LogWarning($"[JackHouse] No colour texture for terrain layer '{set}'. Is Git LFS set up?");
            EditorUtility.SetDirty(layer);
            return layer;
        }

        /// <summary>World ground height from the terrain (falls back to the formula before the terrain exists).</summary>
        private static float Ground(float x, float z) =>
            _terrain != null ? _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y : GroundHeight(x, z);

        // ------------------------------------------------------------------ trees

        private static Material _bark, _branch;

        private static void ForestMaterials()
        {
            _bark = Lit("M_Forest_FirBark", LoadTexture(ForestRoot + "/Textures/FirBark_BaseColor"), new Color(0.78f, 0.74f, 0.7f), 0.1f,
                LoadTexture(ForestRoot + "/Textures/FirBark_Normal"));
            _branch = Lit("M_Forest_FirBranch", LoadTexture(ForestRoot + "/Textures/FirBranch_BaseColor"), new Color(0.7f, 0.76f, 0.68f), 0.05f,
                LoadTexture(ForestRoot + "/Textures/FirBranch_Normal"));
            Cutout(_branch, 0.42f);
            _bark.enableInstancing = true;
            _branch.enableInstancing = true;
        }

        private static void Cutout(Material m, float cutoff)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(m);
        }

        private static GameObject Tree(string model, Transform parent, Vector3 at, float yaw, float scale, float lod1, float cull, bool collider)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ForestRoot}/Models/{model}.fbx");
            if (asset == null) { ModelsMissing++; Debug.LogWarning($"[JackHouse] Can't load {ForestRoot}/Models/{model}.fbx"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = model;
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation;
            go.transform.localScale = asset.transform.localScale * scale;
            var lod0 = new List<Renderer>();
            var lod1r = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = mats[i] != null && mats[i].name.ToLowerInvariant().Contains("branch") ? _branch : _bark;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // canopy cards cast hard black shards on the ground; no shadows is also cheaper
                (r.name.Contains("LOD1") ? lod1r : lod0).Add(r);
            }
            var group = go.GetComponent<LODGroup>();
            if (group == null) group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(lod1, lod0.ToArray()), new LOD(cull, lod1r.ToArray()) });
            group.RecalculateBounds();
            if (collider)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                float s = go.transform.lossyScale.y;
                cap.radius = 0.32f / Mathf.Max(0.01f, go.transform.lossyScale.x);
                cap.height = 4f / s;
                cap.center = new Vector3(0f, 2f / s, 0f);
            }
            ModelsPlaced++;
            return go;
        }

        private static bool Clear(float x, float z, float house, float track) =>
            DistanceToHouse(x, z) >= house && DistanceToTrack(x, z) >= track;

        private static void PlaceTrees(Transform parent, System.Random rng)
        {
            ForestMaterials();
            var trees = Group(parent, "Trees").transform;
            var placed = new List<Vector2>();
            Vector2 c = _houseRect.center;
            float R() => (float)rng.NextDouble();

            bool FarEnough(Vector2 p, float min)
            {
                foreach (var q in placed) if ((q - p).sqrMagnitude < min * min) return false;
                return true;
            }

            // Big trees: a ring that starts 9-12 m from the walls and runs out to ~95 m.
            int count = 0, guard = 0;
            while (count < 560 && guard++ < 30000)
            {
                float a = R() * Mathf.PI * 2f, r = Mathf.Lerp(8f, 100f, Mathf.Sqrt(R()));
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float edge = 9.5f + 3f * Noise(p.x, p.y, 7f, 3.3f);
                if (!Clear(p.x, p.y, edge, 4.2f) || !FarEnough(p, 2.7f)) continue;
                float roll = R();
                string model = roll < 0.07f ? "DeadSpruce" : roll < 0.4f ? "Spruce_A" : roll < 0.75f ? "Spruce_B" : "Spruce_C";
                float scale = Mathf.Lerp(0.82f, 1.22f, R());
                bool near = DistanceToHouse(p.x, p.y) < 45f;
                Tree(model, trees, new Vector3(p.x, Ground(p.x, p.y) - 0.12f, p.y), R() * 360f, scale, 0.22f, 0.012f, near);
                placed.Add(p);
                count++;
            }

            // Saplings: undergrowth, thickest at the edge of the clearing.
            var young = Group(parent, "Saplings").transform;
            guard = 0; count = 0;
            while (count < 220 && guard++ < 20000)
            {
                float a = R() * Mathf.PI * 2f, r = Mathf.Lerp(5f, 70f, R() * R());
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!Clear(p.x, p.y, 5.5f, 2.4f) || !FarEnough(p, 1.3f)) continue;
                string model = R() < 0.55f ? "Sapling_A" : "Sapling_B";
                Tree(model, young, new Vector3(p.x, Ground(p.x, p.y) - 0.05f, p.y), R() * 360f, Mathf.Lerp(0.7f, 1.3f, R()), 0.12f, 0.02f, false);
                placed.Add(p);
                count++;
            }
        }

        // ------------------------------------------------------------------ the forest floor

        private static void PlaceGroundClutter(Transform parent, System.Random rng)
        {
            var floor = Group(parent, "Forest Floor").transform;
            float R() => (float)rng.NextDouble();
            Vector2 c = _houseRect.center;

            var fernMat = Lit("M_Forest_Fern", LoadTexture($"{PolyRoot}/Props/fern_02/fern_02_BaseColor"), new Color(1.0f, 1.08f, 0.9f), 0.1f,
                null);   // no normal map: seen from behind it turned whole drifts black at night
            Cutout(fernMat, 0.45f);
            fernMat.SetFloat("_Cull", 0f);
            fernMat.doubleSidedGI = true;
            fernMat.enableInstancing = true;

            void Scatter(string model, int n, float minR, float maxR, float minSize, float maxSize, bool byHeight, float cull, bool collider,
                float houseClear, float trackClear, Material swap = null, float sink = 0.02f, bool tiltToGround = true)
            {
                var group = Group(floor, model).transform;
                int placed = 0, guard = 0;
                while (placed < n && guard++ < n * 40)
                {
                    float a = R() * Mathf.PI * 2f, r = Mathf.Lerp(minR, maxR, Mathf.Sqrt(R()));
                    var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (!Clear(p.x, p.y, houseClear, trackClear)) continue;
                    float size = Mathf.Lerp(minSize, maxSize, R());
                    var go = Prop(model, group, model, new Vector3(p.x, Ground(p.x, p.y) - sink, p.y), Vector3.forward,
                        height: byHeight ? size : 0f, longest: byHeight ? 0f : size, collider: collider, extraYaw: R() * 360f);
                    if (go == null) return;
                    if (swap != null) foreach (var rr in go.GetComponentsInChildren<Renderer>()) { var m = rr.sharedMaterials; for (int i = 0; i < m.Length; i++) m[i] = swap; rr.sharedMaterials = m; }
                    // Small walk-through clutter (ferns, twigs) casts no moon shadow: at a low moon those shadows were long black blots.
                    if (!collider) foreach (var rr in go.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (tiltToGround)
                    {
                        Vector3 nrm = _terrain != null ? _terrain.terrainData.GetInterpolatedNormal(
                            (p.x - _terrain.transform.position.x) / TerrainSize, (p.y - _terrain.transform.position.z) / TerrainSize) : Vector3.up;
                        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, nrm, 0.7f)) * go.transform.rotation;
                    }
                    // Some Poly Haven FBX files come with their own LOD group (meshes named *_LOD0..n): keep their levels
                    // and only make the last one cull at our distance.
                    var lod = go.GetComponent<LODGroup>();
                    if (lod == null)
                    {
                        lod = go.AddComponent<LODGroup>();
                        lod.SetLODs(new[] { new LOD(cull, go.GetComponentsInChildren<Renderer>()) });
                    }
                    else
                    {
                        var levels = lod.GetLODs();
                        if (levels.Length > 0)
                        {
                            float before = levels.Length > 1 ? levels[levels.Length - 2].screenRelativeTransitionHeight : 1f;
                            levels[levels.Length - 1].screenRelativeTransitionHeight = Mathf.Min(cull, before * 0.9f);
                            lod.SetLODs(levels);
                        }
                    }
                    lod.RecalculateBounds();
                    go.isStatic = true;
                    placed++;
                }
            }

            // Ferns in drifts (more where the ground is damp and open), fallen branches everywhere, logs, stumps and rocks.
            Scatter("fern_02", 230, 5f, 45f, 0.45f, 0.95f, true, 0.035f, false, 3.0f, 1.8f, fernMat, 0.03f, false);
            Scatter("dry_branches_medium_01", 140, 3f, 40f, 0.8f, 2.0f, false, 0.03f, false, 1.6f, 1.2f);
            Scatter("dead_tree_trunk", 22, 10f, 55f, 3.5f, 6.5f, false, 0.02f, true, 6f, 3.5f, null, 0.12f);
            Scatter("tree_stump_01", 30, 8f, 55f, 0.45f, 0.8f, true, 0.02f, true, 5f, 3f, null, 0.05f);
            Scatter("rock_moss_set_01", 22, 8f, 60f, 0.8f, 1.8f, false, 0.02f, true, 5f, 3f, null, 0.15f);
            Scatter("rock_07", 26, 4f, 50f, 0.35f, 0.9f, false, 0.03f, true, 3f, 2f, null, 0.08f);
            Scatter("boulder_01", 8, 14f, 70f, 1.6f, 2.8f, false, 0.015f, true, 8f, 4f, null, 0.35f);
        }
    }
}
