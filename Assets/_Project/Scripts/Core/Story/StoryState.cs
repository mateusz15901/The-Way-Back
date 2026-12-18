using System;
using System.Collections.Generic;

namespace TheWayBack.Core
{
    /// <summary>
    /// Global narrative state that persists across scenes and chapters:
    /// boolean flags ("ch01.police_interview_done") and integer counters ("ch01.notes_read").
    /// Inventory items are stored here too, as "item.&lt;id&gt;" flags (see Inventory in the Interaction assembly).
    ///
    /// Naming convention: "&lt;chapter&gt;.&lt;subject&gt;_&lt;fact&gt;", lower case, e.g. "ch01.jack_reported_missing".
    /// </summary>
    public class StoryState
    {
        private readonly HashSet<string> _flags = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _counters = new Dictionary<string, int>(StringComparer.Ordinal);

        public event Action<string, bool> FlagChanged;
        public event Action<string, int> CounterChanged;

        public bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && _flags.Contains(flag);

        public void SetFlag(string flag, bool value = true)
        {
            if (string.IsNullOrEmpty(flag)) return;
            bool changed = value ? _flags.Add(flag) : _flags.Remove(flag);
            if (changed) FlagChanged?.Invoke(flag, value);
        }

        public int GetCounter(string key) => _counters.TryGetValue(key, out var v) ? v : 0;

        public void SetCounter(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (_counters.TryGetValue(key, out var current) && current == value) return;
            _counters[key] = value;
            CounterChanged?.Invoke(key, value);
        }

        public void AddToCounter(string key, int delta) => SetCounter(key, GetCounter(key) + delta);

        public IEnumerable<string> Flags => _flags;

        public void Clear()
        {
            _flags.Clear();
            _counters.Clear();
        }

        public StoryStateData ToData()
        {
            var data = new StoryStateData();
            data.flags.AddRange(_flags);
            foreach (var pair in _counters)
                data.counters.Add(new StoryCounter { key = pair.Key, value = pair.Value });
            return data;
        }

        public void LoadFrom(StoryStateData data)
        {
            Clear();
            if (data == null) return;
            foreach (var flag in data.flags) _flags.Add(flag);
            foreach (var counter in data.counters) _counters[counter.key] = counter.value;
        }
    }

    [Serializable]
    public class StoryStateData
    {
        public List<string> flags = new List<string>();
        public List<StoryCounter> counters = new List<StoryCounter>();
    }

    [Serializable]
    public class StoryCounter
    {
        public string key;
        public int value;
    }
}
