using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Upgrades saves written by older builds. Each step takes a save at version N and returns version N+1.
    /// Example for a future change:
    /// <code>
    /// { 1, data => { data.checkpointId ??= "start"; return data; } },   // v1 -> v2
    /// </code>
    /// </summary>
    public static class SaveMigrator
    {
        private static readonly Dictionary<int, Func<SaveData, SaveData>> Steps = new Dictionary<int, Func<SaveData, SaveData>>
        {
            // No migrations yet: version 1 is the first released format.
        };

        public static bool TryMigrate(SaveData data)
        {
            if (data == null) return false;

            if (data.version > SaveData.CurrentVersion)
            {
                Debug.LogError($"[Save] Save version {data.version} is newer than this build supports ({SaveData.CurrentVersion}).");
                return false;
            }

            while (data.version < SaveData.CurrentVersion)
            {
                if (!Steps.TryGetValue(data.version, out var step))
                {
                    Debug.LogError($"[Save] No migration step from version {data.version}.");
                    return false;
                }
                int from = data.version;
                data = step(data);
                data.version = from + 1;
            }
            return true;
        }
    }
}
