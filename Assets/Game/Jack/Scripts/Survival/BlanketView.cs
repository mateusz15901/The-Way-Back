using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Space puts Jack's camo blanket over the whole screen, like The Forest's inventory: every item he carries lies on its own fixed spot (<see cref="BlanketLayout"/>),
    /// up to its stack limit, and the middle of the blanket is a crafting mat. Drag things with the mouse onto the mat (up to three kinds), and when they match a recipe
    /// the result appears below; click it to make it (stick + rock + rope = stone axe). Drag from the mat to put things back, or right-click the mat slot to empty it.
    /// E uses the item under the mouse (eat, drink, bandage). Space, Esc or Tab puts the blanket away; whatever was on the mat just goes back.
    /// <para>
    /// The 3D side is <see cref="BlanketStage"/>; recipes are <see cref="RecipeBook"/> data (JSON), contents are the <see cref="Backpack"/> counters, so nothing new is saved
    /// and nothing is taken from the pack until a craft or a use actually happens.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class BlanketView : MonoBehaviour
    {
        /// <summary>Set by the Tab view's Space: open the blanket as soon as the pack is put away.</summary>
        public static bool RequestLayOut;

        private const int Slots = 3;

        private BlanketStage _stage;
        private GameObject _canvasGo;
        private RawImage _screen;
        private Text _title, _info, _hover, _help, _resultLabel;
        private bool _open, _locked, _blockedPause, _dirty;
        private int _openedFrame, _unblockFrame = -1;
        private float _requestedAt, _messageUntil;
        private string _msg = string.Empty;

        private readonly string[] _slotId = new string[Slots];
        private readonly int[] _slotN = new int[Slots];
        private string _dragId; private Transform _held;
        private readonly Dictionary<Vector2Int, Transform> _pileGroups = new Dictionary<Vector2Int, Transform>();
        private readonly Dictionary<Vector2Int, ItemDefinition> _pileDefs = new Dictionary<Vector2Int, ItemDefinition>();
        private readonly SpriteRenderer[] _slotFrames = new SpriteRenderer[Slots];
        private SpriteRenderer _resultFrame;
        private readonly Dictionary<Vector2Int, float> _lift = new Dictionary<Vector2Int, float>();

        private enum Kind { None, Pile, Slot, Result }
        private Kind _hoverKind; private Vector2Int _hoverSpot; private int _hoverSlot;
        private RecipeDefinition _match; private bool _matchKnown;

        public bool IsOpen => _open;

        private void OnEnable() { Backpack.Changed += MarkDirty; }
        private void OnDisable() { Backpack.Changed -= MarkDirty; Close(true); }
        private void OnDestroy()
        {
            Close(true);
            _stage?.Dispose();
            if (_canvasGo != null) Destroy(_canvasGo);
            ReleasePauseBlock(true);
        }

        private void MarkDirty() => _dirty = true;

        private static bool CanAct()
            => SurvivalStats.Instance != null && !PauseState.IsPaused && !PauseState.OpeningBlocked && !ControlLocks.IsLocked && Time.timeScale > 0f;

        // ------------------------------------------------------------------ open / close

        private void Update()
        {
            ReleasePauseBlock(false);
            var kb = Keyboard.current;
            if (RequestLayOut && _requestedAt <= 0f) _requestedAt = Time.unscaledTime;
            if (!RequestLayOut) _requestedAt = 0f;
            else if (Time.unscaledTime - _requestedAt > 3f) { RequestLayOut = false; _requestedAt = 0f; }

            if (!_open)
            {
                bool press = kb != null && kb.spaceKey.wasPressedThisFrame;
                if ((press || RequestLayOut) && CanAct()) { RequestLayOut = false; _requestedAt = 0f; Open(); }
                return;
            }

            bool close = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame);
            if (PauseState.IsPaused || (close && Time.frameCount != _openedFrame)) { Close(false); return; }

            if (_dirty) { Rebuild(); _dirty = false; }
            _stage.Resize();
            _screen.texture = _stage.Texture;
            HandleMouse(kb);
        }

        private void Open()
        {
            if (_stage == null) { _stage = new BlanketStage(); BuildUi(); }
            ClearSlots(); _dragId = null; _dirty = true;
            _open = true; _openedFrame = Time.frameCount;
            if (!_locked) { ControlLocks.Add(this); _locked = true; }
            if (!PauseState.OpeningBlocked) { PauseState.OpeningBlocked = true; _blockedPause = true; }
            _stage.Show();
            _screen.texture = _stage.Texture;
            _canvasGo.SetActive(true);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Rebuild(); _dirty = false;
        }

        private void Close(bool immediate)
        {
            if (!_open) return;
            _open = false; _dragId = null;
            if (_stage != null) _stage.Hide();
            if (_canvasGo != null) _canvasGo.SetActive(false);
            if (_locked) { ControlLocks.Remove(this); _locked = false; }
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            if (_unblockFrame < 0) _unblockFrame = Time.frameCount + 1;   // keep the pause block one more frame so this Escape is not reused
        }

        private void ReleasePauseBlock(bool force)
        {
            if (!_blockedPause || _open) return;
            if (force || (_unblockFrame >= 0 && Time.frameCount >= _unblockFrame))
            {
                PauseState.OpeningBlocked = false; _blockedPause = false; _unblockFrame = -1;
            }
        }

        // ------------------------------------------------------------------ what is where

        private int InSlots(string id) { int n = 0; for (int i = 0; i < Slots; i++) if (_slotId[i] == id) n += _slotN[i]; return n; }

        /// <summary>How many of an item lie on the blanket itself: carried, minus what is on the mat, minus what is in the hand.</summary>
        private int OnBlanket(string id) => Mathf.Max(0, Backpack.Count(id) - InSlots(id) - (_dragId == id ? 1 : 0));

        private void ClearSlots() { for (int i = 0; i < Slots; i++) { _slotId[i] = null; _slotN[i] = 0; } }

        private void Rebuild()
        {
            _stage.Clear(); _pileGroups.Clear(); _pileDefs.Clear(); _lift.Clear();
            // drop anything on the mat that is no longer carried (used up, or the save changed)
            for (int i = 0; i < Slots; i++)
                if (_slotId[i] != null && Backpack.Count(_slotId[i]) < _slotN[i]) { _slotN[i] = Backpack.Count(_slotId[i]); if (_slotN[i] <= 0) _slotId[i] = null; }

            _stage.Mat(Vector2.zero, BlanketLayout.CraftWidth - 0.04f, BlanketLayout.Depth - 2f * BlanketLayout.Margin);
            for (int i = 0; i < Slots; i++) _slotFrames[i] = _stage.Frame(BlanketLayout.IngredientSlots[i], BlanketLayout.SlotSize);
            _resultFrame = _stage.Frame(BlanketLayout.ResultSlot, BlanketLayout.ResultSize);

            foreach (var def in ItemCatalog.All)
            {
                if (!BlanketLayout.TryGetSpot(def.Id, out var spot)) continue;
                int n = Mathf.Min(OnBlanket(def.Id), Mathf.Max(1, def.MaxStack));
                if (n <= 0) continue;
                var g = _stage.NewGroup(def.Id, BlanketLayout.CellCentre(spot));
                ItemPiles.Build(g, def, n, BlanketLayout.CellW, BlanketLayout.CellD, BlanketStage.Top);
                _pileGroups[spot] = g; _pileDefs[spot] = def; _lift[spot] = 0f;
            }
            for (int i = 0; i < Slots; i++)
            {
                if (_slotId[i] == null) continue;
                var def = ItemCatalog.Get(_slotId[i]); if (def == null) continue;
                var g = _stage.NewGroup("slot " + def.Id, BlanketLayout.IngredientSlots[i]);
                ItemPiles.Build(g, def, _slotN[i], BlanketLayout.SlotSize, BlanketLayout.SlotSize, BlanketStage.Top);
            }
            _match = FindMatch(out _matchKnown);
            if (_match != null && _matchKnown)
            {
                var res = ItemCatalog.Get(_match.ResultItem);
                if (res != null)
                {
                    var g = _stage.NewGroup("result", BlanketLayout.ResultSlot);
                    ItemPiles.Build(g, res, Mathf.Max(1, _match.ResultCount), BlanketLayout.ResultSize, BlanketLayout.ResultSize, BlanketStage.Top);
                }
            }
            _held = null;
            if (_dragId != null)
            {
                var def = ItemCatalog.Get(_dragId);
                if (def != null) _held = ItemPiles.Single(def, 0.2f);
                if (_held != null) _held.SetParent(_stage.Content, false);
            }
            _stage.Finish();
        }

        private RecipeDefinition FindMatch(out bool known)
        {
            known = false;
            var have = new Dictionary<string, int>();
            for (int i = 0; i < Slots; i++) if (_slotId[i] != null) have[_slotId[i]] = _slotN[i];
            if (have.Count == 0) return null;
            foreach (var r in RecipeBook.All)
            {
                if (r.Ingredients == null || r.Ingredients.Length != have.Count) continue;
                bool ok = true;
                foreach (var ing in r.Ingredients) if (!have.TryGetValue(ing.Item, out int n) || n != ing.Count) { ok = false; break; }
                if (!ok) continue;
                known = RecipeBook.IsUnlocked(r);
                return r;
            }
            return null;
        }

        // ------------------------------------------------------------------ mouse

        private void HandleMouse(Keyboard kb)
        {
            var mouse = Mouse.current; if (mouse == null) return;
            Vector2 local = _stage.ScreenToLocal(mouse.position.ReadValue());

            _hoverKind = Kind.None;
            if (BlanketLayout.OnResult(local) && _match != null && _matchKnown) _hoverKind = Kind.Result;
            else
            {
                int s = BlanketLayout.SlotAt(local);
                if (s >= 0 && _slotId[s] != null) { _hoverKind = Kind.Slot; _hoverSlot = s; }
                else if (BlanketLayout.CellAt(local, out var spot) && _pileDefs.ContainsKey(spot)) { _hoverKind = Kind.Pile; _hoverSpot = spot; }
            }

            if (_dragId == null)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (_hoverKind == Kind.Result) Craft();
                    else if (_hoverKind == Kind.Slot) TakeFromSlot(_hoverSlot);
                    else if (_hoverKind == Kind.Pile && OnBlanket(_pileDefs[_hoverSpot].Id) > 0) { _dragId = _pileDefs[_hoverSpot].Id; _dirty = true; }
                }
                else if (mouse.rightButton.wasPressedThisFrame && _hoverKind == Kind.Slot) { _slotId[_hoverSlot] = null; _slotN[_hoverSlot] = 0; _dirty = true; }
                if (kb != null && kb.eKey.wasPressedThisFrame && _hoverKind == Kind.Pile) UseItem(_pileDefs[_hoverSpot]);
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) && _match != null && _matchKnown) Craft();
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (BlanketLayout.OnMat(local) && !BlanketLayout.OnResult(local)) DropOnMat(BlanketLayout.SlotAt(local));
                _dragId = null; _dirty = true;
            }
        }

        private void TakeFromSlot(int i)
        {
            _dragId = _slotId[i];
            if (--_slotN[i] <= 0) { _slotId[i] = null; _slotN[i] = 0; }
            _dirty = true;
        }

        private void DropOnMat(int preferred)
        {
            // the slot under the pointer if it is empty or already holds this; otherwise the same kind, otherwise the first empty
            int target = -1;
            if (preferred >= 0 && (_slotId[preferred] == null || _slotId[preferred] == _dragId)) target = preferred;
            for (int i = 0; target < 0 && i < Slots; i++) if (_slotId[i] == _dragId) target = i;
            for (int i = 0; target < 0 && i < Slots; i++) if (_slotId[i] == null) target = i;
            if (target < 0) { Say("The mat is full."); return; }
            _slotId[target] = _dragId; _slotN[target]++;
        }

        private void Craft()
        {
            if (_match == null || !_matchKnown) return;
            var res = ItemCatalog.Get(_match.ResultItem);
            string name = res != null ? res.DisplayName : _match.Name;
            if (!RecipeBook.Craft(_match)) { Say("There is no room for that in the pack."); return; }
            ClearSlots(); _dirty = true;
            Say("You make: " + name + ".");
        }

        private void UseItem(ItemDefinition def)
        {
            var stats = SurvivalStats.Instance;
            if (stats == null || def == null) return;
            if (!def.IsUsable) { Say("Nothing to do with that here."); return; }
            if (OnBlanket(def.Id) <= 0 || !Backpack.Remove(def.Id)) return;
            stats.Apply(def);
            Say(def.UseMessage);
        }

        private void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _msg = text;
            _messageUntil = Time.unscaledTime + 1.5f;
        }

        // ------------------------------------------------------------------ per frame look

        private void LateUpdate()
        {
            if (!_open || _stage == null) return;
            var mouse = Mouse.current;
            Vector2 local = mouse != null ? _stage.ScreenToLocal(mouse.position.ReadValue()) : Vector2.zero;
            if (_held != null) _held.localPosition = new Vector3(local.x, BlanketStage.Top + 0.12f, local.y);
            foreach (var kv in _pileGroups)
            {
                bool sel = _hoverKind == Kind.Pile && _hoverSpot == kv.Key && _dragId == null;
                float lift = Mathf.MoveTowards(_lift[kv.Key], sel ? 0.03f : 0f, Time.unscaledDeltaTime * 0.3f);
                _lift[kv.Key] = lift;
                kv.Value.localPosition = new Vector3(kv.Value.localPosition.x, lift, kv.Value.localPosition.z);
            }
            for (int i = 0; i < Slots; i++)
                if (_slotFrames[i] != null) _slotFrames[i].color = _dragId != null && BlanketLayout.SlotAt(local) == i ? BlanketStage.FrameHot : (_hoverKind == Kind.Slot && _hoverSlot == i ? BlanketStage.FrameHot : BlanketStage.FrameNormal);
            if (_resultFrame != null) _resultFrame.color = _hoverKind == Kind.Result || (_match != null && _matchKnown) ? BlanketStage.FrameHot : BlanketStage.FrameNormal;
            UpdateLabels();
        }

        // ------------------------------------------------------------------ text

        private void BuildUi()
        {
            _canvasGo = new GameObject("Blanket Screen", typeof(Canvas));
            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 45;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var raw = new GameObject("Blanket", typeof(RectTransform), typeof(RawImage));
            raw.transform.SetParent(_canvasGo.transform, false);
            SurvivalUi.Stretch((RectTransform)raw.transform);
            _screen = raw.GetComponent<RawImage>(); _screen.raycastTarget = false;
            var vig = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            vig.transform.SetParent(_canvasGo.transform, false);
            SurvivalUi.Stretch((RectTransform)vig.transform);
            var vr = vig.GetComponent<RawImage>(); vr.raycastTarget = false; vr.texture = VignetteTexture();
            _title = Lbl(font, 30, FontStyle.Bold, 520, 50, TextAnchor.MiddleCenter);
            _info = Lbl(font, 22, FontStyle.Normal, 560, 90, TextAnchor.UpperCenter);
            _resultLabel = Lbl(font, 20, FontStyle.Bold, 360, 36, TextAnchor.MiddleCenter);
            _hover = Lbl(font, 26, FontStyle.Bold, 900, 140, TextAnchor.LowerCenter);
            _help = Lbl(font, 18, FontStyle.Normal, 1200, 30, TextAnchor.MiddleCenter);
            _canvasGo.SetActive(false);
        }

        private static Texture2D _vig;
        /// <summary>A soft dark edge round the screen, so the cloth looks lit by one lamp.</summary>
        private static Texture2D VignetteTexture()
        {
            if (_vig != null) return _vig;
            const int n = 128;
            _vig = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.0f);
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.45f, d)) * 0.7f * 255f));
                }
            _vig.SetPixels32(px); _vig.Apply();
            return _vig;
        }

        private readonly Dictionary<Text, Image> _backs = new Dictionary<Text, Image>();

        private Text Lbl(Font font, int size, FontStyle style, float w, float h, TextAnchor a)
        {
            var back = new GameObject("Text Back", typeof(RectTransform), typeof(Image));
            back.transform.SetParent(_canvasGo.transform, false);
            var bi = back.GetComponent<Image>(); bi.color = new Color(0f, 0f, 0f, 0.55f); bi.raycastTarget = false;
            var t = SurvivalUi.Label(_canvasGo.transform, font, string.Empty, size, style, Color.white, 0, 0, w, h, a);
            _backs[t] = bi;
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.85f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private void Put(Text t, Vector2 screen, float w, float h)
        {
            _backs.TryGetValue(t, out var back);
            bool empty = string.IsNullOrEmpty(t.text);
            if (back != null) back.gameObject.SetActive(!empty);
            t.enabled = !empty;
            if (empty) return;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            SurvivalUi.Place((RectTransform)t.transform, screen.x - w * 0.5f, Screen.height - screen.y - h * 0.5f, w, h);
            float pw = Mathf.Min(w, t.preferredWidth + 6f), ph = t.preferredHeight + 4f;
            SurvivalUi.Place((RectTransform)t.transform, screen.x - pw * 0.5f, Screen.height - screen.y - ph * 0.5f, pw, ph);
            if (back != null) SurvivalUi.Place((RectTransform)back.transform, screen.x - pw * 0.5f - 12f, Screen.height - screen.y - ph * 0.5f - 6f, pw + 24f, ph + 12f);
        }

        private void UpdateLabels()
        {
            if (_title == null) return;
            float k = Mathf.Clamp(Screen.height / 1080f, 0.6f, 1.4f);
            _title.fontSize = Mathf.RoundToInt(30 * k); _info.fontSize = Mathf.RoundToInt(22 * k); _hover.fontSize = Mathf.RoundToInt(26 * k); _resultLabel.fontSize = Mathf.RoundToInt(20 * k);
            _title.text = "CRAFTING";
            Put(_title, _stage.LocalToScreen(BlanketLayout.TitlePos), 520 * k, 50 * k);

            string info;
            if (_match == null) info = HasSlotItems() ? "That doesn't make anything." : "Drag things from the blanket onto the mat.";
            else if (!_matchKnown) info = "You don't know how to make this yet.";
            else info = "Click the result to make it.";
            _info.text = info;
            Put(_info, _stage.LocalToScreen(BlanketLayout.InfoPos) + Vector2.down * 10f * k, 560 * k, 90 * k);

            _resultLabel.text = _match != null && _matchKnown ? _match.Name : string.Empty;
            Put(_resultLabel, _stage.LocalToScreen(BlanketLayout.ResultSlot + new Vector2(0f, -BlanketLayout.ResultSize * 0.5f - 0.04f)), 360 * k, 36 * k);

            string hover = string.Empty;
            if (Time.unscaledTime < _messageUntil) hover = _msg;
            else if (_dragId == null)
            {
                if (_hoverKind == Kind.Pile) hover = Describe(_pileDefs[_hoverSpot], OnBlanket(_pileDefs[_hoverSpot].Id), true);
                else if (_hoverKind == Kind.Slot) hover = Describe(ItemCatalog.Get(_slotId[_hoverSlot]), _slotN[_hoverSlot], false) + "\nDrag it out, or right-click to empty the slot";
                else if (_hoverKind == Kind.Result && _match != null) hover = _match.Name + (string.IsNullOrEmpty(_match.Description) ? string.Empty : "\n" + _match.Description) + "\nClick to make it";
            }
            _hover.text = hover;
            Put(_hover, new Vector2(Screen.width * 0.5f, Screen.height - 62f * k), 900 * k, 140 * k);
            _help.text = "Drag items onto the mat to craft     E  use     Space  put the blanket away";
            Put(_help, new Vector2(Screen.width * 0.5f, 22f * k), 1200 * k, 30 * k);
        }

        private bool HasSlotItems() { for (int i = 0; i < Slots; i++) if (_slotId[i] != null) return true; return false; }

        private static string Describe(ItemDefinition def, int n, bool spot)
        {
            if (def == null) return string.Empty;
            string text = def.DisplayName + (n > 1 ? "  x" + n : string.Empty);
            if (spot && def.MaxStack > 1) text += "  (holds " + def.MaxStack + ")";
            if (!string.IsNullOrEmpty(def.Description)) text += "\n" + def.Description;
            if (spot && def.IsUsable) text += "\nE  " + def.UseVerb.ToLowerInvariant();
            return text;
        }
    }
}
