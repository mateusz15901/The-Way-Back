using UnityEngine;

namespace TheWayOut.Blake.Audio
{
    /// <summary>
    /// Marker: <see cref="VoiceMix"/> leaves AudioSources on this GameObject alone (no ducking under dialogue).
    /// Use it for sounds that must stay clear while someone talks, like a phone ringing in the room.
    /// </summary>
    public class VoiceMixExempt : MonoBehaviour
    {
    }
}
