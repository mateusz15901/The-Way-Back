using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Puts the real (CC0, Poly Haven) textures in Assets/Game/Shared/Art/ThirdParty onto the placeholder materials,
    /// in place, so every scene that uses M_WetAsphalt, M_ForestFloor, M_HospitalWall etc. picks them up without
    /// changing its builder. Runs on every Set Up / Rebuild (after the placeholder materials exist) and from the
    /// menu Tools > The Way Back > Apply Real Textures. If a texture set is missing the material is left as it was.
    ///
    /// Texture sets are folders with NAME_BaseColor (jpg, or png with alpha for foliage), NAME_Normal (OpenGL
    /// normal map) and NAME_MaskMS (png: R metallic, G ambient occlusion, A smoothness). URP Lit reads smoothness
    /// from the metallic map's alpha and occlusion from the green channel of its occlusion map, so the one MaskMS
    /// texture feeds both slots. Sources and licences: Assets/Game/Shared/Art/ThirdParty/CREDITS.md.
    ///
    /// Also gives greybox cubes real-world UVs (<see cref="ApplyWorldUvs"/>), so a 6 m wall shows its plaster at the
    /// same scale as a 1 m cupboard instead of one stretched copy per face.
    /// </summary>
    public static class ThirdPartyArt
    {
        public const string Root = "Assets/Game/Shared/Art/ThirdParty/PolyHaven";
        /// <summary>AmbientCG (CC0) sets, same layout as <see cref="Root"/>; a Surface with <c>ambient</c> set reads from here.</summary>
        public const string AmbientRoot = "Assets/Game/Shared/Art/ThirdParty/AmbientCG";
        public const string WorldUvFolder = ProjectPaths.Root + "/Art/Generated/WorldUV";

        /// <summary>One material and the texture set it gets.</summary>
        private class Surface
        {
            public string material, set;
            /// <summary>Texture repeats per UV unit of the mesh it's mostly used on (world-UV cubes: 1 UV = 1 m).</summary>
            public float tiling = 1f;
            /// <summary>Multiplies the texture colour; white keeps the photo as it is.</summary>
            public Color tint = Color.white;
            public float normalScale = 1f;
            public bool foliage;
            /// <summary>True: the set lives under <see cref="AmbientRoot"/> instead of <see cref="Root"/>.</summary>
            public bool ambient;
        }

        private static readonly Surface[] Surfaces =
        {
            // 01_TheDrive. Road UVs: 1 unit = 7 m (across the road and along it). Ground UVs: 1 unit = 4 m.
            new Surface { material = "M_WetAsphalt", set = "Surfaces/asphalt_02", tiling = 2.5f, tint = new Color(0.82f, 0.82f, 0.84f) },
            new Surface { material = "M_Asphalt", set = "Surfaces/asphalt_02", tiling = 0.4f },
            new Surface { material = "M_Mud", set = "Surfaces/brown_mud_02", tiling = 1.6f, tint = new Color(0.85f, 0.85f, 0.85f) },
            new Surface { material = "M_ForestFloor", set = "Surfaces/forest_leaves_04", tiling = 1.8f, tint = new Color(0.8f, 0.8f, 0.78f) },
            new Surface { material = "M_Bark", set = "Surfaces/pine_bark", tiling = 1f, tint = new Color(0.75f, 0.72f, 0.7f) },
            new Surface { material = "M_Rock", set = "Surfaces/mossy_rock", tiling = 1f, normalScale = 1.2f },
            new Surface { material = "M_SpruceBranch", set = "Foliage/SpruceBranch", foliage = true, tint = new Color(0.78f, 0.82f, 0.78f) },
            new Surface { material = "M_Fern", set = "Foliage/FernFrond", foliage = true },
            new Surface { material = "M_GrassBlades", set = "Foliage/GrassTuft", foliage = true, tint = new Color(0.85f, 0.85f, 0.8f) },
            // Interiors (greybox cubes get world UVs: 1 unit = 1 m).
            new Surface { material = "M_FloorTiles", set = "Surfaces/tiles_107", ambient = true, tiling = 0.5f, tint = new Color(0.86f, 0.89f, 0.9f) },
            new Surface { material = "M_HospitalWall", set = "Surfaces/white_plaster_02", tiling = 0.4f, tint = new Color(0.92f, 0.97f, 0.95f) },
            new Surface { material = "M_Concrete", set = "Surfaces/concrete_floor_worn_001", tiling = 0.4f },
            new Surface { material = "M_Wallpaper", set = "Surfaces/beige_wall_001", tiling = 0.5f },
            new Surface { material = "M_Wood", set = "Surfaces/brown_planks_04", tiling = 0.6f },
            new Surface { material = "M_WoodDark", set = "Surfaces/dark_wooden_planks", tiling = 0.6f },
            new Surface { material = "M_Fabric", set = "Surfaces/poly_wool_herringbone", tiling = 2f, tint = new Color(0.75f, 0.78f, 0.82f) },
            new Surface { material = "M_CarInterior", set = "Surfaces/poly_wool_herringbone", tiling = 3f, tint = new Color(0.32f, 0.32f, 0.34f) },
            new Surface { material = "M_Grass", set = "Surfaces/grass_ground", tiling = 0.5f, tint = new Color(0.8f, 0.85f, 0.75f) },
            // Uniform cloth: neutral grey weave, so the tint is the uniform colour (the plain materials were flat colour + a sine pattern).
            new Surface { material = "M_Uniform_Police", set = "Surfaces/terlenka", tiling = 6f, tint = new Color(0.1f, 0.115f, 0.16f) },
            new Surface { material = "M_Uniform_Medical", set = "Surfaces/stretch_poplin", tiling = 6f, tint = new Color(0.32f, 0.52f, 0.42f) },
            new Surface { material = "M_Uniform_Paramedic", set = "Surfaces/stretch_poplin", tiling = 6f, tint = new Color(0.13f, 0.4f, 0.2f) },
            // AmbientCG (CC0): the generic props that were flat colour.
            new Surface { material = "M_Metal", set = "Surfaces/metal_063", ambient = true, tiling = 1f },
            new Surface { material = "M_Plastic", set = "Surfaces/plastic_006", ambient = true, tiling = 2f },
            new Surface { material = "M_Paper", set = "Surfaces/paper_001", ambient = true, tiling = 3f },
            new Surface { material = "M_Mattress", set = "Surfaces/rough_linen", tiling = 2f, tint = new Color(0.72f, 0.65f, 0.55f) },
            new Surface { material = "M_Bedding", set = "Surfaces/cotton_jersey", tiling = 1.5f, tint = new Color(1.25f, 1.25f, 1.3f) },
        };

        /// <summary>
        /// Parallax depth (URP Lit height scale, in UV-ish units; 0.08 is the ceiling) for each texture set that ships a
        /// NAME_Height map. Bricks, block and roof tiles get the most relief, planks and plaster a little.
        /// </summary>
        private static readonly Dictionary<string, float> HeightScale = new Dictionary<string, float>
        {
            { "brick_wall_005", 0.05f }, { "concrete_block_wall", 0.04f }, { "grey_roof_tiles", 0.04f }, { "pine_bark", 0.04f },
            { "mossy_rock", 0.03f }, { "forest_leaves_04", 0.03f }, { "brown_mud_02", 0.03f }, { "concrete_floor_damaged_01", 0.03f },
            { "brown_planks_04", 0.02f }, { "dark_wooden_planks", 0.02f }, { "old_wood_floor", 0.02f }, { "asphalt_02", 0.02f },
            { "dirty_concrete", 0.02f }, { "worn_cracked_plaster", 0.02f }, { "tiles_107", 0.02f },
        };

        /// <summary>
        /// Gives a material parallax relief from the set's NAME_Height map (white = high), if the set has one and a depth
        /// is listed above. Call after the other maps are assigned. Returns true if relief was applied.
        /// </summary>
        public static bool ApplyHeight(Material material, string setFolder, string setName, float tiling)
        {
            if (material == null || !material.HasProperty("_ParallaxMap")) return false;
            if (!HeightScale.TryGetValue(setName, out float depth)) return false;
            var height = LoadTexture($"{setFolder}/{setName}_Height");
            if (height == null) return false;
            material.SetTexture("_ParallaxMap", height);
            material.SetTextureScale("_ParallaxMap", new Vector2(tiling, tiling));
            material.SetFloat("_Parallax", depth);
            material.EnableKeyword("_PARALLAXMAP");
            return true;
        }

        [MenuItem("Tools/The Way Back/Apply Real Textures", priority = 22)]
        public static void ApplyFromMenu()
        {
            int n = Apply();
            Debug.Log($"[The Way Back] Real textures applied to {n} material(s). Rebuild the scenes for world-scale UVs on greybox geometry.");
        }

        /// <summary>Updates the placeholder materials in place. Returns how many got real textures.</summary>
        public static int Apply()
        {
            EnsureFoliageMaterial("M_SpruceBranch", new Color(0.12f, 0.17f, 0.1f));
            int applied = 0;
            foreach (var s in Surfaces)
            {
                var material = PlaceholderArtGenerator.Load(s.material);
                if (material == null) continue;
                string folder = $"{(s.ambient ? AmbientRoot : Root)}/{s.set}";
                string name = System.IO.Path.GetFileName(s.set);
                var baseMap = LoadTexture($"{folder}/{name}_BaseColor");
                if (baseMap == null) continue;
                var normal = LoadTexture($"{folder}/{name}_Normal");
                var mask = LoadTexture($"{folder}/{name}_MaskMS");

                material.SetTexture("_BaseMap", baseMap);
                material.mainTexture = baseMap;
                material.color = s.tint;
                var scale = new Vector2(s.tiling, s.tiling);
                material.SetTextureScale("_BaseMap", scale);
                material.mainTextureScale = scale;

                if (normal != null && material.HasProperty("_BumpMap"))
                {
                    material.SetTexture("_BumpMap", normal);
                    material.SetFloat("_BumpScale", s.normalScale);
                    material.EnableKeyword("_NORMALMAP");
                }
                if (mask != null && material.HasProperty("_MetallicGlossMap"))
                {
                    material.SetTexture("_MetallicGlossMap", mask);
                    material.EnableKeyword("_METALLICSPECGLOSSMAP");
                    if (material.HasProperty("_SmoothnessTextureChannel")) material.SetFloat("_SmoothnessTextureChannel", 0f);
                    material.SetFloat("_Smoothness", 1f); // multiplies the map
                    material.SetFloat("_Metallic", 0f);
                    material.SetTexture("_OcclusionMap", mask);
                    material.SetFloat("_OcclusionStrength", 1f);
                    material.EnableKeyword("_OCCLUSIONMAP");
                }
                else if (s.foliage && material.HasProperty("_Smoothness"))
                {
                    material.SetFloat("_Smoothness", 0.25f);
                }
                if (s.foliage)
                {
                    if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", 0.4f);
                    if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
                    if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
                    material.EnableKeyword("_ALPHATEST_ON");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                    material.doubleSidedGI = true;
                }
                if (!s.foliage) ApplyHeight(material, folder, name, s.tiling);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                applied++;
            }

            // The solid core inside each spruce reads as deep shade between the branch cards.
            var needles = PlaceholderArtGenerator.Load("M_Needles");
            if (needles != null)
            {
                needles.color = new Color(0.42f, 0.5f, 0.42f);
                if (needles.HasProperty("_Smoothness")) needles.SetFloat("_Smoothness", 0.05f);
                EditorUtility.SetDirty(needles);
            }
            AssetDatabase.SaveAssets();
            return applied;
        }

        /// <summary>Creates an alpha-tested, two-sided foliage material next to the placeholder ones if it doesn't exist yet.</summary>
        private static void EnsureFoliageMaterial(string name, Color fallback)
        {
            if (PlaceholderArtGenerator.Load(name) != null) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = fallback, enableInstancing = true };
            // Without the textures it falls back to the generated needle texture, so the trees still render.
            var needles = PlaceholderArtGenerator.LoadTexture("tex_needles");
            if (needles != null) material.mainTexture = needles;
            ProjectPaths.EnsureFolder(PlaceholderArtGenerator.MaterialFolder);
            AssetDatabase.CreateAsset(material, $"{PlaceholderArtGenerator.MaterialFolder}/{name}.mat");
        }

        public static Texture2D LoadTexture(string pathWithoutExtension)
        {
            foreach (var ext in new[] { ".png", ".jpg", ".tga" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(pathWithoutExtension + ext);
                if (t != null) return t;
            }
            return null;
        }

        // ------------------------------------------------------------------ world-scale UVs for greybox cubes

        /// <summary>
        /// Swaps Unity's built-in cube (UV 0..1 on every face, whatever its size) for a cube whose UVs are in metres,
        /// on every greybox box made of one of the tiling surfaces above. Meshes are shared between boxes of the same size and saved to
        /// Art/Generated/WorldUV/SCENE.asset (regenerated with the scene).
        /// </summary>
        public static void ApplyWorldUvs(Scene scene, string sceneName)
        {
            var builtinCube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (builtinCube == null) return;
            ProjectPaths.EnsureFolder(WorldUvFolder);
            string assetPath = $"{WorldUvFolder}/{sceneName}.asset";
            AssetDatabase.DeleteAsset(assetPath);

            var tiled = new HashSet<string>();
            foreach (var surface in Surfaces) if (!surface.foliage) tiled.Add(surface.material);
            var bySize = new Dictionary<Vector3Int, Mesh>();
            var meshes = new List<Mesh>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh != builtinCube) continue;
                    // Only boxes made of a tiling surface; a cube showing a picture (TV, photo, sign) keeps 0..1 UVs.
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (renderer == null || renderer.sharedMaterial == null || !tiled.Contains(renderer.sharedMaterial.name)) continue;
                    Vector3 s = filter.transform.lossyScale;
                    var key = new Vector3Int(Mathf.RoundToInt(Mathf.Abs(s.x) * 100f), Mathf.RoundToInt(Mathf.Abs(s.y) * 100f), Mathf.RoundToInt(Mathf.Abs(s.z) * 100f));
                    if (!bySize.TryGetValue(key, out var mesh))
                    {
                        mesh = WorldUvCube(new Vector3(key.x, key.y, key.z) / 100f);
                        bySize[key] = mesh;
                        meshes.Add(mesh);
                    }
                    filter.sharedMesh = mesh;
                    if (PrefabUtility.IsPartOfPrefabInstance(filter)) PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                }

            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], assetPath);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], assetPath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Unit cube (like the built-in one) whose UVs measure 'size' metres along each face.</summary>
        private static Mesh WorldUvCube(Vector3 size)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            void Face(Vector3 normal, Vector3 right, Vector3 up, float width, float height)
            {
                int i = v.Count;
                Vector3 c = normal * 0.5f;
                v.Add(c - right * 0.5f - up * 0.5f); uv.Add(new Vector2(0f, 0f));
                v.Add(c + right * 0.5f - up * 0.5f); uv.Add(new Vector2(width, 0f));
                v.Add(c + right * 0.5f + up * 0.5f); uv.Add(new Vector2(width, height));
                v.Add(c - right * 0.5f + up * 0.5f); uv.Add(new Vector2(0f, height));
                for (int k = 0; k < 4; k++) n.Add(normal);
                // Front faces need cross(b - a, c - a) along the outward normal; with right x up = -normal that's a, c, b / a, d, c.
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.down, Vector3.right, Vector3.back, size.x, size.z);

            var mesh = new Mesh { name = $"Box_{size.x:0.##}x{size.y:0.##}x{size.z:0.##}" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
