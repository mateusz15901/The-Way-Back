#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using TheWayBack.Core;
using TheWayBack.Player;

namespace TheWayOut.Jack.DebugMenu
{
    /// <summary>
    /// Automated play-through of scene 07 for checking the escape sequence, movement and survival UI in batch mode.
    /// Start: <c>Unity.exe -batchmode -projectPath ... -executeMethod TheWayOut.Jack.DebugMenu.EscapeCheckDriver.StartCheck -escapecheck [-booklimp] -logFile ...</c>
    /// (no -nographics: screenshots need the GPU). Writes screenshots and <c>report.txt</c> to <c>EscapeShots/</c> next to Assets.
    /// Nothing here ships: this is an editor-only assembly.
    /// </summary>
    public class EscapeCheckDriver : MonoBehaviour
    {
        private const string Flag = "-escapecheck";
        private static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "EscapeShots"));

        public static void StartCheck()
        {
            Directory.CreateDirectory(OutDir);
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Chapter01/07_JackWakes.unity", OpenSceneMode.Single);
            Debug.Log("[EscapeCheck] opened " + scene.path + ", entering play mode");
            EditorApplication.isPlaying = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Flag) < 0) return;
            Debug.Log("[EscapeCheck] boot");
            if (FindFirstObjectByType<EscapeCheckDriver>() != null) return;
            var go = new GameObject("[EscapeCheck]");
            DontDestroyOnLoad(go);
            go.AddComponent<EscapeCheckDriver>();
        }

        private readonly StringBuilder _report = new StringBuilder();
        private Keyboard _kb;
        private Mouse _mouse;
        private readonly System.Collections.Generic.HashSet<Key> _held = new System.Collections.Generic.HashSet<Key>();
        private FirstPersonController _fpc;
        private int _errors;

        private void Awake()
        {
            Application.runInBackground = true; Debug.Log("[EscapeCheck] awake");
            Application.logMessageReceived += OnLog;
            _kb = InputSystem.AddDevice<Keyboard>("EscapeCheckKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("EscapeCheckMouse");
            InputSystem.EnableDevice(_kb); InputSystem.EnableDevice(_mouse);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            StartCoroutine(Main());
        }

        private void OnLog(string msg, string stack, LogType t)
        {
            if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert || t == LogType.Warning)
            {
                if (t != LogType.Warning) _errors++;
                _report.AppendLine($"[{t}] {msg}" + (t == LogType.Exception || t == LogType.Error ? "\n    " + stack.Replace("\n", "\n    ") : ""));
            }
            else if (msg.StartsWith("[EscapeCheck]") || msg.StartsWith("[ChairCaptive]") || msg.StartsWith("[JackHouse]"))
                _report.AppendLine($"[log] {msg}");
        }

        // ------------------------------------------------------------------ helpers

        private void Hold(params Key[] keys)
        {
            if (!_kb.enabled) InputSystem.EnableDevice(_kb);
            if (!_mouse.enabled) InputSystem.EnableDevice(_mouse);
            _held.Clear();
            foreach (var k in keys) _held.Add(k);
            var s = new KeyboardState();
            foreach (var k in _held) s.Set(k, true);
            InputSystem.QueueStateEvent(_kb, s);
        }

        private bool _diag;
        private IEnumerator Tap(Key k)
        {
            Hold(k); yield return null; if (!_diag) { _diag = true; Debug.Log($"[EscapeCheck] diag focused={Application.isFocused} kbEnabled={_kb.enabled} current={Keyboard.current?.name} currentIsMine={Keyboard.current == _kb} kbE={_kb.eKey.isPressed} curE={Keyboard.current?.eKey.isPressed} bg={InputSystem.settings.backgroundBehavior} ed={InputSystem.settings.editorInputBehaviorInPlayMode} mouse={Mouse.current?.name}"); } yield return null; Hold();
            yield return null; yield return null;
        }

        private void Look(float dx, float dy) => InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2(dx, dy) });

        private IEnumerator LookFor(float dx, float dy, int frames)
        {
            for (int i = 0; i < frames; i++) { Look(dx / frames, dy / frames); yield return null; }
        }

        private IEnumerator LookTo(float yawDelta, float pitch) { if (_fpc != null) _fpc.Teleport(_fpc.transform.position, _fpc.Yaw + yawDelta, pitch); yield return null; yield return null; }

        private IEnumerator Wait(float s)
        {
            float t = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t < s) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                File.WriteAllBytes(Path.Combine(OutDir, name + ".jpg"), tex.EncodeToJPG(85));
                Destroy(tex);
            }
            else _report.AppendLine("[shot] no texture for " + name);
            var p = _fpc != null ? _fpc.transform.position : Vector3.zero;
            _report.AppendLine($"[shot] {name}  player {p:F2} yaw {(_fpc != null ? _fpc.Yaw : 0):F0} pitch {(_fpc != null ? _fpc.Pitch : 0):F0} crouch={(_fpc != null && _fpc.IsCrouching)} t={Time.timeSinceLevelLoad:F1}");
        }

        private static Component FindByName(string t) { var ty = Type.GetType(t); return ty == null ? null : FindFirstObjectByType(ty) as Component; }
        private static Component[] FindAllByName(string t) { var ty = Type.GetType(t); if (ty == null) return new Component[0]; var o = FindObjectsByType(ty, FindObjectsSortMode.None); var r = new Component[o.Length]; for (int i = 0; i < o.Length; i++) r[i] = (Component)o[i]; return r; }
        private static object Get(object o, string field) => o?.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.GetValue(o);
        private static void Set(object o, string field, object v) => o?.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)?.SetValue(o, v);

        // ------------------------------------------------------------------ the run

        private IEnumerator Main()
        {
            yield return Wait(6f);
            Screen.SetResolution(1280, 720, false);
            yield return Wait(1f);
            _fpc = FindFirstObjectByType<FirstPersonController>();
            _report.AppendLine($"[run] scene {SceneManager.GetActiveScene().name}, player {(_fpc != null ? _fpc.name : "NONE")}, screen {Screen.width}x{Screen.height}");
            yield return Shot("00_start");
            yield return Wait(8f);   // intro card and wake
            yield return Shot("01_after_intro");

            var pickups = FindAllByName("TheWayBack.Interaction.PickupItem, TheWayBack.Interaction");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pickupsonly") >= 0) goto Pickups;
            // --- jump to the yard: arm the escape, call the car in, then walk Jack to the treeline.
            var escape = FindByName("TheWayOut.Jack.House.ChapterEscape, TheWayOut.Jack");
            _report.AppendLine("[run] ChapterEscape " + (escape != null ? "found" : "MISSING"));
            if (escape != null && _fpc != null)
            {
                var house = (Rect)Get(escape, "house");
                float tree = (float)Get(escape, "treeline");
                var track = (Vector3[])Get(escape, "track");
                Set(escape, "_armed", true); Set(escape, "_arrived", true);
                // a spot clear of the house AND the track: step out from the house centre, away from the track direction
                Vector3 c = new Vector3(house.center.x, 0f, house.center.y);
                Vector3 best = c; float bd = -1f;
                for (int a = 0; a < 360; a += 15)
                {
                    var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                    var p = c + dir * (Mathf.Max(house.width, house.height) * 0.5f + tree + 4f);
                    float dt = float.MaxValue;
                    for (int i = 1; i < track.Length; i++)
                    {
                        var A = new Vector2(track[i - 1].x, track[i - 1].z); var B = new Vector2(track[i].x, track[i].z);
                        var q = new Vector2(p.x, p.z); var ab = B - A;
                        float t = Mathf.Clamp01(Vector2.Dot(q - A, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                        dt = Mathf.Min(dt, Vector2.Distance(q, A + ab * t));
                    }
                    if (dt > bd) { bd = dt; best = p; }
                }
                var ray = new Ray(best + Vector3.up * 60f, Vector3.down);
                if (Physics.Raycast(ray, out var hit, 200f)) best = hit.point + Vector3.up * 0.2f;
                _report.AppendLine($"[run] teleporting to treeline spot {best:F1} (track distance {bd:F1})");
                _fpc.Teleport(best, _fpc.Yaw, 0f);
            }
            yield return Wait(0.8f);
            yield return Shot("02_falling");
            yield return Wait(1f);
            yield return Shot("03_falling_late");
            yield return Wait(8f);
            yield return Shot("04_black_or_chair_fade");
            yield return Wait(4f);
            yield return Shot("05_chair_front");

            // --- chair: look around, look down at lap
            yield return LookTo(0f, 55f); yield return Wait(0.4f); yield return Shot("06_chair_look_down");
            yield return LookTo(-60f, 10f); yield return Wait(0.4f); yield return Shot("07_chair_look_left");
            yield return LookTo(120f, 10f); yield return Wait(0.4f); yield return Shot("08_chair_look_right");
            yield return LookTo(-60f, 12f);

            // --- struggle: mash E
            for (int i = 0; i < 6; i++) { yield return Tap(Key.E); yield return null; }
            yield return Shot("09_struggle_mid");
            for (int i = 0; i < 80 && !Broken(); i++) { if (i == 40) { Debug.Log("[EscapeCheck] E presses are not reaching the game: forcing the struggle"); Set(FindByName("TheWayOut.Jack.House.ChairCaptive, TheWayOut.Jack"), "_progress", 1.3f); } yield return Tap(Key.E); yield return null; if (i == 18) yield return Shot("10_struggle_more"); }
            yield return Wait(0.3f);
            yield return Shot("11_toppling");
            yield return Wait(0.35f);
            yield return Shot("12_on_floor");
            yield return Wait(2.2f);
            yield return Shot("13_rope_off");
            yield return Wait(1.6f);
            yield return Shot("14_getting_up");
            yield return Wait(2.8f);
            yield return Shot("15_standing");
            yield return Wait(4f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-booklimp") >= 0) { yield return BookLimp(); Finish(); yield break; }

            // --- (skip the wall test on re-runs: it passed)
            // --- held items right against a wall (the old clipping case): watch and book, wall about 0.3 m ahead
            yield return FaceWall();
            Hold(Key.B); yield return Wait(1.6f); yield return Shot("30_watch_B_at_wall"); Hold(); yield return Wait(1.2f);
            Hold(Key.N); yield return Wait(1.8f); yield return Shot("32_book_N_at_wall"); Hold(); yield return Wait(0.8f);
            yield return Tap(Key.N); yield return Wait(1.5f);

            // --- an open spot: walking, running, crouch, looking down, watch, book
            foreach (var pk in pickups) _report.AppendLine($"[pickup] {pk.name} at {pk.transform.position:F2}");
            Vector3 spot = _fpc.transform.position;
            foreach (var pk in pickups) if (pk.name.Contains("Kitchen")) { spot = pk.transform.position + Vector3.up * 0.2f; break; }
            _fpc.Teleport(spot + new Vector3(0.6f, 0.3f, 0.6f), 0f, 0f);
            yield return Wait(0.6f);
            yield return FaceOpen();
            yield return Shot("20_open_spot");
            yield return Walk("21_walk", 2.4f, Key.W);
            yield return FaceOpen();
            Hold(Key.W, Key.LeftShift); yield return Wait(1.4f); yield return Shot("22_run"); yield return Wait(0.8f); yield return Shot("23_run_b"); Hold();
            yield return FaceOpen();
            Hold(Key.W, Key.LeftCtrl); yield return Wait(1.6f); yield return Shot("24_crouch_walk"); yield return Wait(0.8f); yield return Shot("25_crouch_walk_b"); Hold();
            yield return Wait(0.8f);
            yield return FaceOpen();
            yield return Shot("26_stand_still");
            yield return LookTo(0f, 60f); yield return Wait(0.5f); yield return Shot("27_look_down"); yield return LookTo(0f, 0f);
            Hold(Key.B); yield return Wait(1.6f); yield return Shot("30_watch_B"); Hold(); yield return Wait(1.2f);
            Hold(Key.N); yield return Wait(0.5f); yield return Shot("31_book_opening"); yield return Wait(1.3f); yield return Shot("32_book_N"); Hold(); yield return Wait(0.6f);
            yield return Tap(Key.N); yield return Wait(0.2f); yield return Shot("33_book_closing"); yield return Wait(1.3f);

            Pickups:
            // --- pickups: stand 1.1 m from each, look straight at it, press E
            int done = 0;
            foreach (var pk in pickups)
            {
                if (done >= 4) break;
                var tgt = pk.transform.position;
                Vector3 from = tgt; bool placed = false;
                for (int k = 0; k < 12 && !placed; k++)
                {
                    var d = Quaternion.Euler(0f, 30f * k + 20f * done, 0f) * Vector3.forward;
                    var o = tgt + Vector3.up * 1.0f;
                    if (Physics.SphereCast(o, 0.25f, d, out _, 1.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var cand = tgt + d * 1.1f;
                    if (Physics.Raycast(new Vector3(cand.x, tgt.y + 0.5f, cand.z), Vector3.down, out var gh, 2f, ~0, QueryTriggerInteraction.Ignore)) { from = gh.point + Vector3.up * 0.05f; placed = true; }
                }
                _report.AppendLine($"[pickup] {pk.name}: stand at {from:F2} placed={placed}");
                var eye = from + Vector3.up * 1.6f;
                var dir = tgt - eye;
                float yawTo = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.z)).eulerAngles.y;
                float pitchTo = Mathf.Atan2(-dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
                _fpc.Teleport(from, yawTo, pitchTo);
                yield return Wait(0.9f);
                yield return Shot("40_pickup_" + pk.name);
                yield return Tap(Key.E); yield return Wait(0.35f);
                yield return Shot("41_pickup_mid_" + pk.name);
                yield return Wait(1.8f);
                yield return Shot("42_pickup_after_" + pk.name);
                done++;
            }
            Finish();
        }

        private string Probe()
        {
            var cam = Camera.main; var wj = FindByName("TheWayOut.Jack.House.WoundedJack, TheWayOut.Jack");
            var anim = Get(wj, "_anim"); var head = anim != null ? (anim.GetType().GetProperty("Head")?.GetValue(anim) as Transform) : null;
            var legs = Get(wj, "_legs") as Transform;
            return $"camY={cam.transform.position.y:F3} camLocal={cam.transform.localPosition:F3} camRoll={cam.transform.localEulerAngles.z:F1} headY={(head != null ? head.position.y : -9):F3} drop={(head != null ? cam.transform.position.y - head.position.y : -9):F3} legsY={(legs != null ? legs.position.y : -9):F3} frozen={Type.GetType("TheWayOut.Jack.Survival.FirstPersonArms, TheWayOut.Jack")?.GetField("CameraFrozen")?.GetValue(null)}";
        }

        private IEnumerator BookLimp()
        {
            var pk = FindAllByName("TheWayBack.Interaction.PickupItem, TheWayBack.Interaction");
            Vector3 spot = _fpc.transform.position;
            foreach (var q in pk) if (q.name.Contains("Kitchen")) { spot = q.transform.position + Vector3.up * 0.2f; break; }
            _fpc.Teleport(spot + new Vector3(0.6f, 0.3f, 0.6f), 0f, 0f);
            yield return Wait(1.5f);
            yield return FaceOpen();
            yield return Wait(1f);
            _report.AppendLine("[bl] idle fwd " + Probe()); yield return Shot("L0_idle_fwd");
            yield return LookTo(0f, 65f); yield return Wait(0.8f);
            _report.AppendLine("[bl] idle down " + Probe()); yield return Shot("L1_idle_down");
            Hold(Key.W);
            for (int i = 0; i < 6; i++) { yield return Wait(0.35f); _report.AppendLine($"[bl] walk down {i} " + Probe()); if (i == 2 || i == 4) yield return Shot("L2_walk_down_" + i); }
            Hold(); yield return Wait(1.2f);
            _report.AppendLine("[bl] idle again " + Probe()); yield return Shot("L3_idle_down_again");
            yield return LookTo(0f, 20f); Hold(Key.W);
            for (int i = 0; i < 4; i++) { yield return Wait(0.4f); _report.AppendLine($"[bl] walk fwd {i} " + Probe()); if (i == 1 || i == 3) yield return Shot("L4_walk_fwd_" + i); }
            Hold(); yield return Wait(1f); yield return FaceOpen(); yield return LookTo(0f, 0f); yield return Wait(0.5f);
            var yaw0 = _fpc.Yaw; var pos0 = _fpc.transform.position;
            Hold(Key.N); yield return null; yield return null; Hold();
            for (int i = 0; i < 8; i++) { yield return Wait(0.2f); _report.AppendLine($"[bl] book open {i} " + Probe()); if (i == 2) yield return Shot("B1_opening"); }
            yield return Wait(1.0f); yield return Shot("B2_open");
            Hold(Key.W); yield return LookFor(300f, 100f, 10); yield return Wait(1f); Hold();
            _report.AppendLine($"[bl] book try move/look: moved={(_fpc.transform.position - pos0).magnitude:F3} yawDelta={Mathf.DeltaAngle(yaw0, _fpc.Yaw):F2} " + Probe());
            yield return Shot("B3_open_after_input");
            yield return Tap(Key.N); yield return Wait(0.3f); yield return Shot("B4_closing"); yield return Wait(1.2f);
            _report.AppendLine("[bl] book closed " + Probe());
            var blanket = FindByName("TheWayOut.Jack.Survival.BlanketView, TheWayOut.Jack");
            yield return Tap(Key.Space); yield return Wait(1.2f);
            _report.AppendLine($"[bl] Space alone: blanket open={(blanket != null ? Get(blanket, "_open") : "no view")}"); yield return Shot("S1_space_alone");
            yield return Tap(Key.Tab); yield return Wait(1.0f); yield return Shot("S2_tab");
            yield return Tap(Key.Space); yield return Wait(2.0f);
            _report.AppendLine($"[bl] Tab then Space: blanket open={(blanket != null ? Get(blanket, "_open") : "no view")}"); yield return Shot("S3_tab_space");
        }

        // Turn to the most open direction (longest free ray at chest height) so walking tests don't end in a wall.
        private IEnumerator FaceOpen()
        {
            Vector3 eye = _fpc.transform.position + Vector3.up * 1.2f;
            float bestYaw = _fpc.Yaw, best = -1f;
            for (int a = 0; a < 360; a += 15)
            {
                var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                float dist = Physics.Raycast(eye, d, out var h, 12f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 12f;
                if (dist > best) { best = dist; bestYaw = a; }
            }
            _report.AppendLine($"[run] open direction yaw {bestYaw:F0}, {best:F1} m free");
            yield return LookTo(Mathf.DeltaAngle(_fpc.Yaw, bestYaw), 0f);
        }

        // Stand 0.3 m from the nearest wall, looking straight at it.
        private IEnumerator FaceWall()
        {
            Vector3 p = _fpc.transform.position, eye = p + Vector3.up * 1.2f;
            float bestD = 99f, bestYaw = 0f; Vector3 hitP = p;
            for (int a = 0; a < 360; a += 15)
            {
                var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                if (Physics.Raycast(eye, d, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) && h.distance < bestD && !h.collider.transform.IsChildOf(_fpc.transform)) { bestD = h.distance; bestYaw = a; hitP = h.point; }
            }
            var back = Quaternion.Euler(0, bestYaw, 0) * Vector3.back;
            _fpc.Teleport(new Vector3(hitP.x, p.y, hitP.z) + back * 0.3f, bestYaw, 0f);
            _report.AppendLine($"[run] standing 0.3 m from a wall at yaw {bestYaw:F0}");
            yield return Wait(0.6f);
        }


        private bool Broken()
        {
            var cc = FindByName("TheWayOut.Jack.House.ChairCaptive, TheWayOut.Jack");
            return cc == null || (bool)Get(cc, "_broken");
        }

        private IEnumerator Walk(string name, float seconds, Key key, float pitchDeg = float.NaN)
        {
            if (!float.IsNaN(pitchDeg)) { yield return LookTo(0f, 45f); }
            Hold(key); yield return Wait(seconds * 0.5f); yield return Shot(name + "_a"); yield return Wait(seconds * 0.5f); yield return Shot(name + "_b"); Hold();
            if (!float.IsNaN(pitchDeg)) yield return LookTo(0f, 0f);
        }

        private void Finish()
        {
            _report.AppendLine($"[run] finished, {_errors} error(s) logged");
            File.WriteAllText(Path.Combine(OutDir, "report.txt"), _report.ToString());
            Debug.Log("[EscapeCheck] done, report in " + OutDir);
            EditorApplication.Exit(0);
        }
    }
}
#endif
