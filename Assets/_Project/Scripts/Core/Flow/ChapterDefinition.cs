using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core.Flow
{
    /// <summary>
    /// Ordered list of the scenes ("segments") that make up a chapter.
    /// Chapter 1 = Drive, News, Rescue, Hospital, Police, News, Jack.
    /// Future chapters are just new assets added to the <see cref="GameCatalog"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "The Way Back/Chapter Definition", fileName = "Chapter_")]
    public class ChapterDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in save files. Never change it after release.")]
        public string chapterId = "ch01";
        public string displayName = "Chapter 1: The Disappearance";
        public List<ChapterSegment> segments = new List<ChapterSegment>();

        public int IndexOfSegment(string segmentId) => segments.FindIndex(s => s.segmentId == segmentId);
        public int IndexOfScene(string sceneName) => segments.FindIndex(s => s.sceneName == sceneName);

        public ChapterSegment GetSegment(int index) =>
            index >= 0 && index < segments.Count ? segments[index] : null;
    }

    [Serializable]
    public class ChapterSegment
    {
        [Tooltip("Stable id used in save files, e.g. 'drive', 'hospital'.")]
        public string segmentId;

        [Tooltip("Scene name exactly as in Build Profiles / Build Settings.")]
        public string sceneName;

        [Tooltip("Shown in the save/load menu.")]
        public string displayTitle;

        [Tooltip("True when the player has free control (e.g. Jack's house). False for cinematic segments.")]
        public bool isPlayable;

        [Tooltip("Write the autosave slot as soon as this segment has loaded.")]
        public bool autosaveOnEnter = true;

        [Min(0f)] public float fadeOutSeconds = 1.5f;
        [Min(0f)] public float fadeInSeconds = 1.5f;
    }
}
