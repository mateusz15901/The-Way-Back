using UnityEngine;

namespace TheWayOut.Blake.Audio
{
    /// <summary>
    /// Tunable voice mix: how much voices are boosted, how far other sounds dip while someone speaks,
    /// and how TV broadcast voices are coloured. Edit <c>Assets/Game/Blake/Resources/TheWayOut/VoiceMixSettings</c>
    /// in the Inspector; changes apply live, also during Play mode, and are kept afterwards.
    /// </summary>
    [CreateAssetMenu(menuName = "The Way Out/Voice Mix Settings", fileName = "VoiceMixSettings")]
    public class VoiceMixSettings : ScriptableObject
    {
        public const string ResourcePath = "TheWayOut/VoiceMixSettings";

        [Header("Voices")]
        [Tooltip("Extra loudness for spoken lines, in dB. Peaks are soft-limited so they don't clip.")]
        [Range(0f, 12f)] public float voiceBoostDb = 4f;

        [Header("Other sounds while someone speaks")]
        [Tooltip("Volume of ambience, music and beds while a line is playing (1 = no change, 0.35 = about -9 dB).")]
        [Range(0f, 1f)] public float duckedLevel = 0.35f;
        [Tooltip("How fast other sounds dip when a line starts.")]
        [Min(0.01f)] public float duckAttackSeconds = 0.15f;
        [Tooltip("How fast other sounds come back after a line ends.")]
        [Min(0.01f)] public float duckReleaseSeconds = 0.8f;
        [Tooltip("Also dip one-shot effects on timeline tracks named 'SFX...' (e.g. the crash). Off keeps impacts at full force.")]
        public bool duckOneShotSfx = false;

        [Header("TV broadcast voices")]
        [Tooltip("Speakers whose clips play as if through a TV speaker (matched against the end of the clip name, e.g. VO_..._anchor).")]
        public string[] tvSpeakerIds = { "anchor", "reporter" };
        [Tooltip("Cuts the low end: small TV speakers have no bass.")]
        [Range(20f, 2000f)] public float tvHighPassHz = 320f;
        [Tooltip("Cuts the top end: older TV sound is dull and boxy.")]
        [Range(1000f, 12000f)] public float tvLowPassHz = 3800f;
        [Tooltip("Speaker crunch.")]
        [Range(0f, 1f)] public float tvDistortion = 0.12f;
        [Tooltip("Broadcast-style squashing: higher is more compressed and evenly loud.")]
        [Range(0f, 4f)] public float tvCompression = 1.6f;
        [Tooltip("How much of the room the TV is in you hear.")]
        [Range(0f, 1f)] public float tvRoom = 0.2f;
        [Tooltip("Mains hum under the broadcast (50 Hz).")]
        [Range(0f, 0.05f)] public float tvHum = 0.004f;
        [Tooltip("Faint static hiss under the broadcast.")]
        [Range(0f, 0.05f)] public float tvStatic = 0.003f;

        public static VoiceMixSettings Load()
        {
            var settings = Resources.Load<VoiceMixSettings>(ResourcePath);
            return settings != null ? settings : CreateInstance<VoiceMixSettings>();
        }
    }
}
