using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// The car's radio/infotainment screen: station, now-playing line, clock, outside temperature and signal bars.
    /// The signal weakens as the road goes deeper into the forest and finally drops to "Searching...", which is
    /// what a rural FM radio really does. Clock runs from a start time in scene seconds.
    /// </summary>
    public class CarRadioDisplay : MonoBehaviour
    {
        [SerializeField] private Text station;
        [SerializeField] private Text nowPlaying;
        [SerializeField] private Text clock;
        [SerializeField] private Text info;
        [SerializeField] private Image[] signalBars;

        [Header("Content")]
        [SerializeField] private string stationName = "ASHBY FM  97.4";
        [SerializeField] private string[] tracks = { "Late Night Calls", "Traffic and weather on the hour", "The Quiet Hours with Ruth Ellery" };
        [SerializeField, Tooltip("Seconds per now-playing line.")] private float trackSeconds = 14f;
        [SerializeField, Tooltip("Clock at the start of the scene, minutes after midnight.")] private float startMinutes = 23 * 60 + 41;
        [SerializeField] private string temperature = "4°C";

        [Header("Signal")]
        [SerializeField, Tooltip("Scene seconds at which signal starts to drop and when it is lost.")]
        private Vector2 signalFade = new Vector2(30f, 55f);
        [SerializeField] private Color barOn = new Color(0.55f, 0.85f, 1f, 1f);
        [SerializeField] private Color barOff = new Color(0.55f, 0.85f, 1f, 0.15f);

        private float _start;

        private void OnEnable() => _start = Time.time;

        private void Update()
        {
            float t = Time.time - _start;

            float minutes = startMinutes + t / 60f;
            int h = Mathf.FloorToInt(minutes / 60f) % 24, m = Mathf.FloorToInt(minutes) % 60;
            if (clock != null) clock.text = $"{h:00}:{m:00}";

            float signal = 1f - Mathf.InverseLerp(signalFade.x, signalFade.y, t);
            // A little flutter, more as it weakens.
            signal = Mathf.Clamp01(signal - (1f - signal) * 0.5f * Mathf.PerlinNoise(t * 1.7f, 0.3f));
            int bars = signal <= 0.02f ? 0 : Mathf.CeilToInt(signal * (signalBars?.Length ?? 0));
            if (signalBars != null)
                for (int i = 0; i < signalBars.Length; i++)
                    if (signalBars[i] != null) signalBars[i].color = i < bars ? barOn : barOff;

            bool lost = signal <= 0.02f;
            if (station != null) station.text = lost ? "FM  97.4" : stationName;
            if (nowPlaying != null)
            {
                if (lost) nowPlaying.text = Mathf.Repeat(t, 1.2f) < 0.8f ? "Searching..." : "";
                else if (tracks != null && tracks.Length > 0)
                    nowPlaying.text = tracks[Mathf.FloorToInt(t / Mathf.Max(1f, trackSeconds)) % tracks.Length];
            }
            if (info != null) info.text = $"{temperature}   Rain";
        }
    }
}
