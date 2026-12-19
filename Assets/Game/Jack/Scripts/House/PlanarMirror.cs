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

        public enum GlassShape { Rectangle, Arch }
        [Header("Glass shape")]
        [Tooltip("Rectangle fills the whole quad; Arch has straight sides and a rounded top, like the ornate wall mirror.")]
        public GlassShape shape = GlassShape.Rectangle;
        [Tooltip("Arch only: how far up the quad (0 to 1) the straight sides run before the rounded top starts.")]
        [Range(0.3f, 0.95f)] public float archSpring = 0.8f;

        [Header("Reflection of Jack himself")]
        [Tooltip("Jack's full-body model: drawn only for the mirror camera, so the player sees himself in the glass but never from the inside.")]
        public GameObject bodyPrefab;
        [Tooltip("Materials by part: skin, clothes, shoes, hair, eyes.")]
        public Material[] bodyMaterials;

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
            if (shape == GlassShape.Arch)
            {
                var mf = GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = BuildArchMesh(archSpring);
            }
            if (bodyPrefab != null) MirrorBody.Ensure(bodyPrefab, bodyMaterials);
        }

        /// <summary>A flat arch (straight sides, elliptical top) in the unit quad's space: x and y from -0.5 to 0.5, visible from -Z like a Unity Quad, uv = position + 0.5.</summary>
        private static Mesh BuildArchMesh(float spring)
        {
            float ys = -0.5f + Mathf.Clamp01(spring);
            const int arcSteps = 28;
            var ring = new System.Collections.Generic.List<Vector2> { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, ys) };
            float ry = 0.5f - ys;
            for (int i = 1; i < arcSteps; i++)
            {
                float a = Mathf.PI * i / arcSteps;              // 0 (right side) round to PI (left side)
                ring.Add(new Vector2(0.5f * Mathf.Cos(a), ys + ry * Mathf.Sin(a)));
            }
            ring.Add(new Vector2(-0.5f, ys));
            var verts = new Vector3[ring.Count + 1];
            var uvs = new Vector2[verts.Length];
            verts[0] = new Vector3(0f, 0f, 0f); uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < ring.Count; i++) { verts[i + 1] = new Vector3(ring[i].x, ring[i].y, 0f); uvs[i + 1] = ring[i] + new Vector2(0.5f, 0.5f); }
            var tris = new int[ring.Count * 3];
            for (int i = 0; i < ring.Count; i++)
            {
                int a = i + 1, b = (i + 1) % ring.Count + 1;
                tris[i * 3] = 0; tris[i * 3 + 1] = b; tris[i * 3 + 2] = a;    // ring runs counter-clockwise seen from the front; Unity wants clockwise
            }
            var mesh = new Mesh { name = "Mirror Arch" };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            mesh.normals = System.Array.ConvertAll(verts, _ => new Vector3(0f, 0f, -1f));
            return mesh;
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

            // The first-person arms, torch and watch are glued to the player camera; in the glass they would float. Jack's body is shown instead.
            _hidden.Clear();
            main.GetComponentsInChildren(false, _viewmodel);
            foreach (var r in _viewmodel) if (r.enabled && !(r is ParticleSystemRenderer)) { r.enabled = false; _hidden.Add(r); }
            MirrorBody.Pose(main);

            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = _rt };
            if (RenderPipeline.SupportsRenderRequest(_cam, request)) RenderPipeline.SubmitRenderRequest(_cam, request);

            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
        }

        private readonly System.Collections.Generic.List<Renderer> _viewmodel = new System.Collections.Generic.List<Renderer>();
        private readonly System.Collections.Generic.List<Renderer> _hidden = new System.Collections.Generic.List<Renderer>();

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
            _cam.cullingMask = main.cullingMask | MirrorBody.Mask;
            _cam.clearFlags = main.clearFlags;
            _cam.backgroundColor = main.backgroundColor;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.useOcclusionCulling = false;
        }
    }

    /// <summary>
    /// Jack's whole body, standing where the player stands, on a layer that only the mirror cameras draw. Arms hang down by his sides (the model is in an
    /// A-pose). Shared by every mirror in the scene; hidden from the player camera by taking its layer out of the camera's culling mask.
    /// </summary>
    public class MirrorBody : MonoBehaviour
    {
        public const int Layer = 31;
        public const int Mask = 1 << Layer;
        private const float ModelEyeHeight = 1.64f;
        private static MirrorBody _instance;

        private Transform _upperL, _lowerL, _handL, _upperR, _lowerR, _handR;

        public static void Ensure(GameObject prefab, Material[] mats)
        {
            if (_instance != null) return;
            var go = Instantiate(prefab);
            go.name = "Mirror Body";
            go.transform.position = new Vector3(0f, -1000f, 0f);     // parked out of sight until a mirror needs it
            _instance = go.AddComponent<MirrorBody>();
            _instance.Setup(mats);
            if (Camera.main != null) Camera.main.cullingMask &= ~Mask;
        }

        public static void Pose(Camera main)
        {
            if (_instance == null || main == null) return;
            _instance.Place(main);
        }

        private void Setup(Material[] mats)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = Layer;
                switch (t.name.ToLowerInvariant())
                {
                    case "upperarm_l": _upperL = t; break;
                    case "lowerarm_l": _lowerL = t; break;
                    case "hand_l": _handL = t; break;
                    case "upperarm_r": _upperR = t; break;
                    case "lowerarm_r": _lowerR = t; break;
                    case "hand_r": _handR = t; break;
                }
            }
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
                var m = PickMaterial(r.name.ToLowerInvariant(), mats);
                if (m == null) continue;
                int n = r is SkinnedMeshRenderer s2 && s2.sharedMesh != null ? s2.sharedMesh.subMeshCount : 1;
                var arr = new Material[Mathf.Max(1, n)];
                for (int i = 0; i < arr.Length; i++) arr[i] = m;
                r.sharedMaterials = arr;
            }
            foreach (var a in GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        private static Material PickMaterial(string rendererName, Material[] mats)
        {
            if (mats == null || mats.Length < 5) return null;
            if (rendererName.Contains("body")) return mats[0];
            if (rendererName.Contains("casualsuit")) return mats[1];
            if (rendererName.Contains("shoes")) return mats[2];
            if (rendererName.Contains("short") || rendererName.Contains("eyebrow") || rendererName.Contains("eyelash")) return mats[3];
            if (rendererName.Contains("low-poly")) return mats[4];
            return mats[0];
        }

        private void Place(Camera main)
        {
            // Make sure the player camera never draws the body.
            main.cullingMask &= ~Mask;

            Vector3 eye = main.transform.position;
            float feetY = eye.y - 1.6f;
            var hits = Physics.RaycastAll(eye, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Transform playerRoot = main.transform.root;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(playerRoot)) continue;
                if (h.distance < best) { best = h.distance; feetY = h.point.y; }
            }
            float yaw = main.transform.eulerAngles.y;
            float scale = Mathf.Clamp((eye.y - feetY) / ModelEyeHeight, 0.6f, 1.15f);
            transform.localScale = Vector3.one * scale;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.position = new Vector3(eye.x, feetY, eye.z) - transform.forward * 0.07f;

            Hang(_upperL, _lowerL, 0.10f, 0.03f);
            Hang(_lowerL, _handL, 0.02f, 0.28f);
            Hang(_upperR, _lowerR, 0.10f, 0.03f);
            Hang(_lowerR, _handR, 0.02f, 0.28f);
        }

        // Turns a bone so the segment from it to its child points (almost) straight down, a little out to its side and forward.
        private void Hang(Transform bone, Transform child, float out_, float forward)
        {
            if (bone == null || child == null) return;
            Vector3 outward = Vector3.Project(bone.position - transform.position, transform.right).normalized;   // away from the body, on this bone's own side
            Vector3 current = child.position - bone.position;
            Vector3 target = (Vector3.down + outward * out_ + transform.forward * forward).normalized;
            if (current.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(current, target) * bone.rotation;
        }
    }
}
