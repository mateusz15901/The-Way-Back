using UnityEngine;
using UnityEngine.UI;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Tints the whole screen faintly red or blue in step with a set of emergency lights, so the strobe still reads
    /// when the player's view is blurred or half closed (Blake coming round at the roadside). Reads the lights'
    /// intensity every frame, so it follows whatever drives them (for example an EmergencyLightFlasher) without
    /// knowing about it. Put it on a full-screen UI Image below the eyelid and fader UI.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class EmergencyLightWash : MonoBehaviour
    {
        [SerializeField] private Light[] redLights;
        [SerializeField] private Light[] blueLights;
        [SerializeField, Min(0.01f), Tooltip("Light intensity that counts as fully on.")] private float referenceIntensity = 6f;
        [SerializeField] private Color red = new Color(1f, 0.08f, 0.05f);
        [SerializeField] private Color blue = new Color(0.1f, 0.25f, 1f);
        [SerializeField, Range(0f, 0.5f), Tooltip("Screen tint at full strength.")] private float maxAlpha = 0.12f;
        [SerializeField, Min(0f), Tooltip("Seconds to fade after a flash (LED bars are near instant, eyes are not).")]
        private float release = 0.09f;

        private Image _image;
        private float _red, _blue;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _image.raycastTarget = false;
        }

        private void LateUpdate()
        {
            _red = Follow(_red, Level(redLights));
            _blue = Follow(_blue, Level(blueLights));
            float total = _red + _blue;
            if (total <= 0.001f)
            {
                _image.color = Color.clear;
                return;
            }
            var color = (red * _red + blue * _blue) / total;
            color.a = Mathf.Clamp01(Mathf.Max(_red, _blue)) * maxAlpha;
            _image.color = color;
        }

        private float Level(Light[] lights)
        {
            float level = 0f;
            if (lights == null) return level;
            foreach (var l in lights)
                if (l != null && l.isActiveAndEnabled) level = Mathf.Max(level, l.intensity / referenceIntensity);
            return Mathf.Clamp01(level);
        }

        private float Follow(float current, float target)
        {
            if (target >= current || release <= 0f) return target;
            return Mathf.MoveTowards(current, target, Time.deltaTime / release);
        }
    }
}
