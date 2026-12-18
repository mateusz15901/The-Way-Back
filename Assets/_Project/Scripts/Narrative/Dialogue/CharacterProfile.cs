using UnityEngine;

namespace TheWayBack.Narrative
{
    /// <summary>A speaking character: name shown in subtitles and subtitle colour.</summary>
    [CreateAssetMenu(menuName = "The Way Back/Narrative/Character", fileName = "Character_")]
    public class CharacterProfile : ScriptableObject
    {
        public string characterId = "character";
        public string displayName = "Character";
        public Color subtitleColor = Color.white;

        [Tooltip("Hide the speaker name in subtitles (e.g. unseen radio chatter).")]
        public bool hideNameInSubtitles;
    }
}
