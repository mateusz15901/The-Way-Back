using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Settings
{
    public enum DisplayModeSetting { Fullscreen = 0, Borderless = 1, Windowed = 2 }

    /// <summary>
    /// Player-facing options (display, graphics, controls, accessibility, audio), saved in PlayerPrefs.
    /// They are machine settings, not story progress, so they deliberately live outside the save-slot system.
    ///
    /// Usage: change a property, then call <see cref="Apply"/> and <see cref="Save"/> (the Settings screen does this).
    /// <see cref="Changed"/> fires after every Apply so consumers (player camera, subtitles, audio) can refresh.
    /// <see cref="SettingsRuntime"/> loads and applies everything once at startup, before the first scene.
    /// </summary>
    public static class GameSettings
    {
        private const string Prefix = "TheWayBack.Settings.";

        /// <summary>Allowed frame caps; 0 means unlimited.</summary>
        public static readonly int[] FrameCaps = { 0, 30, 60, 90, 120, 144, 165, 240 };

        /// <summary>Subtitle size multipliers: Small, Medium, Large.</summary>
        public static readonly float[] SubtitleScales = { 0.85f, 1f, 1.3f };

        public const float MinFov = 55f, MaxFov = 100f, DefaultFov = 68f;
        public const float MinSensitivity = 0.2f, MaxSensitivity = 3f;

        /// <summary>Raised after <see cref="Apply"/>.</summary>
        public static event Action Changed;

        public static bool Loaded { get; private set; }

        // Display
        public static DisplayModeSetting DisplayMode;
        /// <summary>Chosen resolution; (0,0) means the desktop's native resolution.</summary>
        public static Vector2Int Resolution;
        // Graphics
        public static int QualityLevel;
        public static bool VSync;
        /// <summary>Index into <see cref="FrameCaps"/>.</summary>
        public static int FrameCapIndex;
        /// <summary>0..1, 0.5 is neutral. Applied as post exposure by <see cref="SettingsRuntime"/>.</summary>
        public static float Brightness;
        // Controls
        public static float FieldOfView;
        /// <summary>Multiplier on the player's base look speed.</summary>
        public static float MouseSensitivity;
        public static bool InvertY;
        // Accessibility
        public static bool SubtitlesEnabled;
        /// <summary>Index into <see cref="SubtitleScales"/>.</summary>
        public static int SubtitleSizeIndex;
        // Audio (0..1)
        public static float MasterVolume, MusicVolume, SfxVolume, VoiceVolume;

        public static float SubtitleScale => SubtitleScales[Mathf.Clamp(SubtitleSizeIndex, 0, SubtitleScales.Length - 1)];
        public static int FrameCap => FrameCaps[Mathf.Clamp(FrameCapIndex, 0, FrameCaps.Length - 1)];

        /// <summary>Post exposure in EV for the current brightness (about -1.2 to +1.2).</summary>
        public static float BrightnessExposure => (Brightness - 0.5f) * 2.4f;

        // ------------------------------------------------------------------ defaults / persistence

        /// <summary>Resets every value to its default (display values follow the current desktop).</summary>
        public static void ResetToDefaults()
        {
            DisplayMode = DisplayModeSetting.Borderless;
            Resolution = Vector2Int.zero;
            QualityLevel = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            VSync = true;
            FrameCapIndex = 0;
            Brightness = 0.5f;
            FieldOfView = DefaultFov;
            MouseSensitivity = 1f;
            InvertY = false;
            SubtitlesEnabled = true;
            SubtitleSizeIndex = 1;
            MasterVolume = 1f;
            MusicVolume = 0.8f;
            SfxVolume = 1f;
            VoiceVolume = 1f;
        }

        /// <summary>Reads PlayerPrefs; anything never saved keeps its default. Safe to call repeatedly.</summary>
        public static void Load()
        {
            ResetToDefaults();
            DisplayMode = (DisplayModeSetting)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "DisplayMode", (int)DisplayMode), 0, 2);
            Resolution = new Vector2Int(PlayerPrefs.GetInt(Prefix + "ResW", 0), PlayerPrefs.GetInt(Prefix + "ResH", 0));
            QualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Quality", QualityLevel), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            VSync = PlayerPrefs.GetInt(Prefix + "VSync", VSync ? 1 : 0) == 1;
            FrameCapIndex = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "FrameCap", FrameCapIndex), 0, FrameCaps.Length - 1);
            Brightness = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Brightness", Brightness));
            FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Fov", FieldOfView), MinFov, MaxFov);
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Sensitivity", MouseSensitivity), MinSensitivity, MaxSensitivity);
            InvertY = PlayerPrefs.GetInt(Prefix + "InvertY", InvertY ? 1 : 0) == 1;
            SubtitlesEnabled = PlayerPrefs.GetInt(Prefix + "Subtitles", SubtitlesEnabled ? 1 : 0) == 1;
            SubtitleSizeIndex = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "SubtitleSize", SubtitleSizeIndex), 0, SubtitleScales.Length - 1);
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Master", MasterVolume));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Music", MusicVolume));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Sfx", SfxVolume));
            VoiceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "Voice", VoiceVolume));
            Loaded = true;
        }

        /// <summary>Writes every value to PlayerPrefs.</summary>
        public static void Save()
        {
            PlayerPrefs.SetInt(Prefix + "DisplayMode", (int)DisplayMode);
            PlayerPrefs.SetInt(Prefix + "ResW", Resolution.x);
            PlayerPrefs.SetInt(Prefix + "ResH", Resolution.y);
            PlayerPrefs.SetInt(Prefix + "Quality", QualityLevel);
            PlayerPrefs.SetInt(Prefix + "VSync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "FrameCap", FrameCapIndex);
            PlayerPrefs.SetFloat(Prefix + "Brightness", Brightness);
            PlayerPrefs.SetFloat(Prefix + "Fov", FieldOfView);
            PlayerPrefs.SetFloat(Prefix + "Sensitivity", MouseSensitivity);
            PlayerPrefs.SetInt(Prefix + "InvertY", InvertY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "Subtitles", SubtitlesEnabled ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "SubtitleSize", SubtitleSizeIndex);
            PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "Music", MusicVolume);
            PlayerPrefs.SetFloat(Prefix + "Sfx", SfxVolume);
            PlayerPrefs.SetFloat(Prefix + "Voice", VoiceVolume);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ apply

        /// <summary>Pushes the current values into Unity (display, quality, vsync, frame cap, master volume) and raises <see cref="Changed"/>.</summary>
        public static void Apply()
        {
            if (!Loaded) Load();

            AudioListener.volume = MasterVolume;

            // Quality first: a quality level carries its own vsync, which is then overridden below.
            if (QualitySettings.GetQualityLevel() != QualityLevel) QualitySettings.SetQualityLevel(QualityLevel, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = FrameCap > 0 ? FrameCap : -1; // ignored by Unity while vsync is on

            ApplyDisplay();
            Changed?.Invoke();
        }

        private static void ApplyDisplay()
        {
            FullScreenMode mode = DisplayMode == DisplayModeSetting.Fullscreen ? FullScreenMode.ExclusiveFullScreen
                : DisplayMode == DisplayModeSetting.Borderless ? FullScreenMode.FullScreenWindow
                : FullScreenMode.Windowed;

            Resolution native = Screen.currentResolution;
            int w = Resolution.x > 0 ? Resolution.x : native.width;
            int h = Resolution.y > 0 ? Resolution.y : native.height;
            if (w <= 0 || h <= 0) return;

            // Only touch the window when something differs, so applying other settings never flickers the screen.
            if (Screen.fullScreenMode == mode && Screen.width == w && Screen.height == h) return;
            Screen.SetResolution(w, h, mode);
        }

        /// <summary>Distinct width x height pairs the display offers, ascending, never below 800x600.</summary>
        public static List<Vector2Int> GetResolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (r.width >= 800 && r.height >= 600 && !list.Contains(v)) list.Add(v);
            }
            if (list.Count == 0) list.Add(new Vector2Int(1920, 1080)); // editor / unknown display
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }
    }
}
