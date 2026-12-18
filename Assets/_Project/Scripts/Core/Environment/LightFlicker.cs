using UnityEngine;

namespace TheWayBack.Core.Environment
{
    /// <summary>
    /// Irregular flicker for failing fluorescent tubes and bare bulbs. Optionally drives an emissive
    /// renderer so the fitting itself dims with the light.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f), Tooltip("0 = steady, 1 = constantly failing.")]
        private float instability = 0.15f;
        [SerializeField] private float minIntensityFactor = 0.2f;
        [SerializeField] private Renderer emissiveRenderer;
        [SerializeField] private Color emissionColor = Color.white;

        private Light _light;
        private float _baseIntensity;
        private float _nextChange;
        private float _target = 1f;
        private float _current = 1f;
        private MaterialPropertyBlock _block;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            if (Time.time >= _nextChange)
            {
                bool dropout = Random.value < instability;
                _target = dropout ? Random.Range(minIntensityFactor, 0.7f) : Random.Range(0.93f, 1f);
                _nextChange = Time.time + (dropout ? Random.Range(0.03f, 0.12f) : Random.Range(0.1f, 1.5f));
            }
            _current = Mathf.Lerp(_current, _target, 35f * Time.deltaTime);
            _light.intensity = _baseIntensity * _current;

            if (emissiveRenderer != null)
            {
                emissiveRenderer.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, emissionColor * _current);
                emissiveRenderer.SetPropertyBlock(_block);
            }
        }
    }
}
