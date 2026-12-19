using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// The night mist belongs between the trees, not in the living room. Fog in Unity is global, so this watches the player camera: inside the
    /// house footprint the fog thins to almost nothing, outside it comes back, with a short ease so walking through a door does not pop.
    /// The footprint and the outdoor density are set by the scene builder.
    /// </summary>
    public class IndoorFog : MonoBehaviour
    {
        [SerializeField] private Bounds house = new Bounds(Vector3.zero, new Vector3(12f, 12f, 12f));
        [SerializeField] private float outdoorDensity = 0.024f;
        [SerializeField] private float indoorDensity = 0.0015f;
        [SerializeField] private float easePerSecond = 1.8f;

        private float _amount = 1f;   // 1 outdoors, 0 indoors

        /// <summary>Set by the builder: the house volume (world space), and the outdoor fog density.</summary>
        public void Configure(Bounds houseBounds, float outdoor)
        {
            house = houseBounds;
            outdoorDensity = outdoor;
        }

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            bool inside = house.Contains(cam.transform.position);
            _amount = Mathf.MoveTowards(_amount, inside ? 0f : 1f, easePerSecond * Time.deltaTime);
            RenderSettings.fogDensity = Mathf.Lerp(indoorDensity, outdoorDensity, _amount);
        }

        private void OnDisable() => RenderSettings.fogDensity = outdoorDensity;
    }
}
