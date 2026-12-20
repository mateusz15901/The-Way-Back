using System.IO;
using UnityEditor;
using UnityEngine;
using TheWayBack.EditorTools;
using TheWayOut.Blake.Acting;
using static TheWayBack.EditorTools.GreyboxKit;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// The news studio filmed by the TV in scene 02: a bright broadcast set after a typical evening bulletin. A white desk, a
    /// gradient blue wall with a city window on one side and a globe graphic on the other, ring lights across the top, and the
    /// presenter seated behind the desk with his hands clasped, looking into the lens (see <see cref="NewsAnchorLayer"/>).
    /// Wall, window and globe are small textures drawn here in code (no imported art) into
    /// <c>Assets/Game/Blake/Art/Generated</c>, which is rebuilt with the scene.
    /// </summary>
    public static class NewsStudioSet
    {
        private const string TextureFolder = "Assets/Game/Blake/Art/Generated/Textures";
        private const string MaterialFolder = "Assets/Game/Blake/Art/Generated/Materials";

        /// <summary>Height of the desk top above the studio floor; the presenter's forearms rest on it.</summary>
        public const float DeskTop = 0.76f;
        /// <summary>The presenter sits this far behind the studio origin (towards the wall), facing the lens.</summary>
        public const float SeatZ = 1.12f;

        public struct Set
        {
            public Transform anchor;
            public Transform notes;
        }

        /// <summary>Builds wall, graphics, ring lights, desk and the seated presenter under <paramref name="studio"/>.</summary>
        public static Set Build(Transform studio)
        {
            Directory.CreateDirectory(TextureFolder);
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();

            var wall = Unlit("M_NewsStudio_Wall", Save("news_wall", WallTexture()));
            var skyline = Unlit("M_NewsStudio_City", Save("news_city", CityTexture()));
            var globe = Unlit("M_NewsStudio_Globe", Save("news_globe", GlobeTexture()));
            var glow = Unlit("M_NewsStudio_Glow", null, new Color(0.75f, 0.9f, 1f));
            var blueGlow = Unlit("M_NewsStudio_Blue", null, new Color(0.15f, 0.5f, 1f));
            var frame = Lit("M_NewsStudio_Frame", new Color(0.12f, 0.14f, 0.18f), 0.6f);
            var deskWhite = Lit("M_NewsStudio_Desk", new Color(0.93f, 0.94f, 0.96f), 0.55f);
            var deskTop = Lit("M_NewsStudio_DeskTop", new Color(0.97f, 0.97f, 0.98f), 0.8f);
            var paper = Lit("M_NewsStudio_Paper", new Color(0.92f, 0.92f, 0.9f), 0.1f);

            // Back wall and the two framed graphics either side of the presenter.
            Box(studio, "Backdrop", new Vector3(0f, 2.25f, 3.3f), new Vector3(10f, 4.5f, 0.2f), wall, collider: false);
            Panel(studio, "City Window", new Vector3(-1.75f, 1.38f, 3.15f), new Vector2(1.75f, 1.2f), skyline, frame);
            Panel(studio, "Globe Graphic", new Vector3(1.75f, 1.38f, 3.15f), new Vector2(1.75f, 1.2f), globe, frame);
            // Thin light strips either side of the presenter's head.
            foreach (float x in new[] { -0.62f, 0.62f })
                Box(studio, "Light Strip", new Vector3(x, 1.4f, 3.14f), new Vector3(0.035f, 1.5f, 0.02f), glow, collider: false);

            // Ring lights across the top (half of each ring is out of the shot).
            foreach (float x in new[] { -2.1f, 2.1f })
                Ring(studio, "Ring Light", new Vector3(x, 3.3f, 3.0f), 1.35f, 36, glow);

            // Desk: white, glossy top, glowing blue strip down the front.
            Box(studio, "Desk Body", new Vector3(0f, (DeskTop - 0.03f) * 0.5f, 0.6f), new Vector3(2.8f, DeskTop - 0.03f, 0.9f), deskWhite);
            Box(studio, "Desk Top", new Vector3(0f, DeskTop - 0.015f, 0.6f), new Vector3(2.86f, 0.03f, 0.96f), deskTop);
            Box(studio, "Desk Glow Strip", new Vector3(0f, 0.38f, 0.145f), new Vector3(2.5f, 0.05f, 0.012f), blueGlow, collider: false);
            var notes = Box(studio, "Notes", new Vector3(0.55f, DeskTop + 0.004f, 0.66f), new Vector3(0.21f, 0.008f, 0.3f), paper, collider: false);
            notes.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);

            // The presenter, seated behind the desk, in the middle of the shot.
            var prefab = PrefabBuilder.LoadProp("PH_Person_Anchor_Seated");
            Transform anchor;
            if (prefab == null)
            {
                Debug.LogWarning("[Blake] PH_Person_Anchor_Seated is missing; run Tools > The Way Back > Rebuild Placeholder Prefabs and Scenes.");
                anchor = Group(studio, "Anchor (missing prefab)", new Vector3(0f, 0f, SeatZ), 180f).transform;
            }
            else
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetParent(studio, false);
                go.transform.localPosition = new Vector3(0f, 0f, SeatZ);
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                go.name = "Anchor";
                anchor = go.transform;
            }

            // Lights: the key and fill come from the camera side, the rim picks him out from the wall.
            PointLight(studio, "Front Fill", new Vector3(0.9f, 1.7f, -1.8f), new Color(1f, 0.97f, 0.92f), 1.6f, 7f, LightShadows.None);
            return new Set { anchor = anchor, notes = notes.transform };
        }

        /// <summary>Gives the seated presenter his acting once the broadcast camera exists.</summary>
        public static void Animate(Set set, Transform lens)
        {
            if (set.anchor == null || set.anchor.Find("Model") == null) return;
            if (set.anchor.GetComponent<CharacterActor>() == null) set.anchor.gameObject.AddComponent<CharacterActor>();
            var layer = set.anchor.GetComponent<NewsAnchorLayer>();
            if (layer == null) layer = set.anchor.gameObject.AddComponent<NewsAnchorLayer>();
            layer.lens = lens;
            layer.notes = set.notes;
            layer.clasp = new Vector3(0f, DeskTop + 0.05f, 0.40f);
            layer.elbowOut = 0.35f;
            var actor = set.anchor.GetComponent<CharacterActor>();
            actor.breathDegrees = 0.5f;
            actor.headDriftDegrees = 0.35f;
        }

        // ------------------------------------------------------------------ pieces

        private static void Panel(Transform parent, string name, Vector3 centre, Vector2 size, Material picture, Material frame)
        {
            Box(parent, name + " Frame", centre + new Vector3(0f, 0f, 0.03f), new Vector3(size.x + 0.1f, size.y + 0.1f, 0.03f), frame, collider: false);
            Box(parent, name, centre, new Vector3(size.x, size.y, 0.02f), picture, collider: false);
        }

        private static void Ring(Transform parent, string name, Vector3 centre, float radius, int segments, Material material)
        {
            var ring = Group(parent, name, centre).transform;
            float step = 2f * Mathf.PI / segments;
            float length = 2f * radius * Mathf.Tan(step * 0.5f) * 1.04f;
            for (int i = 0; i < segments; i++)
            {
                float a = i * step;
                var pos = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                Box(ring, "Seg", pos, new Vector3(length, 0.09f, 0.05f), material, new Vector3(0f, 0f, a * Mathf.Rad2Deg + 90f), collider: false);
            }
        }

        // ------------------------------------------------------------------ textures

        private static Texture2D WallTexture()
        {
            const int w = 64, h = 256;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                // Deep blue at the bottom, lighter towards the top, like a lit studio cyclorama.
                var c = Color.Lerp(new Color(0.03f, 0.1f, 0.26f), new Color(0.14f, 0.36f, 0.62f), Mathf.SmoothStep(0f, 1f, v));
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }
            return Make(w, h, px);
        }

        private static Texture2D CityTexture()
        {
            const int w = 512, h = 352;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                var sky = Color.Lerp(new Color(0.88f, 0.93f, 0.98f), new Color(0.42f, 0.64f, 0.88f), v);
                for (int x = 0; x < w; x++) px[y * w + x] = sky;
            }
            var rng = new System.Random(7);
            // Two layers of towers: pale, hazy ones behind, darker ones in front, with lit windows.
            for (int layer = 0; layer < 2; layer++)
            {
                int x = -10;
                while (x < w)
                {
                    int bw = rng.Next(28, 62);
                    int bh = (int)(h * (layer == 0 ? Mathf.Lerp(0.3f, 0.7f, (float)rng.NextDouble()) : Mathf.Lerp(0.2f, 0.52f, (float)rng.NextDouble())));
                    Color body = layer == 0 ? new Color(0.62f, 0.72f, 0.84f) : new Color(0.28f, 0.38f, 0.52f);
                    for (int bx = Mathf.Max(0, x); bx < Mathf.Min(w, x + bw); bx++)
                        for (int by = 0; by < bh; by++)
                        {
                            Color c = body;
                            if (bx % 9 < 5 && by % 11 < 6 && bx > x + 3 && bx < x + bw - 3 && by < bh - 6)
                                c = Color.Lerp(body, layer == 0 ? new Color(0.9f, 0.95f, 1f) : new Color(0.75f, 0.88f, 1f), 0.45f);
                            px[by * w + bx] = c;
                        }
                    x += bw + rng.Next(2, 10);
                }
            }
            return Make(w, h, px);
        }

        private static Texture2D GlobeTexture()
        {
            const int w = 512, h = 352;
            var px = new Color32[w * h];
            Vector2 centre = new Vector2(w * 0.56f, h * 0.5f);
            float radius = h * 0.42f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)(h - 1);
                    Color c = Color.Lerp(new Color(0.02f, 0.07f, 0.2f), new Color(0.06f, 0.2f, 0.45f), v);
                    Vector2 d = new Vector2(x, y) - centre;
                    float r = d.magnitude / radius;
                    if (r < 1f)
                    {
                        // Sphere shading plus latitude and longitude lines.
                        float z = Mathf.Sqrt(1f - r * r);
                        float lat = Mathf.Asin(d.y / radius) * Mathf.Rad2Deg;
                        float lon = Mathf.Atan2(d.x / radius, z) * Mathf.Rad2Deg;
                        float light = Mathf.Clamp01(0.35f + 0.65f * z - d.x / radius * 0.18f);
                        Color globe = Color.Lerp(new Color(0.05f, 0.25f, 0.6f), new Color(0.3f, 0.7f, 1f), light);
                        bool line = Mathf.Abs(Mathf.Repeat(lat + 15f, 30f) - 15f) < 0.9f || Mathf.Abs(Mathf.Repeat(lon + 15f, 30f) - 15f) < 1.1f;
                        if (line) globe = Color.Lerp(globe, Color.white, 0.55f);
                        c = Color.Lerp(c, globe, Mathf.SmoothStep(1f, 0.97f, r));
                    }
                    // A soft bright ring round the globe.
                    float ring = Mathf.Exp(-Mathf.Pow((r - 1.12f) * 16f, 2f));
                    c = Color.Lerp(c, new Color(0.55f, 0.85f, 1f), ring * 0.7f);
                    px[y * w + x] = c;
                }
            return Make(w, h, px);
        }

        private static Texture2D Make(int w, int h, Color32[] pixels)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D Save(string name, Texture2D tex)
        {
            string path = $"{TextureFolder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ materials

        private static Material Unlit(string name, Texture2D texture, Color? colour = null)
        {
            var material = LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture"));
            material.SetColor("_BaseColor", colour ?? Color.white);
            if (texture != null) { material.SetTexture("_BaseMap", texture); material.mainTexture = texture; }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Lit(string name, Color colour, float smoothness)
        {
            var material = LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreate(string name, Shader shader)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
