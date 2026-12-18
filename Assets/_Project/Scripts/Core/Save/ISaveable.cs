namespace TheWayBack.Core.Save
{
    /// <summary>
    /// Implement on any component whose state should persist (doors, pickups, the player...).
    /// The GameObject also needs a <see cref="SaveableEntity"/>, which gives it a stable unique id.
    ///
    /// Typical implementation:
    /// <code>
    /// [System.Serializable] struct State { public bool open; }
    /// public string CaptureState() => JsonUtility.ToJson(new State { open = _isOpen });
    /// public void RestoreState(string json) { var s = JsonUtility.FromJson&lt;State&gt;(json); SetOpen(s.open, instant: true); }
    /// </code>
    /// </summary>
    public interface ISaveable
    {
        string CaptureState();
        void RestoreState(string json);
    }
}
