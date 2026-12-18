using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Car scene trick: the car stays still and the road/verge tiles move past it, wrapping around.
    /// Avoids physics and floating-point drift for a long scripted drive. Children are the repeating tiles,
    /// laid out along +Z, each tileLength long.
    /// </summary>
    public class ScrollingRoad : MonoBehaviour
    {
        [SerializeField, Tooltip("Metres per second. ~17 m/s is about 40 mph.")]
        private float speed = 17f;
        [SerializeField] private float tileLength = 40f;

        public float Speed { get => speed; set => speed = value; }

        private void Update()
        {
            int count = transform.childCount;
            if (count == 0) return;
            float wrapDistance = tileLength * count;
            for (int i = 0; i < count; i++)
            {
                Transform tile = transform.GetChild(i);
                Vector3 p = tile.localPosition;
                p.z -= speed * Time.deltaTime;
                if (p.z < -tileLength) p.z += wrapDistance;
                tile.localPosition = p;
            }
        }
    }
}
