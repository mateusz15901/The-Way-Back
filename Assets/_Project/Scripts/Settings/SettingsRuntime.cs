using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheWayBack.Settings
{
    /// <summary>
    /// Loads and applies <see cref="GameSettings"/> once at startup (before any scene), and owns the persistent
    /// global Volume that implements the brightness setting (post exposure, priority above every scene volume).
    /// Spawns itself; no scene object is needed.
    /// </summary>
    public class SettingsRuntime : MonoBehaviour
    {
        private static SettingsRuntime _instance;

        private VolumeProfile _profile;
        private ColorAdjustments _adjustments;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            GameSettings.Load();
            var go = new GameObject("[Settings]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SettingsRuntime>();
            GameSettings.Apply();
        }

        private void Awake()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _adjustments = _profile.Add<ColorAdjustments>(true);
            _adjustments.postExposure.Override(GameSettings.BrightnessExposure);

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 200f;
            volume.weight = 1f;
            volume.sharedProfile = _profile;

            GameSettings.Changed += Refresh;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Refresh;
            if (_profile != null) Destroy(_profile);
        }

        private void Refresh()
        {
            if (_adjustments != null) _adjustments.postExposure.Override(GameSettings.BrightnessExposure);
        }
    }
}
