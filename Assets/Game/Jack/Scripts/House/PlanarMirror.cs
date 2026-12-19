using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// A working mirror. Put on a Unity Quad (its visible side is the mirror's face) laid over the glass of a mirror prop. A second camera sits where
    /// the player's eye would be if it were reflected in the mirror plane, looks through the quad as if it were a window, and renders into a small
    /// RenderTexture that the quad shows (flipped left-to-right, which is what makes it a reflection). It only renders while the player is in front of the
    /// mirror, within <see cref="range"/> metres and the mirror is on screen, so the cost is one extra camera pass for the mirror that is being looked at.
    /// Built for URP; uses a camera render request (no manual begin/end of the render pipeline).
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class PlanarMirror : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float range = 7f;
        [SerializeField, Min(64)] private int pixelsAcross = 512;
        [SerializeField] private Color tint = new Color(0.82f, 0.86f, 0.9f, 1f);

        private Camera _cam;
        private RenderTexture _rt;
        private MeshRenderer _renderer;
        private Material _material;

        private void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) { enabled = false; return; }
            _material = new Material(shader) { name = "Mirror (runtime)" };
            _material.SetColor("_BaseColor", tint);
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_cam != null) Destroy(_cam.gameObject);
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            var main = Camera.main;
            if (main == null || _material == null || !_renderer.isVisible) return;

            Vector3 centre = transform.position;
            Vector3 normal = -transform.forward;                  // a Unity Quad shows its face towards -Z
            Vector3 eye = main.transform.position;
            float side = Vector3.Dot(eye - centre, normal);
            if (side <= 0.02f || side > range) return;           // behind the mirror or too far to bother

            EnsureCamera(main);
            Vector3 up = transform.up;
            Vector3 right = Vector3.Cross(up, normal).normalized;
            Vector3 reflected = eye - 2f * side * normal;        // the eye behind the glass

            _cam.transform.SetPositionAndRotation(reflected, Quaternion.LookRotation(normal, up));
            // The mirror's corners as seen by this camera give an off-axis frustum, so the picture lines up with the quad exactly.
            float hw = transform.lossyScale.x * 0.5f, hh = transform.lossyScale.y * 0.5f;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = centre + transform.right * ((i & 1) == 0 ? -hw : hw) + up * ((i & 2) == 0 ? -hh : hh);
                Vector3 d = c - reflected;
                minX = Mathf.Min(minX, Vector3.Dot(d, right)); maxX = Mathf.Max(maxX, Vector3.Dot(d, right));
                minY = Mathf.Min(minY, Vector3.Dot(d, up)); maxY = Mathf.Max(maxY, Vector3.Dot(d, up));
            }
            float near = Mathf.Max(side, 0.05f);                  // the reflected eye is `side` behind the plane, so the plane is `side` away
            _cam.nearClipPlane = near;
            _cam.farClipPlane = Mathf.Max(main.farClipPlane, 30f);
            _cam.projectionMatrix = Matrix4x4.Frustum(minX, maxX, minY, maxY, near, _cam.farClipPlane);
            // (the frustum is given at the near plane, which is exactly the mirror plane, so no rescaling is needed)

            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = _rt };
            if (RenderPipeline.SupportsRenderRequest(_cam, request)) RenderPipeline.SubmitRenderRequest(_cam, request);
        }

        private void EnsureCamera(Camera main)
        {
            if (_rt == null)
            {
                float aspect = Mathf.Max(0.2f, transform.lossyScale.x / Mathf.Max(0.01f, transform.lossyScale.y));
                int w = pixelsAcross, h = Mathf.Max(64, Mathf.RoundToInt(pixelsAcross / aspect));
                _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Mirror RT", wrapMode = TextureWrapMode.Clamp, useMipMap = false };
                _rt.Create();
                _material.mainTexture = _rt;
                if (_material.HasProperty("_BaseMap")) _material.SetTexture("_BaseMap", _rt);
                _material.mainTextureScale = new Vector2(-1f, 1f);      // a reflection is the picture flipped left to right
                _material.mainTextureOffset = new Vector2(1f, 0f);
            }
            if (_cam == null)
            {
                var go = new GameObject("Mirror Camera") { hideFlags = HideFlags.HideAndDontSave };
                _cam = go.AddComponent<Camera>();
                _cam.enabled = false;
                var data = _cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = true;
            }
            _cam.cullingMask = main.cullingMask;
            _cam.clearFlags = main.clearFlags;
            _cam.backgroundColor = main.backgroundColor;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.useOcclusionCulling = false;
        }
    }
}
