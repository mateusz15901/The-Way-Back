using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Engine-independent save slot logic (no MonoBehaviour, so it is unit-testable).
    /// Slot 0 is the autosave; slots 1..ManualSlotCount are manual saves.
    /// </summary>
    public class SaveSystem
    {
        public const int AutosaveSlot = 0;
        public const int ManualSlotCount = 3;

        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;

        public SaveSystem(ISaveStorage storage, ISaveSerializer serializer = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer ?? new JsonSaveSerializer();
        }

        public static string KeyForSlot(int slot) => slot == AutosaveSlot ? "autosave" : $"slot_{slot}";

        public static IEnumerable<int> AllSlots()
        {
            yield return AutosaveSlot;
            for (int i = 1; i <= ManualSlotCount; i++) yield return i;
        }

        public bool HasSave(int slot) => _storage.Exists(KeyForSlot(slot));

        public bool HasAnySave()
        {
            foreach (int slot in AllSlots())
                if (HasSave(slot)) return true;
            return false;
        }

        public void Save(int slot, SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            data.version = SaveData.CurrentVersion;
            data.savedAtUtcTicks = DateTime.UtcNow.Ticks;
            _storage.Write(KeyForSlot(slot), _serializer.Serialize(data));
        }

        public bool TryLoad(int slot, out SaveData data)
        {
            data = null;
            if (!_storage.TryRead(KeyForSlot(slot), out string text)) return false;

            try
            {
                data = _serializer.Deserialize(text);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Slot {slot} is corrupt: {e.Message}");
                data = null;
                return false;
            }

            if (data == null || !SaveMigrator.TryMigrate(data))
            {
                data = null;
                return false;
            }
            return true;
        }

        /// <summary>Finds the most recently written save across all slots (used by "Continue").</summary>
        public bool TryLoadMostRecent(out int slot, out SaveData data)
        {
            slot = -1;
            data = null;
            foreach (int candidate in AllSlots())
            {
                if (!TryLoad(candidate, out var loaded)) continue;
                if (data == null || loaded.savedAtUtcTicks > data.savedAtUtcTicks)
                {
                    data = loaded;
                    slot = candidate;
                }
            }
            return data != null;
        }

        public void Delete(int slot) => _storage.Delete(KeyForSlot(slot));
    }
}
