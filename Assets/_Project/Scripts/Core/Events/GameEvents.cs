namespace TheWayBack.Core
{
    // Event payloads shared across assemblies. Keep them small, immutable structs.

    /// <summary>Raised when a chapter segment (one scene of the chapter) has started.</summary>
    public readonly struct SegmentStarted
    {
        public readonly string ChapterId;
        public readonly string SegmentId;
        public readonly bool IsPlayable;

        public SegmentStarted(string chapterId, string segmentId, bool isPlayable)
        {
            ChapterId = chapterId;
            SegmentId = segmentId;
            IsPlayable = isPlayable;
        }
    }

    /// <summary>Raised when a cinematic (Timeline) starts or finishes.</summary>
    public readonly struct CinematicStateChanged
    {
        public readonly bool IsPlaying;
        public CinematicStateChanged(bool isPlaying) { IsPlaying = isPlaying; }
    }

    /// <summary>Raised after a save file is written.</summary>
    public readonly struct GameSaved
    {
        public readonly int Slot;
        public GameSaved(int slot) { Slot = slot; }
    }

    /// <summary>Raised after saved state has been restored into the current scene.</summary>
    public readonly struct GameLoaded
    {
        public readonly int Slot;
        public GameLoaded(int slot) { Slot = slot; }
    }

    /// <summary>Request a short on-screen hint, e.g. "It's locked."</summary>
    public readonly struct HintRequested
    {
        public readonly string Text;
        public readonly float Duration;

        public HintRequested(string text, float duration = 2.5f)
        {
            Text = text;
            Duration = duration;
        }
    }
}
