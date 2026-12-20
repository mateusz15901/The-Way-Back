using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// With the pack open (Tab), Space puts Jack's camo blanket over the whole screen, like The Forest's inventory: every item he carries lies on its own fixed spot (<see cref="BlanketLayout"/>),
    /// up to its stack limit. The middle of the blanket is the crafting mat. Left-click a pile and one piece moves to the mat; click a piece on the mat to put it back
    /// (right-click puts all of that kind back). There are no slots: any number of kinds can lie on the mat. The gear below it lights up and turns when what lies on the mat
    /// completes a recipe Jack knows; click it to make the item, which then lies on its own fixed spot. Hovering the gear lists the recipes he has unlocked, so he does not
    /// have to open the book. E uses the item under the mouse (eat, drink, bandage). Space, Esc or Tab puts the blanket away; whatever was on the mat just goes back.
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

        private const int Cells = BlanketLayout.MatCells;

        private BlanketStage _stage;
        private CraftGear _gear;
        private GameObject _canvasGo;
        private RawImage _screen;
        private Text _title, _info, _hover, _help, _tip;
        private bool _open, _locked, _blockedPause, _dirty;
        private int _openedFrame, _unblockFrame = -1;
        private float _requestedAt, _messageUntil;
        private string _msg = string.Empty;

        private readonly string[] _matId = new string[Cells];
        private readonly int[] _matN = new int[Cells];
        private readonly Dictionary<Vector2Int, Transform> _pileGroups = new Dictionary<Vector2Int, Transform>();
        private readonly Dictionary<Vector2Int, ItemDefinition> _pileDefs = new Dictionary<Vector2Int, ItemDefinition>();
        private readonly Dictionary<Vector2Int, float> _lift = new Dictionary<Vector2Int, float>();

        private enum Kind { None, Pile, Mat, Gear }
        private Kind _hoverKind; private Vector2Int _hoverSpot; private int _hoverCell;
        private RecipeDefinition _ready;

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
                // Space alone does nothing: the blanket only comes out from the open pack (Tab, then Space sets RequestLayOut).
                if (RequestLayOut && CanAct()) { RequestLayOut = false; _requestedAt = 0f; Open(); }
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
            if (_stage == null) { _stage = new BlanketStage(); _gear = _stage.AddGear(BlanketLayout.GearPos); BuildUi(); }
            ClearMat(); _dirty = true;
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
            _open = false;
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

        private int OnMat(string id) { int n = 0; for (int i = 0; i < Cells; i++) if (_matId[i] == id) n += _matN[i]; return n; }

        /// <summary>How many of an item lie on the blanket itself: carried, minus what is on the mat.</summary>
        private int OnBlanket(string id) => Mathf.Max(0, Backpack.Count(id) - OnMat(id));

        private void ClearMat() { for (int i = 0; i < Cells; i++) { _matId[i] = null; _matN[i] = 0; } }

        private void Rebuild()
        {
            _stage.Clear(); _pileGroups.Clear(); _pileDefs.Clear(); _lift.Clear();
            // drop anything on the mat that is no longer carried (used up, or the save changed)
            for (int i = 0; i < Cells; i++)
                if (_matId[i] != null && Backpack.Count(_matId[i]) < _matN[i]) { _matN[i] = Backpack.Count(_matId[i]); if (_matN[i] <= 0) _matId[i] = null; }

            foreach (var def in ItemCatalog.All)
            {
                if (!BlanketLayout.TryGetSpot(def.Id, out var spot)) continue;
                int n = Mathf.Min(OnBlanket(def.Id), Mathf.Max(1, def.MaxStack));
                if (n <= 0) continue;
                var g = _stage.NewGroup(def.Id, BlanketLayout.CellCentre(spot));
                ItemPiles.Build(g, def, n, BlanketLayout.CellW, BlanketLayout.CellD, BlanketStage.Top);
                _pileGroups[spot] = g; _pileDefs[spot] = def; _lift[spot] = 0f;
            }
            for (int i = 0; i < Cells; i++)
            {
                if (_matId[i] == null) continue;
                var def = ItemCatalog.Get(_matId[i]); if (def == null) continue;
                var g = _stage.NewGroup("mat " + def.Id, BlanketLayout.MatCellCentre(i));
                ItemPiles.Build(g, def, _matN[i], BlanketLayout.MatCellW, BlanketLayout.MatCellD, BlanketStage.Top);
            }
            _ready = FindReady();
            _stage.Finish();
        }

        /// <summary>True when every item lying on the mat is one of the recipe's ingredients, so extras (a bottle, a torch) block crafting.</summary>
        private bool MatHasOnlyIngredientsOf(RecipeDefinition r)
        {
            for (int i = 0; i < Cells; i++)
            {
                if (_matId[i] == null || _matN[i] <= 0) continue;
                bool found = false;
                foreach (var ing in r.Ingredients) if (ing.Item == _matId[i]) { found = true; break; }
                if (!found) return false;
            }
            return true;
        }

        /// <summary>The recipe Jack knows that is exactly what lies on the mat with what lies on the mat (the one using the most kinds if several are), or null.</summary>
        private RecipeDefinition FindReady()
        {
            RecipeDefinition best = null; int bestKinds = 0;
            foreach (var r in RecipeBook.All)
            {
                if (r.Ingredients == null || r.Ingredients.Length == 0 || !RecipeBook.IsUnlocked(r)) continue;
                bool ok = true;
                foreach (var ing in r.Ingredients) if (OnMat(ing.Item) != ing.Count) { ok = false; break; }
                if (ok) ok = MatHasOnlyIngredientsOf(r);
                if (!ok || !RecipeBook.CanCraft(r)) continue;
                if (r.Ingredients.Length > bestKinds) { best = r; bestKinds = r.Ingredients.Length; }
            }
            return best;
        }

        // ------------------------------------------------------------------ mouse

        private void HandleMouse(Keyboard kb)
        {
            var mouse = Mouse.current; if (mouse == null) return;
            Vector2 local = _stage.ScreenToLocal(mouse.position.ReadValue());

            _hoverKind = Kind.None;
            if (BlanketLayout.OnGear(local)) _hoverKind = Kind.Gear;
            else
            {
                int c = BlanketLayout.MatCellAt(local);
                if (c >= 0 && _matId[c] != null) { _hoverKind = Kind.Mat; _hoverCell = c; }
                else if (BlanketLayout.CellAt(local, out var spot) && _pileDefs.ContainsKey(spot)) { _hoverKind = Kind.Pile; _hoverSpot = spot; }
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (_hoverKind == Kind.Gear) Craft();
                else if (_hoverKind == Kind.Mat) PutBack(_hoverCell, 1);
                else if (_hoverKind == Kind.Pile) LayOnMat(_pileDefs[_hoverSpot]);
            }
            else if (mouse.rightButton.wasPressedThisFrame && _hoverKind == Kind.Mat) PutBack(_hoverCell, _matN[_hoverCell]);

            if (kb != null && kb.eKey.wasPressedThisFrame && _hoverKind == Kind.Pile) UseItem(_pileDefs[_hoverSpot]);
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame)) Craft();
            if (kb != null && _hoverKind == Kind.Pile)
                for (int i = 0; i < QuickSlots.Count; i++)
                    if (((UnityEngine.InputSystem.Controls.KeyControl)kb[Key.Digit1 + i]).wasPressedThisFrame) KeepInPocket(_pileDefs[_hoverSpot], i);
        }

        /// <summary>Digit 1-6 over an item: keep it in that outside pocket of the rucksack (pressing the number it already has empties it).</summary>
        private void KeepInPocket(ItemDefinition def, int slot)
        {
            if (def == null) return;
            if (!QuickSlots.Eligible(def)) { Say("Too small to keep in a pocket."); return; }
            if (QuickSlots.Get(slot) == def.Id) { QuickSlots.Assign(slot, null); Say(def.DisplayName + " out of pocket " + (slot + 1) + "."); }
            else { QuickSlots.Assign(slot, def.Id); Say(def.DisplayName + " in pocket " + (slot + 1) + "."); }
        }

        private void LayOnMat(ItemDefinition def)
        {
            if (def == null || OnBlanket(def.Id) <= 0) return;
            int target = -1;
            for (int i = 0; i < Cells && target < 0; i++) if (_matId[i] == def.Id) target = i;
            for (int i = 0; i < Cells && target < 0; i++) if (_matId[i] == null) target = i;
            if (target < 0) { Say("No room left on the mat."); return; }
            _matId[target] = def.Id; _matN[target]++;
            _dirty = true;
        }

        private void PutBack(int cell, int count)
        {
            _matN[cell] -= count;
            if (_matN[cell] <= 0) { _matN[cell] = 0; _matId[cell] = null; }
            _dirty = true;
        }

        private void Craft()
        {
            if (_ready == null) return;
            var r = _ready;
            var res = ItemCatalog.Get(r.ResultItem);
            string name = res != null ? res.DisplayName : r.Name;
            if (!RecipeBook.Craft(r)) { Say("I can't carry any more."); return; }
            // what went into it leaves the mat (the pack counters were already reduced by the craft)
            foreach (var ing in r.Ingredients)
            {
                int left = ing.Count;
                for (int i = 0; i < Cells && left > 0; i++)
                {
                    if (_matId[i] != ing.Item) continue;
                    int take = Mathf.Min(left, _matN[i]);
                    _matN[i] -= take; left -= take;
                    if (_matN[i] <= 0) { _matN[i] = 0; _matId[i] = null; }
                }
            }
            _dirty = true;
            Say("You make " + Article(name) + ". It will do.");
        }

        private void UseItem(ItemDefinition def)
        {
            var stats = SurvivalStats.Instance;
            if (stats == null || def == null) return;
            if (!def.IsUsable) { Say("Nothing to do with that."); return; }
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
            foreach (var kv in _pileGroups)
            {
                bool sel = _hoverKind == Kind.Pile && _hoverSpot == kv.Key;
                float lift = Mathf.MoveTowards(_lift[kv.Key], sel ? 0.03f : 0f, Time.unscaledDeltaTime * 0.3f);
                _lift[kv.Key] = lift;
                kv.Value.localPosition = new Vector3(kv.Value.localPosition.x, lift, kv.Value.localPosition.z);
            }
            if (_gear != null) { _gear.Lit = _ready != null; _gear.Hot = _hoverKind == Kind.Gear; }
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
            _tip = Lbl(font, 20, FontStyle.Normal, 440, 300, TextAnchor.UpperLeft);
            _tip.supportRichText = true;
            _hover = Lbl(TheWayBack.Interaction.InteractionPromptView.LoadFont(), 32, FontStyle.Normal, 900, 60, TextAnchor.MiddleCenter);
            _hover.color = new Color(0.93f, 0.9f, 0.82f, 0.85f);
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

        /// <summary>Places a label centred on a screen position, shrunk to its text, on a dark panel; an empty label hides itself and its panel.</summary>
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
            _title.fontSize = Mathf.RoundToInt(30 * k); _info.fontSize = Mathf.RoundToInt(22 * k); _hover.fontSize = Mathf.RoundToInt(32 * k); _tip.fontSize = Mathf.RoundToInt(20 * k);
            _title.text = "WHAT I CAN MAKE";
            Put(_title, _stage.LocalToScreen(BlanketLayout.TitlePos), 520 * k, 50 * k);

            string info;
            if (_ready != null)
            {
                var res = ItemCatalog.Get(_ready.ResultItem);
                info = "I can make " + Article(res != null ? res.DisplayName : _ready.Name) + " with this.\nClick the gear.";
            }
            else if (HasMatItems()) info = "Nothing I can make with exactly these.\nTake back anything extra, or add what is missing.";
            else info = "Lay things out here to see what I can make.";
            _info.text = info;
            Put(_info, _stage.LocalToScreen(BlanketLayout.InfoPos) + Vector2.down * 10f * k, 560 * k, 90 * k);

            string hover = string.Empty;
            if (Time.unscaledTime < _messageUntil) hover = _msg;
            else if (_hoverKind == Kind.Pile) hover = Describe(_pileDefs[_hoverSpot], OnBlanket(_pileDefs[_hoverSpot].Id), true) + PocketTag(_pileDefs[_hoverSpot]);
            else if (_hoverKind == Kind.Mat) hover = Describe(ItemCatalog.Get(_matId[_hoverCell]), _matN[_hoverCell], false);
            _hover.text = hover;
            var mp = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float hw = Mathf.Min(900f * k, _hover.preferredWidth + 6f);
            Put(_hover, new Vector2(Mathf.Clamp(mp.x + 30f * k + hw * 0.5f, hw * 0.5f + 16f, Screen.width - hw * 0.5f - 16f), Mathf.Clamp(mp.y - 6f * k, 40f * k, Screen.height - 40f * k)), 900 * k, 60 * k);

            if (_hoverKind == Kind.Gear)
            {
                _tip.text = RecipeList(out _);
                Vector2 g = _stage.LocalToScreen(BlanketLayout.GearPos);
                float w = 470f * k;
                Put(_tip, new Vector2(Mathf.Clamp(g.x + w * 0.5f + 90f * k, w * 0.5f + 20f, Screen.width - w * 0.5f - 20f), Mathf.Clamp(g.y + 60f * k, 160f * k, Screen.height - 160f * k)), w, 300f * k);
            }
            else { _tip.text = string.Empty; Put(_tip, Vector2.zero, 10f, 10f); }
            _help.text = "Click  lay out     Gear  make     E  use     1-6  keep in pocket     Space  put away";
            Put(_help, new Vector2(Screen.width * 0.5f, 22f * k), 1200 * k, 30 * k);
        }

        private static string PocketTag(ItemDefinition def)
        {
            int s = QuickSlots.SlotOf(def.Id);
            return s >= 0 ? "   [pocket " + (s + 1) + "]" : string.Empty;
        }

        private bool HasMatItems() { for (int i = 0; i < Cells; i++) if (_matId[i] != null) return true; return false; }

        /// <summary>The recipes Jack knows, one per line with their ingredients; the one complete on the mat is green, one he could make with what he carries is white, the rest grey.</summary>
        private string RecipeList(out int lines)
        {
            var sb = new System.Text.StringBuilder("<b>What I know how to make</b>\n");
            lines = 1; int shown = 0;
            foreach (var r in RecipeBook.All)
            {
                if (r.Ingredients == null || !RecipeBook.IsUnlocked(r)) continue;
                if (shown >= 9) { sb.Append("<color=#8a8a80>...</color>\n"); lines++; break; }
                string color = r == _ready ? "#9fe08a" : (RecipeBook.CanCraft(r) ? "#ffffff" : "#8a8a80");
                sb.Append("<color=").Append(color).Append(">").Append(r.Name).Append(":  ");
                for (int i = 0; i < r.Ingredients.Length; i++)
                {
                    var ing = r.Ingredients[i]; var d = ItemCatalog.Get(ing.Item);
                    if (i > 0) sb.Append(" + ");
                    if (ing.Count > 1) sb.Append(ing.Count).Append(" x ");
                    sb.Append(d != null ? d.DisplayName.ToLowerInvariant() : ing.Item);
                }
                sb.Append("</color>\n"); lines++; shown++;
            }
            if (shown == 0) { sb.Append("<color=#8a8a80>Nothing yet. I need to find out how.</color>\n"); lines++; }
            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>Just the name and the count, like the small typewriter line shown when Jack looks at something: "Small sticks x2".</summary>
        /// <summary>"a stone axe", "a bandage": the item name in lower case with its article.</summary>
        private static string Article(string name)
        {
            if (string.IsNullOrEmpty(name)) return "something";
            string n = name.ToLowerInvariant();
            return ("aeiou".IndexOf(n[0]) >= 0 ? "an " : "a ") + n;
        }

        private static string Describe(ItemDefinition def, int n, bool spot)
            => def == null ? string.Empty : def.DisplayName + (n > 1 ? "  x" + n : string.Empty);
    }
}
