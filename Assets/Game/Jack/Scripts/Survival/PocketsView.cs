using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TheWayBack.Core;
using TheWayBack.Interaction;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack checks his pockets, in the world and not in a menu. Tap Tab: he looks down at his body and puts his right hand into
    /// his right trouser pocket. A and D shuffle through what is in it (the hand jiggles a little each time) and the current item's
    /// name floats just outside the pocket. Tab again moves to the left pocket, Tab once more (or Esc) puts the hands away.
    /// E / Enter / left click uses the item (eat, drink, bandage); C makes the first thing he can craft.
    /// The body is a simple stand-in built in code (jeans, shirt, sleeves) around the real first-person arm models from
    /// <c>Resources/TheWayOut/Arms</c>; swap it for a full-body model later without touching the logic.
    /// Contents come from <see cref="Backpack"/>, saved with the story state. No UI, no scene or prefab changes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PocketsView : MonoBehaviour
    {
        private const float LookDown = 55f;          // degrees the head tilts to look at the pockets
        private const float ForearmLength = 0.22f;   // sleeve cylinders start this far up the arm from the wrist
        private const float TextSize = 0.0035f;      // TextMesh characterSize (tune in play)

        // Body space: origin at the eye, x right, y up, z forward, yaw follows the player but pitch does not.
        private static readonly Vector3 HangWrist = new Vector3(0.27f, -0.93f, 0.03f);
        private static readonly Vector3 HangFingers = new Vector3(0f, -1f, 0.05f);
        private static readonly Vector3 HangBack = new Vector3(1f, 0f, 0f);
        private static readonly Vector3 PocketWrist = new Vector3(0.185f, -0.77f, 0.045f);
        private static readonly Vector3 PocketFingers = new Vector3(-0.4f, -0.9f, 0.05f);
        private static readonly Vector3 PocketBack = new Vector3(0.7f, 0.2f, 0.7f);
        private static readonly Vector3 Shoulder = new Vector3(0.22f, -0.17f, -0.02f);
        private static readonly Vector3 TextSpot = new Vector3(0.33f, -0.60f, 0.16f);

        private class Side
        {
            public int Pocket;           // Backpack.Right or Backpack.Left
            public float Sign;           // +1 right, -1 left
            public GameObject Arm;
            public HandRig Rig;
            public Transform Upper, Sleeve;
            public float Amount;         // 0 hanging, 1 hand in pocket
            public int Index;            // item being touched
            public float Shuffle;        // 1 right after a scroll, decays
        }

        private InputAction _toggle;
        private FirstPersonController _fpc;
        private Camera _cam;
        private Transform _pivot;
        private Transform _body;
        private TextMesh _label;
        private readonly Side _right = new Side { Pocket = Backpack.Right, Sign = 1f };
        private readonly Side _left = new Side { Pocket = Backpack.Left, Sign = -1f };
        private Side _current;
        private bool _built;
        private bool _active, _locked, _blockedPause;
        private float _t;                                // 0 looking ahead, 1 looking down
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
            if (_body != null) Destroy(_body.gameObject);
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
            _t = Mathf.MoveTowards(_t, _active ? 1f : 0f, Time.unscaledDeltaTime / 0.45f);
            if (_t <= 0f && !_active)
            {
                if (before > 0f) Finish();
                return;
            }
            if (!EnsureBuilt()) return;

            float e = _t * _t * (3f - 2f * _t);
            // Tilt the head by turning the camera pivot (the controller leaves it alone while controls are locked).
            float pitch = _fpc != null ? _fpc.Pitch : 0f;
            _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(pitch, Mathf.Max(pitch, LookDown), e), 0f, 0f);
            _body.gameObject.SetActive(e > 0.02f);
            _body.localPosition = _pivot.localPosition;   // follows crouching

            PoseSide(_right, e);
            PoseSide(_left, e);
            UpdateLabel(e);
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

        /// <summary>Called once the head is back up: give control back and hide the body.</summary>
        private void Finish()
        {
            _active = false;
            _t = 0f;
            if (_locked) { ControlLocks.Remove(this); _locked = false; }
            if (_pivot != null) _pivot.localRotation = Quaternion.Euler(_fpc != null ? _fpc.Pitch : 0f, 0f, 0f);
            if (_body != null) _body.gameObject.SetActive(false);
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

        // ------------------------------------------------------------------ body and arms

        private bool EnsureBuilt()
        {
            if (_built && _cam == Camera.main && _body != null) return true;
            var cam = Camera.main;
            if (cam == null) return false;
            if (_body != null) Destroy(_body.gameObject);
            _cam = cam;
            _fpc = FindFirstObjectByType<FirstPersonController>();
            Transform pivot = cam.transform.parent;
            if (pivot == null) { Debug.LogWarning("PocketsView: the main camera has no pivot parent."); return false; }
            _pivot = pivot;
            if (_fpc == null) Debug.LogWarning("PocketsView: no FirstPersonController found; head will not tilt.");

            // Body root sits at the eye and turns with the player, but not with the head's pitch.
            _body = new GameObject("Jack Body").transform;
            _body.SetParent(pivot.parent != null ? pivot.parent : pivot, false);
            _body.localPosition = pivot.localPosition;
            _body.localRotation = Quaternion.identity;

            var jeans = SurvivalUi.Mat(new Color(0.18f, 0.22f, 0.30f), false);
            var shirt = ArmAssets.ClothMat();
            var dark = SurvivalUi.Mat(new Color(0.03f, 0.03f, 0.035f), false);

            Cyl(_body, "Thigh R", new Vector3(0.12f, -0.68f, 0f), new Vector3(0.12f, -1.2f, 0.01f), 0.09f, jeans);
            Cyl(_body, "Thigh L", new Vector3(-0.12f, -0.68f, 0f), new Vector3(-0.12f, -1.2f, 0.01f), 0.09f, jeans);
            var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Strip(torso, "Torso", _body, new Vector3(0f, -0.40f, -0.02f), new Vector3(0.40f, 0.56f, 0.22f), shirt);
            var belt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Strip(belt, "Hips", _body, new Vector3(0f, -0.72f, 0f), new Vector3(0.34f, 0.12f, 0.20f), jeans);
            foreach (float sgn in new[] { 1f, -1f })
            {
                var slit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Strip(slit, sgn > 0 ? "Pocket R" : "Pocket L", _body, new Vector3(sgn * 0.185f, -0.79f, 0.06f), new Vector3(0.016f, 0.13f, 0.02f), dark);
                slit.transform.localRotation = Quaternion.Euler(0f, sgn * -20f, sgn * 18f);
            }

            // The scene is dark and the body is not lit by it: a faint warm glow so it can be seen (like the watch's).
            var lightGo = new GameObject("Body Glow");
            lightGo.transform.SetParent(_body, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.25f, 0.25f);
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 1.6f; glow.intensity = 0.9f;
            glow.color = new Color(1f, 0.88f, 0.72f); glow.shadows = LightShadows.None;

            BuildArm(_right, "arm_right_hold", "r", shirt);
            BuildArm(_left, "arm_left_hold", "l", shirt);
            _body.gameObject.SetActive(false);
            _built = true;
            return true;
        }

        private void BuildArm(Side s, string model, string side, Material shirt)
        {
            s.Arm = ArmAssets.Spawn(model, _body);
            if (s.Arm != null) { s.Rig = HandRig.Attach(s.Arm, side); s.Rig?.SetPose("relaxed", true); }
            s.Upper = Part(_body, "Upper Arm", PrimitiveType.Cylinder, ArmAssets.SkinMat());
            s.Sleeve = Part(_body, "Sleeve", PrimitiveType.Cylinder, shirt);

            if (s.Pocket == Backpack.Right)
            {
                var go = new GameObject("Pocket Label");
                go.transform.SetParent(_body, false);
                _label = go.AddComponent<TextMesh>();
                var font = TheWayBack.Interaction.InteractionPromptView.LoadFont();
                _label.font = font;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                _label.fontSize = 100;
                _label.characterSize = TextSize;
                _label.anchor = TextAnchor.MiddleLeft;
                _label.alignment = TextAlignment.Left;
                _label.color = new Color(0.94f, 0.92f, 0.86f, 0.95f);
            }
        }

        private void PoseSide(Side s, float e)
        {
            if (s.Arm == null) return;
            float goal = _active && _current == s ? 1f : 0f;
            s.Amount = Mathf.MoveTowards(s.Amount, goal, Time.unscaledDeltaTime / 0.35f);
            s.Shuffle = Mathf.MoveTowards(s.Shuffle, 0f, Time.unscaledDeltaTime / 0.3f);
            float a = s.Amount * s.Amount * (3f - 2f * s.Amount);

            Vector3 fingers = Vector3.Slerp(Mirror(HangFingers, s.Sign).normalized, Mirror(PocketFingers, s.Sign).normalized, a);
            Vector3 back = Vector3.Slerp(Mirror(HangBack, s.Sign).normalized, Mirror(PocketBack, s.Sign).normalized, a);
            Vector3 wrist = Vector3.Lerp(Mirror(HangWrist, s.Sign), Mirror(PocketWrist, s.Sign), a);

            // Shuffling: the hand rummages a little each time the player scrolls.
            float sh = Mathf.Sin(s.Shuffle * 18f) * s.Shuffle;
            wrist += fingers * (0.012f * sh) + Vector3.Cross(fingers, back).normalized * (0.008f * sh);

            ArmAssets.PlaceArm(s.Arm, wrist, fingers, back);

            Vector3 elbow = wrist - fingers * ForearmLength;
            Vector3 shoulder = Mirror(Shoulder, s.Sign);
            Vector3 mid = Vector3.Lerp(elbow, shoulder, 0.42f);
            Between(s.Upper, elbow, mid, 0.043f);
            Between(s.Sleeve, mid, shoulder, 0.056f);
        }

        private void UpdateLabel(float e)
        {
            if (_label == null) return;
            var items = CurrentItems();
            bool show = _active && _current != null && e > 0.9f && Time.unscaledTime >= _messageUntil;
            _label.gameObject.SetActive(show);
            if (!show) return;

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
            var spot = Mirror(TextSpot, _current.Sign);
            _label.anchor = _current.Sign > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            _label.alignment = _current.Sign > 0 ? TextAlignment.Left : TextAlignment.Right;
            _label.transform.localPosition = spot;
            Vector3 toCam = _label.transform.position - _cam.transform.position;
            _label.transform.rotation = Quaternion.LookRotation(toCam, _cam.transform.up);
        }

        // ------------------------------------------------------------------ small helpers

        private static Vector3 Mirror(Vector3 v, float sign) => new Vector3(v.x * sign, v.y, v.z);

        private static Transform Part(Transform parent, string name, PrimitiveType type, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        private static void Strip(GameObject go, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            go.name = name;
            go.transform.SetParent(parent, false);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void Cyl(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat)
            => Between(Part(parent, name, PrimitiveType.Cylinder, mat), a, b, radius);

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
