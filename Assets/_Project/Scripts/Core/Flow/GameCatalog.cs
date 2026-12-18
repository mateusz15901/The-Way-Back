using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core.Flow
{
    /// <summary>The whole game's chapter order plus the front-end scene. One asset per project.</summary>
    [CreateAssetMenu(menuName = "The Way Back/Game Catalog", fileName = "GameCatalog")]
    public class GameCatalog : ScriptableObject
    {
        public string mainMenuScene = "00_MainMenu";
        public List<ChapterDefinition> chapters = new List<ChapterDefinition>();

        public int IndexOfChapter(string chapterId) => chapters.FindIndex(c => c != null && c.chapterId == chapterId);

        public ChapterDefinition GetChapter(int index) =>
            index >= 0 && index < chapters.Count ? chapters[index] : null;

        /// <summary>Finds which chapter/segment owns a scene (used when pressing Play inside a chapter scene).</summary>
        public bool TryFindScene(string sceneName, out int chapterIndex, out int segmentIndex)
        {
            for (chapterIndex = 0; chapterIndex < chapters.Count; chapterIndex++)
            {
                var chapter = chapters[chapterIndex];
                if (chapter == null) continue;
                segmentIndex = chapter.IndexOfScene(sceneName);
                if (segmentIndex >= 0) return true;
            }
            chapterIndex = -1;
            segmentIndex = -1;
            return false;
        }
    }
}
