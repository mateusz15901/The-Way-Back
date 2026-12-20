using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace TheWayOut.Jack.EditorTools
{
    /// <summary>
    /// Batch-mode helpers for checking scene 07 without opening the editor by hand:
    /// <c>Unity.exe -batchmode -projectPath ... -executeMethod TheWayOut.Jack.EditorTools.EscapeCheckBatch.Rebuild -logFile ...</c>
    /// regenerates the placeholder prefabs and scenes (same as the Rebuild menu item, without its dialog).
    /// </summary>
    public static class EscapeCheckBatch
    {
        public static void Rebuild()
        {
            try
            {
                var t = Type.GetType("TheWayBack.EditorTools.ProjectSetup, TheWayBack.Editor");
                if (t == null) { Debug.LogError("[EscapeCheck] ProjectSetup type not found"); EditorApplication.Exit(2); return; }
                var m = t.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static);
                m.Invoke(null, new object[] { false, true });
                AssetDatabase.SaveAssets();
                Debug.Log("[EscapeCheck] Rebuild finished");
            }
            catch (Exception e) { Debug.LogError("[EscapeCheck] Rebuild failed: " + e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}
