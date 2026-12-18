using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Gives a GameObject a stable id and collects the state of every <see cref="ISaveable"/> on it.
    /// Ids are generated automatically in the editor. If you duplicate objects, run
    /// Tools > The Way Back > Fix Duplicate Save IDs.
    /// </summary>
    [DisallowMultipleComponent]
    public class SaveableEntity : MonoBehaviour
    {
        [SerializeField, Tooltip("Unique within the scene. Generated automatically; don't edit by hand unless you mean it.")]
        private string id;

        private static readonly List<SaveableEntity> ActiveEntities = new List<SaveableEntity>();

        public static IReadOnlyList<SaveableEntity> Active => ActiveEntities;

        public string Id => id;

        [Serializable]
        private class ComponentStates
        {
            public List<SaveEntry> components = new List<SaveEntry>();
        }

        private void OnEnable() => ActiveEntities.Add(this);
        private void OnDisable() => ActiveEntities.Remove(this);

        public string CaptureState()
        {
            var states = new ComponentStates();
            foreach (var saveable in GetComponents<ISaveable>())
            {
                states.components.Add(new SaveEntry
                {
                    key = saveable.GetType().FullName,
                    json = saveable.CaptureState()
                });
            }
            return JsonUtility.ToJson(states);
        }

        public void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            var states = JsonUtility.FromJson<ComponentStates>(json);
            if (states?.components == null) return;

            foreach (var saveable in GetComponents<ISaveable>())
            {
                string key = saveable.GetType().FullName;
                var entry = states.components.Find(e => e.key == key);
                if (entry != null) saveable.RestoreState(entry.json);
            }
        }

        public void RegenerateId() => id = Guid.NewGuid().ToString("N");

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Prefab assets keep an empty id; each placed instance gets its own.
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return;
            if (!string.IsNullOrEmpty(id)) return;
            RegenerateId();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveEntities.Clear();
    }
}
