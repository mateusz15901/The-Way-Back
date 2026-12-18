using UnityEngine;

namespace TheWayBack.Narrative
{
    /// <summary>Anything that can show subtitles. The default is <see cref="SubtitleView"/> on the Systems canvas.</summary>
    public interface ISubtitleDisplay
    {
        void Show(string speaker, string text, Color speakerColor);
        void Hide();
    }
}
