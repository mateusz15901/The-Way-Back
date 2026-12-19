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
    /// Jack's survival book. Hold N and he takes a worn book out and opens it; let go and he puts it away. While it is open
    /// the page is shown on screen with tabs down the left: how-to-survive pages, then the recipes (known ones in full,
    /// locked ones as a hint). Switch tabs by clicking, mouse wheel, Q/E, A/D or the number keys.
    /// Opening it freezes control (like the backpack) and frees the cursor so tabs can be clicked.
    /// Crafting itself happens in the backpack; the book only teaches.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class RecipeBookView : MonoBehaviour
    {
        private const float PanelW = 1180f, PanelH = 720f, TabW = 250f;
        private static readonly Color Paper = new Color(0.82f, 0.76f, 0.62f, 1f);
        private static readonly Color PaperDark = new Color(0.7f, 0.63f, 0.5f, 1f);
        private static readonly Color InkBrown = new Color(0.17f, 0.12f, 0.08f, 1f);
        private static readonly Color Faded = new Color(0.4f, 0.33f, 0.25f, 1f);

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
        private GameObject _canvasGo, _book3d;
        private CanvasGroup _group;
        private RectTransform _panel, _tabsRoot;
        private Text _pageTitle, _pageBody;
        private readonly List<Image> _tabBg = new List<Image>();
        private readonly List<Text> _tabText = new List<Text>();
        private readonly List<RectTransform> _tabRect = new List<RectTransform>();
        private int _tab;
        private float _t;
        private bool _open;
        private bool _inCinematic;
        private Camera _cam;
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
            if (_book3d != null) Destroy(_book3d);
        }

        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void OnUnlocked(RecipeDefinition r)
            => EventBus<HintRequested>.Raise(new HintRequested("New recipe in the book: " + r.Name + ".", 4f));

        private void Update()
        {
            if (!_open)
            {
                if (_hold.IsPressed() && CanOpen()) Open();
                AnimateBook(false);
                return;
            }

            if (!_hold.IsPressed() || PauseState.IsPaused || _inCinematic) { Close(); AnimateBook(false); return; }
            HandleNavigation();
            AnimateBook(true);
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
                        if (RectTransformUtility.RectangleContainsScreenPoint(_tabRect[i], pos, null)) { ShowTab(i); return; }
                }
            }
            if (step != 0) ShowTab((_tab + step + Guide.Length) % Guide.Length);
        }

        private void ShowTab(int index)
        {
            _tab = Mathf.Clamp(index, 0, Guide.Length - 1);
            for (int i = 0; i < _tabBg.Count; i++)
            {
                _tabBg[i].color = i == _tab ? Paper : PaperDark;
                _tabText[i].color = i == _tab ? InkBrown : Faded;
            }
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

        private void AnimateBook(bool raise)
        {
            _t = Mathf.MoveTowards(_t, raise ? 1f : 0f, Time.unscaledDeltaTime / 0.5f);
            if (_t <= 0f) { if (_book3d != null) _book3d.SetActive(false); return; }
            var cam = Camera.main;
            if (cam == null) return;
            if (_book3d == null || _cam != cam) BuildBook(cam);
            _book3d.SetActive(true);
            float e = _t * _t * (3f - 2f * _t);
            _book3d.transform.localPosition = Vector3.Lerp(new Vector3(0f, -0.7f, 0.3f), new Vector3(0f, -0.2f, 0.45f), e);
            _book3d.transform.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 62f, e), 0f, 0f);
            // The page panel fades in once the book is nearly up.
            _group.alpha = Mathf.Clamp01((_t - 0.55f) / 0.45f);
        }

        private void BuildBook(Camera cam)
        {
            if (_book3d != null) Destroy(_book3d);
            _cam = cam;
            _book3d = new GameObject("Survival Book");
            _book3d.transform.SetParent(cam.transform, false);
            var cover = SurvivalUi.Mat(new Color(0.22f, 0.13f, 0.08f), false);
            var page = SurvivalUi.Mat(new Color(0.78f, 0.72f, 0.58f), false);
            // Open book seen from above: two covers with pages on top, slightly angled up at the spine.
            for (int side = -1; side <= 1; side += 2)
            {
                var half = new GameObject(side < 0 ? "Left" : "Right").transform;
                half.SetParent(_book3d.transform, false);
                half.localPosition = new Vector3(side * 0.001f, 0f, 0f);
                half.localRotation = Quaternion.Euler(0f, 0f, -side * 5f);
                SurvivalUi.Box(half, "Cover", new Vector3(side * 0.11f, -0.006f, 0f), new Vector3(0.22f, 0.008f, 0.3f), cover);
                SurvivalUi.Box(half, "Pages", new Vector3(side * 0.108f, 0.001f, 0f), new Vector3(0.205f, 0.012f, 0.285f), page);
            }
        }

        // ------------------------------------------------------------------ UI

        private void BuildUi()
        {
            var font = InteractionPromptView.LoadFont();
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

            SurvivalUi.Stretch(SurvivalUi.Img(_canvasGo.transform, "Dim", null, new Color(0f, 0f, 0f, 0.55f)).rectTransform);

            _panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            _panel.SetParent(_canvasGo.transform, false);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(PanelW, PanelH);

            SurvivalUi.Stretch(SurvivalUi.Img(_panel, "Leather", null, new Color(0.14f, 0.09f, 0.06f, 1f)).rectTransform);
            var page = SurvivalUi.Img(_panel, "Page", null, Paper);
            SurvivalUi.Place(page.rectTransform, 16, 16, PanelW - 32, PanelH - 32);

            for (int i = 0; i < Guide.Length; i++)
            {
                var tab = SurvivalUi.Img(_panel, "Tab", null, PaperDark);
                SurvivalUi.Place(tab.rectTransform, 16, 40 + i * 78, TabW, 66);
                _tabBg.Add(tab);
                _tabRect.Add(tab.rectTransform);
                _tabText.Add(SurvivalUi.Label(tab.rectTransform, font, (i + 1) + "   " + Guide[i].Title, 24, FontStyle.Bold, Faded, 16, 0, TabW - 20, 66, TextAnchor.MiddleLeft));
            }
            SurvivalUi.Label(_panel, font, "Scroll / Q E  turn page\nRelease N  close", 18, FontStyle.Italic, Faded, 32, PanelH - 110, TabW - 20, 70, TextAnchor.LowerLeft);

            var rule = SurvivalUi.Img(_panel, "Spine", null, new Color(0.3f, 0.22f, 0.14f, 0.55f));
            SurvivalUi.Place(rule.rectTransform, TabW + 30, 40, 3, PanelH - 80);

            float x = TabW + 70;
            _pageTitle = SurvivalUi.Label(_panel, font, "", 40, FontStyle.Bold, InkBrown, x, 44, PanelW - x - 60, 56, TextAnchor.MiddleLeft);
            _pageBody = SurvivalUi.Label(_panel, font, "", 26, FontStyle.Normal, InkBrown, x, 120, PanelW - x - 60, PanelH - 170, TextAnchor.UpperLeft);
            _pageBody.lineSpacing = 1.1f;
            _pageBody.resizeTextForBestFit = true;
            _pageBody.resizeTextMinSize = 16;
            _pageBody.resizeTextMaxSize = 26;
            _pageBody.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
