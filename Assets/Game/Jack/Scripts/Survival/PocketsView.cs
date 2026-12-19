using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TheWayBack.Core;
using TheWayBack.Interaction;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Jack checks his pockets, in the world and not in a menu. Tap Tab: his head dips and his real trousers (cut from the Jack character
    /// model) come up into view as he looks down at his own lap, with his right forearm going into the right front pocket. A / D
    /// shuffle through what is in the pocket (the hand rummages) and the current item's name floats beside it. Tab again swaps to the left
    /// pocket, Tab once more (or Esc) puts the hands away. E / Enter / click uses the item (eat, drink, bandage); C makes the first thing he can craft.
    /// <para>
    /// How it is built, and why: no skeleton posing and no full-body model (that put the camera inside the shirt). A small "viewmodel" is
    /// parented to the camera at fixed positions, like the watch: <c>Resources/TheWayOut/Pockets/JeansLegs.fbx</c> (the jeans part of Jack's suit mesh,
    /// hips to mid-calf, real texture and pocket stitching, plus a few marker empties), a plain tee hem over the open waist, and the real first-person
    /// arm model with a sleeve, placed so the wrist is at the pocket mouth and the fingers dive into the cloth (the thigh hides them). The legs are placed where
    /// Jack's own body is (pelvis below the eyes, standing on the floor found by a raycast, shoes included) and the head dips far enough to look at his lap, so the jeans
    /// come out of the bottom of the view and run away to the floor. Both pockets are on the one static mesh; only the arm changes side, so there is no mirroring.
    /// Every layout number is a constant below.
    /// </para>
    /// Contents come from <see cref="Backpack"/>, saved with the story state. No UI, no scene or prefab changes.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PocketsView : MonoBehaviour
    {
        // ---- layout, camera space (x right, y up, z forward, camera at the origin) ----
        private const float HeadDip = 65f;        // degrees the head dips to look at his lap (never less than the player's own pitch, never more than MaxPitch)
        private const float MaxPitch = 75f;
        private const float PelvisHeight = 0.95f; // pelvis marker height above the soles in the leg model, metres
        private const float EyeFallback = 1.6f;   // eye height above the floor if the floor can not be found
        private const float BodyBack = 0.08f;     // the eyes sit this far in front of the pelvis
        private const float ShoulderDrop = 0.25f; // shoulder this far below the eyes
        private const float ShoulderOut = 0.2f;   // and this far to the side
        private const float SlideDown = 0.45f;    // how far below the view the legs wait, in metres
        private const float NearClip = 0.05f;     // camera near plane while open, so nothing close is clipped
        private const float FillIntensity = 0.9f; // light that keeps the jeans readable in the dark
        private const float SleeveRadius = 0.052f;
        private const string LegModel = "TheWayOut/Pockets/JeansLegs";
        private const string LegTexture = "TheWayOut/Pockets/jeans_diffuse";
        private const string ShoeTexture = "TheWayOut/Pockets/shoes_diffuse";

        // ---- floating name, camera space, right pocket (left mirrors x) ----
        private static readonly Vector3 LabelSpot = new Vector3(0.0f, -0.07f, 0.5f);
        private const float TextSize = 0.0016f;

        private class Side
        {
            public int Pocket;           // Backpack.Right or Backpack.Left
            public float Sign;           // +1 right, -1 left
            public GameObject Arm;
            public Transform Sleeve;
            public Vector3 Mouth0;       // pocket mouth marker, in the leg model's own space
            public int Index;            // item being touched
            public float Shuffle;        // 1 right after a scroll, decays
        }

        private InputAction _toggle;
        private FirstPersonController _fpc;
        private Camera _cam;
        private Transform _pivot, _root;
        private TextMesh _label;
        private Transform _leg, _hem;
        private Vector3 _origin0, _up0, _front0;           // pelvis markers in the leg model's own space
        private Side _shown;                                 // the side whose pocket the legs are currently laid out for
        private float _eyeHeight = EyeFallback;
        private float _la;                                   // 0 legs waiting below the view, 1 in place
        private float _a;                                    // 0 legs and arm waiting below the view, 1 in place
        private float _nearBackup = -1f;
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
            if (_nearBackup < 0f) { _nearBackup = _cam.nearClipPlane; _cam.nearClipPlane = Mathf.Min(_nearBackup, NearClip); }

            PoseLegs();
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
            _current = _shown = _right;
            _a = 0f; _la = 0f;
            MeasureEyeHeight();
            _messageUntil = 0f;
        }

        /// <summary>How high the camera is above the floor, so the legs stand on it.</summary>
        private void MeasureEyeHeight()
        {
            _eyeHeight = EyeFallback;
            if (_cam == null) return;
            if (Physics.Raycast(_cam.transform.position, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                _eyeHeight = Mathf.Clamp(hit.distance, 1.2f, 2.0f);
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
            _a = 0f; _la = 0f;
            if (_pivot != null) _pivot.localRotation = Quaternion.Euler(_fpc != null ? _fpc.Pitch : 0f, 0f, 0f);
            if (_nearBackup >= 0f) { if (_cam != null) _cam.nearClipPlane = _nearBackup; _nearBackup = -1f; }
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
            if (_nearBackup >= 0f && _cam != null) { _cam.nearClipPlane = _nearBackup; _nearBackup = -1f; }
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

            BuildLegs();
            BuildArm(_right, "arm_right_hold", "r");
            BuildArm(_left, "arm_left_hold", "l");

            // A gentle fill so the jeans and arm can be seen in the dark without blowing out.
            var lightGo = new GameObject("Fill");
            lightGo.transform.SetParent(_root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.3f, 0.1f);
            var fill = lightGo.AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 1.6f; fill.intensity = FillIntensity;
            fill.color = new Color(1f, 0.92f, 0.8f); fill.shadows = LightShadows.None;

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

        /// <summary>Jack's real jeans, found by name, with the pocket mouth markers sorted into right and left by where they actually sit.</summary>
        private void BuildLegs()
        {
            var prefab = Resources.Load<GameObject>(LegModel);
            if (prefab == null) { Debug.LogWarning("PocketsView: missing Resources/" + LegModel + " (jeans model). Pockets will show the hand only."); return; }
            var go = Object.Instantiate(prefab, _root, false);
            go.name = "Jeans";
            _leg = go.transform;

            var jeansMat = LegMat(LegTexture);
            var shoeMat = LegMat(ShoeTexture);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = r.name.StartsWith("Shoes") ? shoeMat : jeansMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            Transform o = ArmAssets.Anchor(go, "Origin"), u = ArmAssets.Anchor(go, "UpPt"), f = ArmAssets.Anchor(go, "FrontPt");
            Transform mr = ArmAssets.Anchor(go, "MouthR"), ml = ArmAssets.Anchor(go, "MouthL");
            if (o == null || u == null || f == null || mr == null || ml == null)
            {
                Debug.LogWarning("PocketsView: jeans model is missing its marker empties; hiding it.");
                Destroy(go); _leg = null; return;
            }
            _origin0 = _root.InverseTransformPoint(o.position);
            _up0 = (_root.InverseTransformPoint(u.position) - _origin0).normalized;
            _front0 = (_root.InverseTransformPoint(f.position) - _origin0).normalized;
            // Which marker is the character's right pocket? Unity is left-handed, so right = up x forward. Do not trust the names alone.
            Vector3 right0 = Vector3.Cross(_up0, _front0);
            Vector3 a = _root.InverseTransformPoint(mr.position), b = _root.InverseTransformPoint(ml.position);
            bool rightIsA = Vector3.Dot(a - _origin0, right0) >= Vector3.Dot(b - _origin0, right0);
            _right.Mouth0 = rightIsA ? a : b;
            _left.Mouth0 = rightIsA ? b : a;

            // A plain tee hem over the open waist so the jeans do not end in thin air.
            var hem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(hem.GetComponent<Collider>());
            hem.name = "Tee Hem";
            hem.transform.SetParent(_root, false);
            var hr = hem.GetComponent<Renderer>();
            hr.sharedMaterial = SurvivalUi.Mat(new Color(0.62f, 0.62f, 0.6f), false);
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; hr.receiveShadows = false;
            _hem = hem.transform;
            _leg.gameObject.SetActive(false); _hem.gameObject.SetActive(false);
        }

        private static Material LegMat(string texture)
        {
            var mat = SurvivalUi.Mat(Color.white, false);
            var tex = Resources.Load<Texture2D>(texture);
            if (tex != null) { mat.mainTexture = tex; if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex); }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);     // double sided: the open waist and any flipped faces still look like cloth
            return mat;
        }

        private void BuildArm(Side s, string armModel, string rigSide)
        {
            s.Arm = ArmAssets.Spawn(armModel, _root);
            if (s.Arm != null)
            {
                var rig = HandRig.Attach(s.Arm, rigSide);
                rig?.SetPose("relaxed", true);
                s.Arm.SetActive(false);
            }
            s.Sleeve = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            Object.Destroy(s.Sleeve.GetComponent<Collider>());
            s.Sleeve.name = "Sleeve";
            s.Sleeve.SetParent(_root, false);
            var sr = s.Sleeve.GetComponent<Renderer>();
            sr.sharedMaterial = ArmAssets.ClothMat(); sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.Sleeve.gameObject.SetActive(false);
        }

        /// <summary>
        /// Lays the real legs out where Jack's own body is: the pelvis straight below the eyes (a little behind them), standing on the floor, facing
        /// the way the player faces. The camera is pitched down at his lap, so the legs come out of the bottom of the view and run away to the floor.
        /// The active hand goes into the pocket on its side; the arm comes from the shoulder.
        /// </summary>
        private void PoseLegs()
        {
            if (_shown == null) _shown = _right;
            float dt = Time.unscaledDeltaTime;
            _la = Mathf.MoveTowards(_la, _active ? 1f : 0f, dt / 0.45f);
            float goal = _active && _current == _shown ? 1f : 0f;
            _a = Mathf.MoveTowards(_a, goal, dt / 0.35f);
            if (_a <= 0.001f && _active && _current != null && _current != _shown) _shown = _current;   // swap pockets with the hand out
            Side s = _shown;
            _right.Shuffle = Mathf.MoveTowards(_right.Shuffle, 0f, dt / 0.3f);
            _left.Shuffle = Mathf.MoveTowards(_left.Shuffle, 0f, dt / 0.3f);

            bool legsOn = _la > 0.001f, armOn = _a > 0.001f;
            _root.gameObject.SetActive(_t > 0.001f || legsOn);
            if (_leg != null) { _leg.gameObject.SetActive(legsOn); _hem.gameObject.SetActive(legsOn); }
            foreach (var side in new[] { _right, _left })
            {
                bool on = armOn && side == s;
                if (side.Arm != null && side.Arm.activeSelf != on) side.Arm.SetActive(on);
                if (side.Sleeve.gameObject.activeSelf != on) side.Sleeve.gameObject.SetActive(on);
            }
            if (!legsOn) return;
            float la = _la * _la * (3f - 2f * _la);
            float aa = _a * _a * (3f - 2f * _a);
            float sg = s.Sign;
            Transform ct = _cam.transform;

            // The real body in camera space: world up, and the way the body faces (the player root's heading, level).
            Vector3 upW = ct.InverseTransformDirection(Vector3.up).normalized;
            Vector3 face = _fpc != null ? _fpc.transform.forward : ct.forward;
            face.y = 0f;
            if (face.sqrMagnitude < 0.001f) face = Vector3.ProjectOnPlane(ct.forward, Vector3.up);
            Vector3 frontW = ct.InverseTransformDirection(face.normalized).normalized;
            Vector3 slide = new Vector3(0f, -SlideDown * (1f - la), 0f);
            Vector3 pelvis = ct.InverseTransformPoint(ct.position - Vector3.up * (_eyeHeight - PelvisHeight) - face.normalized * BodyBack) + slide;

            if (_leg != null)
            {
                Quaternion body = Quaternion.LookRotation(frontW, upW);
                Quaternion rot = body * Quaternion.Inverse(Quaternion.LookRotation(_front0, _up0));
                _leg.localRotation = rot;
                _leg.localPosition = pelvis - rot * _origin0;
                _hem.localRotation = body;
                _hem.localPosition = pelvis + upW * 0.26f + frontW * 0.125f;
                _hem.localScale = new Vector3(0.42f, 0.4f, 0.03f);
            }
            Vector3 mouth = _leg != null ? _leg.localPosition + _leg.localRotation * s.Mouth0 : pelvis;
            Vector3 rightW = Vector3.Cross(upW, frontW);   // left-handed: right = up x forward

            // Hand: wrist just in front of the pocket mouth, fingers diving down into it. Rummages a little after each scroll.
            Vector3 shoulder = new Vector3(0f, 0f, 0f) + rightW * (ShoulderOut * sg) - upW * ShoulderDrop + slide;
            Vector3 wrist = mouth + frontW * 0.03f + new Vector3(0f, -SlideDown * (1f - aa) * 0.5f, 0f);
            Vector3 forearm = (wrist - shoulder).normalized;
            Vector3 fingers = (forearm * 0.55f - upW * 0.55f - frontW * 0.3f - rightW * (0.1f * sg)).normalized;
            Vector3 back = (frontW + upW * 0.3f).normalized;
            float sh = Mathf.Sin(s.Shuffle * 18f) * s.Shuffle;
            wrist += fingers * (0.014f * sh) + rightW * (0.008f * sg * sh);
            if (s.Arm != null) ArmAssets.PlaceArm(s.Arm, wrist, fingers, back);

            // Sleeve: the arm continues past its cut end back to the shoulder, just below the view.
            Between(s.Sleeve, wrist - fingers * 0.2f, shoulder - forearm * 0.3f, SleeveRadius);
        }

        private void UpdateLabel()
        {
            if (_label == null) return;
            bool show = _active && _current != null && _current == _shown && _a > 0.85f && Time.unscaledTime >= _messageUntil;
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
            // Right pocket: text sits to the left of the hand and reads right-aligned towards it; left pocket mirrors.
            _label.anchor = _current.Sign > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _label.alignment = _current.Sign > 0 ? TextAlignment.Right : TextAlignment.Left;
            _label.transform.localPosition = new Vector3(LabelSpot.x * _current.Sign, LabelSpot.y, LabelSpot.z);
            _label.transform.localRotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------ small helpers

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
