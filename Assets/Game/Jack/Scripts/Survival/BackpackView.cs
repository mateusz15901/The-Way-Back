using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's black rucksack, in the world and not in a menu. Tab: the pack appears in front of the camera, shut, showing its front with the things
    /// carried outside (water bottle and torch in the side pockets, a stick in the front pocket, a knife and small axe lashed on). A / D pick one,
    /// E uses it. Space opens the pack: the lid folds back, the bag tilts towards him and everything inside shows in the opening; A / D pick through it,
    /// E uses, Space shuts it again. C crafts the first thing he can make. Tab or Esc puts it away.
    /// <para>
    /// The 3D side is <see cref="BackpackRig"/> and the contents come from <see cref="Backpack"/> (saved with the story state), so nothing here changes the save
    /// format. The watch (B) and the recipe book (N) are separate and still work. In the editor and in development builds a new game starts with a small
    /// test kit (rocks, a knife, a small axe, water), granted once and remembered by the story flag <c>backpack.testkit</c>.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class BackpackView : MonoBehaviour
    {
        private InputAction _toggle;
        private BackpackRig _rig;
        private Camera _cam;
        private bool _active, _locked, _blockedPause, _open;
        private float _show, _openT;
        private int _outIndex, _inIndex, _openedFrame, _unblockFrame = -1;
        private GameObject _canvasGo;
        private Text _name, _help;
        private float _messageUntil;
        private bool _dirty = true;
        private float _nearBackup = -1f;

        public bool IsOpen => _active;

        private void Awake()
        {
            _toggle = new InputAction("Backpack", InputActionType.Button);
            _toggle.AddBinding("<Keyboard>/tab");
            _toggle.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable() { _toggle.Enable(); Backpack.Changed += MarkDirty; }

        private void OnDisable()
        {
            _toggle.Disable();
            Backpack.Changed -= MarkDirty;
            Finish();
        }

        private void OnDestroy()
        {
            _toggle?.Dispose();
            _rig?.Destroy();
            if (_canvasGo != null) Destroy(_canvasGo);
            ReleasePauseBlock(true);
        }

        private void MarkDirty() => _dirty = true;

        private void Start() { GrantTestKit(); }

        /// <summary>Editor and development builds only: a few things to try the rucksack with, once per save.</summary>
        private static void GrantTestKit()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var story = Services.Get<StoryState>();
            if (story == null || story.HasFlag("backpack.testkit")) return;
            story.SetFlag("backpack.testkit", true);
            Backpack.Add("rock", 3); Backpack.Add("knife"); Backpack.Add("small_axe"); Backpack.Add("water_bottle"); Backpack.Add("stick", 2);
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            ReleasePauseBlock(false);
            var kb = Keyboard.current; var pad = Gamepad.current;

            if (_toggle.WasPressedThisFrame())
            {
                if (!_active && CanOpen()) Show();
                else if (_active && Time.frameCount != _openedFrame) Close();
            }
            if (!_active) return;

            bool esc = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (esc || PauseState.IsPaused) { Close(); return; }

            if (kb != null)
            {
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Scroll(1);
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Scroll(-1);
                if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) UseCurrent();
                if (kb.spaceKey.wasPressedThisFrame) ToggleOpen();
                if (kb.cKey.wasPressedThisFrame) CraftFirst();
            }
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) UseCurrent();
            if (pad != null)
            {
                if (pad.dpad.right.wasPressedThisFrame) Scroll(1);
                if (pad.dpad.left.wasPressedThisFrame) Scroll(-1);
                if (pad.buttonSouth.wasPressedThisFrame) UseCurrent();
                if (pad.buttonWest.wasPressedThisFrame) ToggleOpen();
            }
        }

        private void LateUpdate()
        {
            _show = Mathf.MoveTowards(_show, _active ? 1f : 0f, Time.unscaledDeltaTime / 0.35f);
            if (_show <= 0f && !_active) { if (_rig != null && _rig.Root.gameObject.activeSelf) Finish(); return; }
            if (_rig == null || !_rig.Ready) return;
            _openT = Mathf.MoveTowards(_openT, _open ? 1f : 0f, Time.unscaledDeltaTime / 0.6f);

            if (_dirty) { Rebuild(); _dirty = false; }
            // slide up into view from below
            float e = _show * _show * (3f - 2f * _show);
            _rig.Pose(_openT, _open ? -1 : _outIndex, _open ? _inIndex : -1, Time.unscaledTime);
            _rig.Root.localPosition += Vector3.down * (1f - e) * 0.5f;
            UpdateLabels();
        }

        private static bool CanOpen()
            => SurvivalStats.Instance != null && !PauseState.IsPaused && !PauseState.OpeningBlocked
               && !ControlLocks.IsLocked && Time.timeScale > 0f;

        // ------------------------------------------------------------------ open / close

        private void Show()
        {
            if (!EnsureBuilt()) return;
            _active = true; _open = false; _openT = 0f; _outIndex = _inIndex = 0;
            _openedFrame = Time.frameCount;
            if (!_locked) { ControlLocks.Add(this); _locked = true; }
            if (!PauseState.OpeningBlocked) { PauseState.OpeningBlocked = true; _blockedPause = true; }
            _dirty = true; _messageUntil = 0f;
            _rig.SetVisible(true);
            if (_nearBackup < 0f) { _nearBackup = _cam.nearClipPlane; _cam.nearClipPlane = Mathf.Min(_nearBackup, 0.05f); }
            _canvasGo.SetActive(true);
        }

        private void Close()
        {
            _active = false;
            _unblockFrame = Time.frameCount + 1;   // keep the pause block one more frame so this Escape is not reused
        }

        private void Finish()
        {
            _active = false; _show = 0f;
            if (_locked) { ControlLocks.Remove(this); _locked = false; }
            if (_nearBackup >= 0f) { if (_cam != null) _cam.nearClipPlane = _nearBackup; _nearBackup = -1f; }
            if (_rig != null) _rig.SetVisible(false);
            if (_canvasGo != null) _canvasGo.SetActive(false);
            if (_unblockFrame < 0) _unblockFrame = Time.frameCount + 1;
        }

        private void ReleasePauseBlock(bool force)
        {
            if (!_blockedPause || _active) return;
            if (force || (_unblockFrame >= 0 && Time.frameCount >= _unblockFrame))
            {
                PauseState.OpeningBlocked = false; _blockedPause = false; _unblockFrame = -1;
            }
        }

        private void ToggleOpen() { _open = !_open; _messageUntil = 0f; }

        // ------------------------------------------------------------------ items

        private void Rebuild()
        {
            var carried = new List<ItemDefinition>();
            foreach (var def in ItemCatalog.All) if (Backpack.Count(def.Id) > 0) carried.Add(def);
            _rig.Refresh(carried);
            _outIndex = Mathf.Clamp(_outIndex, 0, Mathf.Max(0, _rig.Outside.Count - 1));
            _inIndex = Mathf.Clamp(_inIndex, 0, Mathf.Max(0, _rig.Inside.Count - 1));
        }

        private IReadOnlyList<ItemDefinition> Current => _open ? _rig.Inside : _rig.Outside;

        private void Scroll(int dir)
        {
            int n = Current.Count; if (n == 0) return;
            if (_open) _inIndex = ((_inIndex + dir) % n + n) % n; else _outIndex = ((_outIndex + dir) % n + n) % n;
            _messageUntil = 0f;
        }

        private void UseCurrent()
        {
            var stats = SurvivalStats.Instance; var items = Current;
            if (stats == null || items.Count == 0) return;
            var def = items[Mathf.Clamp(_open ? _inIndex : _outIndex, 0, items.Count - 1)];
            if (!def.IsUsable) { Say("Nothing to do with that here."); return; }
            if (!Backpack.Remove(def.Id)) return;
            stats.Apply(def);
            Say(def.UseMessage);
        }

        private void CraftFirst()
        {
            foreach (var r in RecipeBook.All)
            {
                if (!RecipeBook.IsUnlocked(r) || !RecipeBook.CanCraft(r) || !RecipeBook.Craft(r)) continue;
                var res = ItemCatalog.Get(r.ResultItem);
                Say("You make: " + (res != null ? res.DisplayName : r.Name) + ".");
                return;
            }
            Say("Nothing you can make right now.");
        }

        private void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            EventBus<HintRequested>.Raise(new HintRequested(text, 3f));
            _messageUntil = Time.unscaledTime + 1.2f;
        }

        // ------------------------------------------------------------------ building the view and its text

        private bool EnsureBuilt()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_rig != null && _cam == cam && _rig.Root != null) return _rig.Ready;
            _rig?.Destroy();
            if (_canvasGo != null) Destroy(_canvasGo);
            _cam = cam;
            _rig = new BackpackRig(cam.transform);
            _rig.SetVisible(false);

            _canvasGo = new GameObject("Rucksack Text", typeof(Canvas));
            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _name = SurvivalUi.Label(_canvasGo.transform, font, string.Empty, 28, FontStyle.Bold, Color.white, 0, 0, 800, 150, TextAnchor.UpperCenter);
            _help = SurvivalUi.Label(_canvasGo.transform, font, string.Empty, 18, FontStyle.Normal, new Color(1f, 1f, 1f, 0.7f), 0, 0, 1000, 30, TextAnchor.UpperCenter);
            _canvasGo.SetActive(false);
            return _rig.Ready;
        }

        private void UpdateLabels()
        {
            if (_name == null) return;
            float w = Screen.width, h = Screen.height;
            var items = Current;
            string text;
            if (Time.unscaledTime < _messageUntil) text = string.Empty;
            else if (items.Count == 0) text = _open ? "Nothing else inside" : "Nothing carried outside";
            else
            {
                var def = items[Mathf.Clamp(_open ? _inIndex : _outIndex, 0, items.Count - 1)];
                int n = Backpack.Count(def.Id);
                text = def.DisplayName + (n > 1 ? "  x" + n : string.Empty);
                if (!string.IsNullOrEmpty(def.Description)) text += "\n" + def.Description;
                if (items.Count > 1) text += "\n< A    D >   " + ((_open ? _inIndex : _outIndex) + 1) + " / " + items.Count;
                if (def.IsUsable) text += "     E  " + def.UseVerb.ToLowerInvariant();
            }
            _name.text = text;
            SurvivalUi.Place((RectTransform)_name.transform, (w - 800f) * 0.5f, h * 0.08f, 800f, 150f);
            _help.text = (_open ? "Space  close the pack" : "Space  open the pack") + "     C  craft     Tab  put away";
            SurvivalUi.Place((RectTransform)_help.transform, (w - 1000f) * 0.5f, h * 0.93f, 1000f, 30f);
        }
    }
}
