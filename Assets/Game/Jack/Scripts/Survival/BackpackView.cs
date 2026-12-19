using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The backpack: Tab opens a panel with the item grid, a detail pane (eat / drink) and a crafting list of the recipes
    /// Jack knows (the recipes themselves are read in the <see cref="RecipeBookView"/>). No health/food/water bars here: those
    /// are on Jack's wrist watch (hold B). Opening locks player control (so survival time pauses) and frees the cursor.
    /// Contents come from <see cref="Backpack"/>, which is saved with the story state.
    /// Built in code under its own canvas, so it needs no prefab changes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class BackpackView : MonoBehaviour
    {
        private const float PanelW = 1160f, PanelH = 700f, SlotSize = 108f, SlotGap = 10f;

        private static readonly Color Ink = new Color(0.94f, 0.92f, 0.86f, 1f);
        private static readonly Color Dim = new Color(0.62f, 0.6f, 0.55f, 1f);
        private static readonly Color SlotNormal = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color SlotHover = new Color(1f, 1f, 1f, 0.15f);
        private static readonly Color Accent = new Color(0.9f, 0.74f, 0.38f, 1f);

        private InputAction _toggle;
        private CanvasGroup _canvasGroup;
        private GameObject _canvasGo;
        private GameObject _eventSystem;
        private RectTransform _panel;
        private readonly List<SlotUi> _slots = new List<SlotUi>();
        private Image _detailIcon;
        private Text _detailName, _detailKind, _detailBody, _effects, _message, _useLabel;
        private Button _useButton;
        private readonly List<CraftRow> _craftRows = new List<CraftRow>();
        private string _selectedId;
        private bool _open;
        private int _openedFrame;
        private float _lastClickTime;
        private string _lastClickId;
        private CursorLockMode _lockBefore;
        private bool _cursorVisibleBefore;

        private class SlotUi
        {
            public Button Button;
            public Image Icon, Border;
            public Text Count;
            public string ItemId;
        }

        private class CraftRow
        {
            public Button Button;
            public Image Bg;
            public Text Name, Needs;
            public RecipeDefinition Recipe;
        }

        public bool IsOpen => _open;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _toggle = new InputAction("Backpack", InputActionType.Button);
            _toggle.AddBinding("<Keyboard>/tab");
            _toggle.AddBinding("<Gamepad>/buttonNorth");
            Build();
            SetVisible(false);
        }

        private void OnEnable()
        {
            _toggle.Enable();
            Backpack.Changed += Refresh;
        }

        private void OnDisable()
        {
            _toggle.Disable();
            Backpack.Changed -= Refresh;
            if (_open) Close();
        }

        private void OnDestroy()
        {
            _toggle?.Dispose();
            if (_canvasGo != null) Destroy(_canvasGo);
            if (_eventSystem != null) Destroy(_eventSystem);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (_open)
            {
                bool close = _toggle.WasPressedThisFrame()
                             || (kb != null && kb.escapeKey.wasPressedThisFrame)
                             || (pad != null && pad.buttonEast.wasPressedThisFrame);
                if (close && Time.frameCount != _openedFrame) Close();
                else if (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) UseSelected();
                return;
            }

            if (_toggle.WasPressedThisFrame() && CanOpen()) Open();
        }

        private static bool CanOpen()
        {
            if (PauseState.IsPaused || ControlLocks.IsLocked || Time.timeScale <= 0f) return false;
            return SurvivalStats.Instance != null;   // only while Jack is playable
        }

        // ------------------------------------------------------------------ open / close

        private void Open()
        {
            _open = true;
            _openedFrame = Time.frameCount;
            ControlLocks.Add(this);
            _lockBefore = Cursor.lockState;
            _cursorVisibleBefore = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureEventSystem();

            if (_selectedId == null || Backpack.Count(_selectedId) == 0)
            {
                var contents = Backpack.Contents();
                _selectedId = contents.Count > 0 ? contents[0].Key.Id : null;
            }
            _message.text = string.Empty;
            SetVisible(true);
            Refresh();
        }

        private void Close()
        {
            _open = false;
            SetVisible(false);
            ControlLocks.Remove(this);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (_eventSystem != null) _eventSystem.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private void SetVisible(bool visible)
        {
            if (_canvasGo != null) _canvasGo.SetActive(visible);
        }

        private void EnsureEventSystem()
        {
            // The pause menu and main menu bring their own EventSystem while they are open; use ours only if none is active.
            if (EventSystem.current != null && EventSystem.current.gameObject.activeInHierarchy && EventSystem.current.gameObject != _eventSystem) return;
            if (_eventSystem == null)
            {
                _eventSystem = new GameObject("Backpack EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                _eventSystem.transform.SetParent(transform, false);
                _eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            _eventSystem.SetActive(true);
        }

        // ------------------------------------------------------------------ using items

        private void UseSelected()
        {
            var def = ItemCatalog.Get(_selectedId);
            var stats = SurvivalStats.Instance;
            if (def == null || !def.IsUsable || stats == null) return;
            if (!Backpack.Remove(def.Id)) return;

            stats.Apply(def);
            _message.text = def.UseMessage;
            _message.color = Ink;
            if (Backpack.Count(def.Id) == 0)
            {
                var contents = Backpack.Contents();
                _selectedId = contents.Count > 0 ? contents[0].Key.Id : null;
            }
            Refresh();
        }

        private void OnSlotClicked(SlotUi slot)
        {
            if (string.IsNullOrEmpty(slot.ItemId)) return;
            bool second = _lastClickId == slot.ItemId && Time.unscaledTime - _lastClickTime < 0.35f;
            _selectedId = slot.ItemId;
            _lastClickId = slot.ItemId;
            _lastClickTime = Time.unscaledTime;
            _message.text = string.Empty;
            Refresh();
            if (second) UseSelected();   // double-click uses it
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh()
        {
            if (!_open) return;
            var contents = Backpack.Contents();
            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                if (i < contents.Count)
                {
                    var def = contents[i].Key;
                    slot.ItemId = def.Id;
                    slot.Icon.enabled = true;
                    slot.Icon.sprite = SurvivalIcons.Get(def.Icon);
                    slot.Icon.color = IconTint(def);
                    slot.Count.text = contents[i].Value > 1 ? "x" + contents[i].Value : string.Empty;
                    slot.Button.interactable = true;
                }
                else
                {
                    slot.ItemId = null;
                    slot.Icon.enabled = false;
                    slot.Count.text = string.Empty;
                    slot.Button.interactable = false;
                }
                slot.Border.enabled = slot.ItemId != null && slot.ItemId == _selectedId;
            }

            var sel = ItemCatalog.Get(_selectedId);
            if (sel == null || Backpack.Count(sel.Id) == 0)
            {
                _detailIcon.enabled = false;
                _detailName.text = contents.Count == 0 ? "Nothing yet" : "Select an item";
                _detailKind.text = string.Empty;
                _detailBody.text = contents.Count == 0 ? "Look around. People who keep a place like this leave things behind." : string.Empty;
                _effects.text = string.Empty;
                _useButton.gameObject.SetActive(false);
            }
            else
            {
                _detailIcon.enabled = true;
                _detailIcon.sprite = SurvivalIcons.Get(sel.Icon);
                _detailIcon.color = IconTint(sel);
                _detailName.text = sel.DisplayName;
                _detailKind.text = sel.Kind == ItemKind.Key ? "KEY ITEM" : sel.Kind == ItemKind.Consumable ? "CONSUMABLE" : "MATERIAL";
                _detailBody.text = sel.Description;
                _effects.text = EffectsText(sel);
                _useButton.gameObject.SetActive(sel.IsUsable);
                _useLabel.text = sel.IsUsable ? sel.UseVerb.ToUpperInvariant() : string.Empty;
            }
            RefreshCrafting();
        }

        private static string EffectsText(ItemDefinition d)
        {
            var parts = new List<string>();
            if (d.Health != 0f) parts.Add($"Health {Signed(d.Health)}");
            if (d.Food != 0f) parts.Add($"Food {Signed(d.Food)}");
            if (d.Water != 0f) parts.Add($"Water {Signed(d.Water)}");
            return string.Join("     ", parts);
        }

        private static string Signed(float v) => (v > 0 ? "+" : "") + Mathf.RoundToInt(v);

        private static Color IconTint(ItemDefinition d)
        {
            switch (d.Icon)
            {
                case "bottle": return new Color(0.62f, 0.8f, 0.95f);
                case "tin": return new Color(0.86f, 0.66f, 0.4f);
                case "key": return new Color(0.88f, 0.8f, 0.55f);
                default: return Ink;
            }
        }

        private void RefreshCrafting()
        {
            var known = new List<RecipeDefinition>();
            foreach (var r in RecipeBook.All) if (RecipeBook.IsUnlocked(r)) known.Add(r);
            for (int i = 0; i < _craftRows.Count; i++)
            {
                var row = _craftRows[i];
                row.Recipe = i < known.Count ? known[i] : null;
                row.Button.gameObject.SetActive(row.Recipe != null);
                if (row.Recipe == null) continue;
                bool can = RecipeBook.CanCraft(row.Recipe);
                var res = ItemCatalog.Get(row.Recipe.ResultItem);
                row.Name.text = (res != null ? res.DisplayName : row.Recipe.Name).ToUpperInvariant();
                var parts = new List<string>();
                foreach (var ing in row.Recipe.Ingredients)
                {
                    var d = ItemCatalog.Get(ing.Item);
                    parts.Add((d != null ? d.DisplayName : ing.Item) + " " + Backpack.Count(ing.Item) + "/" + ing.Count);
                }
                row.Needs.text = string.Join(", ", parts);
                row.Button.interactable = can;
                row.Name.color = can ? Ink : Dim;
            }
        }

        private void OnCraft(CraftRow row)
        {
            if (row.Recipe == null || !RecipeBook.Craft(row.Recipe)) return;
            var res = ItemCatalog.Get(row.Recipe.ResultItem);
            _message.text = "You make: " + (res != null ? res.DisplayName : row.Recipe.Name) + ".";
            _message.color = Ink;
            Refresh();
        }

        // ------------------------------------------------------------------ building the UI

        private void Build()
        {
            var font = InteractionPromptView.LoadFont();
            var round = UiSprites.RoundedRect();

            _canvasGo = new GameObject("Backpack Canvas", typeof(RectTransform));
            _canvasGo.transform.SetParent(transform, false);
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();
            _canvasGroup = _canvasGo.AddComponent<CanvasGroup>();

            // Dim the world behind.
            var dim = Img(_canvasGo.transform, "Dim", null, new Color(0f, 0f, 0f, 0.7f));
            Stretch(dim.rectTransform);

            _panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            _panel.SetParent(_canvasGo.transform, false);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(PanelW, PanelH);
            var panelImg = _panel.GetComponent<Image>();
            panelImg.sprite = round; panelImg.type = Image.Type.Sliced; panelImg.color = new Color(0.055f, 0.055f, 0.06f, 0.97f);
            var edge = Img(_panel, "Edge", round, new Color(1f, 1f, 1f, 0.06f));
            edge.type = Image.Type.Sliced;
            Stretch(edge.rectTransform);
            edge.rectTransform.offsetMin = new Vector2(1.5f, 1.5f); edge.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);
            var inner = Img(_panel, "Inner", round, new Color(0.055f, 0.055f, 0.06f, 1f));
            inner.type = Image.Type.Sliced;
            Stretch(inner.rectTransform);
            inner.rectTransform.offsetMin = new Vector2(3f, 3f); inner.rectTransform.offsetMax = new Vector2(-3f, -3f);

            Label(_panel, font, "BACKPACK", 38, FontStyle.Bold, Ink, 44, 26, 500, 50, TextAnchor.MiddleLeft);
            Label(_panel, font, "TAB  close", 20, FontStyle.Normal, Dim, PanelW - 344, 38, 300, 30, TextAnchor.MiddleRight);
            Rule(_panel, 44, 88, PanelW - 88);

            // Item grid.
            Label(_panel, font, "ITEMS", 18, FontStyle.Normal, Dim, 44, 104, 300, 24, TextAnchor.MiddleLeft);
            for (int i = 0; i < Backpack.SlotCount; i++)
            {
                int col = i % 4, row = i / 4;
                _slots.Add(BuildSlot(font, round, 44 + col * (SlotSize + SlotGap), 136 + row * (SlotSize + SlotGap)));
            }

            // Crafting: the recipes Jack knows, makeable ones lit. Recipes are read in the book (hold N).
            float cy = 136 + 3 * (SlotSize + SlotGap) + 14;
            Label(_panel, font, "CRAFTING   (recipes: hold N)", 18, FontStyle.Normal, Dim, 44, cy - 26, 460, 24, TextAnchor.MiddleLeft);
            for (int i = 0; i < 2; i++) _craftRows.Add(BuildCraftRow(font, round, 44, cy + 4 + i * 54));

            // Detail pane.
            float dx = 570f;
            Rule(_panel, dx - 30, 104, 0, true, PanelH - 150);
            var iconBox = Img(_panel, "Detail Icon Box", round, SlotNormal);
            iconBox.type = Image.Type.Sliced;
            Place(iconBox.rectTransform, dx, 136, 150, 150);
            _detailIcon = Img(iconBox.rectTransform, "Icon", null, Ink);
            _detailIcon.preserveAspect = true;
            Place(_detailIcon.rectTransform, 20, 20, 110, 110);
            _detailName = Label(_panel, font, "", 32, FontStyle.Bold, Ink, dx + 176, 140, 390, 44, TextAnchor.MiddleLeft);
            _detailKind = Label(_panel, font, "", 16, FontStyle.Normal, Accent, dx + 176, 186, 390, 24, TextAnchor.MiddleLeft);
            _detailBody = Label(_panel, font, "", 21, FontStyle.Normal, new Color(0.82f, 0.8f, 0.75f), dx + 176, 216, 390, 100, TextAnchor.UpperLeft);
            _detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _effects = Label(_panel, font, "", 22, FontStyle.Bold, Accent, dx, 306, 560, 34, TextAnchor.MiddleLeft);

            var useGo = new GameObject("Use Button", typeof(RectTransform), typeof(Image), typeof(Button));
            var useRt = (RectTransform)useGo.transform;
            useRt.SetParent(_panel, false);
            Place(useRt, dx, 352, 250, 58);
            var useImg = useGo.GetComponent<Image>();
            useImg.sprite = round; useImg.type = Image.Type.Sliced; useImg.color = Color.white;
            _useButton = useGo.GetComponent<Button>();
            _useButton.targetGraphic = useImg;
            _useButton.colors = Colors(new Color(0.9f, 0.74f, 0.38f, 0.92f), new Color(1f, 0.86f, 0.52f, 1f), new Color(0.8f, 0.64f, 0.3f, 1f));
            _useButton.onClick.AddListener(UseSelected);
            _useLabel = Label(useRt, font, "", 24, FontStyle.Bold, new Color(0.1f, 0.08f, 0.04f), 0, 0, 250, 58, TextAnchor.MiddleCenter);
            Label(_panel, font, "or double-click / E", 16, FontStyle.Normal, Dim, dx + 266, 366, 300, 30, TextAnchor.MiddleLeft);

            _message = Label(_panel, font, "", 20, FontStyle.Italic, Ink, dx, 428, 540, 80, TextAnchor.UpperLeft);
            _message.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private SlotUi BuildSlot(Font font, Sprite round, float x, float y)
        {
            var go = new GameObject("Slot", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_panel, false);
            Place(rt, x, y, SlotSize, SlotSize);

            var border = Img(rt, "Selected", round, Accent);
            border.type = Image.Type.Sliced;
            Stretch(border.rectTransform);
            border.rectTransform.offsetMin = new Vector2(-3f, -3f); border.rectTransform.offsetMax = new Vector2(3f, 3f);
            border.raycastTarget = false;
            border.rectTransform.SetAsFirstSibling();

            var img = go.GetComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = Color.white;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            button.colors = Colors(SlotNormal, SlotHover, new Color(1f, 1f, 1f, 0.22f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var icon = Img(rt, "Icon", null, Ink);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Place(icon.rectTransform, 16, 14, SlotSize - 32, SlotSize - 32);
            var count = Label(rt, font, "", 20, FontStyle.Bold, Ink, 0, SlotSize - 30, SlotSize - 8, 26, TextAnchor.MiddleRight);

            var slot = new SlotUi { Button = button, Icon = icon, Border = border, Count = count };
            button.onClick.AddListener(() => OnSlotClicked(slot));
            icon.enabled = false;
            border.enabled = false;
            return slot;
        }

        private CraftRow BuildCraftRow(Font font, Sprite round, float x, float y)
        {
            var go = new GameObject("Craft Row", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_panel, false);
            Place(rt, x, y, 4 * SlotSize + 3 * SlotGap, 48);
            var img = go.GetComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = Color.white;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            button.colors = Colors(SlotNormal, SlotHover, new Color(1f, 1f, 1f, 0.22f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var row = new CraftRow { Button = button, Bg = img };
            row.Name = Label(rt, font, "", 20, FontStyle.Bold, Ink, 14, 0, 190, 48, TextAnchor.MiddleLeft);
            row.Needs = Label(rt, font, "", 16, FontStyle.Normal, Dim, 210, 0, 4 * SlotSize + 3 * SlotGap - 220, 48, TextAnchor.MiddleLeft);
            button.onClick.AddListener(() => OnCraft(row));
            return row;
        }

        // ---- tiny UI helpers (top-left origin, y grows downward)

        private static ColorBlock Colors(Color normal, Color highlight, Color pressed)
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = normal; c.highlightedColor = highlight; c.selectedColor = normal; c.pressedColor = pressed;
            c.disabledColor = normal;
            c.colorMultiplier = 1f; c.fadeDuration = 0.08f;
            return c;
        }

        private static Image Img(Transform parent, string name, Sprite sprite, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.color = colour; img.raycastTarget = false;
            return img;
        }

        private static Text Label(Transform parent, Font font, string text, int size, FontStyle style, Color colour,
            float x, float y, float w, float h, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Place(rt, x, y, w, h);
            var t = go.GetComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.fontStyle = style; t.color = colour; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.supportRichText = false;
            return t;
        }

        private static void Rule(Transform parent, float x, float y, float length, bool vertical = false, float height = 0f)
        {
            var img = Img(parent, "Rule", null, new Color(1f, 1f, 1f, 0.09f));
            if (vertical) Place(img.rectTransform, x, y, 2f, height > 0 ? height : length);
            else Place(img.rectTransform, x, y, length, 2f);
        }

        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
