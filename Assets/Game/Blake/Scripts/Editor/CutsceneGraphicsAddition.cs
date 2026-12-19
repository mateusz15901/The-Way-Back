using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if TWB_URP
using UnityEngine.Rendering.Universal;
#endif
using TheWayBack.EditorTools;
using static TheWayBack.EditorTools.GreyboxKit;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Brings the cutscene scenes (01 to 05) up towards the look of scene 07. Runs after whichever builder made each
    /// scene (a <c>Chapter01SceneBuilder.SceneAdditions</c> entry), so no scene builder is touched:
    /// <list type="bullet">
    /// <item>A per-scene colour grade like 07's (neutral tonemap, bloom, grain, chromatic fringe, vignette),
    /// as a Volume that sits above the shared grade. 05 gets a shallow depth of field on the detectives.</item>
    /// <item>Hospital (04) and interview room (05): shaped ceiling light pools with shadows, window light, bounce
    /// light, and set dressing (ceiling tiles, skirting, window with blinds, privacy curtain, handrails, doors, signs,
    /// IV stand, notice boards, clock, camera dome, jug and cups on the table), all procedural, with real-looking
    /// materials (smoothness, emission) instead of flat boxes.</item>
    /// </list>
    /// Everything lives under one root per scene and generated profiles/materials go to the (git-ignored) Generated folder.
    /// </summary>
    [InitializeOnLoad]
    public static class CutsceneGraphicsAddition
    {
        private const string Folder = "Assets/Game/Blake/Art/Generated/Cutscene";

        static CutsceneGraphicsAddition()
        {
            Register(D.DriveScene, () => AddGrade(D.DriveScene, Grade.Drive));
            Register(D.NewsCrashScene, () => AddGrade(D.NewsCrashScene, Grade.Home));
            Register(D.RescueScene, () => AddGrade(D.RescueScene, Grade.Rescue));
            Register(D.HospitalScene, () => { AddGrade(D.HospitalScene, Grade.Hospital); DressHospital(); });
            Register(D.PoliceScene, () => { AddGrade(D.PoliceScene, Grade.Police); DressPolice(); });
        }

        private static void Register(string scene, System.Action action)
        {
            Chapter01SceneBuilder.SceneAdditions.TryGetValue(scene, out var existing);
            Chapter01SceneBuilder.SceneAdditions[scene] = existing + action;
        }

        // ------------------------------------------------------------------ materials

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        private static Material Mat(string name, Color color, float smoothness = 0.3f, float metallic = 0f, Color? emission = null)
        {
            string path = $"{Folder}/{name}.mat";
            ProjectPaths.EnsureFolder(Folder);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", emission.Value);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ grades

        private enum Grade { Drive, Home, Rescue, Hospital, Police }

        private static void AddGrade(string scene, Grade grade)
        {
            ProjectPaths.EnsureFolder(Folder);
            string path = $"{Folder}/VP_Cutscene_{grade}.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
#if TWB_URP
            // Neutral rather than ACES (ACES crushes a dark cutscene to black), a little exposure, then a per-scene look.
            var tone = Vc<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = Vc<ColorAdjustments>(profile);
            var vignette = Vc<Vignette>(profile);
            var grain = Vc<FilmGrain>(profile);
            var bloom = Vc<Bloom>(profile);
            var ca = Vc<ChromaticAberration>(profile);

            grain.type.Override(FilmGrainLookup.Medium4);
            grain.response.Override(0.7f);

            switch (grade)
            {
                case Grade.Drive:       // cold wet night, headlights bloom
                    color.postExposure.Override(0.45f); color.contrast.Override(14f); color.saturation.Override(-14f);
                    color.colorFilter.Override(new Color(0.93f, 0.97f, 1f));
                    bloom.threshold.Override(0.8f); bloom.intensity.Override(0.75f); bloom.scatter.Override(0.75f);
                    vignette.intensity.Override(0.34f); vignette.smoothness.Override(0.5f);
                    grain.intensity.Override(0.3f); ca.intensity.Override(0.18f);
                    break;
                case Grade.Home:        // a lamplit room cooled by the television
                    color.postExposure.Override(0.35f); color.contrast.Override(10f); color.saturation.Override(-8f);
                    bloom.threshold.Override(0.85f); bloom.intensity.Override(0.65f); bloom.scatter.Override(0.7f);
                    vignette.intensity.Override(0.36f); vignette.smoothness.Override(0.5f);
                    grain.intensity.Override(0.28f); ca.intensity.Override(0.12f);
                    break;
                case Grade.Rescue:      // strobing red/blue through a haze
                    color.postExposure.Override(0.4f); color.contrast.Override(14f); color.saturation.Override(-6f);
                    bloom.threshold.Override(0.7f); bloom.intensity.Override(1.0f); bloom.scatter.Override(0.8f);
                    vignette.intensity.Override(0.4f); vignette.smoothness.Override(0.45f);
                    grain.intensity.Override(0.34f); ca.intensity.Override(0.28f);
                    break;
                case Grade.Hospital:    // cold clinical, slightly green, fluorescent bloom
                    color.postExposure.Override(0.5f); color.contrast.Override(8f); color.saturation.Override(-16f);
                    color.colorFilter.Override(new Color(0.94f, 1f, 0.98f));
                    bloom.threshold.Override(0.9f); bloom.intensity.Override(0.7f); bloom.scatter.Override(0.72f);
                    vignette.intensity.Override(0.3f); vignette.smoothness.Override(0.5f);
                    grain.intensity.Override(0.22f); ca.intensity.Override(0.1f);
                    break;
                case Grade.Police:      // one hard light in a dim room
                    color.postExposure.Override(0.5f); color.contrast.Override(16f); color.saturation.Override(-20f);
                    bloom.threshold.Override(0.95f); bloom.intensity.Override(0.5f); bloom.scatter.Override(0.65f);
                    vignette.intensity.Override(0.42f); vignette.smoothness.Override(0.5f);
                    grain.intensity.Override(0.3f); ca.intensity.Override(0.1f);

                    var dof = Vc<DepthOfField>(profile);   // the detectives are about 2 m away: the room behind softens
                    dof.mode.Override(DepthOfFieldMode.Bokeh);
                    dof.focusDistance.Override(2.0f);
                    dof.focalLength.Override(50f);
                    dof.aperture.Override(3.2f);
                    break;
            }
#endif
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject($"Volume ({scene} cutscene grade)");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 12;   // above the shared grade (0) and 01's night grade (10)
            volume.sharedProfile = profile;
        }

#if TWB_URP
        private static T Vc<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);   // sub-asset, or it is lost on reload
            return c;
        }
#endif

        // ------------------------------------------------------------------ small builders

        private static GameObject B(Transform p, string name, Vector3 pos, Vector3 size, Material m, Vector3 euler = default) =>
            Box(p, name, pos, size, m, euler, collider: false);

        private static GameObject Cyl(Transform p, string name, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default) =>
            Primitive(PrimitiveType.Cylinder, p, name, pos, scale, m, euler, collider: false);

        private static void NoShadow(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Ceiling tile grid: thin dark lines every 0.6 m, just under the ceiling.</summary>
        private static void CeilingTiles(Transform p, Vector2 half, float y, Material m)
        {
            var g = Group(p, "Ceiling Tiles").transform;
            for (float x = -half.x + 0.3f; x < half.x; x += 0.6f)
                NoShadow(B(g, "TileLine_X", new Vector3(x, y, 0f), new Vector3(0.012f, 0.004f, half.y * 2f), m));
            for (float z = -half.y + 0.3f; z < half.y; z += 0.6f)
                NoShadow(B(g, "TileLine_Z", new Vector3(0f, y, z), new Vector3(half.x * 2f, 0.004f, 0.012f), m));
        }

        /// <summary>Skirting board round a rectangular room (inner size), 10 cm high.</summary>
        private static void Skirting(Transform p, Vector2 half, Material m, float height = 0.1f, string skip = null)
        {
            var g = Group(p, "Skirting").transform;
            float t = 0.02f, h = height / 2f;
            if (skip != "north") B(g, "N", new Vector3(0f, h, half.y - t / 2f), new Vector3(half.x * 2f, height, t), m);
            if (skip != "south") B(g, "S", new Vector3(0f, h, -half.y + t / 2f), new Vector3(half.x * 2f, height, t), m);
            B(g, "E", new Vector3(half.x - t / 2f, h, 0f), new Vector3(t, height, half.y * 2f), m);
            B(g, "W", new Vector3(-half.x + t / 2f, h, 0f), new Vector3(t, height, half.y * 2f), m);
        }

        // ------------------------------------------------------------------ 04 hospital

        private static void DressHospital()
        {
            var root = new GameObject("--- Hospital dressing (graphics pass) ---").transform;
            var white = Mat("CG_PaintWhite", new Color(0.88f, 0.9f, 0.9f), 0.35f);
            var trim = Mat("CG_Trim", new Color(0.22f, 0.25f, 0.27f), 0.4f);
            var steel = Mat("CG_Steel", new Color(0.7f, 0.72f, 0.74f), 0.8f, 1f);
            var rail = Mat("CG_Handrail", new Color(0.6f, 0.75f, 0.78f), 0.55f);
            var curtain = Mat("CG_Curtain", new Color(0.45f, 0.62f, 0.66f), 0.05f);
            var night = Mat("CG_NightWindow", new Color(0.02f, 0.03f, 0.05f), 0.9f, 0f, new Color(0.05f, 0.09f, 0.2f));
            var exit = Mat("CG_ExitSign", new Color(0.05f, 0.4f, 0.15f), 0.4f, 0f, new Color(0.1f, 1.2f, 0.4f));
            var door = Mat("CG_DoorBlue", new Color(0.3f, 0.45f, 0.55f), 0.35f);
            var wood = Mat("CG_DoorEdge", new Color(0.55f, 0.45f, 0.35f), 0.3f);
            var glow = Mat("CG_PanelGlow", new Color(0.8f, 0.9f, 0.9f), 0.2f, 0f, new Color(0.9f, 1f, 1f));
            var paper = Mat("CG_Paper", new Color(0.9f, 0.9f, 0.86f), 0.1f);
            var bag = Mat("CG_DripBag", new Color(0.8f, 0.9f, 0.95f), 0.9f, 0f, new Color(0.05f, 0.07f, 0.08f));
            var floorStripe = Mat("CG_FloorStripe", new Color(0.1f, 0.4f, 0.55f), 0.6f);

            // ---- the ward (inner room 4.5 x 2.8 x 5.0 around the origin) ----
            var ward = Group(root, "Ward").transform;
            var half = new Vector2(2.25f, 2.5f);
            CeilingTiles(ward, half, 2.79f, trim);
            Skirting(ward, half, trim, 0.12f);

            // window on the west wall with venetian blind slats and a night glow outside
            var win = Group(ward, "Window", new Vector3(-2.22f, 1.55f, -0.1f)).transform;
            B(win, "Night", new Vector3(-0.012f, 0f, 0f), new Vector3(0.02f, 1.25f, 1.7f), night);
            B(win, "Frame_Top", new Vector3(0f, 0.65f, 0f), new Vector3(0.07f, 0.07f, 1.84f), white);
            B(win, "Frame_Bottom", new Vector3(0f, -0.65f, 0f), new Vector3(0.1f, 0.07f, 1.84f), white);
            B(win, "Frame_Mullion", new Vector3(0f, 0f, 0f), new Vector3(0.06f, 1.25f, 0.05f), white);
            B(win, "Frame_Left", new Vector3(0f, 0f, -0.9f), new Vector3(0.07f, 1.3f, 0.07f), white);
            B(win, "Frame_Right", new Vector3(0f, 0f, 0.9f), new Vector3(0.07f, 1.3f, 0.07f), white);
            for (int i = 0; i < 12; i++)   // half-drawn blind
                NoShadow(B(win, "Slat", new Vector3(0.05f, 0.55f - i * 0.035f, 0f), new Vector3(0.025f, 0.02f, 1.7f), steel, new Vector3(0f, 0f, 22f)));
            SpotLight(win, "Night Spill", new Vector3(0.25f, 0.1f, 0f), new Vector3(15f, 90f, 0f), new Color(0.45f, 0.6f, 1f), 1.6f, 6f, 110f, LightShadows.None);

            // privacy curtain on a ceiling track at the east side of the bed, in folds
            var cur = Group(ward, "Privacy Curtain", new Vector3(1.55f, 0f, 0f)).transform;
            B(cur, "Track", new Vector3(0f, 2.3f, 0f), new Vector3(0.03f, 0.03f, 3.2f), steel);
            for (int i = 0; i < 16; i++)
            {
                float z = -1.55f + i * 0.2f;
                B(cur, "Fold", new Vector3((i % 2 == 0 ? 0.04f : -0.04f), 1.1f, z), new Vector3(0.025f, 2.1f, 0.24f), curtain, new Vector3(0f, i % 2 == 0 ? 14f : -14f, 0f));
            }
            B(cur, "Hem", new Vector3(0f, 0.12f, 0f), new Vector3(0.05f, 0.04f, 3.2f), trim);

            // door-wall details (the wall the camera faces, z = 2.5): handrail, sanitiser, whiteboard, clock
            var north = Group(ward, "North Wall Details").transform;
            B(north, "Handrail", new Vector3(-1.2f, 0.92f, 2.455f), new Vector3(2.1f, 0.05f, 0.05f), rail);
            for (float x = -2.1f; x < -0.2f; x += 0.7f) B(north, "Handrail Bracket", new Vector3(x, 0.92f, 2.47f), new Vector3(0.03f, 0.03f, 0.05f), steel);
            B(north, "Sanitiser", new Vector3(-0.35f, 1.3f, 2.44f), new Vector3(0.1f, 0.2f, 0.08f), white);
            B(north, "Sanitiser Pump", new Vector3(-0.35f, 1.18f, 2.4f), new Vector3(0.03f, 0.03f, 0.06f), steel);
            B(north, "Whiteboard Frame", new Vector3(-1.35f, 1.65f, 2.475f), new Vector3(0.96f, 0.66f, 0.03f), steel);
            B(north, "Whiteboard", new Vector3(-1.35f, 1.65f, 2.455f), new Vector3(0.9f, 0.6f, 0.01f), paper);
            for (int i = 0; i < 5; i++)
                B(north, "Board Line", new Vector3(-1.5f + (i % 2) * 0.06f, 1.82f - i * 0.1f, 2.449f), new Vector3(0.55f - (i % 3) * 0.1f, 0.012f, 0.004f), trim);
            var clockFace = Cyl(north, "Clock Face", new Vector3(1.9f, 2.25f, 2.47f), new Vector3(0.34f, 0.012f, 0.34f), paper, new Vector3(90f, 0f, 0f));
            Cyl(north, "Clock Rim", new Vector3(1.9f, 2.25f, 2.482f), new Vector3(0.37f, 0.01f, 0.37f), trim, new Vector3(90f, 0f, 0f));
            B(north, "Clock Hand H", new Vector3(1.9f, 2.28f, 2.455f), new Vector3(0.012f, 0.1f, 0.004f), trim);
            B(north, "Clock Hand M", new Vector3(1.94f, 2.25f, 2.455f), new Vector3(0.14f, 0.01f, 0.004f), trim);
            clockFace.name = "Clock Face";

            // IV stand and drip between the bed and the monitor
            var iv = Group(ward, "IV Stand", new Vector3(-0.7f, 0f, -0.25f)).transform;
            Cyl(iv, "Base", new Vector3(0f, 0.04f, 0f), new Vector3(0.5f, 0.02f, 0.5f), steel);
            Cyl(iv, "Pole", new Vector3(0f, 0.95f, 0f), new Vector3(0.025f, 0.95f, 0.025f), steel);
            B(iv, "Arm", new Vector3(0f, 1.86f, 0f), new Vector3(0.3f, 0.02f, 0.02f), steel);
            B(iv, "Bag", new Vector3(0.1f, 1.7f, 0f), new Vector3(0.1f, 0.2f, 0.035f), bag);
            B(iv, "Pump", new Vector3(0.04f, 1.15f, 0f), new Vector3(0.14f, 0.12f, 0.1f), white);
            B(iv, "Pump Light", new Vector3(0.04f, 1.15f, 0.052f), new Vector3(0.05f, 0.02f, 0.004f), Mat("CG_PumpLed", Color.black, 0.5f, 0f, new Color(0.2f, 1.4f, 0.4f)));

            // ceiling pools: the strip lights as soft cones with shadows, plus a little bounce so walls aren't black
            var lights = Group(root, "Ward Lighting").transform;
            SpotLight(lights, "Ceiling Pool Bed", new Vector3(0f, 2.7f, 0.2f), new Vector3(90f, 0f, 0f), new Color(0.9f, 0.97f, 1f), 3.2f, 5.5f, 100f, LightShadows.Soft);
            PointLight(lights, "Wall Bounce W", new Vector3(-1.8f, 1.5f, 1.2f), new Color(0.7f, 0.85f, 0.88f), 0.55f, 4f, LightShadows.None);
            PointLight(lights, "Wall Bounce E", new Vector3(1.8f, 1.6f, -0.4f), new Color(0.75f, 0.9f, 0.85f), 0.45f, 4f, LightShadows.None);
            // dim corridor glow through the doorway
            SpotLight(lights, "Corridor Spill", new Vector3(0.6f, 2.4f, 3.7f), new Vector3(70f, 180f, 0f), new Color(0.9f, 0.97f, 1f), 2.4f, 6f, 90f, LightShadows.None);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.17f, 0.19f, 0.2f);
            RenderSettings.ambientEquatorColor = new Color(0.13f, 0.145f, 0.15f);
            RenderSettings.ambientGroundColor = new Color(0.07f, 0.075f, 0.075f);

            // ---- the corridor (14 x 2.8 x 2.4 centred on z = 3.85, x from -7 to 7, back wall at z = 5.05) ----
            var cor = Group(root, "Corridor", new Vector3(0f, 0f, 3.85f)).transform;
            CeilingTiles(cor, new Vector2(7f, 1.2f), 2.79f, trim);
            B(cor, "Back Skirting", new Vector3(0f, 0.06f, 1.18f), new Vector3(14f, 0.12f, 0.02f), trim);
            B(cor, "Back Handrail", new Vector3(0f, 0.92f, 1.14f), new Vector3(14f, 0.05f, 0.05f), rail);
            B(cor, "Floor Stripe", new Vector3(0f, 0.004f, 0.55f), new Vector3(14f, 0.004f, 0.12f), floorStripe);
            float[] doorX = { -5.6f, -3.2f, -0.8f, 4.6f };
            for (int i = 0; i < doorX.Length; i++)
            {
                var d = Group(cor, $"Ward Door {i + 1}", new Vector3(doorX[i], 0f, 1.16f)).transform;
                B(d, "Frame", new Vector3(0f, 1.05f, 0.005f), new Vector3(1.22f, 2.14f, 0.025f), wood);
                B(d, "Leaf", new Vector3(0f, 1.03f, -0.005f), new Vector3(1.1f, 2.08f, 0.03f), door);
                B(d, "Vision Panel", new Vector3(0f, 1.5f, -0.025f), new Vector3(0.18f, 0.5f, 0.006f), glow);
                B(d, "Handle", new Vector3(0.45f, 1.0f, -0.05f), new Vector3(0.1f, 0.025f, 0.025f), steel);
                B(d, "Number Plate", new Vector3(0f, 2.28f, -0.01f), new Vector3(0.3f, 0.1f, 0.01f), paper);
            }
            B(cor, "Exit Sign", new Vector3(5.6f, 2.45f, 1.16f), new Vector3(0.55f, 0.18f, 0.03f), exit);
            B(cor, "Notice Board", new Vector3(2.3f, 1.55f, 1.17f), new Vector3(1.0f, 0.7f, 0.03f), Mat("CG_Cork", new Color(0.5f, 0.38f, 0.26f), 0.05f));
            for (int i = 0; i < 4; i++)
                B(cor, "Notice", new Vector3(2.0f + i * 0.24f, 1.55f + (i % 2) * 0.1f, 1.15f), new Vector3(0.17f, 0.22f, 0.004f), paper);
            for (float x = -6f; x < 6f; x += 3f)   // light panels: a bright emissive strip under each fixture
                B(cor, "Light Panel", new Vector3(x + 0.5f, 2.77f, 0f), new Vector3(1.2f, 0.02f, 0.28f), glow);
            SpotLight(cor, "Corridor Pool A", new Vector3(-3f, 2.7f, 0f), new Vector3(90f, 0f, 0f), new Color(0.9f, 0.97f, 1f), 3f, 5f, 100f, LightShadows.Soft);
            SpotLight(cor, "Corridor Pool B", new Vector3(3.5f, 2.7f, 0f), new Vector3(90f, 0f, 0f), new Color(0.9f, 0.97f, 1f), 3f, 5f, 100f, LightShadows.Soft);
            PointLight(cor, "Exit Glow", new Vector3(5.6f, 2.2f, 0.9f), new Color(0.2f, 1f, 0.5f), 0.5f, 3f, LightShadows.None);
        }

        // ------------------------------------------------------------------ 05 police interview

        private static void DressPolice()
        {
            var root = new GameObject("--- Interview room dressing (graphics pass) ---").transform;
            var trim = Mat("CG_PoliceTrim", new Color(0.12f, 0.13f, 0.14f), 0.35f);
            var paintLow = Mat("CG_PoliceDado", new Color(0.2f, 0.27f, 0.29f), 0.25f);
            var steel = Mat("CG_PoliceSteel", new Color(0.55f, 0.57f, 0.6f), 0.75f, 1f);
            var cabinet = Mat("CG_Cabinet", new Color(0.35f, 0.38f, 0.4f), 0.55f, 0.6f);
            var plastic = Mat("CG_Jug", new Color(0.8f, 0.9f, 0.95f), 0.9f, 0f, new Color(0.02f, 0.03f, 0.04f));
            var cup = Mat("CG_Cup", new Color(0.92f, 0.92f, 0.9f), 0.6f);
            var paper = Mat("CG_PolicePaper", new Color(0.9f, 0.88f, 0.8f), 0.1f);
            var cold = Mat("CG_HighWindow", new Color(0.02f, 0.03f, 0.05f), 0.9f, 0f, new Color(0.08f, 0.13f, 0.28f));
            var led = Mat("CG_RecLed", Color.black, 0.5f, 0f, new Color(2.2f, 0.12f, 0.08f));
            var lens = Mat("CG_Lens", new Color(0.02f, 0.02f, 0.03f), 0.95f, 0.5f);
            var sign = Mat("CG_Sign", new Color(0.7f, 0.1f, 0.1f), 0.3f);

            // room inner 4 x 2.7 x 4, centred; the camera looks +z at the north wall (z = 2)
            var half = new Vector2(2f, 2f);
            CeilingTiles(root, half, 2.69f, trim);
            Skirting(root, half, trim, 0.12f);

            // two-tone wall: darker painted dado on the north wall and a rail above it
            B(root, "North Dado", new Vector3(0f, 0.55f, 1.985f), new Vector3(4f, 1.1f, 0.02f), paintLow);
            B(root, "North Dado Rail", new Vector3(0f, 1.11f, 1.98f), new Vector3(4f, 0.04f, 0.03f), trim);
            B(root, "East Dado", new Vector3(1.985f, 0.55f, 0f), new Vector3(0.02f, 1.1f, 4f), paintLow);
            B(root, "West Dado", new Vector3(-1.985f, 0.55f, 0f), new Vector3(0.02f, 1.1f, 4f), paintLow);

            // high barred window, cold night light falling across the two detectives
            var win = Group(root, "High Window", new Vector3(1.1f, 1.95f, 1.975f)).transform;
            B(win, "Night", new Vector3(0f, 0f, 0f), new Vector3(0.9f, 0.4f, 0.015f), cold);
            for (int i = 0; i < 5; i++) B(win, "Bar", new Vector3(-0.36f + i * 0.18f, 0f, -0.01f), new Vector3(0.025f, 0.42f, 0.025f), steel);
            B(win, "Frame", new Vector3(0f, 0.22f, -0.005f), new Vector3(0.96f, 0.04f, 0.04f), trim);
            B(win, "Frame2", new Vector3(0f, -0.22f, -0.005f), new Vector3(0.96f, 0.04f, 0.04f), trim);
            SpotLight(win, "Night Light", new Vector3(0f, -0.1f, -0.15f), new Vector3(50f, 180f, 0f), new Color(0.45f, 0.58f, 0.95f), 3.2f, 5.5f, 80f, LightShadows.Soft);

            // wall clock, no-smoking sign, radiator, filing cabinet
            Cyl(root, "Clock Face", new Vector3(-1.1f, 2.0f, 1.96f), new Vector3(0.3f, 0.012f, 0.3f), paper, new Vector3(90f, 0f, 0f));
            Cyl(root, "Clock Rim", new Vector3(-1.1f, 2.0f, 1.972f), new Vector3(0.33f, 0.01f, 0.33f), trim, new Vector3(90f, 0f, 0f));
            B(root, "Clock Hand H", new Vector3(-1.1f, 2.03f, 1.945f), new Vector3(0.012f, 0.09f, 0.004f), trim);
            B(root, "Clock Hand M", new Vector3(-1.06f, 2.0f, 1.945f), new Vector3(0.12f, 0.01f, 0.004f), trim);
            B(root, "Sign", new Vector3(-0.2f, 1.7f, 1.965f), new Vector3(0.22f, 0.22f, 0.01f), sign);
            B(root, "Sign Bar", new Vector3(-0.2f, 1.7f, 1.958f), new Vector3(0.2f, 0.025f, 0.004f), paper);
            var rad = Group(root, "Radiator", new Vector3(-1.4f, 0.45f, 1.9f)).transform;
            for (int i = 0; i < 9; i++) B(rad, "Fin", new Vector3(-0.32f + i * 0.08f, 0f, 0f), new Vector3(0.05f, 0.5f, 0.06f), Mat("CG_Radiator", new Color(0.82f, 0.82f, 0.8f), 0.4f));
            B(root, "Filing Cabinet", new Vector3(-1.7f, 0.65f, 1.65f), new Vector3(0.45f, 1.3f, 0.6f), cabinet);
            for (int i = 0; i < 4; i++)
            {
                B(root, "Drawer Line", new Vector3(-1.7f, 0.2f + i * 0.32f, 1.34f), new Vector3(0.42f, 0.01f, 0.005f), trim);
                B(root, "Drawer Handle", new Vector3(-1.7f, 0.33f + i * 0.32f, 1.34f), new Vector3(0.14f, 0.02f, 0.02f), steel);
            }

            // CCTV dome in the north-east ceiling corner
            B(root, "Dome Bracket", new Vector3(1.7f, 2.6f, 1.7f), new Vector3(0.05f, 0.1f, 0.05f), trim);
            Primitive(PrimitiveType.Sphere, root, "CCTV Dome", new Vector3(1.7f, 2.5f, 1.7f), new Vector3(0.2f, 0.16f, 0.2f), lens, collider: false);

            // table dressing: jug and cups, a stack of paper, the recorder's red light
            B(root, "Jug", new Vector3(0.1f, 0.89f, 0.35f), new Vector3(0.1f, 0.2f, 0.1f), plastic);
            B(root, "Cup 1", new Vector3(-0.1f, 0.81f, 0.4f), new Vector3(0.06f, 0.09f, 0.06f), cup);
            B(root, "Cup 2", new Vector3(0.28f, 0.81f, 0.45f), new Vector3(0.06f, 0.09f, 0.06f), cup);
            B(root, "Papers", new Vector3(-0.1f, 0.78f, 0.15f), new Vector3(0.21f, 0.015f, 0.3f), paper, new Vector3(0f, 12f, 0f));
            B(root, "Recorder LED", new Vector3(-0.38f, 0.83f, 0.01f), new Vector3(0.012f, 0.006f, 0.012f), led);
            PointLight(root, "Recorder Glow", new Vector3(-0.38f, 0.86f, 0.01f), new Color(1f, 0.1f, 0.06f), 0.12f, 0.6f, LightShadows.None);

            // one hard overhead pool (the existing ceiling point light becomes a dim fill), shadows on
            var existing = GameObject.Find("CeilingLight");
            if (existing != null)
            {
                var l = existing.GetComponent<Light>();
                if (l != null) l.intensity = 0.6f;
            }
            SpotLight(root, "Overhead Pool", new Vector3(0f, 2.6f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.94f, 0.82f), 5.5f, 5f, 95f, LightShadows.Soft);
            PointLight(root, "Cool Wall Bounce", new Vector3(0f, 1.6f, 1.6f), new Color(0.6f, 0.72f, 0.9f), 0.35f, 4f, LightShadows.None);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.1f, 0.115f, 0.125f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.08f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.037f, 0.04f);
        }
    }
}
