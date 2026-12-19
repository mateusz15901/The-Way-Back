using UnityEngine;
using UnityEngine.Rendering;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// The quiet cue that something can be used: a few tiny warm specks of dust that drift and glint around whatever the player is looking at
    /// (no outline, no glow plate). One small particle system is moved onto the focused object's bounds; <c>Set(null)</c> fades it out.
    /// Uses the built-in <c>Sprites/Default</c> shader and a generated soft dot, so there is nothing to author and nothing to strip from a build.
    /// </summary>
    public static class InteractOutline
    {
        private const int MaxSpecks = 9;
        private static GameObject _host;
        private static ParticleSystem _ps;
        private static Texture2D _dot;
        private static Material _mat;
        private static GameObject _current;

        public static void Set(GameObject target)
        {
            if (_current == target && (target == null || (_ps != null && _ps.isEmitting))) return;
            _current = target;
            if (target == null) { Clear(); return; }

            var renderers = target.GetComponentsInChildren<Renderer>(false);
            Bounds b = default; bool any = false;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer || !r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) { Clear(); return; }

            Ensure();
            _host.transform.position = b.center;
            var shape = _ps.shape;
            Vector3 size = Vector3.Min(Vector3.Max(b.size, new Vector3(0.08f, 0.08f, 0.08f)), new Vector3(1.4f, 1.4f, 1.4f));
            shape.scale = size;
            var emission = _ps.emission;
            emission.rateOverTime = Mathf.Clamp(3f + size.magnitude * 3f, 3f, MaxSpecks);
            if (!_ps.isPlaying) _ps.Play();
            emission.enabled = true;
        }

        public static void Clear()
        {
            _current = null;
            if (_ps != null) { var e = _ps.emission; e.enabled = false; }   // live specks finish their short life and fade away
        }

        private static void Ensure()
        {
            if (_host != null) return;
            _host = new GameObject("Interact Specks") { hideFlags = HideFlags.DontSave };
            _ps = _host.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);
            main.startColor = new Color(1f, 0.93f, 0.78f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            var shape = _ps.shape; shape.shapeType = ParticleSystemShapeType.Box;
            var vel = _ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f); vel.z = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);
            vel.y = new ParticleSystem.MinMaxCurve(0.01f, 0.04f);
            var col = _ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0.2f, 0.65f), new GradientAlphaKey(0.9f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;                                                       // a slow fade in, a faint dip, one last glint, gone
            var r = _host.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sharedMaterial = Material();
        }

        private static Material Material()
        {
            if (_mat != null) return _mat;
            const int n = 32;
            _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            _dot.SetPixels32(px); _dot.Apply(false, true);
            _mat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            _mat.mainTexture = _dot;
            return _mat;
        }
    }
}
