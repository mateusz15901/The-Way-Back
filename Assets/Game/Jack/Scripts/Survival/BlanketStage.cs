using System.Collections.Generic;
using UnityEngine;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// The blanket as a screen: a small hidden stage far from the world with the camo blanket and the forest floor round it, seen from above at an angle by a
    /// perspective camera (so the 3D items show their sides and cast real shadows) that renders into a full-screen texture. <see cref="BlanketView"/> shows that texture as UI and puts the items on the stage. Keeping the stage far away and on its own layer means
    /// nothing of the forest shows through, and the 3D item models are the same ones used everywhere else.
    /// Blanket space: x to the right, z up the screen, in metres, origin in the middle of the blanket.
    /// </summary>
    internal sealed class BlanketStage
    {
        private const int StageLayer = 30;
        public const float Top = BlanketMesh.Thickness + 0.022f;   // resting height of items

        public readonly Camera Camera;
        public RenderTexture Texture { get; private set; }
        public Transform Content => _content;
        private readonly Transform _root;
        private readonly Transform _content;
        private bool _fog;
        private const float Pitch = 64f, Fov = 42f;

        public BlanketStage()
        {
            var go = new GameObject("Blanket Stage");
            go.transform.position = new Vector3(2000f, 2000f, 2000f);
            _root = go.transform;
            BlanketMesh.Create(_root);
            BlanketMesh.CreateGround(_root);
            _content = new GameObject("Content").transform;
            _content.SetParent(_root, false);

            var lg = new GameObject("Stage Key Light");
            lg.transform.SetParent(_root, false);
            lg.transform.localPosition = new Vector3(-0.9f, 2.2f, -0.2f);
            lg.transform.localRotation = Quaternion.LookRotation(new Vector3(0.45f, -1f, 0.12f));
            var l = lg.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 110f; l.innerSpotAngle = 60f; l.range = 9f; l.intensity = 8.5f; l.color = new Color(1f, 0.93f, 0.8f);
            l.shadows = LightShadows.Soft; l.shadowStrength = 0.85f;
            var fg = new GameObject("Stage Fill Light");
            fg.transform.SetParent(_root, false);
            fg.transform.localPosition = new Vector3(0.8f, 1.8f, -1.2f);
            var f = fg.AddComponent<Light>();
            f.type = LightType.Point; f.range = 9f; f.intensity = 1.5f; f.color = new Color(0.85f, 0.9f, 1f); f.shadows = LightShadows.None;

            var cg = new GameObject("Blanket Camera");
            cg.transform.SetParent(_root, false);
            Camera = cg.AddComponent<Camera>();
            Camera.orthographic = false; Camera.fieldOfView = Fov; Camera.nearClipPlane = 0.05f; Camera.farClipPlane = 30f;
            Camera.clearFlags = CameraClearFlags.SolidColor; Camera.backgroundColor = new Color(0.03f, 0.028f, 0.022f);
            Camera.cullingMask = 1 << StageLayer; Camera.allowHDR = false; Camera.allowMSAA = true; Camera.enabled = false;
            PlaceCamera(16f / 9f);

            SetLayer(_root, StageLayer);
        }

        /// <summary>Starts rendering to a screen-sized texture. Fog is turned off while the blanket is up (it is global) and restored by <see cref="Hide"/>.</summary>
        public void Show()
        {
            _fog = RenderSettings.fog; RenderSettings.fog = false;
            Resize();
            Camera.enabled = true;
        }

        public void Hide()
        {
            if (Camera != null) Camera.enabled = false;
            RenderSettings.fog = _fog;
            if (Texture != null) { if (Camera != null) Camera.targetTexture = null; Texture.Release(); Object.Destroy(Texture); Texture = null; }
        }

        /// <summary>Keeps the texture the size of the screen and the blanket filling it.</summary>
        public void Resize()
        {
            int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
            if (Texture == null || Texture.width != w || Texture.height != h)
            {
                if (Texture != null) { Camera.targetTexture = null; Texture.Release(); Object.Destroy(Texture); }
                Texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Blanket Screen" };
                Camera.targetTexture = Texture;
            }
            PlaceCamera(w / (float)h);
        }

        /// <summary>Puts the camera above the near side of the blanket, looking down at it at <see cref="Pitch"/> degrees, as close as it can be with the whole item area in view.</summary>
        private void PlaceCamera(float aspect)
        {
            Camera.aspect = aspect;
            var dir = Quaternion.Euler(Pitch, 0f, 0f) * Vector3.forward;   // looking away and down
            var look = new Vector3(0f, Top, -0.02f);
            float hw = BlanketLayout.Width * 0.5f - BlanketLayout.Margin + 0.02f, hz = BlanketLayout.Depth * 0.5f - BlanketLayout.Margin + 0.02f;
            var corners = new[] { new Vector3(-hw, Top, -hz), new Vector3(hw, Top, -hz), new Vector3(-hw, Top, hz), new Vector3(hw, Top, hz) };
            float d = 1.2f;
            for (; d < 6f; d += 0.03f)
            {
                Camera.transform.localPosition = look - dir * d;
                Camera.transform.localRotation = Quaternion.LookRotation(dir);
                bool ok = true;
                foreach (var c in corners)
                {
                    var v = Camera.WorldToViewportPoint(_root.TransformPoint(c));
                    if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.04f || v.y > 0.96f) { ok = false; break; }
                }
                if (ok) break;
            }
        }

        public void Dispose()
        {
            Hide();
            if (_root != null) Object.Destroy(_root.gameObject);
        }

        /// <summary>A transform on the stage to build things under (layer set for you). Cleared by <see cref="Clear"/>.</summary>
        public Transform NewGroup(string name, Vector2 at, float y = 0f)
        {
            var g = new GameObject(name).transform;
            g.SetParent(_content, false);
            g.localPosition = new Vector3(at.x, y, at.y);
            return g;
        }

        public void Clear() { foreach (Transform t in _content) Object.Destroy(t.gameObject); }

        /// <summary>Call after building under a group so the new objects are on the stage layer.</summary>
        public void Finish() => SetLayer(_content, StageLayer);

        /// <summary>A flat rounded frame (stitched outline on a faint dark square) lying on the blanket, <paramref name="size"/> metres across.</summary>
        public SpriteRenderer Frame(Vector2 at, float size)
        {
            var g = NewGroup("Frame", at, BlanketMesh.Thickness + 0.018f);
            var sr = g.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = FrameSprite(); sr.color = FrameNormal;
            g.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.localScale = new Vector3(size, size, size);
            return sr;
        }

        /// <summary>A darker rounded patch on the cloth behind the crafting slots, so the crafting area reads as its own mat.</summary>
        public void Mat(Vector2 at, float width, float depth)
        {
            var g = NewGroup("Mat", at, BlanketMesh.Thickness + 0.012f);
            var sr = g.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = MatSprite(); sr.color = new Color(0.02f, 0.02f, 0.015f, 0.5f);
            g.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.localScale = new Vector3(width, depth, 1f);
        }

        private static Sprite _mat;
        private static Sprite MatSprite()
        {
            if (_mat != null) return _mat;
            const int n = 64; const float r = 14f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - 1f - r), dy = Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - 1f - r);
                    float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            _mat = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return _mat;
        }

        public static readonly Color FrameNormal = new Color(1f, 1f, 1f, 0.9f), FrameHot = new Color(1f, 0.93f, 0.55f, 1f);

        private static Sprite _frame;
        private static Sprite FrameSprite()
        {
            if (_frame != null) return _frame;
            const int n = 128; const float r = 16f;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // distance to a rounded square of half-size n/2-3
                    float dx = Mathf.Abs(x + 0.5f - n * 0.5f) - (n * 0.5f - 4f - r), dy = Mathf.Abs(y + 0.5f - n * 0.5f) - (n * 0.5f - 4f - r);
                    float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                    float ang = Mathf.Atan2(y - n * 0.5f, x - n * 0.5f);
                    bool dash = Mathf.Repeat(ang * 14f, 1f) < 0.6f || (Mathf.Abs(dx) < 0.5f - r || Mathf.Abs(dy) < 0.5f - r) && ((x / 6 + y / 6) % 2 == 0);
                    float line = Mathf.Clamp01(1.5f - Mathf.Abs(d + 1.5f)) * (dash ? 1f : 0f);
                    float fill = d < 0f ? 0.18f : 0f;
                    float a = Mathf.Max(line, fill);
                    px[y * n + x] = new Color32((byte)(line > fill ? 255 : 10), (byte)(line > fill ? 255 : 8), (byte)(line > fill ? 255 : 6), (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            _frame = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return _frame;
        }

        // ------------------------------------------------------------------ screen <-> blanket

        /// <summary>The blanket-space position under a screen position (where the view ray meets the top of the cloth).</summary>
        public Vector2 ScreenToLocal(Vector2 screen)
        {
            var ray = Camera.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var plane = new Plane(_root.up, _root.TransformPoint(new Vector3(0f, Top, 0f)));
            if (!plane.Raycast(ray, out float t)) return new Vector2(9999f, 9999f);
            var l = _root.InverseTransformPoint(ray.GetPoint(t));
            return new Vector2(l.x, l.z);
        }

        public Vector2 LocalToScreen(Vector2 local)
        {
            var p = Camera.WorldToScreenPoint(_root.TransformPoint(new Vector3(local.x, Top, local.y)));
            return new Vector2(p.x, p.y);
        }

        /// <summary>Approximate pixels per metre at a point on the blanket.</summary>
        public float PixelsPerMetre(Vector2 local) => (LocalToScreen(local + Vector2.right * 0.5f) - LocalToScreen(local - Vector2.right * 0.5f)).magnitude;

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }
    }
}
