using UnityEngine;
using TheWayBack.Core;
using TheWayBack.Core.Save;
using TheWayBack.Player;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Once Jack has the torch (story flag <c>item.flashlight</c>) it is in his right hand, low at the bottom right of the view: the real first-person
    /// right arm (<c>arm_right_hold</c>) gripping the yellow torch model (<c>Resources/TheWayOut/Torch/FlashlightHeld.fbx</c>, the same Poly Haven torch
    /// that lies in the cellar) from above, fingers closed round it (hand pose <c>grip_torch</c> in hand_poses.json). The torch is placed by its marker
    /// empties so its grip point sits in the palm and its lens points forward. The beam is a spot light at the lens that aims at where the camera looks;
    /// while the hand is lowered (menus, pockets, cutscenes) the shared Flashlight's own camera light takes over again, so F always works.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class HeldTorch : MonoBehaviour
    {
        // camera space (x right, y up, z forward). Wrist at the lower right, fingers pointing left, torch pointing forward out of an overhand grip.
        private static readonly Vector3 Wrist = new Vector3(0.17f, -0.2f, 0.42f);
        private static readonly Vector3 Hidden = new Vector3(0.1f, -0.4f, -0.05f);
        private static readonly Vector3 FingerHint = new Vector3(-0.6f, 0.55f, 0.2f);   // roughly where the fingers point (made perpendicular to the torch)
        private static readonly Vector3 TorchAxis = new Vector3(0.15f, 0.12f, 0.98f);   // lens direction
        private const float PalmAlong = 0.42f;      // palm centre: this fraction of the way from the wrist to the finger marker
        private const float GripAlong = 0.06f;     // the hand holds the torch this far forward of its marked grip point (towards the lens), away from the lanyard at the butt
        private const float GripBelowPalm = 0.03f;  // the torch's axis sits this far under the palm
        private const string Model = "TheWayOut/Torch/FlashlightHeld";
        private const string Texture = "TheWayOut/Torch/flashlight_diffuse";
        private const float AimDistance = 6f;       // the beam converges on the point this far along the camera's view

        private GameObject _arm;
        private Transform _torch;
        private Vector3 _grip0, _front0, _up0;
        private Transform _lensPt;
        private Light _spot;
        private Material _glassOn, _glassOff;
        private Renderer _body;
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
            if (_spot != null) Destroy(_spot.gameObject);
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
                if (_spot != null) _spot.enabled = false;
                if (_flash != null && _flash.Beam != null) _flash.Beam.enabled = _flash.IsOn;   // hand is away: the camera light is the torch again
                return;
            }
            if (!EnsureBuilt()) return;
            _arm.SetActive(true); _torch.gameObject.SetActive(true);

            float e = _t * _t * (3f - 2f * _t);
            Transform ct = _cam.transform;
            Vector3 sway = new Vector3(Mathf.Sin(Time.time * 1.3f), Mathf.Cos(Time.time * 1.9f), 0f) * 0.003f;
            Vector3 wrist = Vector3.Lerp(Hidden, Wrist, e) + sway;
            Vector3 a = TorchAxis.normalized;
            Vector3 f = Vector3.ProjectOnPlane(FingerHint, a).normalized;
            Vector3 back = Vector3.Cross(a, f).normalized;                     // back of the hand
            if (back.y < 0f) back = -back;
            ArmAssets.PlaceArm(_arm, wrist, f, back);

            // Palm centre from the arm's own markers, then the torch's grip point goes just under it.
            Transform wp = ArmAssets.Anchor(_arm, "WristPt"), fp = ArmAssets.Anchor(_arm, "FingerPt");
            Vector3 palm = wrist + f * 0.08f;
            if (wp != null && fp != null)
            {
                Vector3 w = ct.InverseTransformPoint(wp.position), tip = ct.InverseTransformPoint(fp.position);
                palm = w + (tip - w) * PalmAlong;
            }
            Vector3 grip = palm - back * GripBelowPalm;
            Quaternion rot = Quaternion.LookRotation(a, back) * Quaternion.Inverse(Quaternion.LookRotation(_front0, _up0));
            _torch.localRotation = rot;
            _torch.localPosition = grip - rot * (_grip0 + _front0 * GripAlong);

            UpdateBeam(ct, e);
        }

        private void UpdateBeam(Transform ct, float e)
        {
            bool on = _flash != null && _flash.IsOn;
            var cameraLight = _flash != null ? _flash.Beam : null;
            bool useMine = e > 0.6f && _spot != null && _lensPt != null;
            if (_body != null) { var m = _body.sharedMaterials; if (m.Length > 1) { m[1] = on ? _glassOn : _glassOff; _body.sharedMaterials = m; } }
            if (_spot == null) return;
            _spot.enabled = useMine && on;
            if (cameraLight != null && useMine) cameraLight.enabled = false;       // the lens is the light source now
            if (!useMine) { if (cameraLight != null) cameraLight.enabled = on; return; }
            Vector3 lens = _lensPt.position;
            Vector3 aim = ct.position + ct.forward * AimDistance;
            _spot.transform.position = lens;
            _spot.transform.rotation = Quaternion.LookRotation((aim - lens).normalized, ct.up);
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
            if (_spot != null) Destroy(_spot.gameObject);
            _cam = cam;
            _flash = FindFirstObjectByType<Flashlight>();

            _arm = ArmAssets.Spawn("arm_right_hold", cam.transform);
            var prefab = Resources.Load<GameObject>(Model);
            if (_arm == null || prefab == null)
            {
                if (prefab == null) Debug.LogWarning("HeldTorch: missing Resources/" + Model);
                if (_arm != null) Destroy(_arm);
                _arm = null;
                return false;
            }
            _rig = HandRig.Attach(_arm, "r");
            _rig?.SetPose("grip_torch", true);

            var go = Instantiate(prefab, cam.transform, false);
            go.name = "Held Torch";
            _torch = go.transform;
            var bodyMat = SurvivalUi.Mat(Color.white, false);
            var tex = Resources.Load<Texture2D>(Texture);
            if (tex != null) { bodyMat.mainTexture = tex; if (bodyMat.HasProperty("_BaseMap")) bodyMat.SetTexture("_BaseMap", tex); }
            if (bodyMat.HasProperty("_Smoothness")) bodyMat.SetFloat("_Smoothness", 0.35f);
            _glassOff = SurvivalUi.Mat(new Color(0.6f, 0.65f, 0.7f), false);
            _glassOn = SurvivalUi.Mat(new Color(1f, 0.96f, 0.8f), true);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                var m = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < m.Length; i++) m[i] = i == 1 ? _glassOff : bodyMat;
                r.sharedMaterials = m;
                if (_body == null) _body = r;
            }
            Transform g = ArmAssets.Anchor(go, "GripPt"), l = ArmAssets.Anchor(go, "LensPt"), u = ArmAssets.Anchor(go, "UpPt");
            if (g == null || l == null || u == null) { Debug.LogWarning("HeldTorch: torch model is missing its markers."); Destroy(go); Destroy(_arm); _arm = null; return false; }
            _lensPt = l;
            _grip0 = cam.transform.InverseTransformPoint(g.position);
            _front0 = (cam.transform.InverseTransformPoint(l.position) - _grip0).normalized;
            _up0 = (cam.transform.InverseTransformPoint(u.position) - _grip0).normalized;

            // The beam: a spot light at the lens with the same look as the shared Flashlight's own light.
            var sgo = new GameObject("Torch Beam");
            sgo.transform.SetParent(cam.transform, false);
            _spot = sgo.AddComponent<Light>();
            _spot.type = LightType.Spot;
            var src = _flash != null ? _flash.Beam : null;
            _spot.range = src != null ? src.range : 18f;
            _spot.intensity = src != null ? src.intensity : 2.5f;
            _spot.spotAngle = src != null ? src.spotAngle : 55f;
            _spot.innerSpotAngle = src != null ? src.innerSpotAngle : 30f;
            _spot.color = src != null ? src.color : new Color(1f, 0.95f, 0.82f);
            _spot.shadows = src != null ? src.shadows : LightShadows.Soft;
            _spot.cookie = src != null ? src.cookie : null;
            _spot.enabled = false;
            return true;
        }
    }
}
