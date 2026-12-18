using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using TheWayBack.Narrative;

namespace TheWayOut.Blake.EditorTools
{
    /// <summary>
    /// Assigns recorded voice clips to the lines of Chapter 1's dialogue assets by file name.
    /// A clip named <c>VO_01_TheDrive_03_jack</c> goes to line 3 of <c>DLG_01_TheDrive</c>, and the
    /// last part is checked against the line's speaker id. Lines that already have a clip are left alone
    /// unless you use the "Relink" menu item. Runs by itself whenever dialogue assets or VO clips are imported,
    /// so after <b>Tools &gt; The Way Back &gt; Set Up Project</b> the voices are already in place.
    /// </summary>
    public static class VoiceLineLinker
    {
        private static readonly Regex ClipName = new Regex(@"^VO_(?<dialogue>.+)_(?<index>\d{2})_(?<speaker>[a-z0-9_]+?)$");

        /// <summary>Fills empty voice slots from the VO clips found anywhere in the project.</summary>
        [MenuItem("Tools/The Way Back/Voice Lines/Link Missing Voice Clips")]
        public static void LinkMissing() => Link(overwrite: false, log: true);

        /// <summary>Reassigns every voice slot that has a matching VO clip, replacing what is there.</summary>
        [MenuItem("Tools/The Way Back/Voice Lines/Relink All Voice Clips")]
        public static void RelinkAll() => Link(overwrite: true, log: true);

        /// <returns>The number of lines that were given a clip.</returns>
        public static int Link(bool overwrite, bool log)
        {
            var clips = FindVoiceClips();
            int linked = 0;

            foreach (string guid in AssetDatabase.FindAssets("t:DialogueAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<DialogueAsset>(path);
                if (asset == null || !asset.name.StartsWith("DLG_")) continue;
                if (!clips.TryGetValue(asset.name.Substring(4), out var byIndex)) continue;

                bool changed = false;
                for (int i = 0; i < asset.lines.Count; i++)
                {
                    var line = asset.lines[i];
                    if (!byIndex.TryGetValue(i + 1, out var entry)) continue;
                    if (line.voiceClip != null && !overwrite) continue;

                    string speakerId = line.speaker != null ? line.speaker.characterId : null;
                    if (speakerId != entry.speaker)
                    {
                        Debug.LogWarning($"[VoiceLineLinker] {asset.name} line {i + 1}: clip {entry.clip.name} is for '{entry.speaker}' but the line's speaker is '{speakerId}'. Skipped; check the script order.", asset);
                        continue;
                    }

                    if (line.voiceClip == entry.clip) continue;
                    line.voiceClip = entry.clip;
                    changed = true;
                    linked++;
                }

                if (changed) EditorUtility.SetDirty(asset);
            }

            if (linked > 0) AssetDatabase.SaveAssets();
            if (log) Debug.Log($"[VoiceLineLinker] Linked {linked} voice clip(s).");
            return linked;
        }

        private static Dictionary<string, Dictionary<int, (AudioClip clip, string speaker)>> FindVoiceClips()
        {
            var result = new Dictionary<string, Dictionary<int, (AudioClip, string)>>();
            foreach (string guid in AssetDatabase.FindAssets("VO_ t:AudioClip"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var match = ClipName.Match(System.IO.Path.GetFileNameWithoutExtension(path));
                if (!match.Success) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;

                string dialogue = match.Groups["dialogue"].Value;
                if (!result.TryGetValue(dialogue, out var byIndex))
                    result[dialogue] = byIndex = new Dictionary<int, (AudioClip, string)>();
                byIndex[int.Parse(match.Groups["index"].Value)] = (clip, match.Groups["speaker"].Value);
            }
            return result;
        }

        /// <summary>Links missing clips after dialogue assets or VO clips are imported.</summary>
        private class Postprocessor : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (string path in imported)
                {
                    string file = System.IO.Path.GetFileName(path);
                    if (file.StartsWith("DLG_") || file.StartsWith("VO_"))
                    {
                        EditorApplication.delayCall -= LinkQuietly;
                        EditorApplication.delayCall += LinkQuietly;
                        return;
                    }
                }
            }

            private static void LinkQuietly()
            {
                int n = Link(overwrite: false, log: false);
                if (n > 0) Debug.Log($"[VoiceLineLinker] Linked {n} voice clip(s) to Chapter 1 dialogue.");
            }
        }
    }
}
