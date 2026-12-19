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
    /// Jack checks his pockets (tap Tab). The world dims, the selected item floats in front of the camera as a small 3D
    /// object you can turn (drag with the mouse, or A / D) and flip over (F) to read the back of notes, photos and the phone.
    /// Four trouser pockets hold supplies (one kind of item each); key things (torch, keys, tools) are carried in hand and
    /// shown in a strip, they never need a pocket. Eat / drink / craft work from here (E, or the button).
    /// The 3D item is drawn by a small camera far from the world into a RenderTexture, so it never clips into walls and
    /// needs no layers or scene changes. Items without a <c>Model</c> get a simple model built from primitives.
    /// Contents come from <see cref="Backpack"/> (saved with the story state). Everything is built in code.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PocketsView : MonoBehaviour
    {
        private static readonly string[] PocketNames = { "LEFT FRONT", "RIGHT FRONT", "LEFT BACK", "RIGHT BACK" };
        private static readonly Vector3 StageOrigin = new Vector3(4000f, -4000f, 4000f);

        private static readonly Color Ink = new Color(0.94f, 0.92f, 0.86f, 1f);
        private static readonly Color Dim = new Color(0.62f, 0.6f, 0.55f, 1f);
        private static readonly Color SlotNormal = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color SlotHover = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color Accent = new Color(0.9f, 0.74f, 0.38f, 1f);

        private InputAction _toggle;
        private GameObject _canvasGo, _eventSystem;
        private RawImage _stageImage;
        private Text _name, _kind, _body, _effects, _message, _hint, _useLabel;
        private Button _useButton;
        private readonly List<SlotUi> _pockets = new List<SlotUi>();
        private readonly List<SlotUi> _carried = new List<SlotUi>();
        private readonly List<CraftRow> _craftRows = new List<CraftRow>();

        // 3D stage
        private GameObject _stage;
        private Camera _stageCam;
        private RenderTexture _rt;
        private Transform _pivot;
        private string _modelId;
        private float _yaw = 25f, _pitch = 12f, _flip;
        private bool _flipped;

        private string _selectedId;
        private bool _open, _blockedPause;
        private int _openedFrame, _unblockFrame = -1;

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
            public Text Name, Needs;
            public RecipeDefinition Recipe;
        }

        public bool IsOpen => _open;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _toggle = new InputAction("Pockets", InputActionType.Button);
            _toggle.AddBinding("<Keyboard>/tab");
            _toggle.AddBinding("<Gamepad>/buttonNorth");
            Build();
            _canvasGo.SetActive(false);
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
            ReleasePauseBlock(true);
        }

        private void OnDestroy()
        {
            _toggle?.Dispose();
            if (_canvasGo != null) Destroy(_canvasGo);
            if (_eventSystem != null) Destroy(_eventSystem);
            if (_stage != null) Destroy(_stage);
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            ReleasePauseBlock(true);
        }

        private void Update()
        {
            ReleasePauseBlock(false);
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (!_open)
            {
                if (_toggle.WasPressedThisFrame() && CanOpen()) Open();
                return;
            }

            bool close = (_toggle.WasPressedThisFrame() && Time.frameCount != _openedFrame)
                         || (kb != null && kb.escapeKey.wasPressedThisFrame)
                         || (pad != null && pad.buttonEast.wasPressedThisFrame)
                         || PauseState.IsPaused;
            if (close) { Close(); return; }

            if (kb != null)
            {
                if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) UseSelected();
                if (kb.fKey.wasPressedThisFrame) Flip();
                if (kb.rightArrowKey.wasPressedThisFrame) Step(1);
                if (kb.leftArrowKey.wasPressedThisFrame) Step(-1);
            }
            Animate(kb);
        }

        /// <summary>Only while Jack is playable, nothing else has the controls, and the game is running.</summary>
        private static bool CanOpen()
            => SurvivalStats.Instance != null && !PauseState.IsPaused && !PauseState.OpeningBlocked
               && !ControlLocks.IsLocked && Time.timeScale > 0f;

        // ------------------------------------------------------------------ open / close

        private void Open()
        {
            _open = true;
            _openedFrame = Time.frameCount;
            ControlLocks.Add(this);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // Escape closes this view; keep it from also opening the pause menu.
            if (!PauseState.OpeningBlocked) { PauseState.OpeningBlocked = true; _blockedPause = true; }
            EnsureEventSystem();
            EnsureStage();

            var all = AllIds();
            if (_selectedId == null || Backpack.Count(_selectedId) == 0) _selectedId = all.Count > 0 ? all[0] : null;
            _message.text = string.Empty;
            _canvasGo.SetActive(true);
            _stageCam.enabled = true;
            ResetPose();
            Refresh();
        }

        private void Close()
        {
            _open = false;
            _canvasGo.SetActive(false);
            if (_stageCam != null) _stageCam.enabled = false;
            ControlLocks.Remove(this);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (_eventSystem != null) _eventSystem.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            _unblockFrame = Time.frameCount + 1;   // hold the pause block one more frame so this Escape is not reused
        }

        private void ReleasePauseBlock(bool force)
        {
            if (!_blockedPause || _open) return;
            if (force || (_unblockFrame >= 0 && Time.frameCount >= _unblockFrame))
            {
                PauseState.OpeningBlocked = false;
                _blockedPause = false;
                _unblockFrame = -1;
            }
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null && EventSystem.current.gameObject.activeInHierarchy && EventSystem.current.gameObject != _eventSystem) return;
            if (_eventSystem == null)
            {
                _eventSystem = new GameObject("Pockets EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                _eventSystem.transform.SetParent(transform, false);
                _eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            _eventSystem.SetActive(true);
        }

        // ------------------------------------------------------------------ selection, use, flip

        private static List<string> AllIds()
        {
            var ids = new List<string>();
            foreach (var kv in Backpack.Contents()) ids.Add(kv.Key.Id);
            return ids;
        }

        private void Select(string id)
        {
            if (string.IsNullOrEmpty(id) || id == _selectedId) return;
            _selectedId = id;
            _message.text = string.Empty;
            ResetPose();
            Refresh();
        }

        private void Step(int dir)
        {
            var all = AllIds();
            if (all.Count == 0) return;
            int i = all.IndexOf(_selectedId);
            Select(all[(i + dir + all.Count) % all.Count]);
        }

        private void Flip()
        {
            var def = ItemCatalog.Get(_selectedId);
            if (def == null) return;
            _flipped = !_flipped;
            Refresh();
        }

        private void ResetPose()
        {
            _yaw = 25f; _pitch = 12f; _flip = 0f; _flipped = false;
            RebuildModel();
        }

        private void UseSelected()
        {
            var def = ItemCatalog.Get(_selectedId);
            var stats = SurvivalStats.Instance;
            if (def == null || !def.IsUsable || stats == null) return;
            if (!Backpack.Remove(def.Id)) return;

            stats.Apply(def);
            _message.text = def.UseMessage;
            if (Backpack.Count(def.Id) == 0)
            {
                var all = AllIds();
                _selectedId = all.Count > 0 ? all[0] : null;
                ResetPose();
            }
            Refresh();
        }

        private void OnCraft(CraftRow row)
        {
            if (row.Recipe == null || !RecipeBook.Craft(row.Recipe)) return;
            var res = ItemCatalog.Get(row.Recipe.ResultItem);
            _message.text = "You make: " + (res != null ? res.DisplayName : row.Recipe.Name) + ".";
            Refresh();
        }

        // ------------------------------------------------------------------ 3D stage

        private void EnsureStage()
        {
            if (_stage != null) return;
            _stage = new GameObject("Pockets Stage");
            _stage.transform.position = StageOrigin;

            _rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32) { name = "Pockets Stage RT", antiAliasing = 4 };
            _rt.Create();

            var camGo = new GameObject("Stage Camera");
            camGo.transform.SetParent(_stage.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -0.55f);
            _stageCam = camGo.AddComponent<Camera>();
            _stageCam.clearFlags = CameraClearFlags.SolidColor;
            _stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCam.fieldOfView = 28f;
            _stageCam.nearClipPlane = 0.05f;
            _stageCam.farClipPlane = 5f;
            _stageCam.allowHDR = false;
            _stageCam.allowMSAA = false;
            _stageCam.targetTexture = _rt;
            _stageCam.enabled = false;
            _stageImage.texture = _rt;

            AddLight("Key", new Vector3(-0.5f, 0.45f, -0.5f), new Color(1f, 0.9f, 0.75f), 2.2f);
            AddLight("Rim", new Vector3(0.6f, 0.1f, 0.35f), new Color(0.6f, 0.7f, 1f), 1.2f);
            AddLight("Fill", new Vector3(0.1f, -0.4f, -0.6f), new Color(0.8f, 0.8f, 0.85f), 0.6f);

            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(_stage.transform, false);
        }

        private void AddLight(string name, Vector3 pos, Color colour, float intensity)
        {
            var go = new GameObject(name + " Light");
            go.transform.SetParent(_stage.transform, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour; l.intensity = intensity; l.range = 3f;
            l.shadows = LightShadows.None;
        }

        private void RebuildModel()
        {
            if (_pivot == null) return;
            _pivot.localRotation = Quaternion.identity;
            for (int i = _pivot.childCount - 1; i >= 0; i--) Destroy(_pivot.GetChild(i).gameObject);
            _modelId = _selectedId;
            var def = ItemCatalog.Get(_selectedId);
            if (def == null) return;

            GameObject model = null;
            if (!string.IsNullOrEmpty(def.Model))
            {
                var prefab = Resources.Load<GameObject>(def.Model);
                if (prefab != null) model = Instantiate(prefab);
            }
            if (model == null) model = ItemModels.Build(def);
            model.transform.SetParent(_pivot, false);
            // Fit to a comfortable size and centre it on the pivot.
            var rends = model.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (size > 0.0001f) model.transform.localScale *= 0.22f / size;
                b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                model.transform.position += _pivot.position - b.center;
            }
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Animate(Keyboard kb)
        {
            float dt = Time.unscaledDeltaTime;
            if (_pivot != null && _modelId != _selectedId) RebuildModel();

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed
                && RectTransformUtility.RectangleContainsScreenPoint(_stageImage.rectTransform, mouse.position.ReadValue(), null))
            {
                var d = mouse.delta.ReadValue();
                _yaw -= d.x * 0.35f;
                _pitch = Mathf.Clamp(_pitch + d.y * 0.35f, -80f, 80f);
            }
            if (kb != null)
            {
                if (kb.aKey.isPressed) _yaw += 140f * dt;
                if (kb.dKey.isPressed) _yaw -= 140f * dt;
                if (kb.wKey.isPressed) _pitch = Mathf.Clamp(_pitch + 90f * dt, -80f, 80f);
                if (kb.sKey.isPressed) _pitch = Mathf.Clamp(_pitch - 90f * dt, -80f, 80f);
            }
            _flip = Mathf.MoveTowards(_flip, _flipped ? 180f : 0f, 720f * dt);
            if (_pivot != null) _pivot.localRotation = Quaternion.Euler(_pitch, _yaw + _flip, 0f);
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh()
        {
            if (!_open) return;
            var contents = Backpack.Contents();
            var supplies = new List<KeyValuePair<ItemDefinition, int>>();
            var keys = new List<KeyValuePair<ItemDefinition, int>>();
            foreach (var kv in contents) (kv.Key.Stacks ? supplies : keys).Add(kv);

            for (int i = 0; i < _pockets.Count; i++)
                Fill(_pockets[i], i < supplies.Count ? supplies[i] : (KeyValuePair<ItemDefinition, int>?)null);
            for (int i = 0; i < _carried.Count; i++)
                Fill(_carried[i], i < keys.Count ? keys[i] : (KeyValuePair<ItemDefinition, int>?)null);

            var sel = ItemCatalog.Get(_selectedId);
            if (sel == null || Backpack.Count(sel.Id) == 0)
            {
                _name.text = contents.Count == 0 ? "Nothing yet" : "Select an item";
                _kind.text = string.Empty;
                _body.text = contents.Count == 0 ? "Just lint and a bit of grit. Look around the house." : string.Empty;
                _effects.text = string.Empty;
                _useButton.gameObject.SetActive(false);
                _stageImage.enabled = false;
            }
            else
            {
                _stageImage.enabled = true;
                _name.text = sel.DisplayName;
                _kind.text = sel.Kind == ItemKind.Key ? "IN YOUR HAND" : "IN A POCKET";
                bool hasBack = !string.IsNullOrEmpty(sel.BackText);
                _body.text = _flipped
                    ? (hasBack ? sel.BackText : "Nothing on the back.")
                    : (!string.IsNullOrEmpty(sel.FrontText) ? sel.FrontText : sel.Description);
                _effects.text = EffectsText(sel);
                _useButton.gameObject.SetActive(sel.IsUsable);
                _useLabel.text = sel.IsUsable ? sel.UseVerb.ToUpperInvariant() : string.Empty;
            }
            var selDef = sel;
            _hint.text = "Drag / A D turn" + (selDef != null && !string.IsNullOrEmpty(selDef.BackText) ? "    F flip over" : string.Empty) + (selDef != null && selDef.IsUsable ? "    E " + selDef.UseVerb.ToLowerInvariant() : string.Empty) + "    Left / Right choose    Tab close";
            RefreshCrafting();
        }

        private void Fill(SlotUi slot, KeyValuePair<ItemDefinition, int>? entry)
        {
            if (entry.HasValue)
            {
                var def = entry.Value.Key;
                slot.ItemId = def.Id;
                slot.Icon.enabled = true;
                slot.Icon.sprite = SurvivalIcons.Get(def.Icon);
                slot.Icon.color = IconTint(def);
                slot.Count.text = entry.Value.Value > 1 ? "x" + entry.Value.Value : string.Empty;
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

        // ------------------------------------------------------------------ building the UI (1920x1080 reference, top-left origin)

        private void Build()
        {
            var font = InteractionPromptView.LoadFont();
            var round = UiSprites.RoundedRect();

            _canvasGo = new GameObject("Pockets Canvas", typeof(RectTransform));
            _canvasGo.transform.SetParent(transform, false);
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();

            var dim = SurvivalUi.Img(_canvasGo.transform, "Dim", null, new Color(0f, 0f, 0f, 0.62f));
            SurvivalUi.Stretch(dim.rectTransform);

            // The 3D item, centre screen.
            var stageGo = new GameObject("Item Stage", typeof(RectTransform), typeof(RawImage));
            var stageRt = (RectTransform)stageGo.transform;
            stageRt.SetParent(_canvasGo.transform, false);
            SurvivalUi.Place(stageRt, 560f, 40f, 800f, 800f);
            _stageImage = stageGo.GetComponent<RawImage>();
            _stageImage.color = Color.white;
            _stageImage.raycastTarget = false;

            // Title and text, left.
            SurvivalUi.Label(_canvasGo.transform, font, "POCKETS", 34, FontStyle.Bold, Ink, 80, 60, 400, 46, TextAnchor.MiddleLeft);
            _name = SurvivalUi.Label(_canvasGo.transform, font, "", 38, FontStyle.Bold, Ink, 80, 250, 470, 52, TextAnchor.MiddleLeft);
            _kind = SurvivalUi.Label(_canvasGo.transform, font, "", 17, FontStyle.Normal, Accent, 80, 304, 470, 26, TextAnchor.MiddleLeft);
            _body = SurvivalUi.Label(_canvasGo.transform, font, "", 22, FontStyle.Normal, new Color(0.84f, 0.82f, 0.77f), 80, 340, 440, 240, TextAnchor.UpperLeft);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _effects = SurvivalUi.Label(_canvasGo.transform, font, "", 22, FontStyle.Bold, Accent, 80, 590, 470, 34, TextAnchor.MiddleLeft);

            var useGo = new GameObject("Use Button", typeof(RectTransform), typeof(Image), typeof(Button));
            var useRt = (RectTransform)useGo.transform;
            useRt.SetParent(_canvasGo.transform, false);
            SurvivalUi.Place(useRt, 80, 636, 240, 56);
            var useImg = useGo.GetComponent<Image>();
            useImg.sprite = round; useImg.type = Image.Type.Sliced; useImg.color = Color.white;
            _useButton = useGo.GetComponent<Button>();
            _useButton.targetGraphic = useImg;
            _useButton.colors = Colors(new Color(0.9f, 0.74f, 0.38f, 0.92f), new Color(1f, 0.86f, 0.52f, 1f), new Color(0.8f, 0.64f, 0.3f, 1f));
            _useButton.onClick.AddListener(UseSelected);
            _useLabel = SurvivalUi.Label(useRt, font, "", 24, FontStyle.Bold, new Color(0.1f, 0.08f, 0.04f), 0, 0, 240, 56, TextAnchor.MiddleCenter);

            _message = SurvivalUi.Label(_canvasGo.transform, font, "", 20, FontStyle.Italic, Ink, 80, 712, 440, 120, TextAnchor.UpperLeft);
            _message.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Crafting, right.
            SurvivalUi.Label(_canvasGo.transform, font, "MAKE   (recipes: N)", 17, FontStyle.Normal, Dim, 1400, 250, 440, 24, TextAnchor.MiddleLeft);
            for (int i = 0; i < 3; i++) _craftRows.Add(BuildCraftRow(font, round, 1400, 282 + i * 62));

            // Carried in hand, left of the pockets.
            SurvivalUi.Label(_canvasGo.transform, font, "IN YOUR HAND", 15, FontStyle.Normal, Dim, 80, 850, 300, 22, TextAnchor.MiddleLeft);
            for (int i = 0; i < 6; i++) _carried.Add(BuildSlot(font, round, 80 + i * 84, 876, 76, null));

            // The four pockets.
            SurvivalUi.Label(_canvasGo.transform, font, "TROUSER POCKETS", 15, FontStyle.Normal, Dim, 760, 850, 300, 22, TextAnchor.MiddleLeft);
            for (int i = 0; i < Backpack.PocketCount; i++) _pockets.Add(BuildSlot(font, round, 760 + i * 112, 876, 104, PocketNames[i]));

            _hint = SurvivalUi.Label(_canvasGo.transform, font, "", 17, FontStyle.Normal, Dim, 80, 1000, 1760, 26, TextAnchor.MiddleLeft);
        }

        private SlotUi BuildSlot(Font font, Sprite round, float x, float y, float size, string label)
        {
            var go = new GameObject("Slot", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvasGo.transform, false);
            SurvivalUi.Place(rt, x, y, size, size);

            var border = SurvivalUi.Img(rt, "Selected", round, Accent);
            border.type = Image.Type.Sliced;
            SurvivalUi.Stretch(border.rectTransform);
            border.rectTransform.offsetMin = new Vector2(-3f, -3f); border.rectTransform.offsetMax = new Vector2(3f, 3f);
            border.rectTransform.SetAsFirstSibling();

            var img = go.GetComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = Color.white;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            button.colors = Colors(SlotNormal, SlotHover, new Color(1f, 1f, 1f, 0.22f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var icon = SurvivalUi.Img(rt, "Icon", null, Ink);
            icon.preserveAspect = true;
            SurvivalUi.Place(icon.rectTransform, size * 0.15f, size * 0.12f, size * 0.7f, size * 0.7f);
            var count = SurvivalUi.Label(rt, font, "", 18, FontStyle.Bold, Ink, 0, size - 28, size - 8, 24, TextAnchor.MiddleRight);
            if (label != null) SurvivalUi.Label(rt, font, label, 11, FontStyle.Normal, Dim, 6, 4, size - 12, 16, TextAnchor.MiddleLeft);

            var slot = new SlotUi { Button = button, Icon = icon, Border = border, Count = count };
            button.onClick.AddListener(() => Select(slot.ItemId));
            icon.enabled = false;
            border.enabled = false;
            return slot;
        }

        private CraftRow BuildCraftRow(Font font, Sprite round, float x, float y)
        {
            var go = new GameObject("Craft Row", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_canvasGo.transform, false);
            SurvivalUi.Place(rt, x, y, 440, 54);
            var img = go.GetComponent<Image>();
            img.sprite = round; img.type = Image.Type.Sliced; img.color = Color.white;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            button.colors = Colors(SlotNormal, SlotHover, new Color(1f, 1f, 1f, 0.22f));
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var row = new CraftRow { Button = button };
            row.Name = SurvivalUi.Label(rt, font, "", 19, FontStyle.Bold, Ink, 14, 4, 410, 24, TextAnchor.MiddleLeft);
            row.Needs = SurvivalUi.Label(rt, font, "", 14, FontStyle.Normal, Dim, 14, 28, 410, 22, TextAnchor.MiddleLeft);
            button.onClick.AddListener(() => OnCraft(row));
            return row;
        }

        private static ColorBlock Colors(Color normal, Color highlight, Color pressed)
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = normal; c.highlightedColor = highlight; c.selectedColor = normal; c.pressedColor = pressed;
            c.disabledColor = normal;
            c.colorMultiplier = 1f; c.fadeDuration = 0.08f;
            return c;
        }
    }

    /// <summary>Simple 3D stand-ins for items that have no model yet, built from primitives and sized in metres.</summary>
    internal static class ItemModels
    {
        public static GameObject Build(ItemDefinition def)
        {
            var root = new GameObject("Item " + def.Id);
            switch (def.Icon)
            {
                case "bottle":
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, 0), new Vector3(0.066f, 0.095f, 0.066f), new Color(0.72f, 0.85f, 0.95f), 0.9f);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.115f, 0), new Vector3(0.03f, 0.03f, 0.03f), new Color(0.72f, 0.85f, 0.95f), 0.9f);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.034f, 0.012f, 0.034f), new Color(0.15f, 0.35f, 0.7f), 0.4f);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0f, 0), new Vector3(0.068f, 0.03f, 0.068f), new Color(0.95f, 0.95f, 0.95f), 0.2f);
                    break;
                case "tin":
                    Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.075f, 0.05f, 0.075f), new Color(0.72f, 0.72f, 0.74f), 0.7f);
                    Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.077f, 0.032f, 0.077f), new Color(0.75f, 0.2f, 0.12f), 0.2f);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(0.06f, 0.004f, 0.06f), new Color(0.82f, 0.82f, 0.84f), 0.8f);
                    break;
                case "key":
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.07f, 0), new Vector3(0.05f, 0.004f, 0.05f), new Color(0.55f, 0.5f, 0.4f), 0.6f).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(root, PrimitiveType.Cube, new Vector3(0, -0.01f, 0), new Vector3(0.01f, 0.1f, 0.004f), new Color(0.55f, 0.5f, 0.4f), 0.6f);
                    Part(root, PrimitiveType.Cube, new Vector3(0.012f, -0.05f, 0), new Vector3(0.024f, 0.012f, 0.004f), new Color(0.55f, 0.5f, 0.4f), 0.6f);
                    break;
                case "torch":
                    Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.035f, 0.07f, 0.035f), new Color(0.12f, 0.12f, 0.12f), 0.3f);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.08f, 0), new Vector3(0.055f, 0.025f, 0.055f), new Color(0.2f, 0.2f, 0.2f), 0.4f);
                    Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.106f, 0), new Vector3(0.048f, 0.002f, 0.048f), new Color(0.95f, 0.92f, 0.8f), 0.9f);
                    break;
                default:
                    if (def.Id == "stick")
                        Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.015f, 0.14f, 0.015f), new Color(0.38f, 0.27f, 0.17f), 0.1f).transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
                    else if (def.Id == "cloth_rag" || def.Id == "bandage")
                        Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.012f, 0.07f), new Color(0.78f, 0.74f, 0.66f), 0.05f);
                    else if (!string.IsNullOrEmpty(def.BackText))
                        Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.11f, 0.15f, 0.003f), new Color(0.86f, 0.83f, 0.74f), 0.05f);   // a note or photo
                    else
                        Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.07f, 0.07f, 0.07f), new Color(0.6f, 0.58f, 0.52f), 0.1f);
                    break;
            }
            return root;
        }

        private static GameObject Part(GameObject root, PrimitiveType type, Vector3 pos, Vector3 scale, Color colour, float smooth)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            // Unity's cylinder is 2 units tall; halve Y so the numbers above read as the real half-height.
            go.transform.localScale = type == PrimitiveType.Cylinder ? new Vector3(scale.x, scale.y, scale.z) : scale;
            var mat = SurvivalUi.Mat(colour, false);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
