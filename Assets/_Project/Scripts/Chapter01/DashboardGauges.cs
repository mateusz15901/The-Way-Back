using UnityEngine;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Drives the speedometer and rev counter needles from the car: speed from <see cref="CarOnRoad"/>, revs from
    /// <see cref="EngineSound"/> (so the needle jumps with the engine note when the wheels spin in the slide).
    /// Needles are pivots that turn about their local Z; 0° points straight up, positive is clockwise as the driver sees it.
    /// </summary>
    public class DashboardGauges : MonoBehaviour
    {
        [SerializeField] private CarOnRoad car;
        [SerializeField] private EngineSound engine;

        [Header("Speedometer")]
        [SerializeField] private Transform speedNeedle;
        [SerializeField] private float maxSpeedKmh = 200f;

        [Header("Rev counter")]
        [SerializeField] private Transform revNeedle;
        [SerializeField] private float maxRpm = 7000f;

        [Header("Needles")]
        [SerializeField, Tooltip("Needle angle at zero and at full scale, degrees clockwise from straight up.")]
        private Vector2 sweep = new Vector2(-125f, 125f);
        [SerializeField, Tooltip("How quickly the needles follow, higher is snappier.")] private float response = 6f;

        private float _speed, _rpm;

        private void LateUpdate()
        {
            float kmh = car != null ? car.Speed * 3.6f : 0f;
            float rpm = engine != null ? engine.Rpm : 0f;
            float k = 1f - Mathf.Exp(-response * Time.deltaTime);
            _speed = Mathf.Lerp(_speed, kmh, k);
            _rpm = Mathf.Lerp(_rpm, rpm, k * 1.5f);
            Point(speedNeedle, _speed / maxSpeedKmh);
            Point(revNeedle, _rpm / maxRpm);
        }

        private void Point(Transform needle, float fraction)
        {
            if (needle == null) return;
            float angle = Mathf.Lerp(sweep.x, sweep.y, Mathf.Clamp01(fraction));
            needle.localRotation = Quaternion.Euler(0f, 0f, -angle); // driver looks along +Z: negative Z turns clockwise
        }
    }
}
