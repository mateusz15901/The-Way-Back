using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Settings;

namespace TheWayBack.Menu
{
    /// <summary>
    /// The Settings screen: binds the rows and sliders to <see cref="GameSettings"/>. Every change is applied
    /// immediately (so brightness, volume and FOV can be judged live) and written to PlayerPrefs when the screen
    /// closes (<see cref="Close"/>) or the player resets to defaults.
    /// Three pages: Display (screen, graphics), Gameplay (controls, subtitles), Audio.
    /// The component only needs the scene's rows; it works the same in any scene (e.g. a future pause menu).
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        [System.Serializable]
        public class Tab
        {
            public Button button;
            public GameObject page;
            public Text label;
            public GameObject firstRow;
        }

        [Header("Tabs")]
        [SerializeField] private Tab[] tabs = new Tab[0];
        [SerializeField] private Color tabActive = new Color(0.96f, 0.94f, 0.9f);
        [SerializeField] private Color tabInactive = new Color(0.45f, 0.44f, 0.42f);

        [Header("Display")]
        [SerializeField] private OptionRow displayMode;
        [SerializeField] private OptionRow resolution;
        [SerializeField] private OptionRow quality;
        [SerializeField] private OptionRow vsync;
        [SerializeField] private OptionRow frameCap;
        [SerializeField] private Slider brightness;

        [Header("Gameplay")]
        [SerializeField] private Slider fieldOfView;
        [SerializeField] private Slider sensitivity;
        [SerializeField] private OptionRow invertY;
        [SerializeField] private OptionRow subtitles;
        [SerializeField] private OptionRow subtitleSize;

        [Header("Audio")]
        [SerializeField] private Slider master;
        [SerializeField] private Slider music;
        [SerializeField] private Slider sfx;
        [SerializeField] private Slider voice;

        [Header("Navigation")]
        [SerializeField, Tooltip("Called after the settings are saved and the screen should close.")]
        private UnityEngine.Events.UnityEvent onClose = new UnityEngine.Events.UnityEvent();

        /// <summary>Raised by <see cref="Close"/>, after saving; wire it to whatever hides this screen.</summary>
        public UnityEngine.Events.UnityEvent OnClose => onClose;

        private List<Vector2Int> _resolutions = new List<Vector2Int>();
        private bool _binding;
        private bool _wired;

        private void Awake()
        {
            if (!GameSettings.Loaded) GameSettings.Load();
            Wire();
        }

        private void OnEnable()
        {
            Refresh();
            ShowTab(0);
        }

        // ------------------------------------------------------------------ binding

        private void Wire()
        {
            if (_wired) return;
            _wired = true;

            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                if (tabs[i].button != null) tabs[i].button.onClick.AddListener(() => ShowTab(index));
            }

            Bind(displayMode, i => { GameSettings.DisplayMode = (DisplayModeSetting)i; });
            Bind(resolution, i => { GameSettings.Resolution = i == 0 ? Vector2Int.zero : _resolutions[i - 1]; });
            Bind(quality, i => { GameSettings.QualityLevel = i; });
            Bind(vsync, i => { GameSettings.VSync = i == 1; });
            Bind(frameCap, i => { GameSettings.FrameCapIndex = i; });
            Bind(brightness, v => { GameSettings.Brightness = v; });

            Bind(fieldOfView, v => { GameSettings.FieldOfView = v; });
            Bind(sensitivity, v => { GameSettings.MouseSensitivity = v; });
            Bind(invertY, i => { GameSettings.InvertY = i == 1; });
            Bind(subtitles, i => { GameSettings.SubtitlesEnabled = i == 1; });
            Bind(subtitleSize, i => { GameSettings.SubtitleSizeIndex = i; });

            Bind(master, v => { GameSettings.MasterVolume = v; });
            Bind(music, v => { GameSettings.MusicVolume = v; });
            Bind(sfx, v => { GameSettings.SfxVolume = v; });
            Bind(voice, v => { GameSettings.VoiceVolume = v; });
        }

        private void Bind(OptionRow row, System.Action<int> set)
        {
            if (row == null) return;
            row.IndexChanged += i =>
            {
                if (_binding) return;
                set(i);
                GameSettings.Apply();
            };
        }

        private void Bind(Slider slider, System.Action<float> set)
        {
            if (slider == null) return;
            slider.onValueChanged.AddListener(v =>
            {
                if (_binding) return;
                set(v);
                GameSettings.Apply();
            });
        }

        /// <summary>Fills every control from <see cref="GameSettings"/> without applying anything.</summary>
        public void Refresh()
        {
            _binding = true;

            displayMode?.SetOptions(new[] { "Fullscreen", "Borderless", "Windowed" }, (int)GameSettings.DisplayMode);

            _resolutions = GameSettings.GetResolutions();
            var resolutionNames = new List<string> { "Native" };
            int resolutionIndex = 0;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                resolutionNames.Add(_resolutions[i].x + " x " + _resolutions[i].y);
                if (_resolutions[i] == GameSettings.Resolution) resolutionIndex = i + 1;
            }
            resolution?.SetOptions(resolutionNames, resolutionIndex);

            quality?.SetOptions(QualitySettings.names, GameSettings.QualityLevel);
            vsync?.SetOptions(new[] { "Off", "On" }, GameSettings.VSync ? 1 : 0);

            var caps = new List<string>();
            foreach (int cap in GameSettings.FrameCaps) caps.Add(cap == 0 ? "Unlimited" : cap + " FPS");
            frameCap?.SetOptions(caps, GameSettings.FrameCapIndex);

            Set(brightness, 0f, 1f, GameSettings.Brightness);
            Set(fieldOfView, GameSettings.MinFov, GameSettings.MaxFov, GameSettings.FieldOfView);
            Set(sensitivity, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, GameSettings.MouseSensitivity);
            invertY?.SetOptions(new[] { "Off", "On" }, GameSettings.InvertY ? 1 : 0);
            subtitles?.SetOptions(new[] { "Off", "On" }, GameSettings.SubtitlesEnabled ? 1 : 0);
            subtitleSize?.SetOptions(new[] { "Small", "Medium", "Large" }, GameSettings.SubtitleSizeIndex);

            Set(master, 0f, 1f, GameSettings.MasterVolume);
            Set(music, 0f, 1f, GameSettings.MusicVolume);
            Set(sfx, 0f, 1f, GameSettings.SfxVolume);
            Set(voice, 0f, 1f, GameSettings.VoiceVolume);

            _binding = false;
        }

        private static void Set(Slider slider, float min, float max, float value)
        {
            if (slider == null) return;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.Invoke(value); // refreshes value labels; the screen's own handler ignores it while binding
        }

        // ------------------------------------------------------------------ tabs / buttons

        /// <summary>Shows one page of settings.</summary>
        public void ShowTab(int index)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                bool active = i == index;
                if (tabs[i].page != null) tabs[i].page.SetActive(active);
                if (tabs[i].label != null) tabs[i].label.color = active ? tabActive : tabInactive;
            }
        }

        /// <summary>Restores every setting to its default and applies it.</summary>
        public void ResetToDefaults()
        {
            GameSettings.ResetToDefaults();
            GameSettings.Apply();
            GameSettings.Save();
            Refresh();
        }

        /// <summary>Saves and asks the host (menu or pause menu) to close this screen.</summary>
        public void Close()
        {
            GameSettings.Save();
            onClose.Invoke();
        }
    }
}
