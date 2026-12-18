using UnityEditor;

namespace TheWayBack.EditorTools
{
    /// <summary>Single source of truth for where generated and authored content lives.</summary>
    public static class ProjectPaths
    {
        public const string Root = "Assets/_Project";

        public const string Scenes = Root + "/Scenes";
        public const string Chapter01Scenes = Scenes + "/Chapter01";
        public const string Prefabs = Root + "/Prefabs";
        public const string Resources = Root + "/Resources/TheWayBack";
        public const string Data = Root + "/Data";
        public const string Characters = Data + "/Characters";
        public const string Dialogue = Data + "/Dialogue/Chapter01";
        public const string Chapters = Data + "/Chapters";
        public const string AudioData = Data + "/Audio";
        public const string Timelines = Root + "/Timelines/Chapter01";
        public const string RenderingSettings = Root + "/Settings/Rendering";
        public const string PlaceholderArt = Root + "/Art/Placeholder";

        /// <summary>Creates a folder (and its parents) through the AssetDatabase if it doesn't exist.</summary>
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
