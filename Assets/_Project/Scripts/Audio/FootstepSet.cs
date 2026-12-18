using UnityEngine;

namespace TheWayBack.Audio
{
    /// <summary>Footstep clips for one surface (concrete, wood, carpet, gravel, hospital lino...).</summary>
    [CreateAssetMenu(menuName = "The Way Back/Audio/Footstep Set", fileName = "Footsteps_")]
    public class FootstepSet : ScriptableObject
    {
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 0.5f;
        public Vector2 pitchRange = new Vector2(0.93f, 1.07f);

        private int _lastIndex = -1;

        /// <summary>Random clip that never repeats the previous one (repetition is the first thing players notice).</summary>
        public AudioClip Next()
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            int index;
            do index = Random.Range(0, clips.Length); while (index == _lastIndex);
            _lastIndex = index;
            return clips[index];
        }
    }
}
