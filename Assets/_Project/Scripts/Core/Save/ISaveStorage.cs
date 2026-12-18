using System.Collections.Generic;

namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Where save files physically live. The default is <see cref="FileSaveStorage"/>.
    /// A Steam Cloud / platform implementation can be dropped in later without touching gameplay code.
    /// </summary>
    public interface ISaveStorage
    {
        bool Exists(string key);
        bool TryRead(string key, out string contents);
        void Write(string key, string contents);
        void Delete(string key);
        IEnumerable<string> Keys();
    }

    /// <summary>Converts SaveData to and from text.</summary>
    public interface ISaveSerializer
    {
        string Serialize(SaveData data);
        SaveData Deserialize(string text);
    }
}
