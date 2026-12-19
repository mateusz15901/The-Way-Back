using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if TWB_URP
using UnityEngine.Rendering.Universal;
#endif

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Creates the post-processing Volume profiles:
    ///  - VP_Global_Grounded: restrained filmic grade used by every scene (ACES, slight desaturation, grain, vignette)
    ///  - VP_VisionBlur: Depth of Field used by VisionEffects for Blake's blurred, concussed vision
    /// Only URP overrides are created automatically; with another pipeline the profiles are created empty.
    /// </summary>
    public static class RenderingSetup
    {
        public const string GlobalProfilePath = ProjectPaths.RenderingSettings + "/VP_Global_Grounded.asset";
        public const string BlurProfilePath = ProjectPaths.RenderingSettings + "/VP_VisionBlur.asset";
        public const string DriveProfilePath = ProjectPaths.RenderingSettings + "/VP_Drive_Night.asset";

        public static VolumeProfile GlobalProfile => AssetDatabase.LoadAssetAtPath<VolumeProfile>(GlobalProfilePath);
        public static VolumeProfile BlurProfile => AssetDatabase.LoadAssetAtPath<VolumeProfile>(BlurProfilePath);
        public static VolumeProfile DriveProfile => AssetDatabase.LoadAssetAtPath<VolumeProfile>(DriveProfilePath);

        public static void BuildAll()
        {
            ProjectPaths.EnsureFolder(ProjectPaths.RenderingSettings);

            if (GlobalProfile == null)
            {
                var profile = CreateProfile(GlobalProfilePath);
#if TWB_URP
                var tonemapping = Add<Tonemapping>(profile);
                tonemapping.mode.Override(TonemappingMode.ACES);

                var color = Add<ColorAdjustments>(profile);
                color.saturation.Override(-15f);
                color.contrast.Override(10f);

                var vignette = Add<Vignette>(profile);
                vignette.intensity.Override(0.3f);
                vignette.smoothness.Override(0.45f);

                var grain = Add<FilmGrain>(profile);
                grain.type.Override(FilmGrainLookup.Medium3);
                grain.intensity.Override(0.22f);

                var bloom = Add<Bloom>(profile);
                bloom.threshold.Override(1.1f);
                bloom.intensity.Override(0.35f);
#endif
            }

            if (BlurProfile == null)
            {
                var profile = CreateProfile(BlurProfilePath);
#if TWB_URP
                var dof = Add<DepthOfField>(profile);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(0f);
                dof.gaussianEnd.Override(0.6f);
                dof.gaussianMaxRadius.Override(1.5f);
                dof.highQualitySampling.Override(true);

                var blurVignette = Add<Vignette>(profile);
                blurVignette.intensity.Override(0.5f);
#endif
            }

            if (DriveProfile == null)
            {
                // 01_TheDrive on top of the shared grade: cool moonlit night, headlights and reflectors bloom on the
                // wet road, a touch more contrast so the forest falls into black.
                var profile = CreateProfile(DriveProfilePath);
#if TWB_URP
                var white = Add<WhiteBalance>(profile);
                white.temperature.Override(-12f);
                white.tint.Override(2f);

                var bloom = Add<Bloom>(profile);
                bloom.threshold.Override(0.85f);
                bloom.intensity.Override(0.6f);
                bloom.scatter.Override(0.72f);

                var color = Add<ColorAdjustments>(profile);
                color.contrast.Override(16f);
                color.saturation.Override(-22f);
#endif
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Adds a global Volume with 'profile' on top of the shared grade (higher priority wins).</summary>
        public static Volume AddSceneVolume(Transform parent, VolumeProfile profile, string name, float priority = 10f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.sharedProfile = profile;
            return volume;
        }

        private static VolumeProfile CreateProfile(string path)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile); // must be a sub-asset or it is lost on reload
            EditorUtility.SetDirty(profile);
            return component;
        }

        /// <summary>Turns on post-processing for a camera (URP needs this per camera).</summary>
        public static void EnablePostProcessing(Camera camera)
        {
#if TWB_URP
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.requiresDepthTexture = true;   // soft particles (mist) need scene depth
            data.dithering = true;   // breaks up banding in dark fog gradients
#endif
        }

        /// <summary>Adds a global Volume using the shared grade to the open scene.</summary>
        public static Volume AddGlobalVolume(Transform parent)
        {
            var go = new GameObject("Global Volume (grade)");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0;
            volume.sharedProfile = GlobalProfile;
            return volume;
        }
    }
}
