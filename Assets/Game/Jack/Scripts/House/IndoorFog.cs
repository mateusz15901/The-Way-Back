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
        private ParticleSystem _mist;
        private ParticleSystem.Particle[] _buffer;

        /// <summary>Set by the builder: the house volume (world space), and the outdoor fog density.</summary>
        public void Configure(Bounds houseBounds, float outdoor)
        {
            house = houseBounds;
            outdoorDensity = outdoor;
        }

        private void Start()
        {
            var go = GameObject.Find("Ground Mist");
            if (go != null) _mist = go.GetComponent<ParticleSystem>();
        }

        /// <summary>The drifting ground-mist sheets are world-space particles that float through walls: any sheet inside (or touching) the house is removed.</summary>
        private void LateUpdate()
        {
            if (_mist == null) return;
            int max = _mist.main.maxParticles;
            if (_buffer == null || _buffer.Length < max) _buffer = new ParticleSystem.Particle[max];
            int n = _mist.GetParticles(_buffer);
            var zone = house; zone.Expand(3f);
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                if (_buffer[i].remainingLifetime > 0f && zone.Contains(_buffer[i].position)) { _buffer[i].remainingLifetime = 0f; changed = true; }
            }
            if (changed) _mist.SetParticles(_buffer, n);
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
