#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TheWayBack.Core;
using TheWayBack.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TheWayOut.Jack.DebugMenu
{
    /// <summary>
    /// F1 debug menu for quick testing (editor and development builds only; stripped from release builds).
    /// Self-spawning: no scene or prefab change needed.
    /// <list type="bullet">
    /// <item>Spawn: save where you stand as this scene's spawn point, teleport back to it, or make the scene start there
    /// automatically (so you can skip the cellar puzzle). Stored per scene in PlayerPrefs, not in saves.</item>
    /// <item>Items: -1 / +1 / +5 for every catalogued item (sticks, rocks, rope...). Uses the backpack if the build has one
    /// (found by reflection, so this compiles with or without it), otherwise the plain story counters.</item>
    /// </list>
    /// </summary>
    public sealed class DebugMenu : MonoBehaviour
    {
        private const string PrefKey = "DebugMenu.Spawn.";
        private const string AutoKey = "DebugMenu.AutoSpawn";

        private static readonly string[] FallbackItems =
            { "stick", "rock", "rope", "cloth_rag", "bandage", "splint", "water_bottle", "soup_tin", "bean_tin", "torch", "knife", "axe" };

        private bool _open;
        private Vector2 _scroll;
        private string _status = "";
        private bool _autoSpawn;
        private CursorLockMode _prevLock;
        private bool _prevVisible;
        private FirstPersonController _player;

        private readonly List<KeyValuePair<string, string>> _items = new List<KeyValuePair<string, string>>();
        private Type _backpack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            if (FindFirstObjectByType<DebugMenu>() != null) return;
            var go = new GameObject("[DebugMenu]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugMenu>();
        }

        private void Awake()
        {
            _autoSpawn = PlayerPrefs.GetInt(AutoKey, 0) == 1;
            _backpack = Type.GetType("TheWayBack.Interaction.Backpack, TheWayBack.Interaction");
            BuildItemList();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void BuildItemList()
        {
            _items.Clear();
            var catalog = Type.GetType("TheWayBack.Interaction.ItemCatalog, TheWayBack.Interaction");
            var all = catalog?.GetProperty("All", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as System.Collections.IEnumerable;
            if (all != null)
            {
                foreach (var def in all)
                {
                    var t = def.GetType();
                    var id = t.GetField("Id")?.GetValue(def) as string;
                    var name = t.GetField("DisplayName")?.GetValue(def) as string;
                    if (!string.IsNullOrEmpty(id)) _items.Add(new KeyValuePair<string, string>(id, string.IsNullOrEmpty(name) ? id : name));
                }
            }
            if (_items.Count == 0)
                foreach (var id in FallbackItems) _items.Add(new KeyValuePair<string, string>(id, id));
        }

        // ------------------------------------------------------------ open / close

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) SetOpen(!_open);
        }

        private void SetOpen(bool open)
        {
            if (open == _open) return;
            _open = open;
            _player = FindFirstObjectByType<FirstPersonController>();
            if (open)
            {
                _prevLock = Cursor.lockState;
                _prevVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (_player != null) { _player.SetLookEnabled(false); _player.SetMovementEnabled(false); }
            }
            else
            {
                Cursor.lockState = _prevLock;
                Cursor.visible = _prevVisible;
                if (_player != null) { _player.SetLookEnabled(true); _player.SetMovementEnabled(true); }
            }
        }

        // ------------------------------------------------------------ spawn point

        private static string SceneKey => PrefKey + SceneManager.GetActiveScene().name;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _open = false;
            if (_autoSpawn) StartCoroutine(AutoTeleport());
        }

        private IEnumerator AutoTeleport()
        {
            // Let the scene's own spawn logic run first.
            yield return new WaitForSecondsRealtime(0.4f);
            TeleportToSaved();
        }

        private void SaveSpawn()
        {
            _player = FindFirstObjectByType<FirstPersonController>();
            if (_player == null) { _status = "No player in this scene."; return; }
            var p = _player.transform.position;
            PlayerPrefs.SetString(SceneKey, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1};{2};{3}", p.x, p.y, p.z, _player.Yaw));
            PlayerPrefs.Save();
            _status = "Spawn saved for " + SceneManager.GetActiveScene().name + ".";
        }

        private void TeleportToSaved()
        {
            _player = FindFirstObjectByType<FirstPersonController>();
            if (_player == null) { _status = "No player in this scene."; return; }
            var raw = PlayerPrefs.GetString(SceneKey, "");
            var parts = raw.Split(';');
            if (parts.Length != 4) { _status = "No spawn saved for this scene yet."; return; }
            var c = System.Globalization.CultureInfo.InvariantCulture;
            if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float, c, out var x) ||
                !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, c, out var y) ||
                !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, c, out var z) ||
                !float.TryParse(parts[3], System.Globalization.NumberStyles.Float, c, out var yaw))
            { _status = "Saved spawn is unreadable."; return; }
            _player.Teleport(new Vector3(x, y, z), yaw, 0f);
            _status = "Teleported to saved spawn.";
        }

        // ------------------------------------------------------------ items

        private int Count(string id)
        {
            if (_backpack != null)
            {
                var m = _backpack.GetMethod("Count", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (m != null) return (int)m.Invoke(null, new object[] { id });
            }
            var story = Services.Get<StoryState>();
            return story == null ? 0 : story.GetCounter("inv." + id);
        }

        private void Change(string id, int delta)
        {
            if (_backpack != null)
            {
                var name = delta > 0 ? "Add" : "Remove";
                var m = _backpack.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(int) }, null);
                if (m != null)
                {
                    m.Invoke(null, new object[] { id, Mathf.Abs(delta) });
                    return;
                }
            }
            var story = Services.Get<StoryState>();
            if (story == null) return;
            int now = Mathf.Max(0, story.GetCounter("inv." + id) + delta);
            story.SetCounter("inv." + id, now);
            story.SetFlag("item." + id, now > 0);
        }

        // ------------------------------------------------------------ UI

        private void OnGUI()
        {
            if (!_open) return;
            float w = 360f, h = Mathf.Min(Screen.height - 40f, 640f);
            GUILayout.BeginArea(new Rect(20, 20, w, h), GUI.skin.box);
            GUILayout.Label("DEBUG MENU (F1 to close)");

            GUILayout.Label("Spawn point - " + SceneManager.GetActiveScene().name);
            if (_player != null) GUILayout.Label("Now at " + _player.transform.position.ToString("F1"));
            if (GUILayout.Button("Save current position as spawn")) SaveSpawn();
            if (GUILayout.Button("Teleport to saved spawn")) TeleportToSaved();
            bool auto = GUILayout.Toggle(_autoSpawn, "Start every scene at its saved spawn");
            if (auto != _autoSpawn) { _autoSpawn = auto; PlayerPrefs.SetInt(AutoKey, auto ? 1 : 0); PlayerPrefs.Save(); }
            if (GUILayout.Button("Forget this scene's spawn")) { PlayerPrefs.DeleteKey(SceneKey); _status = "Spawn cleared."; }

            GUILayout.Space(8);
            GUILayout.Label("Items");
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (var item in _items)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(item.Value + "  x" + Count(item.Key), GUILayout.Width(190));
                if (GUILayout.Button("-1", GUILayout.Width(40))) Change(item.Key, -1);
                if (GUILayout.Button("+1", GUILayout.Width(40))) Change(item.Key, 1);
                if (GUILayout.Button("+5", GUILayout.Width(40))) Change(item.Key, 5);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (_status.Length > 0) GUILayout.Label(_status);
            GUILayout.EndArea();
        }
    }
}
#endif
