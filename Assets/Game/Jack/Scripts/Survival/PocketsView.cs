using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TheWayBack.Core;
using TheWayBack.Interaction;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack checks his pockets, in the world and not in a menu. Tap Tab: his head dips and a small piece of his trousers, with a
    /// pocket opening, comes up into view with his right forearm going into it. A / D shuffle through what is in the pocket (the hand
    /// rummages) and the current item's name floats beside it. Tab again swaps to the left pocket, Tab once more (or Esc) puts
    /// the hands away. E / Enter / click uses the item (eat, drink, bandage); C makes the first thing he can craft.
    /// <para>
    /// How it is built, and why: no skeleton posing and no full-body model. A tiny "viewmodel" is parented to the camera at fixed
    /// positions (like the watch): a denim panel with a seam, a pocket lip and a dark opening, plus the real first-person arm model
    /// (<c>arm_right_hold</c> / <c>arm_left_hold</c>, already known to render) with a sleeve, placed so the wrist is at the opening and the fingers
    /// dive behind the panel. Every layout number is a constant below. The left pocket is built from mirrored coordinates, never from a negative scale.
    /// </para>
    /// Contents come from <see cref="Backpack"/>, saved with the story state. No UI, no scene or prefab changes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PocketsView : MonoBehaviour
    {
        // ---- layout, camera space unless noted (x right, y up, z forward, camera at the origin) ----
        private const float HeadDip = 28f;        // degrees the head dips (never less than the player's own pitch, never more than MaxPitch)
        private const float MaxPitch = 40f;
        private static readonly Vector3 PanelBase = new Vector3(0.20f, -0.12f, 0.75f);   // where the trouser panel sits (right pocket; left mirrors x)
        private const float PanelTilt = 37f;      // degrees the panel leans to face the camera (0 = flat on the ground)
        private const float SlideDown = 0.45f;    // how far below the view the panel waits, in metres

        // ---- inside the panel's own frame: x right/outward, y up the leg (screen up), z into the cloth (towards the leg) ----
        private static readonly Vector2 PanelSize = new Vector2(0.40f, 0.56f);
        private const float PanelCentreX = -0.03f;                   // outer seam is at +0.17 (right pocket)
        private static readonly Vector3 SlitCentre = new Vector3(0.055f, -0.17f, -0.01f);
        private const float SlitAngle = 45f;                         // opening runs from the waistband up and out to the side seam
        private static readonly Vector3 WristFromSlit = new Vector3(0.0f, -0.01f, -0.025f);
        private static readonly Vector3 FingerDir = new Vector3(-0.30f, 0.15f, 0.94f);   // fingers dive into the cloth
        private static readonly Vector3 BackDir = new Vector3(0.30f, 0.25f, -0.92f);     // back of the hand faces the camera
        private const float SleeveRadius = 0.052f;

        // ---- floating name, camera space, right pocket (left mirrors x) ----
        private static readonly Vector3 LabelSpot = new Vector3(-0.07f, -0.17f, 0.62f);
        private const float TextSize = 0.0016f;

        private class Side
        {
            public int Pocket;           // Backpack.Right or Backpack.Left
            public float Sign;           // +1 right, -1 left
            public Transform Panel;
            public GameObject Arm;
            public Transform Sleeve;
            public float Amount;         // 0 away, 1 hand in pocket
            public int Index;            // item being touched
            public float Shuffle;        // 1 right after a scroll, decays
        }

        private InputAction _toggle;
        private FirstPersonController _fpc;
        private Camera _cam;
        private Transform _pivot, _root;
        private TextMesh _label;
        private readonly Side _right = new Side { Pocket = Backpack.Right, Sign = 1f };
        private readonly Side _left = new Side { Pocket = Backpack.Left, Sign = -1f };
        private Side _current;
        private bool _built;
        private bool _active, _locked, _blockedPause;
        private float _t;                                // 0 looking ahead, 1 head dipped
        private int _openedFrame, _unblockFrame = -1;
        private float _messageUntil;

        public bool IsOpen => _active;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _toggle = new InputAction("Pockets", InputActionType.Button);
            _toggle.AddBinding("<Keyboard>/tab");
            _toggle.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable() { _toggle.Enable(); }

        private void OnDisable()
        {
            _toggle.Disable();
            Finish();
        }

        private void OnDestroy()
        {
            _toggle?.Dispose();
            if (_root != null) Destroy(_root.gameObject);
            ReleasePauseBlock(true);
        }

        private void Update()
        {
            ReleasePauseBlock(false);
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (_toggle.WasPressedThisFrame())
            {
                if (!_active && CanOpen()) Open();
                else if (_active && Time.frameCount != _openedFrame)
                {
                    if (_current == _right) SwitchTo(_left); else Close();
                }
            }
            if (_active)
            {
                bool esc = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
                if (esc || PauseState.IsPaused) Close();
            }
            if (_active)
            {
                if (kb != null)
                {
                    if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Scroll(1);
                    if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Scroll(-1);
                    if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) UseCurrent();
                    if (kb.cKey.wasPressedThisFrame) CraftFirst();
                }
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) UseCurrent();
                if (pad != null)
                {
                    if (pad.dpad.right.wasPressedThisFrame) Scroll(1);
                    if (pad.dpad.left.wasPressedThisFrame) Scroll(-1);
                    if (pad.buttonSouth.wasPressedThisFrame) UseCurrent();
                }
            }
        }

        private void LateUpdate()
        {
            float before = _t;
            _t = Mathf.MoveTowards(_t, _active ? 1f : 0f, Time.unscaledDeltaTime / 0.4f);
            if (_t <= 0f && !_active)
            {
                if (before > 0f) Finish();
                return;
            }
            if (!EnsureBuilt()) return;

            float e = _t * _t * (3f - 2f * _t);
            // Dip the head by turning the camera pivot (the controller leaves it alone while controls are locked).
            float pitch = _fpc != null ? _fpc.Pitch : 0f;
            float goal = Mathf.Min(MaxPitch, Mathf.Max(pitch, HeadDip));
            _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(pitch, goal, e), 0f, 0f);

            PoseSide(_right);
            PoseSide(_left);
            UpdateLabel();
        }

        /// <summary>Only while Jack is playable, nothing else has the controls, and the game is running.</summary>
        private static bool CanOpen()
            => SurvivalStats.Instance != null && !PauseState.IsPaused && !PauseState.OpeningBlocked
               && !ControlLocks.IsLocked && Time.timeScale > 0f;

        // ------------------------------------------------------------------ open / close

        private void Open()
        {
            if (!EnsureBuilt()) return;
            _active = true;
            _openedFrame = Time.frameCount;
            if (!_locked) { ControlLocks.Add(this); _locked = true; }
            // Escape closes this; keep it from also opening the pause menu.
            if (!PauseState.OpeningBlocked) { PauseState.OpeningBlocked = true; _blockedPause = true; }
            _right.Index = _left.Index = 0;
            _current = _right;
            _messageUntil = 0f;
        }

        private void SwitchTo(Side s)
        {
            _current = s;
            s.Index = 0;
            _messageUntil = 0f;
        }

        private void Close()
        {
            _active = false;
            _current = null;
            _unblockFrame = Time.frameCount + 1;   // hold the pause block one more frame so this Escape is not reused
        }

        /// <summary>Called once the head is back up: give control back and hide everything.</summary>
        private void Finish()
        {
            _active = false;
            _t = 0f;
            if (_locked) { ControlLocks.Remove(this); _locked = false; }
            if (_pivot != null) _pivot.localRotation = Quaternion.Euler(_fpc != null ? _fpc.Pitch : 0f, 0f, 0f);
            if (_root != null) _root.gameObject.SetActive(false);
            if (_unblockFrame < 0) _unblockFrame = Time.frameCount + 1;
        }

        private void ReleasePauseBlock(bool force)
        {
            if (!_blockedPause || _active) return;
            if (force || (_unblockFrame >= 0 && Time.frameCount >= _unblockFrame))
            {
                PauseState.OpeningBlocked = false;
                _blockedPause = false;
                _unblockFrame = -1;
            }
        }

        // ------------------------------------------------------------------ items

        private List<ItemDefinition> CurrentItems() => _current == null ? new List<ItemDefinition>() : Backpack.ItemsIn(_current.Pocket);

        private void Scroll(int dir)
        {
            if (_current == null) return;
            var items = CurrentItems();
            if (items.Count == 0) return;
            _current.Index = ((_current.Index + dir) % items.Count + items.Count) % items.Count;
            _current.Shuffle = 1f;
            _messageUntil = 0f;
        }

        private void UseCurrent()
        {
            var stats = SurvivalStats.Instance;
            var items = CurrentItems();
            if (_current == null || stats == null || items.Count == 0) return;
            var def = items[Mathf.Clamp(_current.Index, 0, items.Count - 1)];
            if (!def.IsUsable) { Say("Nothing to do with that here."); return; }
            if (!Backpack.Remove(def.Id)) return;
            stats.Apply(def);
            _current.Shuffle = 1f;
            Say(def.UseMessage);
        }

        private void CraftFirst()
        {
            foreach (var r in RecipeBook.All)
            {
                if (!RecipeBook.IsUnlocked(r) || !RecipeBook.CanCraft(r) || !RecipeBook.Craft(r)) continue;
                var res = ItemCatalog.Get(r.ResultItem);
                Say("You make: " + (res != null ? res.DisplayName : r.Name) + ".");
                if (_current != null) _current.Shuffle = 1f;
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

        // ------------------------------------------------------------------ the viewmodel

        private bool EnsureBuilt()
        {
            if (_built && _cam == Camera.main && _root != null) return true;
            var cam = Camera.main;
            if (cam == null) return false;
            if (_root != null) Destroy(_root.gameObject);
            _built = false;
            _cam = cam;
            _fpc = FindFirstObjectByType<FirstPersonController>();

            // The pitch lives on the camera pivot: the direct child of the player root that holds the camera.
            Transform pivot = cam.transform.parent;
            if (_fpc != null)
            {
                Transform t = cam.transform;
                while (t.parent != null && t.parent != _fpc.transform) t = t.parent;
                if (t.parent == _fpc.transform) pivot = t;
            }
            if (pivot == null) { Debug.LogWarning("PocketsView: could not find the camera pivot under the player."); return false; }
            _pivot = pivot;
            if (_fpc == null) Debug.LogWarning("PocketsView: no FirstPersonController found; head will not dip.");

            _root = new GameObject("Pocket View").transform;
            _root.SetParent(cam.transform, false);

            var jeans = SurvivalUi.Mat(new Color(0.13f, 0.18f, 0.29f), false);
            var jeansDark = SurvivalUi.Mat(new Color(0.08f, 0.11f, 0.18f), false);
            var jeansLight = SurvivalUi.Mat(new Color(0.22f, 0.29f, 0.42f), false);
            var stitch = SurvivalUi.Mat(new Color(0.78f, 0.55f, 0.2f), true);
            var hole = SurvivalUi.Mat(new Color(0.004f, 0.004f, 0.006f), true);
            var sleeve = ArmAssets.ClothMat();

            BuildSide(_right, "arm_right_hold", "r", jeans, jeansDark, jeansLight, stitch, hole, sleeve);
            BuildSide(_left, "arm_left_hold", "l", jeans, jeansDark, jeansLight, stitch, hole, sleeve);

            // A gentle fill so the panel and arm can be seen in the dark without blowing out.
            var lightGo = new GameObject("Fill");
            lightGo.transform.SetParent(_root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0.1f);
            var fill = lightGo.AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 2f; fill.intensity = 0.3f;
            fill.color = new Color(1f, 0.9f, 0.78f); fill.shadows = LightShadows.None;

            var go = new GameObject("Pocket Label");
            go.transform.SetParent(_root, false);
            _label = go.AddComponent<TextMesh>();
            var font = InteractionPromptView.LoadFont();
            _label.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _label.fontSize = 100;
            _label.characterSize = TextSize;
            _label.color = new Color(0.94f, 0.92f, 0.86f, 0.95f);

            _root.gameObject.SetActive(false);
            _built = true;
            return true;
        }

        private void BuildSide(Side s, string armModel, string rigSide, Material jeans, Material dark, Material light, Material stitch, Material hole, Material sleeve)
        {
            float sg = s.Sign;
            s.Panel = new GameObject(sg > 0 ? "Right Pocket Panel" : "Left Pocket Panel").transform;
            s.Panel.SetParent(_root, false);

            // Panel frame: x outward, y up the leg (screen up), z into the cloth. Built flat; tilted when posed.
            Cube(s.Panel, "Denim", new Vector3(PanelCentreX * sg, 0f, 0.0075f), new Vector3(PanelSize.x, PanelSize.y, 0.015f), jeans);
            float top = PanelSize.y * 0.5f, bottom = -top, outer = (PanelCentreX + PanelSize.x * 0.5f) * sg;
            Cube(s.Panel, "Waistband", new Vector3(PanelCentreX * sg, bottom + 0.035f, -0.004f), new Vector3(PanelSize.x, 0.07f, 0.012f), dark);
            Cube(s.Panel, "Belt Loop", new Vector3((PanelCentreX + 0.12f) * sg, bottom + 0.045f, -0.012f), new Vector3(0.022f, 0.10f, 0.012f), dark);
            Cube(s.Panel, "Side Seam", new Vector3(outer - 0.01f * sg, 0f, -0.002f), new Vector3(0.02f, PanelSize.y, 0.006f), light);
            Cube(s.Panel, "Side Stitch", new Vector3(outer - 0.032f * sg, 0f, -0.006f), new Vector3(0.004f, PanelSize.y, 0.002f), stitch);

            // The pocket: a lighter lip along the opening, a dark mouth, stitching on both sides. Opening runs up and out to the side seam.
            float ang = -SlitAngle * sg;
            Vector3 c = new Vector3(SlitCentre.x * sg, SlitCentre.y, SlitCentre.z);
            Vector3 across = Quaternion.Euler(0f, 0f, ang) * Vector3.right;   // perpendicular to the opening
            Strip(s.Panel, "Pocket Lip", c + across * (0.022f * sg) + new Vector3(0f, 0f, 0.004f), ang, new Vector3(0.05f, 0.27f, 0.012f), light);
            Strip(s.Panel, "Pocket Mouth", c, ang, new Vector3(0.026f, 0.25f, 0.02f), hole);
            Strip(s.Panel, "Stitch A", c + across * (0.045f * sg) + new Vector3(0f, 0f, -0.002f), ang, new Vector3(0.004f, 0.27f, 0.002f), stitch);
            Strip(s.Panel, "Stitch B", c - across * (0.025f * sg) + new Vector3(0f, 0f, -0.002f), ang, new Vector3(0.004f, 0.25f, 0.002f), stitch);

            s.Arm = ArmAssets.Spawn(armModel, s.Panel);
            if (s.Arm != null)
            {
                var rig = HandRig.Attach(s.Arm, rigSide);
                rig?.SetPose("relaxed", true);
            }
            s.Sleeve = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            Object.Destroy(s.Sleeve.GetComponent<Collider>());
            s.Sleeve.name = "Sleeve";
            s.Sleeve.SetParent(s.Panel, false);
            var sr = s.Sleeve.GetComponent<Renderer>();
            sr.sharedMaterial = sleeve; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.Panel.gameObject.SetActive(false);
        }

        private void PoseSide(Side s)
        {
            float goal = _active && _current == s ? 1f : 0f;
            s.Amount = Mathf.MoveTowards(s.Amount, goal, Time.unscaledDeltaTime / 0.35f);
            s.Shuffle = Mathf.MoveTowards(s.Shuffle, 0f, Time.unscaledDeltaTime / 0.3f);
            bool show = s.Amount > 0.001f;
            if (s.Panel.gameObject.activeSelf != show) s.Panel.gameObject.SetActive(show);
            _root.gameObject.SetActive(_t > 0.001f || show);
            if (!show) return;
            float a = s.Amount * s.Amount * (3f - 2f * s.Amount);
            float sg = s.Sign;

            // The panel slides up into view from below, leaning to face the camera.
            Vector3 pos = new Vector3(PanelBase.x * sg, PanelBase.y - SlideDown * (1f - a), PanelBase.z);
            // Panel frame in camera space: z (into the cloth) points down and away, y (up the leg) points up and away.
            float r = PanelTilt * Mathf.Deg2Rad;
            Vector3 zDir = new Vector3(0f, -Mathf.Sin(r), Mathf.Cos(r));
            Vector3 yDir = new Vector3(0f, Mathf.Cos(r), Mathf.Sin(r));
            s.Panel.localPosition = pos;
            s.Panel.localRotation = Quaternion.LookRotation(zDir, yDir);

            // Hand: wrist at the opening, fingers into the cloth. Rummages a little after each scroll.
            Vector3 fingers = new Vector3(FingerDir.x * sg, FingerDir.y, FingerDir.z).normalized;
            Vector3 back = new Vector3(BackDir.x * sg, BackDir.y, BackDir.z).normalized;
            Vector3 wrist = new Vector3(SlitCentre.x * sg, SlitCentre.y, SlitCentre.z) + new Vector3(WristFromSlit.x * sg, WristFromSlit.y, WristFromSlit.z);
            float sh = Mathf.Sin(s.Shuffle * 18f) * s.Shuffle;
            wrist += fingers * (0.014f * sh) + new Vector3(0.008f * sg, 0.006f, 0f) * sh;
            if (s.Arm != null) ArmAssets.PlaceArm(s.Arm, wrist, fingers, back);

            // Sleeve: the arm continues past its cut end, up towards the shoulder and out of frame.
            Vector3 from = wrist - fingers * 0.2f;
            Vector3 to = wrist - fingers * 1.0f + new Vector3(0.25f * sg, 0f, 0f);
            Between(s.Sleeve, from, to, SleeveRadius);
        }

        private void UpdateLabel()
        {
            if (_label == null) return;
            bool show = _active && _current != null && _current.Amount > 0.85f && Time.unscaledTime >= _messageUntil;
            _label.gameObject.SetActive(show);
            if (!show) return;

            var items = CurrentItems();
            if (items.Count == 0)
            {
                _label.text = "Empty";
            }
            else
            {
                _current.Index = Mathf.Clamp(_current.Index, 0, items.Count - 1);
                var def = items[_current.Index];
                string text = def.DisplayName + (Backpack.Count(def.Id) > 1 ? "  x" + Backpack.Count(def.Id) : string.Empty);
                if (items.Count > 1) text += "\n< A  D >  " + (_current.Index + 1) + "/" + items.Count;
                if (def.IsUsable) text += "\nE  " + def.UseVerb.ToLowerInvariant();
                _label.text = text;
            }
            // Right pocket: text sits to the left of the panel and reads right-aligned towards it; left pocket mirrors.
            _label.anchor = _current.Sign > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _label.alignment = _current.Sign > 0 ? TextAlignment.Right : TextAlignment.Left;
            _label.transform.localPosition = new Vector3(LabelSpot.x * _current.Sign, LabelSpot.y, LabelSpot.z);
            _label.transform.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ small helpers

        private static void Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(c.GetComponent<Collider>());
            c.name = name;
            c.transform.SetParent(parent, false);
            c.transform.localPosition = pos;
            c.transform.localScale = scale;
            var r = c.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>A cube turned about the panel's z axis (its long side runs along the opening).</summary>
        private static void Strip(Transform parent, string name, Vector3 pos, float zAngle, Vector3 scale, Material mat)
        {
            Cube(parent, name, pos, scale, mat);
            parent.Find(name).localRotation = Quaternion.Euler(0f, 0f, zAngle);
        }

        /// <summary>Stretches a unit cylinder between two points (local space of its parent).</summary>
        private static void Between(Transform cyl, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            cyl.localPosition = (a + b) * 0.5f;
            cyl.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            cyl.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        }
    }
}
