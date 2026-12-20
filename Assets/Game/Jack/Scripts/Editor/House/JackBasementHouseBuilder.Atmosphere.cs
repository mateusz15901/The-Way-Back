using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TheWayOut.Jack.House;
using static TheWayBack.EditorTools.GreyboxKit;
using static TheWayOut.Jack.EditorTools.HouseKit;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Cheap atmosphere for the night forest (no volumetric-fog package, so it runs on weak GPUs): drifting sheets of ground
    /// mist (a few dozen soft particles at knee height), faint light cones in the mist in front of the car's headlights, and the
    /// <see cref="ForestQuality"/> switch that turns the expensive parts down on low quality levels.
    /// </summary>
    public static partial class JackBasementHouseBuilder
    {
        private static void BuildAtmosphere(Transform parent)
        {
            BuildSky();
            Group(parent, "Sky Camera", Vector3.zero).AddComponent<SkyCamera>();
            var mist = BuildGroundMist(parent);
            var quality = Group(parent, "Forest Quality", Vector3.zero).AddComponent<ForestQuality>();
            Set(quality, "terrain", _terrain);
            SetObjects(quality, "atmosphere", new Object[] { mist });
        }

        // ------------------------------------------------------------------ night sky

        /// <summary>Towards the moon in the sky panorama (Poly Haven kloppenheim_02, moon at about 17 degrees; raised to 26 here).</summary>
        private static readonly Vector3 MoonDirection = new Vector3(0.731f, 0.438f, -0.523f).normalized;

        /// <summary>
        /// A real night sky (CC0 HDRI with stars and a low moon) instead of a flat colour, kept dim; the fog colour is
        /// matched to the sky's horizon so distant trees fade into the sky instead of standing out as black cut-outs.
        /// </summary>
        private static void BuildSky()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture>(ForestRoot + "/Sky/NightSky_Kloppenheim02.hdr");
            if (tex == null) { Debug.LogWarning("[JackHouse] Night sky panorama missing; keeping the flat sky."); return; }
            string path = $"{GeneratedFolder}/M_NightSky.mat";
            ProjectPathsEnsure();
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Exposure", 0.35f);   // calibrated from test renders: stars show, tree tops stand dark against the sky
            m.SetFloat("_Rotation", 0f);
            m.SetFloat("_Mapping", 1f);        // latitude-longitude
            m.SetFloat("_ImageType", 0f);      // 360 degrees
            EditorUtility.SetDirty(m);
            RenderSettings.skybox = m;
            RenderSettings.fogColor = new Color(0.105f, 0.12f, 0.145f);   // a little darker than the horizon, so far trees fade but keep their outline
        }

        // ------------------------------------------------------------------ ground mist

        private static GameObject BuildGroundMist(Transform parent)
        {
            var go = Group(parent, "Ground Mist", Vector3.zero);
            Vector3 centre = _houseRect.center.x * Vector3.right + _houseRect.center.y * Vector3.forward;
            go.transform.position = new Vector3(centre.x, Ground(centre.x, centre.z) + 0.7f, centre.z);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = 50f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.52f, 0.6f, 0.72f, 0.16f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            var emission = ps.emission; emission.rateOverTime = 1.8f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(110f, 0.9f, 110f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.5f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.03f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = SoftParticleMaterial("M_GroundMist", LoadTexture(ForestRoot + "/Textures/Mist_Soft"), false);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.9f;       // never fills the whole screen when the camera is inside a sheet
            ps.Play();
            return go;
        }

        /// <summary>URP particle-unlit material, transparent (alpha-blended, or additive).</summary>
        private static Material SoftParticleMaterial(string name, Texture2D tex, bool additive)
        {
            string path = $"{GeneratedFolder}/{name}.mat";
            ProjectPathsEnsure();
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", Color.white);
            if (tex != null) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ProjectPathsEnsure() => TheWayBack.EditorTools.ProjectPaths.EnsureFolder(GeneratedFolder);

        // ------------------------------------------------------------------ headlight cones

        /// <summary>A faint cone of lit mist in front of a headlight (local +Z), vertex alpha fading to nothing at the far end.</summary>
        private static Renderer BuildBeamCone(Transform headlight, float length, float halfAngleDeg)
        {
            string path = $"{GeneratedFolder}/BeamCone.asset";
            ProjectPathsEnsure();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "BeamCone" };
                AssetDatabase.CreateAsset(mesh, path);
            }
            const int seg = 20;
            float rFar = Mathf.Tan(halfAngleDeg * Mathf.Deg2Rad) * length;
            var verts = new Vector3[2 + seg * 3];
            var cols = new Color[verts.Length];
            var tris = new System.Collections.Generic.List<int>();
            verts[0] = Vector3.zero; cols[0] = new Color(1f, 1f, 1f, 0f);       // lamp: starts with no alpha so the lens isn't hidden
            // rings at 10%, 45% and 100% of the length
            float[] at = { 0.1f, 0.45f, 1f }; float[] alpha = { 0.55f, 0.35f, 0f };
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    float z = at[ring] * length, rad = at[ring] * rFar;
                    verts[1 + ring * seg + i] = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, z);
                    cols[1 + ring * seg + i] = new Color(1f, 1f, 1f, alpha[ring]);
                }
            for (int i = 0; i < seg; i++)
            {
                int n = (i + 1) % seg;
                tris.AddRange(new[] { 0, 1 + i, 1 + n });                                   // lamp -> first ring
                for (int ring = 0; ring < 2; ring++)
                {
                    int a0 = 1 + ring * seg, b0 = 1 + (ring + 1) * seg;
                    tris.AddRange(new[] { a0 + i, b0 + i, b0 + n, a0 + i, b0 + n, a0 + n });
                }
            }
            mesh.Clear();
            mesh.vertices = verts; mesh.colors = cols; mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds(); mesh.RecalculateNormals();
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("Beam");
            go.transform.SetParent(headlight, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SoftParticleMaterial("M_HeadlightBeam", null, true);
            // Soft particles: the cone fades out where it meets geometry instead of cutting a hard line through it (needs the depth texture, on in the PC pipeline asset).
            mr.sharedMaterial.SetFloat("_SoftParticlesEnabled", 1f);
            mr.sharedMaterial.SetFloat("_SoftParticlesNearFadeDistance", 0f);
            mr.sharedMaterial.SetFloat("_SoftParticlesFarFadeDistance", 2.5f);
            mr.sharedMaterial.EnableKeyword("_SOFTPARTICLES_ON");
            EditorUtility.SetDirty(mr.sharedMaterial);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }
    }
}
