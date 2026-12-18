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
            ("06_cellar_stairs_up", new Vector3(10.9f, BY + 1.7f, 5.4f), new Vector3(8.4f, 0.2f, 6.7f)),
            ("07_utility", new Vector3(7.0f, 1.6f, 4.8f), new Vector3(10.5f, 0.8f, 6.5f)),
            ("08_utility_to_kitchen", new Vector3(9.0f, 1.6f, 6.0f), new Vector3(10.6f, 1.0f, 4.2f)),
            ("09_kitchen", new Vector3(10.6f, 1.6f, 3.6f), new Vector3(7.0f, 0.8f, 1.0f)),
            ("10_kitchen_units", new Vector3(8.0f, 1.6f, 1.0f), new Vector3(8.5f, 0.9f, 4.2f)),
            ("11_hall_front", new Vector3(5.0f, 1.6f, 6.6f), new Vector3(5.2f, 1.0f, 0f)),
            ("12_hall_stairs", new Vector3(4.7f, 1.6f, 0.8f), new Vector3(5.7f, 1.5f, 5.0f)),
            ("13_lounge", new Vector3(3.8f, 1.6f, 3.8f), new Vector3(1.0f, 0.8f, 0.8f)),
            ("14_lounge_back", new Vector3(0.6f, 1.6f, 0.6f), new Vector3(3.5f, 0.8f, 3.8f)),
            ("15_dining", new Vector3(3.8f, 1.6f, 4.6f), new Vector3(1.0f, 0.8f, 6.8f)),
            ("16_landing", new Vector3(4.7f, UpY + 1.6f, 6.8f), new Vector3(4.7f, UpY + 1.0f, 0.5f)),
            ("17_master", new Vector3(3.8f, UpY + 1.6f, 1.5f), new Vector3(0.8f, UpY + 0.6f, 1.5f)),
            ("18_master_chest", new Vector3(2.2f, UpY + 1.6f, 2.6f), new Vector3(3.2f, UpY + 0.6f, 0.3f)),
            ("19_spare", new Vector3(3.8f, UpY + 1.6f, 5.7f), new Vector3(0.8f, UpY + 0.6f, 5.7f)),
            ("20_study", new Vector3(6.7f, UpY + 1.6f, 1.5f), new Vector3(10.5f, UpY + 0.6f, 2.5f)),
            ("21_outside_front", new Vector3(5.2f, 1.7f, -7f), new Vector3(5.6f, 2.5f, 3.6f)),
            ("22_outside_corner", new Vector3(-6f, 2.0f, -6f), new Vector3(5.6f, 2.5f, 3.6f)),
        };

        private static void Shoot(string outDir, StringBuilder report)
        {
            report.AppendLine("\n== Screenshots");
            var go = new GameObject("Inspect Camera");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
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
                foreach (bool lit in new[] { false, true })
                {
                    lamp.enabled = lit;
                    go.transform.position = eye;
                    go.transform.rotation = Quaternion.LookRotation(at - eye, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    string file = Path.Combine(outDir, $"{name}{(lit ? "_flash" : "")}.jpg");
                    File.WriteAllBytes(file, tex.EncodeToJPG(80));
                }
                report.AppendLine($"  {name}");
            }
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }
    }
}
