using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using TheWayBack.Core.Flow;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Unity-side bridge to <see cref="SaveSystem"/>. Lives on the Systems prefab.
    ///
    /// World state model: every <see cref="SaveableEntity"/> in a scene is captured into an in-memory
    /// "world state" dictionary keyed "scene/id" whenever the player leaves that scene. Saving writes that
    /// dictionary plus the current scene, so state from earlier chapters is never lost.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Sub-folder of Application.persistentDataPath.")]
        private string saveFolder = "Saves";

        [SerializeField] private bool prettyPrintJson = true;

        private SaveSystem _system;
        private readonly Dictionary<string, string> _world = new Dictionary<string, string>();

        public string SaveDirectory { get; private set; }

        private void Awake()
        {
            SaveDirectory = Path.Combine(Application.persistentDataPath, saveFolder);
            _system = new SaveSystem(new FileSaveStorage(SaveDirectory), new JsonSaveSerializer(prettyPrintJson));
            Services.Register(this);
        }

        private void OnDestroy() => Services.Unregister(this);

        public bool HasAnySave() => _system.HasAnySave();
        public bool HasSave(int slot) => _system.HasSave(slot);
        public bool TryLoad(int slot, out SaveData data) => _system.TryLoad(slot, out data);
        public bool TryLoadMostRecent(out int slot, out SaveData data) => _system.TryLoadMostRecent(out slot, out data);
        public void DeleteSlot(int slot) => _system.Delete(slot);

        public void Autosave(string checkpointId = null) => SaveToSlot(SaveSystem.AutosaveSlot, checkpointId);

        public bool SaveToSlot(int slot, string checkpointId = null)
        {
            var flow = Services.Get<GameFlowManager>();
            if (flow == null || !flow.InGame)
            {
                Debug.LogWarning("[Save] Nothing to save: not currently in a chapter.");
                return false;
            }

            CaptureSceneToWorldState();

            var data = new SaveData
            {
                chapterId = flow.CurrentChapter.chapterId,
                segmentId = flow.CurrentSegment.segmentId,
                sceneName = flow.CurrentSegment.sceneName,
                displayTitle = flow.CurrentSegment.displayTitle,
                checkpointId = checkpointId,
                playTimeSeconds = flow.PlayTimeSeconds,
                story = flow.Story.ToData(),
                world = new List<SaveEntry>()
            };
            foreach (var pair in _world) data.world.Add(new SaveEntry { key = pair.Key, json = pair.Value });

            try
            {
                _system.Save(slot, data);
            }
            catch (IOException e)
            {
                Debug.LogError($"[Save] Could not write slot {slot}: {e.Message}");
                return false;
            }

            EventBus<GameSaved>.Raise(new GameSaved(slot));
            return true;
        }

        // ---------------------------------------------------------------- world state

        public void ClearWorldState() => _world.Clear();

        public void SetWorldState(List<SaveEntry> entries)
        {
            _world.Clear();
            if (entries == null) return;
            foreach (var entry in entries) _world[entry.key] = entry.json;
        }

        /// <summary>Copies the state of every active SaveableEntity in the loaded scene(s) into the world state.</summary>
        public void CaptureSceneToWorldState()
        {
            foreach (var entity in SaveableEntity.Active)
            {
                if (string.IsNullOrEmpty(entity.Id)) continue;
                _world[KeyFor(entity)] = entity.CaptureState();
            }
        }

        /// <summary>Applies remembered state to the entities of the newly loaded scene.</summary>
        public void RestoreSceneFromWorldState()
        {
            // Copy: restoring can enable/disable objects, which edits the Active list.
            var entities = new List<SaveableEntity>(SaveableEntity.Active);
            foreach (var entity in entities)
            {
                if (string.IsNullOrEmpty(entity.Id)) continue;
                if (_world.TryGetValue(KeyFor(entity), out string json)) entity.RestoreState(json);
            }
        }

        private static string KeyFor(SaveableEntity entity)
        {
            Scene scene = entity.gameObject.scene;
            return scene.name + "/" + entity.Id;
        }
    }
}
