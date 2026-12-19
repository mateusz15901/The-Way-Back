using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's survival book, laid out like The Forest's: hold N and he holds a two-page book open in both hands (coloured tabs
    /// along the top). The left page is a main index of coloured bands, the right page is the cover (an illustration)
    /// or the chosen section: how-to-survive pages, then the recipes (known ones in full, locked ones as a hint).
    /// Pick a section by clicking a band or a top tab, or turn pages with the mouse wheel, Q/E, A/D or the number keys
    /// (0 = index). Let go of N and he puts it away.
    /// Opening it freezes control (like the backpack) and frees the cursor so tabs can be clicked.
    /// Crafting itself happens in the backpack; the book only teaches.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class RecipeBookView : MonoBehaviour
    {
        private const float PanelW = 1180f, PanelH = 700f;
        private static readonly Color Cover = new Color(0.12f, 0.28f, 0.3f, 1f);
        private static readonly Color PageCol = new Color(0.66f, 0.74f, 0.77f, 1f);
        private static readonly Color PageShade = new Color(0.55f, 0.64f, 0.68f, 1f);
        private static readonly Color InkBrown = new Color(0.1f, 0.15f, 0.17f, 1f);
        private static readonly Color Faded = new Color(0.32f, 0.4f, 0.43f, 1f);
        private static readonly Color Skin = new Color(0.8f, 0.62f, 0.52f, 1f);
        private static readonly Color[] BandColours =
        {
            new Color(0.78f, 0.27f, 0.25f), new Color(0.38f, 0.58f, 0.27f), new Color(0.87f, 0.58f, 0.2f), new Color(0.2f, 0.5f, 0.6f),
        };

        private struct Page { public string Title; public string Body; public bool IsRecipes; }

        private static readonly Page[] Guide =
        {
            new Page { Title = "Staying alive", Body =
                "Three things kill you out here, in this order: cold, thirst, hunger.\n\n" +
                "Water first. You can go days without food but not without water. Drink early and often; do not wait until your mouth is dry.\n\n" +
                "Eat when you can, not when you must. A tin eaten cold now is worth more than a hot meal you never reach.\n\n" +
                "Rest your eyes in the dark. Do not stumble. A twisted ankle with nobody coming is how this ends." },
            new Page { Title = "Reading your body", Body =
                "Hold B and look at your watch. It shows three bars: health, food, water.\n\n" +
                "Health comes back slowly while food and water are both above a quarter. Let either run dry and it drains instead.\n\n" +
                "The bars blink when they are nearly gone. Take that seriously." },
            new Page { Title = "Your backpack", Body =
                "Tab opens the backpack. Click an item to read about it. Double-click or press E to eat, drink or use it.\n\n" +
                "Anything that can be made from what you carry is listed under Crafting in the backpack. The recipes themselves are kept here, in the book.\n\n" +
                "Pick up everything useful. Doors and drawers hide more than they show." },
            new Page { Title = "Recipes", IsRecipes = true },
        };

        private InputAction _hold;
        private GameObject _canvasGo;
        private CanvasGroup _group;
        private RectTransform _panel;
        private Text _pageTitle, _pageBody;
        private GameObject _coverGroup, _textGroup;
        private readonly List<Image> _tabBg = new List<Image>();
        private readonly List<RectTransform> _tabRect = new List<RectTransform>();   // index 0 = main index, then one per page
        private readonly List<RectTransform> _bandRect = new List<RectTransform>();  // one per page
        private int _tab = -1;                                                       // -1 = index and cover
        private float _t;
        private bool _open;
        private bool _inCinematic;
        private CursorLockMode _lockBefore;
        private bool _cursorVisibleBefore;

        private void Awake()
        {
            _hold = new InputAction("Book", InputActionType.Button);
            _hold.AddBinding("<Keyboard>/n");
            _hold.AddBinding("<Gamepad>/dpad/down");
            BuildUi();
            _canvasGo.SetActive(false);
        }

        private void OnEnable()
        {
            _hold.Enable();
            EventBus<CinematicStateChanged>.Subscribe(OnCinematic);
            RecipeBook.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            _hold.Disable();
            EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic);
            RecipeBook.Unlocked -= OnUnlocked;
            if (_open) Close();
        }

        private void OnDestroy()
        {
            _hold?.Dispose();
            if (_canvasGo != null) Destroy(_canvasGo);
        }

        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void OnUnlocked(RecipeDefinition r)
            => EventBus<HintRequested>.Raise(new HintRequested("New recipe in the book: " + r.Name + ".", 4f));

        private void Update()
        {
            if (!_open)
            {
                if (_hold.IsPressed() && CanOpen()) Open();
                Animate(false);
                return;
            }

            if (!_hold.IsPressed() || PauseState.IsPaused || _inCinematic) { Close(); Animate(false); return; }
            HandleNavigation();
            Animate(true);
        }

        private static bool CanOpen()
            => SurvivalStats.Instance != null && !ControlLocks.IsLocked && !PauseState.IsPaused && Time.timeScale > 0f;

        private void Open()
        {
            _open = true;
            ControlLocks.Add(this);
            _lockBefore = Cursor.lockState;
            _cursorVisibleBefore = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _canvasGo.SetActive(true);
            ShowTab(_tab);
            Animate(true);
        }

        private void Close()
        {
            _open = false;
            ControlLocks.Remove(this);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _canvasGo.SetActive(false);
        }

        // ------------------------------------------------------------------ navigation

        private void HandleNavigation()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            int step = 0;
            if (kb != null)
            {
                if (kb.qKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) step = -1;
                if (kb.eKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) step = 1;
                if (kb.digit0Key.wasPressedThisFrame) { ShowTab(-1); return; }
                for (int i = 0; i < Guide.Length; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { ShowTab(i); return; }
            }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.1f) step = -1; else if (wheel < -0.1f) step = 1;

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 pos = mouse.position.ReadValue();
                    for (int i = 0; i < _tabRect.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(_tabRect[i], pos, null)) { ShowTab(i - 1); return; }
                    if (_tab < 0)
                        for (int i = 0; i < _bandRect.Count; i++)
                            if (RectTransformUtility.RectangleContainsScreenPoint(_bandRect[i], pos, null)) { ShowTab(i); return; }
                }
            }
            if (step != 0) ShowTab(Mathf.Clamp(_tab + step, -1, Guide.Length - 1));
        }

        private void ShowTab(int index)
        {
            _tab = Mathf.Clamp(index, -1, Guide.Length - 1);
            for (int i = 0; i < _tabBg.Count; i++)
            {
                var c = i == 0 ? new Color(0.5f, 0.55f, 0.57f) : BandColours[(i - 1) % BandColours.Length];
                _tabBg[i].color = i - 1 == _tab ? c : c * 0.7f + new Color(0f, 0f, 0f, 0.3f);
                _tabRect[i].localScale = i - 1 == _tab ? new Vector3(1.1f, 1.15f, 1f) : Vector3.one;
            }
            _coverGroup.SetActive(_tab < 0);
            _textGroup.SetActive(_tab >= 0);
            if (_tab < 0) return;
            var page = Guide[_tab];
            _pageTitle.text = page.Title.ToUpperInvariant();
            _pageBody.text = page.IsRecipes ? RecipesText() : page.Body;
        }

        private static string RecipesText()
        {
            var sb = new StringBuilder();
            foreach (var r in RecipeBook.All)
            {
                if (RecipeBook.IsUnlocked(r))
                {
                    sb.Append(r.Name.ToUpperInvariant()).Append('\n');
                    var parts = new List<string>();
                    foreach (var ing in r.Ingredients)
                    {
                        var def = ItemCatalog.Get(ing.Item);
                        parts.Add((def != null ? def.DisplayName : ing.Item) + (ing.Count > 1 ? " x" + ing.Count : ""));
                    }
                    var res = ItemCatalog.Get(r.ResultItem);
                    sb.Append(string.Join(" + ", parts)).Append("  >  ").Append(res != null ? res.DisplayName : r.ResultItem).Append('\n');
                    sb.Append(r.Description).Append("\n\n");
                }
                else
                {
                    sb.Append("???\n").Append(string.IsNullOrEmpty(r.Hint) ? "Not yet discovered." : r.Hint).Append("\n\n");
                }
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the book in Jack's hands

        private void Animate(bool raise)
        {
            _t = Mathf.MoveTowards(_t, raise ? 1f : 0f, Time.unscaledDeltaTime / 0.4f);
            float e = _t * _t * (3f - 2f * _t);
            _panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(-PanelH - 80f, -30f, e));
            _group.alpha = Mathf.Clamp01(_t * 2f);
            if (!raise && _t <= 0f && _canvasGo.activeSelf) _canvasGo.SetActive(false);
        }

        // ------------------------------------------------------------------ UI

        private static Texture2D _coverTex;

        /// <summary>The cover illustration, drawn once: warm sky, layered mountains, pines, a tiny figure.</summary>
        private static Sprite CoverSprite()
        {
            const int w = 160, h = 240;
            if (_coverTex == null)
            {
                _coverTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)h, u = x / (float)w;
                    Color c = Color.Lerp(new Color(0.12f, 0.2f, 0.24f), new Color(0.95f, 0.82f, 0.62f), Mathf.Pow(v, 1.3f));
                    float ridge1 = 0.62f + 0.17f * Mathf.Sin(u * 7f + 1f) + 0.08f * Mathf.Sin(u * 17f);
                    float ridge2 = 0.42f + 0.1f * Mathf.Sin(u * 5f + 3f) + 0.05f * Mathf.Sin(u * 23f);
                    if (v < ridge1) c = new Color(0.22f, 0.35f, 0.4f);
                    if (v < ridge2) c = new Color(0.1f, 0.2f, 0.24f);
                    // pines: triangles along the bottom corners
                    float pineL = Mathf.Abs(u - 0.12f) * 4f + (1f - v) * 0.1f, pineR = Mathf.Abs(u - 0.9f) * 4f;
                    if (v < 0.55f - pineL * 0.9f + 0.1f && u < 0.28f) c = new Color(0.05f, 0.12f, 0.15f);
                    if (v < 0.6f - pineR * 0.9f + 0.1f && u > 0.72f) c = new Color(0.05f, 0.12f, 0.15f);
                    if (v < 0.1f) c = new Color(0.05f, 0.12f, 0.15f);
                    px[y * w + x] = c;
                }
                // a small standing figure at the bottom centre
                for (int y = 14; y < 38; y++)
                    for (int x = w / 2 - 2; x <= w / 2 + 2; x++) px[y * w + x] = new Color32(8, 16, 20, 255);
                _coverTex.SetPixels32(px);
                _coverTex.Apply();
            }
            return Sprite.Create(_coverTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildUi()
        {
            var font = InteractionPromptView.LoadFont();
            var round = UiSprites.RoundedRect();
            _canvasGo = new GameObject("Recipe Book Canvas", typeof(RectTransform));
            _canvasGo.transform.SetParent(transform, false);
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 190;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = _canvasGo.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;

            // Light dim only: the world stays visible behind the book, as in the reference.
            SurvivalUi.Stretch(SurvivalUi.Img(_canvasGo.transform, "Dim", null, new Color(0f, 0f, 0f, 0.25f)).rectTransform);

            _panel = new GameObject("Book", typeof(RectTransform)).GetComponent<RectTransform>();
            _panel.SetParent(_canvasGo.transform, false);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0f);
            _panel.sizeDelta = new Vector2(PanelW, PanelH);

            // Hands holding the book from below (placeholder shapes in skin tone; swap for rendered hands later).
            var handL = SurvivalUi.Img(_panel, "Left Hand", round, Skin); handL.type = Image.Type.Sliced;
            SurvivalUi.Place(handL.rectTransform, -60, PanelH - 190, 230, 300);
            handL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            var handR = SurvivalUi.Img(_panel, "Right Hand", round, Skin); handR.type = Image.Type.Sliced;
            SurvivalUi.Place(handR.rectTransform, PanelW - 170, PanelH - 190, 230, 300);
            handR.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 18f);

            // Cover boards and pages. Origin: panel top-left, y down. Book body sits below a 60px strip for the tabs.
            const float top = 66f, bodyH = PanelH - top - 40f, half = PanelW / 2f - 20f;
            var boards = SurvivalUi.Img(_panel, "Boards", round, Cover); boards.type = Image.Type.Sliced;
            SurvivalUi.Place(boards.rectTransform, 20, top - 8, PanelW - 40, bodyH + 16);
            var left = SurvivalUi.Img(_panel, "Left Page", round, PageCol); left.type = Image.Type.Sliced;
            SurvivalUi.Place(left.rectTransform, 34, top, half - 14, bodyH);
            var right = SurvivalUi.Img(_panel, "Right Page", round, PageCol); right.type = Image.Type.Sliced;
            SurvivalUi.Place(right.rectTransform, PanelW / 2f + 6, top, half - 14, bodyH);
            var spine = SurvivalUi.Img(_panel, "Spine", null, new Color(0.1f, 0.2f, 0.22f, 0.8f));
            SurvivalUi.Place(spine.rectTransform, PanelW / 2f - 4, top, 8, bodyH);

            // Tabs along the top: main index (grey) then one per page.
            _tabBg.Clear(); _tabRect.Clear();
            for (int i = 0; i <= Guide.Length; i++)
            {
                var tab = SurvivalUi.Img(_panel, "Tab", round, Color.gray); tab.type = Image.Type.Sliced;
                bool onRight = i > 0;
                float x = onRight ? PanelW / 2f + 30 + (i - 1) * 66 : 56;
                SurvivalUi.Place(tab.rectTransform, x, top - 42, 58, 44);
                _tabBg.Add(tab); _tabRect.Add(tab.rectTransform);
                SurvivalUi.Label(tab.rectTransform, font, i == 0 ? "0" : i.ToString(), 22, FontStyle.Bold, InkBrown, 0, 0, 58, 44, TextAnchor.MiddleCenter);
            }

            // Left page: the main index, coloured bands like The Forest's.
            var idx = SurvivalUi.Label(_panel, font, "MAIN INDEX", 18, FontStyle.Bold, Faded, 56, top + 18, 300, 26, TextAnchor.MiddleLeft);
            idx.horizontalOverflow = HorizontalWrapMode.Overflow;
            _bandRect.Clear();
            for (int i = 0; i < Guide.Length; i++)
            {
                var band = SurvivalUi.Img(_panel, "Band", round, BandColours[i % BandColours.Length]); band.type = Image.Type.Sliced;
                SurvivalUi.Place(band.rectTransform, 56, top + 62 + i * 62, half - 58, 48);
                _bandRect.Add(band.rectTransform);
                SurvivalUi.Label(band.rectTransform, font, (i + 1) + "   " + Guide[i].Title.ToUpperInvariant(), 22, FontStyle.Bold, Color.white, 18, 0, half - 80, 48, TextAnchor.MiddleLeft);
            }
            SurvivalUi.Label(_panel, font, "Click a band, a tab, or scroll.   Release N to put it away.", 17, FontStyle.Italic, Faded, 56, top + bodyH - 56, half - 58, 40, TextAnchor.LowerLeft);

            // Right page, cover state.
            _coverGroup = new GameObject("Cover", typeof(RectTransform));
            var cg = (RectTransform)_coverGroup.transform;
            cg.SetParent(_panel, false);
            SurvivalUi.Stretch(cg);
            var art = SurvivalUi.Img(cg, "Cover Art", null, Color.white);
            art.sprite = CoverSprite();
            SurvivalUi.Place(art.rectTransform, PanelW / 2f + 36, top + 26, half - 74, bodyH - 52);
            SurvivalUi.Label(cg, font, "SURVIVAL", 46, FontStyle.Bold, new Color(0.9f, 0.66f, 0.28f), PanelW / 2f + 36, top + bodyH - 190, half - 74, 60, TextAnchor.MiddleCenter);
            SurvivalUi.Label(cg, font, "THIS BOOK HOLDS WHAT YOU NEED TO STAY ALIVE ON YOUR OWN.", 18, FontStyle.Bold, Color.white, PanelW / 2f + 56, top + bodyH - 128, half - 114, 60, TextAnchor.UpperCenter);

            // Right page, text state.
            _textGroup = new GameObject("Text", typeof(RectTransform));
            var tg = (RectTransform)_textGroup.transform;
            tg.SetParent(_panel, false);
            SurvivalUi.Stretch(tg);
            float x0 = PanelW / 2f + 36;
            _pageTitle = SurvivalUi.Label(tg, font, "", 34, FontStyle.Bold, InkBrown, x0, top + 20, half - 74, 50, TextAnchor.MiddleLeft);
            _pageBody = SurvivalUi.Label(tg, font, "", 24, FontStyle.Normal, InkBrown, x0, top + 84, half - 74, bodyH - 110, TextAnchor.UpperLeft);
            _pageBody.lineSpacing = 1.08f;
            _pageBody.resizeTextForBestFit = true;
            _pageBody.resizeTextMinSize = 14;
            _pageBody.resizeTextMaxSize = 24;
            _pageBody.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
