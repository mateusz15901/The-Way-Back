using UnityEngine;

namespace TheWayBack.Player
{
    /// <summary>
    /// Subtle procedural head motion: walking bob plus slow idle breathing.
    /// Sits on the "CameraBob" transform between CameraPivot and the camera. Keep values small: motion sickness
    /// is a real accessibility concern, so the settings menu should expose <see cref="intensity"/>.
    /// </summary>
    public class HeadBob : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField, Range(0f, 1f)] public float intensity = 1f;

        [Header("Walking")]
        [SerializeField] private float stepFrequency = 1.8f;  // cycles per second at walk speed
        [SerializeField] private float verticalAmplitude = 0.035f;
        [SerializeField] private float horizontalAmplitude = 0.02f;

        [Header("Idle breathing")]
        [SerializeField] private float breathingFrequency = 0.25f;
        [SerializeField] private float breathingAmplitude = 0.006f;

        private float _phase;
        private Vector3 _restPosition;

        private void Awake()
        {
            _restPosition = transform.localPosition;
            if (controller == null) controller = GetComponentInParent<FirstPersonController>();
        }

        private void LateUpdate()
        {
            float speed = controller != null && controller.IsGrounded ? controller.HorizontalVelocity.magnitude : 0f;
            float speedFactor = Mathf.Clamp01(speed / 1.9f);

            _phase += Time.deltaTime * stepFrequency * Mathf.Max(speedFactor, 0.0001f) * Mathf.PI * 2f;

            Vector3 walk = new Vector3(
                Mathf.Sin(_phase * 0.5f) * horizontalAmplitude,
                Mathf.Abs(Mathf.Sin(_phase * 0.5f)) * verticalAmplitude - verticalAmplitude * 0.5f,
                0f) * speedFactor;

            Vector3 breathing = new Vector3(0f, Mathf.Sin(Time.time * breathingFrequency * Mathf.PI * 2f) * breathingAmplitude, 0f);

            Vector3 target = _restPosition + (walk + breathing) * intensity;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, 12f * Time.deltaTime);
        }
    }
}
