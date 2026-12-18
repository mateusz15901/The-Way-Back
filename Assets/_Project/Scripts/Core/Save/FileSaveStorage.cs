using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Stores saves as files in a folder (by default Application.persistentDataPath/Saves).
    /// Writes are atomic: data goes to a temp file first and then replaces the old save,
    /// keeping the previous version as a ".bak" so a crash or power cut never leaves a corrupt save.
    /// </summary>
    public class FileSaveStorage : ISaveStorage
    {
        private const string Extension = ".sav";
        private const string TempExtension = ".tmp";
        private const string BackupExtension = ".bak";

        private readonly string _root;

        public FileSaveStorage(string rootDirectory)
        {
            _root = rootDirectory;
            Directory.CreateDirectory(_root);
        }

        public string RootDirectory => _root;

        private string PathFor(string key) => Path.Combine(_root, key + Extension);

        public bool Exists(string key) => File.Exists(PathFor(key)) || File.Exists(PathFor(key) + BackupExtension);

        public bool TryRead(string key, out string contents)
        {
            contents = null;
            string path = PathFor(key);
            try
            {
                if (File.Exists(path))
                {
                    contents = File.ReadAllText(path);
                    if (!string.IsNullOrWhiteSpace(contents)) return true;
                }

                string backup = path + BackupExtension;
                if (File.Exists(backup))
                {
                    Debug.LogWarning($"[Save] '{key}' missing or empty, falling back to backup.");
                    contents = File.ReadAllText(backup);
                    return !string.IsNullOrWhiteSpace(contents);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Failed to read '{key}': {e.Message}");
            }
            return false;
        }

        public void Write(string key, string contents)
        {
            string path = PathFor(key);
            string temp = path + TempExtension;
            string backup = path + BackupExtension;

            File.WriteAllText(temp, contents);

            if (File.Exists(path))
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Replace(temp, path, backup);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        public void Delete(string key)
        {
            string path = PathFor(key);
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + BackupExtension)) File.Delete(path + BackupExtension);
        }

        public IEnumerable<string> Keys()
        {
            if (!Directory.Exists(_root)) yield break;
            foreach (string file in Directory.GetFiles(_root, "*" + Extension))
                yield return Path.GetFileNameWithoutExtension(file);
        }
    }

    /// <summary>In-memory storage, used by tests and handy for "no saving" debug runs.</summary>
    public class InMemorySaveStorage : ISaveStorage
    {
        private readonly Dictionary<string, string> _files = new Dictionary<string, string>();

        public bool Exists(string key) => _files.ContainsKey(key);
        public bool TryRead(string key, out string contents) => _files.TryGetValue(key, out contents);
        public void Write(string key, string contents) => _files[key] = contents;
        public void Delete(string key) => _files.Remove(key);
        public IEnumerable<string> Keys() => _files.Keys;
    }

    public class JsonSaveSerializer : ISaveSerializer
    {
        private readonly bool _prettyPrint;

        public JsonSaveSerializer(bool prettyPrint = false) { _prettyPrint = prettyPrint; }

        public string Serialize(SaveData data) => JsonUtility.ToJson(data, _prettyPrint);

        public SaveData Deserialize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            return JsonUtility.FromJson<SaveData>(text);
        }
    }
}
