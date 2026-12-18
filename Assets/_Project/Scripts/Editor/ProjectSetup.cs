using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheWayBack.EditorTools
{
    /// <summary>
    /// Menu: Tools > The Way Back.
    /// "Set Up Project" generates everything that's missing (placeholder audio, textures, materials, data assets,
    /// prefabs, the 8 Chapter 1 scenes, build scene list). It never overwrites files that already exist,
    /// so it is safe to run again after you have started replacing placeholders.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Menu = "Tools/The Way Back/";

        [MenuItem(Menu + "Set Up Project (create missing)", priority = 0)]
        public static void SetUpProject() => Run(overwriteGenerated: false, rebuildPrefabsAndScenes: false);

        [MenuItem(Menu + "Rebuild Placeholder Prefabs and Scenes", priority = 20)]
        public static void RebuildScenes()
        {
            if (!EditorUtility.DisplayDialog("Rebuild placeholder content",
                    "This regenerates the Systems/Player/PH_ prefabs, the Chapter 1 scenes and their timelines, " +
                    "discarding any edits made to them. Audio, textures, materials and data assets are kept.\n\nContinue?",
                    "Rebuild", "Cancel"))
                return;
            Run(overwriteGenerated: false, rebuildPrefabsAndScenes: true);
        }

        [MenuItem(Menu + "Regenerate Placeholder Audio and Textures", priority = 21)]
        public static void RegenerateMedia()
        {
            if (!EditorUtility.DisplayDialog("Regenerate placeholder media",
                    "Overwrites the generated .wav files, textures and placeholder materials. " +
                    "Files you replaced with real assets under the same name will be overwritten too.\n\nContinue?",
                    "Regenerate", "Cancel"))
                return;
            PlaceholderAudioGenerator.GenerateAll(overwrite: true);
            PlaceholderArtGenerator.GenerateAll(overwrite: true);
            ThirdPartyArt.Apply();
        }

        [MenuItem(Menu + "Fix Duplicate Save IDs In Open Scenes", priority = 40)]
        public static void FixSaveIds()
        {
            int changed = 0;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                int n = Chapter01SceneBuilder.AssignSaveIds(scene);
                if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
                changed += n;
            }
            Debug.Log($"[The Way Back] Assigned {changed} new save id(s).");
        }

        [MenuItem(Menu + "Open Save Folder", priority = 41)]
        public static void OpenSaveFolder()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "Saves");
            System.IO.Directory.CreateDirectory(path);
            EditorUtility.RevealInFinder(path);
        }

        private static void Run(bool overwriteGenerated, bool rebuildPrefabsAndScenes)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                Progress("Generating placeholder audio", 0.05f);
                PlaceholderAudioGenerator.GenerateAll(overwriteGenerated);

                Progress("Generating placeholder textures and materials", 0.2f);
                PlaceholderArtGenerator.GenerateAll(overwriteGenerated);
                ThirdPartyArt.Apply(); // real CC0 textures onto the placeholder materials (every run, in place)

                Progress("Creating post-processing profiles", 0.3f);
                RenderingSetup.BuildAll();

                Progress("Creating characters, dialogue and chapter data", 0.4f);
                Chapter01DataBuilder.BuildAll();

                Progress("Building prefabs", 0.5f);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // scratch scene
                PrefabBuilder.BuildAll(rebuildPrefabsAndScenes);

                Progress("Building Chapter 1 scenes", 0.7f);
                Chapter01SceneBuilder.BuildAll(rebuildPrefabsAndScenes);
                Chapter01SceneBuilder.ApplyBuildSettings();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorSceneManager.OpenScene(Chapter01SceneBuilder.ScenePath(Chapter01DataBuilder.MainMenuScene));
            Debug.Log("[The Way Back] Project set up. Press Play in 00_MainMenu to run Chapter 1 from the start, " +
                      "or open any scene in Assets/_Project/Scenes/Chapter01 and press Play to test it alone.");
        }

        private static void Progress(string message, float progress) =>
            EditorUtility.DisplayProgressBar("The Way Back setup", message, progress);
    }
}
