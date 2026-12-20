using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack's survival book, laid out like The Forest's. Tap N and he lifts an open book in both hands (real 3D hands and
    /// book, see <see cref="ArmAssets"/>) with coloured tabs along the top. The left page is a main index of coloured bands,
    /// the right page is the cover illustration or the chosen section: how-to-survive pages, then recipes (known ones in
    /// full, locked ones as a hint). Pick a section by clicking a band or tab, or turn pages with the mouse wheel, Q/E, A/D or
    /// the number keys (0 = index). Close it with N again, Escape, or a click anywhere outside the book.
    /// The page text is a world-space canvas lying on the book's pages.
    /// Opening it freezes control (like the rucksack view) and frees the cursor so tabs can be clicked.
    /// Crafting itself happens in the rucksack (Tab); the book only teaches.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class RecipeBookView : MonoBehaviour
    {
        private const float PxToMetre = 0.0004f;     // 960 px of canvas = 0.384 m, the width of the two pages
        private const float PanelW = 960f, PanelH = 660f, Half = 470f;
        private static readonly Color PageShade = new Color(0.55f, 0.64f, 0.68f, 1f);
        private static readonly Color InkBrown = new Color(0.1f, 0.15f, 0.17f, 1f);
        private static readonly Color Faded = new Color(0.32f, 0.4f, 0.43f, 1f);
        private static readonly Color[] BandColours =
        {
            new Color(0.78f, 0.27f, 0.25f), new Color(0.38f, 0.58f, 0.27f), new Color(0.87f, 0.58f, 0.2f), new Color(0.2f, 0.5f, 0.6f),
        };

        private struct Page { public string Title; public string Body; public bool IsRecipes; }

        private static readonly Page[] Guide =
        {
            new Page { Title = "Staying alive", Body =
                "Three things kill you out here, in this order: cold, thirst, hunger.\n\n" +
                "Water first. You can go days without food but not without water. Drink early and often.\n\n" +
                "Eat when you can, not when you must. A tin eaten cold now is worth more than a hot meal you never reach.\n\n" +
                "Do not stumble about in the dark. A twisted ankle with nobody coming is how this ends." },
            new Page { Title = "Reading your body", Body =
                "Tap B and look at your watch. It shows three bars: health, food, water.\n\n" +
                "Health comes back slowly while food and water are both above a quarter. Let either run dry and it drains instead.\n\n" +
                "The bars blink when they are nearly gone. Take that seriously." },
            new Page { Title = "Your rucksack", Body =
                "You carry a black rucksack. Tab brings it up in front of you; open it, pick through what is inside with A and D, and press E to eat, drink or use it.\n\n" +
                "Anything you can make from what you carry is listed under Make. The recipes themselves are kept here, in the book.\n\n" +
                "Pick up everything useful. Doors and drawers hide more than they show." },
            new Page { Title = "Recipes", IsRecipes = true },
        };

        private InputAction _toggle;
        private GameObject _book, _armL, _armR, _canvasGo;
        private HandRig _rigL, _rigR;
        private Transform _bookRoot;
        private Camera _cam;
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
        private int _openedFrame, _unblockFrame = -1;
        private bool _blockedPause;

        private void Awake()
        {
            _toggle = new InputAction("Book", InputActionType.Button);
            _toggle.AddBinding("<Keyboard>/n");
            _toggle.AddBinding("<Gamepad>/dpad/down");
        }

        private void OnEnable()
        {
            _toggle.Enable();
            EventBus<CinematicStateChanged>.Subscribe(OnCinematic);
            RecipeBook.Unlocked += OnUnlocked;
        }

        private void OnDisable()
        {
            SetCameraHeld(false);
            _toggle.Disable();
            EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic);
            RecipeBook.Unlocked -= OnUnlocked;
            if (_open) Close();
            ReleasePauseBlock(true);
        }

        private void OnDestroy()
        {
            _toggle?.Dispose();
            if (_book != null) Destroy(_book);
            if (_armL != null) Destroy(_armL);
            if (_armR != null) Destroy(_armR);
        }

        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void OnUnlocked(RecipeDefinition r)
            => EventBus<HintRequested>.Raise(new HintRequested("New recipe in the book: " + r.Name + ".", 4f));

        private void Update()
        {
            ReleasePauseBlock(false);
            var kb = Keyboard.current;
            bool escape = kb != null && kb.escapeKey.wasPressedThisFrame;

            if (!_open)
            {
                if (_toggle.WasPressedThisFrame() && CanOpen()) Open();
            }
            else
            {
                bool close = (_toggle.WasPressedThisFrame() && Time.frameCount != _openedFrame) || escape
                             || PauseState.IsPaused || _inCinematic || OutsideClick();
                if (close) Close(); else HandleNavigation();
            }
            Animate();
        }

        private static bool CanOpen()
            => SurvivalStats.Instance != null && !ControlLocks.IsLocked && !PauseState.IsPaused && Time.timeScale > 0f;

        private void Open()
        {
            if (!EnsureBuilt()) return;
            _open = true;
            _openedFrame = Time.frameCount;
            ControlLocks.Add(this);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!PauseState.OpeningBlocked) { PauseState.OpeningBlocked = true; _blockedPause = true; }
            ShowTab(_tab);
        }

        private void Close()
        {
            _open = false;
            ControlLocks.Remove(this);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _unblockFrame = Time.frameCount + 1;   // keep Escape from also opening the pause menu this frame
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

        // ------------------------------------------------------------------ input

        private bool OutsideClick()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || _cam == null || _panel == null || _t < 0.8f) return false;
            var corners = new Vector3[4];
            _panel.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in corners)
            {
                Vector3 sp = _cam.WorldToScreenPoint(c);
                min = Vector2.Min(min, sp); max = Vector2.Max(max, sp);
            }
            min -= new Vector2(30f, 30f); max += new Vector2(30f, 70f);   // margin, and the tabs above the pages
            Vector2 p = mouse.position.ReadValue();
            return p.x < min.x || p.x > max.x || p.y < min.y || p.y > max.y;
        }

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

                if (mouse.leftButton.wasPressedThisFrame && _cam != null)
                {
                    Vector2 pos = mouse.position.ReadValue();
                    for (int i = 0; i < _tabRect.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(_tabRect[i], pos, _cam)) { ShowTab(i - 1); return; }
                    if (_tab < 0)
                        for (int i = 0; i < _bandRect.Count; i++)
                            if (RectTransformUtility.RectangleContainsScreenPoint(_bandRect[i], pos, _cam)) { ShowTab(i); return; }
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

        // Camera space: the book lies tilted towards the player, spine running up the view, hands under the lower corners.
        private static readonly Vector3 BookShown = new Vector3(0f, -0.04f, 0.40f), BookHidden = new Vector3(0f, -0.55f, 0.24f);
        private static readonly Vector3 BookOut = new Vector3(0f, 0.5f, -0.87f), BookUp = new Vector3(0f, 0.9f, 0.43f);

        // Opening, in order: the right hand drops to the trouser pocket and scratches at it, comes back up with the book, then the left hand
        // comes up and joins it. Everything is driven by _t (0..1, 1.2 s to open, 0.5 s to close, so closing just runs it backwards).
        private static readonly Vector3 RestWristR = new Vector3(0.22f, -0.5f, 0.1f);
        private static readonly Vector3 PocketWristR = new Vector3(0.23f, -0.3f, 0.2f), PocketFingersR = new Vector3(0.05f, -0.75f, 0.65f), PocketBackR = new Vector3(0.8f, 0.2f, 0.3f);
        private static readonly Vector3 LowWristL = new Vector3(-0.22f, -0.5f, 0.2f), LowFingersL = new Vector3(0.2f, 0.6f, 0.8f), LowBackL = new Vector3(0f, 1f, -0.2f);
        private bool _bookPoseR;

        private HeadBob _bob;
        private float _bobIntensity = 1f;
        private bool _held;

        private void SetCameraHeld(bool hold)
        {
            if (hold == _held) return;
            _held = hold;
            FirstPersonArms.CameraFrozen = hold;
            if (_bob == null) _bob = FindFirstObjectByType<HeadBob>();
            if (_bob == null) return;
            if (hold) { _bobIntensity = _bob.intensity; _bob.intensity = 0f; }
            else _bob.intensity = _bobIntensity;
        }

        private static float Smooth01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private void Animate()
        {
            _t = Mathf.MoveTowards(_t, _open ? 1f : 0f, Time.unscaledDeltaTime / (_open ? 1.2f : 0.5f));
            bool visible = _t > 0f && _book != null;
            bool bookUp = visible && _t > 0.25f;
            bool leftIn = visible && _t > 0.5f;
            if (_book != null) _book.SetActive(bookUp);
            if (_armR != null) _armR.SetActive(visible);
            if (_armL != null) _armL.SetActive(leftIn);
            // While the book is open or still moving the camera is held perfectly still: no head bob, no limp dip/roll (look and movement are
            // already blocked by the control lock), so the hands drawn against the camera cannot slide or glitch. Released when it is away.
            SetCameraHeld(visible);
            if (!visible) { _bookPoseR = false; return; }
            FirstPersonArms.Mark();   // these arms are drawn, so Jack's own body arms step out of the picture

            float pocket = Smooth01(_t / 0.18f);                 // right hand goes down to the pocket
            float rise = Smooth01((_t - 0.3f) / 0.35f);          // book comes up in the right hand
            float left = Smooth01((_t - 0.55f) / 0.35f);         // left hand joins
            Vector3 off = Vector3.Lerp(BookHidden - BookShown, Vector3.zero, rise);
            Vector3 centre = BookShown + off;
            if (bookUp) Place(_book, "PageCenter", "PageOut", "PageUp", BookShown + off, BookOut, BookUp);

            // Each hand holds a lower corner from behind: palm on the back cover, fingers flat behind it, thumb round the bottom
            // edge onto the front margin. Positions and finger angles are data: Resources/TheWayOut/Arms/hand_poses.json (grips + poses).
            GripPose(HandPoses.Grip("book_right"), centre, new Vector3(0.235f, -0.105f, -0.06f), new Vector3(-1f, 0.15f, -0.05f), out var rw, out var rf, out var rb);
            GripPose(HandPoses.Grip("book_left"), centre, new Vector3(-0.235f, -0.105f, -0.06f), new Vector3(1f, 0.15f, -0.05f), out var lw, out var lf, out var lb);

            // right hand: rest -> pocket (scratching at it) -> book grip
            Vector3 pw = Vector3.Lerp(RestWristR, PocketWristR, pocket);
            float scratch = (_t > 0.1f && _t < 0.3f) ? Mathf.Sin((_t - 0.1f) * 75f) * 0.016f * Mathf.Sin((_t - 0.1f) / 0.2f * Mathf.PI) : 0f;
            pw += new Vector3(0.004f, scratch, 0f);
            Vector3 w = Vector3.Lerp(pw, rw, rise), f = Vector3.Slerp(PocketFingersR, rf, rise), b = Vector3.Slerp(PocketBackR, rb, rise);
            ArmAssets.PlaceArm(_armR, w, f.normalized, b);
            bool wantBook = rise > 0.5f;
            if (wantBook != _bookPoseR) { _bookPoseR = wantBook; _rigR?.SetPose(wantBook ? "book_right" : "relaxed"); }

            if (leftIn)
                ArmAssets.PlaceArm(_armL, Vector3.Lerp(LowWristL, lw, left), Vector3.Slerp(LowFingersL, lf, left).normalized, Vector3.Slerp(LowBackL, lb, left));
            PlaceCanvas();
        }

        /// <summary>Puts the book so its page centre is at <paramref name="centre"/>, page normal along <paramref name="outDir"/>, spine along <paramref name="upDir"/> (camera space).</summary>
        private void Place(GameObject root, string centre, string outA, string upA, Vector3 position, Vector3 outDir, Vector3 upDir)
        {
            var p = root.transform.parent;
            Transform c = ArmAssets.Anchor(root, centre), o = ArmAssets.Anchor(root, outA), u = ArmAssets.Anchor(root, upA);
            root.transform.localPosition = Vector3.zero; root.transform.localRotation = Quaternion.identity;
            if (c == null || o == null || u == null) { root.transform.localPosition = position; return; }
            Vector3 c0 = p.InverseTransformPoint(c.position);
            Vector3 out0 = p.InverseTransformPoint(o.position) - c0, up0 = p.InverseTransformPoint(u.position) - c0;
            // Align (up, out): LookRotation takes forward then up, so use the spine as forward and the page normal as up.
            Quaternion rot = Quaternion.LookRotation(upDir, outDir) * Quaternion.Inverse(Quaternion.LookRotation(up0, out0));
            root.transform.localRotation = rot;
            root.transform.localPosition = position - rot * c0;
        }

        /// <summary>A hand's grip from hand_poses.json (book space) as a camera-space wrist, finger direction and back-of-hand direction; falls back to the given wrist/forward if the file has none.</summary>
        private static void GripPose(GripDef g, Vector3 centre, Vector3 wrist, Vector3 forward, out Vector3 w, out Vector3 f, out Vector3 b)
        {
            Vector3 w0 = g != null ? HandPoses.V(g.wrist) : wrist, f0 = g != null ? HandPoses.V(g.forward) : forward;
            Vector3 b0 = g != null ? HandPoses.V(g.back) : new Vector3(0f, 0f, -1f);
            Vector3 Rel(Vector3 v) => Vector3.right * v.x + BookUp * v.y + BookOut * v.z;
            w = centre + Rel(w0); f = Rel(f0); b = Rel(b0);
        }

        private void PlaceCanvas()
        {
            if (_canvasGo == null) return;
            Transform c = ArmAssets.Anchor(_book, "PageCenter"), o = ArmAssets.Anchor(_book, "PageOut"), u = ArmAssets.Anchor(_book, "PageUp");
            if (c == null || o == null || u == null) return;
            var t = _canvasGo.transform;
            t.position = c.position;
            t.rotation = Quaternion.LookRotation(-(o.position - c.position), u.position - c.position);
            t.localScale = Vector3.one * PxToMetre;
        }

        private bool EnsureBuilt()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_book != null && _cam == cam) return true;
            if (_book != null) Destroy(_book);
            if (_armL != null) Destroy(_armL);
            if (_armR != null) Destroy(_armR);
            _cam = cam;
            _book = ArmAssets.Spawn("open_book", cam.transform);
            _armL = ArmAssets.Spawn("arm_left_hold", cam.transform);
            _armR = ArmAssets.Spawn("arm_right_hold", cam.transform);
            _rigL = HandRig.Attach(_armL, "l"); _rigL?.SetPose("book_left", true);
            _rigR = HandRig.Attach(_armR, "r"); _rigR?.SetPose("relaxed", true);
            if (_book == null) return false;
            BuildUi(cam);
            ViewModelLayer.Adopt(_canvasGo, cam);   // the pages are drawn over the world too
            return true;
        }

        // ------------------------------------------------------------------ UI (world-space canvas on the pages)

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
                    float pineL = Mathf.Abs(u - 0.12f) * 4f + (1f - v) * 0.1f, pineR = Mathf.Abs(u - 0.9f) * 4f;
                    if (v < 0.55f - pineL * 0.9f + 0.1f && u < 0.28f) c = new Color(0.05f, 0.12f, 0.15f);
                    if (v < 0.6f - pineR * 0.9f + 0.1f && u > 0.72f) c = new Color(0.05f, 0.12f, 0.15f);
                    if (v < 0.1f) c = new Color(0.05f, 0.12f, 0.15f);
                    px[y * w + x] = c;
                }
                for (int y = 14; y < 38; y++)
                    for (int x = w / 2 - 2; x <= w / 2 + 2; x++) px[y * w + x] = new Color32(8, 16, 20, 255);
                _coverTex.SetPixels32(px);
                _coverTex.Apply();
            }
            return Sprite.Create(_coverTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildUi(Camera cam)
        {
            var font = InteractionPromptView.LoadFont();
            var round = UiSprites.RoundedRect();
            _canvasGo = new GameObject("Book Pages Canvas", typeof(RectTransform));
            _canvasGo.transform.SetParent(_book.transform, true);
            var canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;
            var scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            _panel = (RectTransform)_canvasGo.transform;
            _panel.sizeDelta = new Vector2(PanelW, PanelH);
            _panel.pivot = new Vector2(0.5f, 0.5f);

            // Tabs along the top edge: main index (grey) then one per page.
            _tabBg.Clear(); _tabRect.Clear();
            for (int i = 0; i <= Guide.Length; i++)
            {
                var tab = SurvivalUi.Img(_panel, "Tab", round, Color.gray); tab.type = Image.Type.Sliced;
                float x = i == 0 ? 30 : Half + 40 + (i - 1) * 62;
                SurvivalUi.Place(tab.rectTransform, x, -38, 54, 44);
                _tabBg.Add(tab); _tabRect.Add(tab.rectTransform);
                SurvivalUi.Label(tab.rectTransform, font, i == 0 ? "0" : i.ToString(), 22, FontStyle.Bold, InkBrown, 0, 0, 54, 44, TextAnchor.MiddleCenter);
            }

            // Left page: the main index, coloured bands like The Forest's.
            SurvivalUi.Label(_panel, font, "MAIN INDEX", 18, FontStyle.Bold, Faded, 36, 22, 300, 26, TextAnchor.MiddleLeft);
            _bandRect.Clear();
            for (int i = 0; i < Guide.Length; i++)
            {
                var band = SurvivalUi.Img(_panel, "Band", round, BandColours[i % BandColours.Length]); band.type = Image.Type.Sliced;
                SurvivalUi.Place(band.rectTransform, 36, 66 + i * 62, Half - 70, 48);
                _bandRect.Add(band.rectTransform);
                SurvivalUi.Label(band.rectTransform, font, (i + 1) + "   " + Guide[i].Title.ToUpperInvariant(), 21, FontStyle.Bold, Color.white, 16, 0, Half - 100, 48, TextAnchor.MiddleLeft);
            }
            SurvivalUi.Label(_panel, font, "Click a band or tab, or scroll.\nN, Esc or click away: close.", 16, FontStyle.Italic, Faded, 36, PanelH - 90, Half - 70, 60, TextAnchor.LowerLeft);

            // Right page, cover state.
            _coverGroup = new GameObject("Cover", typeof(RectTransform));
            var cg = (RectTransform)_coverGroup.transform;
            cg.SetParent(_panel, false);
            SurvivalUi.Stretch(cg);
            var art = SurvivalUi.Img(cg, "Cover Art", null, Color.white);
            art.sprite = CoverSprite();
            SurvivalUi.Place(art.rectTransform, PanelW / 2f + 30, 24, Half - 60, PanelH - 48);
            SurvivalUi.Label(cg, font, "SURVIVAL", 40, FontStyle.Bold, new Color(0.9f, 0.66f, 0.28f), PanelW / 2f + 30, PanelH - 190, Half - 60, 56, TextAnchor.MiddleCenter);
            SurvivalUi.Label(cg, font, "THIS BOOK HOLDS WHAT YOU NEED TO STAY ALIVE ON YOUR OWN.", 16, FontStyle.Bold, Color.white, PanelW / 2f + 50, PanelH - 130, Half - 100, 60, TextAnchor.UpperCenter);

            // Right page, text state.
            _textGroup = new GameObject("Text", typeof(RectTransform));
            var tg = (RectTransform)_textGroup.transform;
            tg.SetParent(_panel, false);
            SurvivalUi.Stretch(tg);
            float x0 = PanelW / 2f + 34;
            _pageTitle = SurvivalUi.Label(tg, font, "", 30, FontStyle.Bold, InkBrown, x0, 22, Half - 70, 46, TextAnchor.MiddleLeft);
            _pageBody = SurvivalUi.Label(tg, font, "", 22, FontStyle.Normal, InkBrown, x0, 80, Half - 70, PanelH - 110, TextAnchor.UpperLeft);
            _pageBody.lineSpacing = 1.05f;
            _pageBody.resizeTextForBestFit = true;
            _pageBody.resizeTextMinSize = 12;
            _pageBody.resizeTextMaxSize = 22;
            _pageBody.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
