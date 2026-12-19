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
    /// The body is Jack's real character model (<c>Resources/TheWayOut/Body/JackBody.fbx</c>, a copy of
    /// <c>_Project/Art/Models/Characters/Jack/Jack.fbx</c>): its own mesh, suit and shoes, with the head shrunk away so it never
    /// fills the camera, and its real arm bones driven by two-bone IK so the hands go into the pockets.
    /// Contents come from <see cref="Backpack"/>, saved with the story state. No UI, no scene or prefab changes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PocketsView : MonoBehaviour
    {
        private const float MaxPitch = 70f;          // never tilt further than this (no flipping over)
        private const float PocketBelowCenter = 12f; // the pocket sits this many degrees below the middle of the screen
        private const float TextSize = 0.0022f;      // TextMesh characterSize (tune in play)
        private const float ForearmLength = 0.22f;   // sleeve cylinders start this far up the arm from the wrist

        // Body space: origin at the eye, x right, y up, z forward, yaw follows the player but pitch does not.
        // Targets are relative to each hip joint of the model, so they follow the model's real proportions.
        private static readonly Vector3 PocketMouth = new Vector3(0.07f, -0.03f, 0.07f);   // wrist target, x mirrored per side
        private static readonly Vector3 HangSpot = new Vector3(0.11f, -0.08f, 0.02f);
        private static readonly Vector3 PocketFingers = new Vector3(-0.2f, -0.95f, 0.15f);
        private static readonly Vector3 HangFingers = new Vector3(0f, -1f, 0.05f);
        private static readonly Vector3 ElbowPole = new Vector3(0.5f, -0.2f, -0.85f);       // elbows swing back and out
        private static readonly Vector3 TextOffset = new Vector3(0.20f, 0.13f, 0.02f);      // from the pocket mouth, label sits beside it
        // The model is moved so the RIGHT pocket mouth lands here (body space: x right, y up, z forward, origin at the eye);
        // the left one mirrors it. The head then tilts to put that point just below the middle of the screen.
        private static readonly Vector3 MouthTarget = new Vector3(0.17f, -0.62f, 0.22f);

        private class Side
        {
            public int Pocket;           // Backpack.Right or Backpack.Left
            public float Sign;           // +1 right, -1 left
            public Transform Thigh, Upper, Lower, Hand, Fingers;
            public Quaternion RestUpper, RestLower, RestHand;
            public float L1, L2;
            public float Amount;         // 0 hanging, 1 hand in pocket
            public int Index;            // item being touched
            public float Shuffle;        // 1 right after a scroll, decays
            public Vector3 MouthLocal;   // pocket mouth in body space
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
        private float _lookPitch = 58f;                  // degrees down, worked out from MouthTarget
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
            float goalPitch = Mathf.Min(MaxPitch, Mathf.Max(pitch, _lookPitch));
            _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(pitch, goalPitch, e), 0f, 0f);
            _body.gameObject.SetActive(e > 0.02f);
            _body.position = _pivot.position;   // follows crouching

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
            _built = false;
            _cam = cam;
            _fpc = FindFirstObjectByType<FirstPersonController>();
            // The pitch lives on the camera pivot: the direct child of the player root that holds the camera. Tilting any other
            // transform in between would add to the controller's own pitch and can flip the view over.
            Transform pivot = cam.transform.parent;
            Transform root = _fpc != null ? _fpc.transform : (pivot != null ? pivot.parent : null);
            if (_fpc != null)
            {
                Transform t = cam.transform;
                while (t.parent != null && t.parent != root) t = t.parent;
                if (t.parent == root) pivot = t;
            }
            if (pivot == null || root == null) { Debug.LogWarning("PocketsView: could not find the camera pivot under the player."); return false; }
            _pivot = pivot;
            if (_fpc == null) Debug.LogWarning("PocketsView: no FirstPersonController found; head will not tilt.");
            var prefab = Resources.Load<GameObject>("TheWayOut/Body/JackBody");
            if (prefab == null) { Debug.LogWarning("PocketsView: missing Resources/TheWayOut/Body/JackBody.fbx (Git LFS file not pulled?)."); return false; }

            // Body root sits at the eye and turns with the player, but not with the head's pitch.
            _body = new GameObject("Jack Body").transform;
            _body.SetParent(root, false);
            _body.position = pivot.position;
            _body.localRotation = Quaternion.identity;

            var model = Instantiate(prefab, _body, false);
            model.name = "Model";
            foreach (var an in model.GetComponentsInChildren<Animator>(true)) an.enabled = false;   // bones are posed here only

            var all = model.GetComponentsInChildren<Transform>(true);
            Transform Find(string n) { foreach (var t in all) if (string.Equals(t.name, n, System.StringComparison.OrdinalIgnoreCase)) return t; return null; }
            Transform head = Find("head"), footL = Find("foot_l"), ballL = Find("ball_l");
            if (head == null || !Bind(_right, "r", Find) || !Bind(_left, "l", Find))
            {
                Debug.LogWarning("PocketsView: the Jack model has no head or arm bones with the expected names.");
                Destroy(_body.gameObject);
                return false;
            }

            // Face the model along the body's forward axis (the importer's axis choice is not assumed).
            if (footL != null && ballL != null)
            {
                Vector3 f = _body.InverseTransformDirection(ballL.position - footL.position);
                f.y = 0f;
                if (f.sqrMagnitude > 1e-6f) model.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, Vector3.up));
            }
            // Auto-frame: slide the model so its right pocket mouth sits at MouthTarget, then aim the head at it.
            Vector3 mouth = _body.InverseTransformPoint(_right.Thigh.position) + PocketMouth;
            model.transform.localPosition += MouthTarget - mouth;
            _lookPitch = Mathf.Clamp(Mathf.Atan2(-MouthTarget.y, MouthTarget.z) * Mathf.Rad2Deg - PocketBelowCenter, 25f, MaxPitch);
            // The head would fill the camera: shrink it away.
            head.localScale = Vector3.one * 0.0001f;

            var skin = ArmAssets.SkinMat();
            var suit = BodyMat("suit_diffuse");
            var shoes = BodyMat("shoes_diffuse");
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (n.Contains("body")) r.sharedMaterial = skin;
                else if (n.Contains("casualsuit")) r.sharedMaterial = suit;
                else if (n.Contains("shoes")) r.sharedMaterial = shoes;
                else r.enabled = false;   // hair, eyes, brows, lashes: they belong to the head
            }

            // Hip joints and pocket mouths in body space (after placement).
            foreach (var s in new[] { _right, _left })
            {
                Vector3 hip = _body.InverseTransformPoint(s.Thigh.position);
                s.MouthLocal = hip + Mirror(PocketMouth, s.Sign);
                // The pocket opening: a pale seam round a dark slit, so it reads as a pocket in the trousers (tune with PocketMouth).
                float tilt = 20f * s.Sign;
                Vector3 at = s.MouthLocal + new Vector3(-0.01f * s.Sign, -0.03f, 0.0f);
                MakeStrip("Pocket Seam", at + new Vector3(0f, 0f, -0.003f), tilt, new Vector3(0.03f, 0.15f, 0.012f), new Color(0.42f, 0.45f, 0.52f));
                MakeStrip("Pocket Opening", at, tilt, new Vector3(0.018f, 0.12f, 0.02f), new Color(0.005f, 0.005f, 0.007f));
            }


            // The scene is dark and the body is not lit by it: a very gentle fill from above and behind so it can be seen without blowing out (raise Intensity if it is too dark).
            var lightGo = new GameObject("Body Glow");
            lightGo.transform.SetParent(_body, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.25f, -0.35f);
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 2.2f; glow.intensity = 0.12f;
            glow.color = new Color(1f, 0.88f, 0.72f); glow.shadows = LightShadows.None;

            var go = new GameObject("Pocket Label");
            go.transform.SetParent(_body, false);
            _label = go.AddComponent<TextMesh>();
            var font = TheWayBack.Interaction.InteractionPromptView.LoadFont();
            _label.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _label.fontSize = 100;
            _label.characterSize = TextSize;
            _label.color = new Color(0.94f, 0.92f, 0.86f, 0.95f);

            _body.gameObject.SetActive(false);
            _built = true;
            return true;
        }

        private void MakeStrip(string name, Vector3 pos, float tiltDeg, Vector3 scale, Color colour)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(c.GetComponent<Collider>());
            c.name = name;
            c.transform.SetParent(_body, false);
            c.transform.localPosition = pos;
            c.transform.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);
            c.transform.localScale = scale;
            var r = c.GetComponent<Renderer>();
            r.sharedMaterial = SurvivalUi.Mat(colour, true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static bool Bind(Side s, string side, System.Func<string, Transform> find)
        {
            s.Thigh = find("thigh_" + side);
            s.Upper = find("upperarm_" + side);
            s.Lower = find("lowerarm_" + side);
            s.Hand = find("hand_" + side);
            s.Fingers = find("middle_01_" + side);
            if (s.Thigh == null || s.Upper == null || s.Lower == null || s.Hand == null || s.Fingers == null) return false;
            s.RestUpper = s.Upper.localRotation; s.RestLower = s.Lower.localRotation; s.RestHand = s.Hand.localRotation;
            s.L1 = Vector3.Distance(s.Upper.position, s.Lower.position);
            s.L2 = Vector3.Distance(s.Lower.position, s.Hand.position);
            return true;
        }

        private static Material BodyMat(string texture)
        {
            var m = SurvivalUi.Mat(Color.white, false);
            var t = Resources.Load<Texture2D>("TheWayOut/Body/" + texture);
            if (t != null) { m.mainTexture = t; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            return m;
        }

        /// <summary>Two-bone IK: the real shoulder, elbow and wrist bones reach for a point in body space.</summary>
        private void PoseSide(Side s, float e)
        {
            float goal = _active && _current == s ? 1f : 0f;
            s.Amount = Mathf.MoveTowards(s.Amount, goal, Time.unscaledDeltaTime / 0.35f);
            s.Shuffle = Mathf.MoveTowards(s.Shuffle, 0f, Time.unscaledDeltaTime / 0.3f);
            float a = s.Amount * s.Amount * (3f - 2f * s.Amount);

            Vector3 hip = _body.InverseTransformPoint(s.Thigh.position);
            Vector3 hang = hip + Mirror(HangSpot, s.Sign);
            Vector3 targetLocal = Vector3.Lerp(hang, s.MouthLocal, a);
            Vector3 fingersLocal = Vector3.Slerp(HangFingers.normalized, Mirror(PocketFingers, s.Sign).normalized, a);

            // Shuffling: the hand rummages a little each time the player scrolls.
            float sh = Mathf.Sin(s.Shuffle * 18f) * s.Shuffle;
            targetLocal += fingersLocal * (0.012f * sh) + new Vector3(0.006f * s.Sign, 0f, 0f) * sh;

            s.Upper.localRotation = s.RestUpper; s.Lower.localRotation = s.RestLower; s.Hand.localRotation = s.RestHand;

            Vector3 shoulder = s.Upper.position;
            Vector3 d = _body.TransformPoint(targetLocal) - shoulder;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(s.L1 - s.L2) + 0.01f, s.L1 + s.L2 - 0.005f);
            Vector3 dir = d.normalized;
            float along = (s.L1 * s.L1 - s.L2 * s.L2 + dist * dist) / (2f * dist);
            float h = Mathf.Sqrt(Mathf.Max(0f, s.L1 * s.L1 - along * along));
            Vector3 pole = _body.TransformDirection(Mirror(ElbowPole, s.Sign));
            pole = Vector3.ProjectOnPlane(pole, dir).normalized;
            Vector3 elbow = shoulder + dir * along + pole * h;
            Vector3 wrist = shoulder + dir * dist;

            s.Upper.rotation = Quaternion.FromToRotation(s.Lower.position - shoulder, elbow - shoulder) * s.Upper.rotation;
            s.Lower.rotation = Quaternion.FromToRotation(s.Hand.position - s.Lower.position, wrist - s.Lower.position) * s.Lower.rotation;
            s.Hand.rotation = Quaternion.FromToRotation(s.Fingers.position - s.Hand.position, _body.TransformDirection(fingersLocal)) * s.Hand.rotation;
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
            var spot = _current.MouthLocal + Mirror(TextOffset, _current.Sign);
            _label.anchor = _current.Sign > 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            _label.alignment = _current.Sign > 0 ? TextAlignment.Left : TextAlignment.Right;
            _label.transform.localPosition = spot;
            Vector3 toCam = _label.transform.position - _cam.transform.position;
            _label.transform.rotation = Quaternion.LookRotation(toCam, _cam.transform.up);
        }

        // ------------------------------------------------------------------ small helpers


        private static Vector3 Mirror(Vector3 v, float sign) => new Vector3(v.x * sign, v.y, v.z);
    }
}
