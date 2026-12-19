using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TheWayBack.EditorTools;
using D = TheWayBack.EditorTools.Chapter01DataBuilder;

namespace TheWayOut.Jack.EditorTools
{
    public static partial class JackBasementHouseBuilder
    {
        /// <summary>
        /// Rebuilds only 07_JackWakes, then writes screenshots of every room and a text report (materials without textures,
        /// colliders standing in doorways, door leaves outside their openings) to "HouseShots" next to the Assets folder.
        /// Meant for batch mode:
        /// <c>Unity.exe -batchmode -projectPath &lt;project&gt; -executeMethod TheWayOut.Jack.EditorTools.JackBasementHouseBuilder.RebuildAndInspect -logFile &lt;file&gt;</c>
        /// (no -nographics: the screenshots need the GPU). Also on the menu.
        /// </summary>
        [MenuItem("Tools/The Way Back/Chapter 1/Rebuild and Inspect 07 House")]
        public static void RebuildAndInspect()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "HouseShots"));
            Directory.CreateDirectory(outDir);
            var report = new StringBuilder();
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type != LogType.Log || msg.Contains("[JackHouse]"))
                    report.AppendLine($"[{type}] {msg}" + (type == LogType.Exception ? "\n" + stack : ""));
            };

            AssetDatabase.Refresh();
            string path = Chapter01SceneBuilder.ScenePath(D.JackScene);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                Build();
                if (Chapter01SceneBuilder.SceneAdditions.TryGetValue(D.JackScene, out var additions)) additions?.Invoke();
                ThirdPartyArt.ApplyWorldUvs(scene, D.JackScene);
                Chapter01SceneBuilder.AssignSaveIds(scene);
                EditorSceneManager.SaveScene(scene, path);
            }
            catch (System.Exception e)
            {
                report.AppendLine("BUILD FAILED: " + e);
            }

            Physics.SyncTransforms();
            CheckMaterials(report);
            CheckDoorways(report);
            Shoot(outDir, report);
            WalkTest(report);

            File.WriteAllText(Path.Combine(outDir, "report.txt"), report.ToString());
            Debug.Log($"[JackHouse] Inspection written to {outDir}");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void CheckMaterials(StringBuilder report)
        {
            report.AppendLine("\n== Materials without a colour texture (surfaces) or with a missing shader");
            var seen = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) { report.AppendLine($"  null material on {PathOf(r.transform)}"); continue; }
                    if (!seen.Add(m)) continue;
                    if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader") report.AppendLine($"  bad shader: {m.name} on {PathOf(r.transform)}");
                    if (m.name.StartsWith("M_H_") && m.name.Contains("_0.") && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null)
                        report.AppendLine($"  no texture: {m.name} (e.g. {PathOf(r.transform)})");
                    if (m.name.StartsWith("M_PH_") && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null)
                        report.AppendLine($"  no texture: {m.name} (e.g. {PathOf(r.transform)})");
                    if (m.name == "M_H_Fallback") report.AppendLine($"  grey fallback on {PathOf(r.transform)}");
                }
        }

        private static void CheckDoorways(StringBuilder report)
        {
            report.AppendLine("\n== Solid colliders standing in a doorway (1.0 m either side of the opening)");
            foreach (var door in Object.FindObjectsByType<TheWayBack.Interaction.Door>(FindObjectsSortMode.None))
                Doorway(report, door.name, door.transform);
            var cellar = GameObject.Find("Cellar Door");
            if (cellar != null) Doorway(report, cellar.name, cellar.transform);
        }

        private static void Doorway(StringBuilder report, string name, Transform hinge)
        {
            var leaf = hinge.GetComponent<BoxCollider>();
            if (leaf == null) return;
            Bounds b = leaf.bounds;
            Vector3 centre = b.center;
            bool alongX = b.size.x > b.size.z;
            Vector3 half = alongX ? new Vector3(0.45f, 0.8f, 1.0f) : new Vector3(1.0f, 0.8f, 0.45f);
            report.AppendLine($"  {name}: leaf centre {centre:F2}, size {b.size:F2}");
            foreach (var c in Physics.OverlapBox(centre, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(hinge) || c.transform == hinge) continue;
                string n = PathOf(c.transform);
                if (n.Contains("/Wall") || n.Contains("Floor") || n.Contains("Ceiling") || n.Contains("Slab")) continue;
                report.AppendLine($"    blocked by {n}");
            }
        }

        // name, eye position, look-at point
        private static readonly (string, Vector3, Vector3)[] Shots =
        {
            ("01_cellarA_wake", new Vector3(8.3f, BY + 1.6f, 1.3f), new Vector3(9.5f, BY + 1.0f, 3.0f)),
            ("02_cellarA_west", new Vector3(9.8f, BY + 1.6f, 2.0f), new Vector3(6.4f, BY + 0.8f, 2.4f)),
            ("03_cellarA_door", new Vector3(8.6f, BY + 1.6f, 1.6f), new Vector3(7.4f, BY + 1.0f, 4.2f)),
            ("04_cellarA_bench", new Vector3(8.6f, BY + 1.6f, 2.4f), new Vector3(10.8f, BY + 0.8f, 2.6f)),
            ("05_cellarB_stairs", new Vector3(7.2f, BY + 1.6f, 5.0f), new Vector3(10.0f, BY + 1.2f, 6.7f)),
            ("06_cellar_stairs_up", new Vector3(7.0f, BY + 1.7f, 5.6f), new Vector3(10.4f, 0.3f, 6.7f)),
            ("07_utility", new Vector3(7.0f, 1.6f, 4.8f), new Vector3(10.5f, 0.8f, 6.5f)),
            ("08_utility_to_kitchen", new Vector3(9.0f, 1.6f, 6.0f), new Vector3(10.6f, 1.0f, 4.2f)),
            ("09_kitchen", new Vector3(10.6f, 1.6f, 3.6f), new Vector3(7.0f, 0.8f, 1.0f)),
            ("10_kitchen_units", new Vector3(8.0f, 1.6f, 1.0f), new Vector3(8.5f, 0.9f, 4.2f)),
            ("11_hall_front", new Vector3(5.0f, 1.6f, 6.6f), new Vector3(5.2f, 1.0f, 0f)),
            ("12_hall_stairs", new Vector3(4.7f, 1.6f, 0.8f), new Vector3(5.7f, 1.5f, 5.0f)),
            ("13_lounge", new Vector3(3.9f, 1.6f, 2.9f), new Vector3(1.0f, 0.8f, 0.8f)),
            ("14_lounge_back", new Vector3(0.6f, 1.6f, 0.6f), new Vector3(3.5f, 0.8f, 3.8f)),
            ("15_dining", new Vector3(3.8f, 1.6f, 4.6f), new Vector3(1.0f, 0.8f, 6.8f)),
            ("16_landing", new Vector3(4.7f, UpY + 1.6f, 6.8f), new Vector3(4.7f, UpY + 1.0f, 0.5f)),
            ("17_master", new Vector3(3.8f, UpY + 1.6f, 1.5f), new Vector3(0.8f, UpY + 0.6f, 1.5f)),
            ("18_master_chest", new Vector3(2.2f, UpY + 1.6f, 2.6f), new Vector3(3.2f, UpY + 0.6f, 0.3f)),
            ("19_spare", new Vector3(3.8f, UpY + 1.6f, 5.7f), new Vector3(0.8f, UpY + 0.6f, 5.7f)),
            ("20_study", new Vector3(6.7f, UpY + 1.6f, 1.5f), new Vector3(10.5f, UpY + 0.6f, 2.5f)),
            ("21_outside_front", new Vector3(5.2f, 1.7f, -7f), new Vector3(5.6f, 2.5f, 3.6f)),
            ("22_outside_corner", new Vector3(-6f, 2.0f, -6f), new Vector3(5.6f, 2.5f, 3.6f)),
            ("23_forest_track", new Vector3(5.4f, 2.2f, -9f), new Vector3(4.0f, 1.0f, -40f)),
            ("24_forest_to_house", new Vector3(16f, 3.0f, -24f), new Vector3(5.6f, 2.0f, 3.0f)),
            ("25_forest_floor", new Vector3(-12f, 1.8f, -4f), new Vector3(-22f, 0.0f, -14f)),
            ("26_yard_to_moon", new Vector3(5.2f, 1.7f, -6f), new Vector3(19.8f, 10.4f, -16.5f)),
            ("27_treeline_back", new Vector3(-4f, 1.7f, -16f), new Vector3(5.2f, 2.0f, 0f)),
        };

        private static void Shoot(string outDir, StringBuilder report)
        {
            report.AppendLine("\n== Screenshots");
            var go = new GameObject("Inspect Camera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 400f;
            RenderingSetup.EnablePostProcessing(cam);   // so the shots show the 07 grade
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            // A light on the camera so dark rooms still show what is in them (the lit look is checked by playing).
            var lamp = go.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 9f;
            lamp.intensity = 0.8f;
            foreach (var (name, eye, at) in Shots)
            {
                bool rawToo = name.StartsWith("09") || name.StartsWith("13") || name.StartsWith("21") || name.StartsWith("23") || name.StartsWith("24");
                foreach (int variant in rawToo ? new[] { 0, 1, 2 } : new[] { 0, 1 })
                {
                    bool lit = variant == 1;
                    lamp.enabled = lit;
                    SetPost(cam, variant != 2);   // variant 2: no post-processing, to tell the grade from the lighting
                    Vector3 e = Warp(eye), a = Warp(at);
                    if (_terrain != null && !_houseRect.Contains(new Vector2(e.x, e.z)))
                    {
                        // Outside, heights are above the ground under that point (the terrain has hills).
                        e.y = Ground(e.x, e.z) + eye.y;
                        if (!_houseRect.Contains(new Vector2(a.x, a.z))) a.y = Ground(a.x, a.z) + at.y;
                    }
                    go.transform.position = e;
                    go.transform.rotation = Quaternion.LookRotation(a - e, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    string file = Path.Combine(outDir, $"{name}{(variant == 1 ? "_flash" : variant == 2 ? "_raw" : "")}.jpg");
                    File.WriteAllBytes(file, tex.EncodeToJPG(80));
                }
                report.AppendLine($"  {name}");
            }
            // Sky check: what the skybox is, and the moon view at a few exposures (to calibrate the night sky).
            var sky = RenderSettings.skybox;
            if (sky == null) report.AppendLine("  sky: none");
            else
            {
                var st = sky.HasProperty("_MainTex") ? sky.GetTexture("_MainTex") as Texture2D : null;
                string texInfo = st == null ? "none" : st.name + " " + st.format + " " + st.width + "x" + st.height;
                float exposure = sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : -1f;
                report.AppendLine($"  sky: {sky.name} shader={sky.shader.name} supported={sky.shader.isSupported} tex={texInfo} exposure={exposure} fog={RenderSettings.fogColor}");
            }
            // Diagnostics for the dark blots on the forest floor: the track view with ferns hidden, then with moon shadows off.
            lamp.enabled = false;
            SetPost(cam, true);
            var ferns = new List<GameObject>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("fern_02") && t.parent != null && !t.parent.name.StartsWith("fern_02")) ferns.Add(t.gameObject);
            Light moon = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) moon = l;
            report.AppendLine($"  diag: {ferns.Count} fern clumps, moon={(moon != null ? moon.name : "none")}");
            var families = new List<GameObject>();
            var under = GameObject.Find("Undergrowth");
            if (under != null) foreach (Transform t in under.transform) families.Add(t.gameObject);
            report.AppendLine($"  diag: {families.Count} plant families");
            var diags = new List<string> { "noferns", "noshadows" };
            foreach (var fam in families) diags.Add("no_" + fam.name);
            foreach (string diag in diags)
            {
                foreach (var f in ferns) f.SetActive(diag != "noferns");
                foreach (var fam in families) fam.SetActive(diag != "no_" + fam.name);
                var keepShadows = moon != null ? moon.shadows : LightShadows.None;
                if (moon != null && diag == "noshadows") moon.shadows = LightShadows.None;
                foreach (var (sname, eye, at) in Shots)
                {
                    if (!sname.StartsWith("23")) continue;
                    Vector3 e = Warp(eye), a = Warp(at);
                    if (_terrain != null) { e.y = Ground(e.x, e.z) + eye.y; a.y = Ground(a.x, a.z) + at.y; }
                    go.transform.position = e;
                    go.transform.rotation = Quaternion.LookRotation(a - e, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, $"diag_{sname.Substring(0, 2)}_{diag}.jpg"), tex.EncodeToJPG(80));
                }
                if (moon != null) moon.shadows = keepShadows;
            }
            foreach (var f in ferns) f.SetActive(true);
            foreach (var fam in families) fam.SetActive(true);
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }

        private static void SetPost(Camera cam, bool on)
        {
#if TWB_URP
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = on;
#endif
        }

        // A walk through the whole slice with a capsule the size of the player, legs in layout coordinates (warped at run time).
        private static readonly (string, Vector3, Vector3)[] Walk =
        {
            ("wake spot -> cellar door", new Vector3(8.3f, BY, 1.3f), new Vector3(7.4f, BY, 3.5f)),
            ("through the cellar door", new Vector3(7.4f, BY, 3.5f), new Vector3(7.4f, BY, 5.0f)),
            ("room B -> foot of cellar stairs", new Vector3(7.4f, BY, 5.0f), new Vector3(7.45f, BY, 6.7f)),
            ("up the cellar stairs", new Vector3(7.45f, BY, 6.7f), new Vector3(10.8f, 0f, 6.7f)),
            ("off the top step into the utility room", new Vector3(10.8f, 0f, 6.7f), new Vector3(10.8f, 0f, 5.4f)),
            ("utility -> utility door", new Vector3(10.8f, 0f, 5.4f), new Vector3(10.6f, 0f, 4.9f)),
            ("through the utility door", new Vector3(10.6f, 0f, 4.9f), new Vector3(10.6f, 0f, 3.4f)),
            ("kitchen, round the table", new Vector3(10.6f, 0f, 3.4f), new Vector3(9.9f, 0f, 1.2f)),
            ("kitchen -> kitchen door", new Vector3(9.9f, 0f, 1.2f), new Vector3(6.9f, 0f, 1.35f)),
            ("into the hall", new Vector3(6.9f, 0f, 1.35f), new Vector3(5.67f, 0f, 1.6f)),
            ("up the house stairs", new Vector3(5.67f, 0f, 1.6f), new Vector3(5.67f, UpY, 6.75f)),
            ("landing, round the stairwell", new Vector3(5.67f, UpY, 6.75f), new Vector3(4.72f, UpY, 6.75f)),
            ("landing south", new Vector3(4.72f, UpY, 6.75f), new Vector3(4.72f, UpY, 1.5f)),
            ("into the master bedroom", new Vector3(4.72f, UpY, 1.5f), new Vector3(3.2f, UpY, 1.5f)),
            ("into the spare room", new Vector3(4.72f, UpY, 5.7f), new Vector3(3.2f, UpY, 5.7f)),
            ("into the study", new Vector3(4.72f, UpY, 1.9f), new Vector3(6.9f, UpY, 1.5f)),
            ("down the house stairs", new Vector3(5.67f, UpY, 6.75f), new Vector3(5.67f, 0f, 1.6f)),
            ("hall -> front door", new Vector3(5.67f, 0f, 1.6f), new Vector3(5.2f, 0f, 0.6f)),
            ("out of the front door", new Vector3(5.2f, 0f, 0.6f), new Vector3(5.2f, -0.02f, -1.6f)),
            ("to the end trigger", new Vector3(5.2f, -0.02f, -1.6f), new Vector3(5.2f, -0.02f, -2.8f)),
            ("into the lounge", new Vector3(4.8f, 0f, 2.4f), new Vector3(3.0f, 0f, 2.4f)),
            ("into the dining room", new Vector3(4.8f, 0f, 5.7f), new Vector3(3.6f, 0f, 5.7f)),
        };

        private static void WalkTest(StringBuilder report)
        {
            report.AppendLine("\n== Walk test (player-sized capsule, doors open)");
            // Doors open for the walk: their leaves' colliders off.
            var off = new List<Collider>();
            foreach (var door in Object.FindObjectsByType<TheWayBack.Interaction.Door>(FindObjectsSortMode.None))
                off.AddRange(door.GetComponentsInChildren<Collider>());
            var cellarDoor = GameObject.Find("Cellar Door");
            if (cellarDoor != null) off.AddRange(cellarDoor.GetComponentsInChildren<Collider>());
            var player = GameObject.FindWithTag("Player");
            if (player != null) off.AddRange(player.GetComponentsInChildren<Collider>());
            off.RemoveAll(c => !c.enabled);
            foreach (var c in off) c.enabled = false;

            var go = new GameObject("Walk Test Capsule");
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = 1.75f; cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.3f; cc.slopeLimit = 45f; cc.skinWidth = 0.04f;
            int ok = 0;
            foreach (var (name, fromL, toL) in Walk)
            {
                Vector3 from = Warp(fromL), to = Warp(toL);
                cc.enabled = false;
                go.transform.position = from + Vector3.up * 0.06f;
                cc.enabled = true;
                Physics.SyncTransforms();
                string result = null;
                try
                {
                    float best = float.MaxValue;
                    int sinceBetter = 0;
                    for (int i = 0; i < 1500; i++)
                    {
                        Vector3 p = go.transform.position;
                        Vector3 d = new Vector3(to.x - p.x, 0f, to.z - p.z);
                        float dist = d.magnitude;
                        if (dist < 0.2f) break;
                        if (dist < best - 0.02f) { best = dist; sinceBetter = 0; }
                        else if (++sinceBetter > 60) break;
                        cc.Move(d / dist * Mathf.Min(0.05f, dist) + Vector3.down * 0.08f);
                    }
                    Vector3 end = go.transform.position;
                    float left = new Vector2(to.x - end.x, to.z - end.z).magnitude;
                    bool reached = left < 0.25f && Mathf.Abs(end.y - to.y) < 0.35f;
                    if (reached) { ok++; result = "ok"; }
                    else
                    {
                        var near = new List<string>();
                        Vector3 bottom = end + Vector3.up * 0.35f, top = end + Vector3.up * 1.4f;
                        foreach (var c in Physics.OverlapCapsule(bottom, top, 0.42f, ~0, QueryTriggerInteraction.Ignore))
                            if (c != cc) near.Add(PathOf(c.transform));
                        result = $"STUCK at {end:F2} (target {to:F2}, {left:F2} m short, height {end.y - to.y:+0.00;-0.00}); touching: {string.Join(", ", near)}";
                    }
                }
                catch (System.Exception e) { result = "ERROR " + e.Message; }
                report.AppendLine($"  {name}: {result}");
            }
            report.AppendLine($"  {ok} of {Walk.Length} legs walked.");
            Object.DestroyImmediate(go);
            foreach (var c in off) c.enabled = true;
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }
    }
}
