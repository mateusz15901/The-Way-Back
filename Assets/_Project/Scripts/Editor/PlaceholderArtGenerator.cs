using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Generates simple procedural textures and materials for greybox scenes. Materials use the active
    /// render pipeline's default Lit shader, so they work in URP (and would in HDRP).
    /// Replace the textures/materials with real ones in place and every scene picks them up.
    /// </summary>
    public static class PlaceholderArtGenerator
    {
        public const string TextureFolder = ProjectPaths.PlaceholderArt + "/Textures";
        public const string MaterialFolder = ProjectPaths.PlaceholderArt + "/Materials";
        private const int Size = 256;

        public static void GenerateAll(bool overwrite)
        {
            ProjectPaths.EnsureFolder(TextureFolder);
            ProjectPaths.EnsureFolder(MaterialFolder);

            Texture("tex_concrete", overwrite, (x, y) => Grey(0.55f + 0.25f * Fbm(x, y, 8f, 1)));
            Texture("tex_asphalt", overwrite, (x, y) => Grey(0.12f + 0.08f * Fbm(x, y, 32f, 2) + Speck(x, y, 3, 0.985f) * 0.25f));
            Texture("tex_wood_planks", overwrite, WoodPlanks);
            Texture("tex_floor_tiles", overwrite, FloorTiles);
            Texture("tex_wallpaper", overwrite, Wallpaper);
            Texture("tex_fabric", overwrite, (x, y) => Grey(0.5f + 0.1f * Mathf.Sin(x * 300f) * Mathf.Sin(y * 300f) + 0.1f * Fbm(x, y, 16f, 4)));
            Texture("tex_grass", overwrite, (x, y) => new Color(0.16f, 0.22f, 0.1f) * (0.7f + 0.6f * Fbm(x, y, 24f, 5)));
            Vignette("tex_ui_vignette", overwrite);
            // 01_TheDrive forest road
            Texture("tex_forest_floor", overwrite, ForestFloor);
            Texture("tex_mud", overwrite, (x, y) => new Color(0.2f, 0.16f, 0.11f) * (0.6f + 0.6f * Fbm(x, y, 12f, 21)) + Grey(0.05f * Speck(x, y, 22, 0.97f)));
            Texture("tex_bark", overwrite, Bark);
            Texture("tex_needles", overwrite, (x, y) => new Color(0.09f, 0.14f, 0.08f) * (0.55f + 0.9f * Fbm(x, y, 40f, 23)));
            Texture("tex_rock", overwrite, (x, y) => Grey(0.3f + 0.25f * Fbm(x, y, 10f, 24)) * new Color(1f, 1f, 0.95f) + new Color(0f, 0.04f, 0f) * Mathf.Clamp01(Fbm(x, y, 5f, 25) * 2f - 0.9f));
            TextureWithAlpha("tex_fern", overwrite, Fern);
            TextureWithAlpha("tex_grass_blades", overwrite, GrassBlades);
            Texture("tex_chevron", overwrite, Chevron);
            AssetDatabase.Refresh();

            // Name, colour, texture, smoothness, metallic, emission
            Material("M_Concrete", new Color(0.62f, 0.62f, 0.6f), "tex_concrete", 0.15f, 0f, overwrite);
            Material("M_Asphalt", Color.white, "tex_asphalt", 0.35f, 0f, overwrite);
            Material("M_RoadLine", new Color(0.85f, 0.82f, 0.7f), null, 0.3f, 0f, overwrite);
            Material("M_Grass", Color.white, "tex_grass", 0.05f, 0f, overwrite);
            Material("M_Wood", new Color(0.55f, 0.42f, 0.3f), "tex_wood_planks", 0.25f, 0f, overwrite);
            Material("M_WoodDark", new Color(0.28f, 0.2f, 0.14f), "tex_wood_planks", 0.2f, 0f, overwrite);
            Material("M_FloorTiles", new Color(0.8f, 0.82f, 0.8f), "tex_floor_tiles", 0.55f, 0f, overwrite);
            Material("M_Wallpaper", new Color(0.7f, 0.66f, 0.55f), "tex_wallpaper", 0.1f, 0f, overwrite);
            Material("M_HospitalWall", new Color(0.82f, 0.86f, 0.84f), null, 0.3f, 0f, overwrite);
            Material("M_Fabric", new Color(0.35f, 0.38f, 0.42f), "tex_fabric", 0.05f, 0f, overwrite);
            Material("M_Bedding", new Color(0.86f, 0.88f, 0.9f), "tex_fabric", 0.05f, 0f, overwrite);
            Material("M_Mattress", new Color(0.55f, 0.5f, 0.42f), "tex_fabric", 0.05f, 0f, overwrite);
            Material("M_CarPaint", new Color(0.12f, 0.16f, 0.22f), null, 0.75f, 0.6f, overwrite);
            Material("M_CarInterior", new Color(0.09f, 0.09f, 0.1f), "tex_fabric", 0.2f, 0f, overwrite);
            Material("M_Plastic", new Color(0.15f, 0.15f, 0.16f), null, 0.45f, 0f, overwrite);
            Material("M_Metal", new Color(0.6f, 0.62f, 0.65f), null, 0.6f, 1f, overwrite);
            Material("M_Skin", new Color(0.72f, 0.56f, 0.46f), null, 0.3f, 0f, overwrite);
            Material("M_Uniform_Police", new Color(0.08f, 0.09f, 0.12f), "tex_fabric", 0.1f, 0f, overwrite);
            Material("M_Uniform_Medical", new Color(0.25f, 0.4f, 0.32f), "tex_fabric", 0.1f, 0f, overwrite);
            Material("M_Uniform_Paramedic", new Color(0.1f, 0.3f, 0.15f), "tex_fabric", 0.1f, 0f, overwrite);
            Material("M_Paper", new Color(0.92f, 0.9f, 0.84f), null, 0.05f, 0f, overwrite);
            Material("M_NewsBackdrop", new Color(0.05f, 0.12f, 0.25f), null, 0.4f, 0f, overwrite, emission: new Color(0.02f, 0.08f, 0.2f));
            Material("M_Screen", Color.black, null, 0.9f, 0f, overwrite, emission: new Color(0.25f, 0.35f, 0.4f));
            Material("M_LightFixture", Color.white, null, 0.5f, 0f, overwrite, emission: new Color(2.5f, 2.5f, 2.3f));
            Material("M_Glass", new Color(0.4f, 0.45f, 0.5f), null, 0.95f, 0f, overwrite);
            // 01_TheDrive forest road (wet: high smoothness so headlights glint off it)
            Material("M_WetAsphalt", new Color(0.62f, 0.62f, 0.64f), "tex_asphalt", 0.86f, 0f, overwrite);
            Material("M_Puddle", new Color(0.02f, 0.022f, 0.026f), null, 0.97f, 0f, overwrite);
            Material("M_ForestFloor", Color.white, "tex_forest_floor", 0.32f, 0f, overwrite);
            Material("M_Mud", Color.white, "tex_mud", 0.62f, 0f, overwrite);
            Material("M_Bark", Color.white, "tex_bark", 0.2f, 0f, overwrite);
            Material("M_Needles", Color.white, "tex_needles", 0.12f, 0f, overwrite);
            Material("M_Undergrowth", new Color(0.75f, 0.8f, 0.65f), "tex_needles", 0.18f, 0f, overwrite);
            Material("M_Fern", Color.white, "tex_fern", 0.3f, 0f, overwrite, cutout: true);
            Material("M_GrassBlades", Color.white, "tex_grass_blades", 0.35f, 0f, overwrite, cutout: true);
            Material("M_Rock", Color.white, "tex_rock", 0.4f, 0f, overwrite);
            Material("M_PostWhite", new Color(0.72f, 0.72f, 0.7f), null, 0.5f, 0f, overwrite);
            Material("M_Reflector", new Color(0.85f, 0.45f, 0.08f), null, 0.9f, 0f, overwrite, emission: new Color(0.18f, 0.08f, 0.01f));
            Material("M_Chevron", Color.white, "tex_chevron", 0.35f, 0f, overwrite);
            AssetDatabase.SaveAssets();
        }

        public static Material Load(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{name}.mat");

        // ------------------------------------------------------------------ materials

        private static Shader LitShader()
        {
            // Shader.Find returns null (not a destroyed object) when missing, so ?? is safe here.
            bool hdrp = GraphicsSettings.defaultRenderPipeline != null &&
                        GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("HDRenderPipeline");
            if (hdrp) return Shader.Find("HDRP/Lit");
            return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        private static void Material(string name, Color color, string texture, float smoothness, float metallic,
            bool overwrite, Color? emission = null, bool cutout = false)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null && !overwrite) return;

            bool isNew = material == null;
            if (isNew) material = new Material(LitShader());

            material.color = color; // maps to _BaseColor (URP/HDRP) via [MainColor]
            if (texture != null)
                material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}.png");
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (emission.HasValue && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (cutout)
            {
                // Alpha-tested, two-sided foliage cards (URP Lit property names; HDRP ignores the ones it lacks).
                if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
                if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", 0.5f);
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
                material.doubleSidedGI = true;
            }
            material.enableInstancing = true;

            if (isNew) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
        }

        // ------------------------------------------------------------------ textures

        private delegate Color Pixel(float u, float v);

        private static void Texture(string name, bool overwrite, Pixel pixel)
        {
            string path = $"{TextureFolder}/{name}.png";
            if (!overwrite && File.Exists(path)) return;

            var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = pixel(x / (float)Size, y / (float)Size);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void TextureWithAlpha(string name, bool overwrite, Pixel pixel)
        {
            string path = $"{TextureFolder}/{name}.png";
            if (!overwrite && File.Exists(path)) return;

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = pixel(x / (float)Size, y / (float)Size);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        /// <summary>Black with transparent centre, for the UI edge-darkening overlay.</summary>
        private static void Vignette(string name, bool overwrite)
        {
            string path = $"{TextureFolder}/{name}.png";
            if (!overwrite && File.Exists(path)) return;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = x / (Size - 1f) * 2f - 1f, dy = y / (Size - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Sqrt(2f);
                    pixels[y * Size + x] = new Color(0f, 0f, 0f, Mathf.SmoothStep(0.25f, 1f, r));
                }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        public static Texture2D LoadTexture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{name}.png");

        private static Color Grey(float v) => new Color(v, v, v);

        /// <summary>Tileable fractal noise (sampled on a torus so textures wrap without seams).</summary>
        private static float Fbm(float u, float v, float scale, int seed)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int o = 0; o < 4; o++)
            {
                sum += amp * TileNoise(u, v, scale * freq, seed + o * 13);
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum;
        }

        private static float TileNoise(float u, float v, float scale, int seed)
        {
            // Blend four offsets so the noise is periodic over [0,1].
            float a = Mathf.PerlinNoise(u * scale + seed, v * scale + seed);
            float b = Mathf.PerlinNoise((u - 1f) * scale + seed, v * scale + seed);
            float c = Mathf.PerlinNoise(u * scale + seed, (v - 1f) * scale + seed);
            float d = Mathf.PerlinNoise((u - 1f) * scale + seed, (v - 1f) * scale + seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Speck(float u, float v, int seed, float threshold)
        {
            float h = Mathf.Abs(Mathf.Sin((Mathf.Floor(u * Size) * 12.9898f + Mathf.Floor(v * Size) * 78.233f + seed) * 43758.5453f)) % 1f;
            return h > threshold ? 1f : 0f;
        }

        private static Color WoodPlanks(float u, float v)
        {
            const int planks = 4;
            float plank = Mathf.Floor(v * planks);
            float local = v * planks - plank;
            float grain = Mathf.Sin((u * 40f + TileNoise(u, v, 4f, (int)plank) * 6f) * Mathf.PI) * 0.5f + 0.5f;
            float tone = 0.75f + 0.15f * TileNoise(u, plank * 0.37f, 2f, 7) + 0.1f * grain;
            float gap = local < 0.03f ? 0.35f : 1f;
            return new Color(0.62f, 0.45f, 0.3f) * tone * gap;
        }

        private static Color FloorTiles(float u, float v)
        {
            const int tiles = 4;
            float fu = u * tiles % 1f, fv = v * tiles % 1f;
            bool grout = fu < 0.025f || fv < 0.025f;
            float dirt = 0.85f + 0.15f * Fbm(u, v, 8f, 9);
            return grout ? Grey(0.45f) : Grey(0.92f * dirt);
        }

        private static Color ForestFloor(float u, float v)
        {
            // Wet needle litter and dead leaves over dark soil.
            float soil = Fbm(u, v, 10f, 31);
            float litter = Fbm(u, v, 48f, 32);
            var c = Color.Lerp(new Color(0.12f, 0.09f, 0.06f), new Color(0.24f, 0.2f, 0.12f), litter);
            c = Color.Lerp(c, new Color(0.1f, 0.14f, 0.07f), Mathf.Clamp01(soil * 2.2f - 1.1f)); // moss patches
            return c * (0.75f + 0.5f * soil) + Grey(0.08f * Speck(u, v, 33, 0.96f));
        }

        private static Color Bark(float u, float v)
        {
            // Vertical furrows (v runs up the trunk).
            float furrow = Mathf.Abs(Mathf.Sin((u * 14f + TileNoise(u, v, 3f, 41) * 1.5f) * Mathf.PI));
            float tone = 0.6f + 0.4f * Fbm(u, v * 0.25f, 16f, 42);
            var c = new Color(0.2f, 0.16f, 0.12f) * tone * Mathf.Lerp(0.45f, 1f, furrow);
            return Color.Lerp(c, new Color(0.12f, 0.16f, 0.08f), Mathf.Clamp01(Fbm(u, v, 6f, 43) * 2f - 1.15f)); // lichen
        }

        /// <summary>One fern frond, stem up the middle (v = 0 at the base), leaflets angled towards the tip.</summary>
        private static Color Fern(float u, float v)
        {
            float x = Mathf.Abs(u - 0.5f) * 2f;                              // 0 at the stem, 1 at the edge
            float width = 0.95f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 0.92f + 0.04f)), 0.8f);
            float leaflet = Mathf.Repeat(v * 18f - x * 1.6f, 1f);            // angled leaflets
            float leafletShape = Mathf.Sin(leaflet * Mathf.PI);
            bool stem = x < 0.035f && v < 0.97f;
            bool leaf = x < width * (0.25f + 0.75f * leafletShape) && leafletShape > 0.25f;
            float alpha = stem || leaf ? 1f : 0f;
            var c = Color.Lerp(new Color(0.08f, 0.15f, 0.05f), new Color(0.2f, 0.26f, 0.08f), v * 0.6f + 0.3f * Fbm(u, v, 8f, 51));
            if (stem) c = new Color(0.16f, 0.14f, 0.06f);
            return new Color(c.r, c.g, c.b, alpha);
        }

        /// <summary>A tuft of grass blades (v = 0 at the root).</summary>
        private static Color GrassBlades(float u, float v)
        {
            float alpha = 0f;
            for (int k = 0; k < 9; k++)
            {
                float root = 0.1f + k * 0.1f + (Mathf.Sin(k * 12.9898f) * 0.5f) * 0.06f;
                float lean = Mathf.Sin(k * 4.1f) * 0.25f;
                float height = 0.55f + 0.4f * Mathf.Abs(Mathf.Sin(k * 7.7f));
                if (v > height) continue;
                float centre = root + lean * v * v;
                float halfWidth = 0.022f * (1f - v / height);
                if (Mathf.Abs(u - centre) < halfWidth) alpha = 1f;
            }
            var c = Color.Lerp(new Color(0.12f, 0.15f, 0.06f), new Color(0.32f, 0.33f, 0.16f), v);
            return new Color(c.r, c.g, c.b, alpha);
        }

        /// <summary>Bend warning board: white chevron pointing left on black, white border.</summary>
        private static Color Chevron(float u, float v)
        {
            bool border = u < 0.05f || u > 0.95f || v < 0.05f || v > 0.95f;
            float arm = Mathf.Abs(v - 0.5f) * 0.9f;                         // "<": x grows with distance from the middle
            bool chevron = Mathf.Abs((u - 0.3f) - arm) < 0.11f && v > 0.12f && v < 0.88f;
            return border || chevron ? Grey(0.92f) : Grey(0.03f);
        }

        private static Color Wallpaper(float u, float v)
        {
            float stripe = Mathf.Sin(u * Mathf.PI * 2f * 8f) > 0.6f ? 0.9f : 1f;
            float stain = 1f - 0.25f * Mathf.Clamp01(Fbm(u, v, 3f, 11) - 0.45f) * 3f;
            return new Color(0.78f, 0.72f, 0.58f) * stripe * stain;
        }
    }
}
