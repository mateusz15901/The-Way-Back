using System.Collections;
using UnityEngine;
using TheWayBack.Chapter01;

namespace TheWayBack.Menu
{
    /// <summary>
    /// Slow, endless walk down the dark forest road behind the menu: the camera follows a generated
    /// <see cref="RoadPath"/> at walking pace with a faint sway, and when the road runs out it fades through
    /// black and starts again. Purely cosmetic; nothing here touches game state.
    /// </summary>
    public class MenuCameraDrift : MonoBehaviour
    {
        [SerializeField] private RoadPath road;
        [SerializeField] private float startDistance = 30f;
        [SerializeField, Tooltip("Metres per second.")] private float speed = 0.85f;
        [SerializeField, Tooltip("Metres from the road centre line; negative is the left (verge) side.")]
        private float lateral = -2.1f;
        [SerializeField] private float height = 1.5f;
        [SerializeField, Tooltip("The road is left this far before the end, then the scene fades and loops.")]
        private float endMargin = 60f;
        [SerializeField, Tooltip("Black overlay used to hide the loop restart (optional).")] private CanvasGroup loopCover;

        private float _distance;
        private float _time;
        private bool _looping;

        /// <summary>Distance along the road of the camera, for effects that follow it (the passing headlights).</summary>
        public float Distance => _distance;

        private void Start()
        {
            _distance = startDistance;
            Place(0f);
        }

        private void Update()
        {
            if (road == null || _looping) return;
            float dt = Time.unscaledDeltaTime;
            _time += dt;
            _distance += speed * dt;
            Place(_time);
            if (_distance > road.Length - endMargin) StartCoroutine(Restart());
        }

        private void Place(float t)
        {
            if (road == null) return;
            Vector3 position = road.Position(_distance) + road.Right(_distance) * lateral;
            // Footfall: a tiny vertical rhythm and side sway at roughly a slow walking cadence.
            position.y += height + Mathf.Sin(t * 3.4f) * 0.012f;
            position += road.Right(_distance) * (Mathf.Sin(t * 1.7f) * 0.03f);

            Vector3 ahead = road.Position(_distance + 14f) - road.Position(_distance - 1f);
            ahead.y *= 0.4f;
            Quaternion look = Quaternion.LookRotation(ahead.normalized, Vector3.up);
            // Looks a little towards the trees on the right, drifting slowly, like someone checking the dark.
            float yaw = 7f + Mathf.Sin(t * 0.21f) * 6f;
            float pitch = Mathf.Sin(t * 0.17f + 1f) * 1.4f - 1f;
            transform.SetPositionAndRotation(position, look * Quaternion.Euler(pitch, yaw, Mathf.Sin(t * 0.3f) * 0.4f));
        }

        private IEnumerator Restart()
        {
            _looping = true;
            yield return Fade(0f, 1f, 2.5f);
            _distance = startDistance;
            _time = 0f;
            Place(0f);
            yield return Fade(1f, 0f, 2.5f);
            _looping = false;
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            if (loopCover == null) { yield return new WaitForSecondsRealtime(seconds); yield break; }
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                loopCover.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            loopCover.alpha = to;
        }
    }
}
