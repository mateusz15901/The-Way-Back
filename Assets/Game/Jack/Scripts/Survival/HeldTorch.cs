using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Core.Save;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Once Jack has the torch (story flag <c>item.flashlight</c>) it is in his right hand, low at the bottom right of the view: the real first-person
    /// right arm (<c>arm_right_hold</c>) with the fingers closed round the handle (hand pose <c>grip_torch</c> in hand_poses.json) and a torch
    /// built from primitives (handle, head, lens). The lens glows while the beam is on. The beam itself is still the shared <c>Flashlight</c> (F), so nothing
    /// about saves or the toggle changes. The hand lowers out of view while a cutscene, a menu, the pockets, the book or the watch have the screen.
    /// </summary>
    public class HeldTorch : MonoBehaviour
    {
        // camera space (x right, y up, z forward). Wrist at the lower right, fingers pointing left and up, torch pointing forward out of the fist.
        private static readonly Vector3 Wrist = new Vector3(0.17f, -0.2f, 0.42f);
        private static readonly Vector3 Hidden = new Vector3(0.1f, -0.4f, -0.05f);
        private static readonly Vector3 Fingers = new Vector3(-0.75f, 0.55f, 0.15f);
        private static readonly Vector3 TorchAxis = new Vector3(0.15f, 0.1f, 0.98f);   // handle direction, roughly across the palm
        private const float HandleLength = 0.2f;

        private GameObject _arm;
        private Transform _torch;
        private Renderer _lens;
        private Material _lensOn, _lensOff;
        private Camera _cam;
        private HandRig _rig;
        private Flashlight _flash;
        private bool _inCinematic;
        private float _t;

        private void OnEnable() { EventBus<CinematicStateChanged>.Subscribe(OnCinematic); }
        private void OnDisable() { EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic); }
        private void OnCinematic(CinematicStateChanged evt) => _inCinematic = evt.IsPlaying;

        private void OnDestroy()
        {
            if (_arm != null) Destroy(_arm);
            if (_torch != null) Destroy(_torch.gameObject);
        }

        private static bool Has()
        {
            var story = Services.Get<StoryState>();
            return story != null && story.HasFlag("item.flashlight");
        }

        private void LateUpdate()
        {
            var watch = FindWatch();
            bool show = Has() && !_inCinematic && !PauseState.IsPaused && !ControlLocks.IsLocked && SurvivalStats.Instance != null
                        && (watch == null || !watch.IsRaised);
            _t = Mathf.MoveTowards(_t, show ? 1f : 0f, Time.unscaledDeltaTime / 0.45f);
            if (_t <= 0f)
            {
                if (_arm != null) { _arm.SetActive(false); _torch.gameObject.SetActive(false); }
                return;
            }
            if (!EnsureBuilt()) return;
            _arm.SetActive(true); _torch.gameObject.SetActive(true);

            float e = _t * _t * (3f - 2f * _t);
            Vector3 sway = new Vector3(Mathf.Sin(Time.time * 1.3f), Mathf.Cos(Time.time * 1.9f), 0f) * 0.003f;
            Vector3 wrist = Vector3.Lerp(Hidden, Wrist, e) + sway;
            Vector3 f = Fingers.normalized, a = TorchAxis.normalized;
            Vector3 back = Vector3.Cross(a, f); back = -back;                  // back of the hand: up and to the right, slightly to the player
            if (back.y < 0f) back = -back;
            ArmAssets.PlaceArm(_arm, wrist, f, back);

            // The handle runs through the fist: a little out along the fingers and towards the palm side.
            Vector3 palm = -back.normalized;
            Vector3 handleMid = wrist + f * 0.065f + palm * 0.02f;
            _torch.localPosition = handleMid + a * (HandleLength * 0.3f);
            _torch.localRotation = Quaternion.LookRotation(a, back);

            bool on = _flash != null && _flash.IsOn;
            if (_lens != null) _lens.sharedMaterial = on ? _lensOn : _lensOff;
        }

        private WristWatch _watch;
        private WristWatch FindWatch() { if (_watch == null) _watch = FindFirstObjectByType<WristWatch>(); return _watch; }

        private bool EnsureBuilt()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_arm != null && _cam == cam) return true;
            if (_arm != null) Destroy(_arm);
            if (_torch != null) Destroy(_torch.gameObject);
            _cam = cam;
            _flash = FindFirstObjectByType<Flashlight>();

            _arm = ArmAssets.Spawn("arm_right_hold", cam.transform);
            if (_arm == null) return false;
            _rig = HandRig.Attach(_arm, "r");
            _rig?.SetPose("grip_torch", true);

            _torch = new GameObject("Held Torch").transform;
            _torch.SetParent(cam.transform, false);
            var body = SurvivalUi.Mat(new Color(0.07f, 0.07f, 0.08f), false);
            var ring = SurvivalUi.Mat(new Color(0.16f, 0.16f, 0.17f), false);
            _lensOff = SurvivalUi.Mat(new Color(0.55f, 0.58f, 0.6f), false);
            _lensOn = SurvivalUi.Mat(new Color(1f, 0.95f, 0.75f), true);
            // local frame: z along the torch (forward = out of the fist), origin at the middle of the handle
            Part(PrimitiveType.Cylinder, "Handle", new Vector3(0f, 0f, 0f), new Vector3(0.034f, HandleLength * 0.5f, 0.034f), body, true);
            Part(PrimitiveType.Cylinder, "Head", new Vector3(0f, 0f, HandleLength * 0.5f + 0.02f), new Vector3(0.056f, 0.03f, 0.056f), ring, true);
            var lens = Part(PrimitiveType.Cylinder, "Lens", new Vector3(0f, 0f, HandleLength * 0.5f + 0.052f), new Vector3(0.048f, 0.003f, 0.048f), _lensOff, true);
            _lens = lens.GetComponent<Renderer>();
            Part(PrimitiveType.Cylinder, "End Cap", new Vector3(0f, 0f, -HandleLength * 0.5f - 0.004f), new Vector3(0.036f, 0.005f, 0.036f), ring, true);
            return true;
        }

        /// <summary>A primitive standing along the torch's z axis (cylinders are turned from y to z).</summary>
        private GameObject Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, bool alongZ)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(_torch, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = alongZ ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go;
        }
    }
}
