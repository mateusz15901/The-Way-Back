using System;
using System.Collections.Generic;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Root object written to disk. Serialized with JsonUtility, so only use
    /// [Serializable] classes, public fields, Lists and primitives (no Dictionaries).
    ///
    /// When you change this layout in a way older saves can't read, bump CurrentVersion
    /// and add a step to SaveMigrator.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        // Where the player is in the story.
        public string chapterId;
        public string segmentId;
        public string sceneName;
        public string checkpointId;

        // Metadata for the load menu.
        public long savedAtUtcTicks;
        public float playTimeSeconds;
        public string displayTitle;

        // Narrative state that survives scene and chapter changes.
        public StoryStateData story = new StoryStateData();

        // Per-object state, keyed "<sceneName>/<saveableId>", so revisiting a location in a later chapter
        // finds doors, pickups etc. the way the player left them.
        public List<SaveEntry> world = new List<SaveEntry>();

        public DateTime SavedAtUtc => new DateTime(savedAtUtcTicks, DateTimeKind.Utc);
    }

    [Serializable]
    public class SaveEntry
    {
        public string key;
        public string json;
    }
}
