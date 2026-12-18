using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Menu
{
    /// <summary>Shows a Slider's value as text next to it (percentage, multiplier or degrees).</summary>
    [RequireComponent(typeof(Text))]
    public class SliderValueLabel : MonoBehaviour
    {
        public enum Format { Percent, Multiplier, Degrees }

        [SerializeField] private Slider slider;
        [SerializeField] private Format format = Format.Percent;

        private Text _text;

        private void Awake()
        {
            _text = GetComponent<Text>();
            if (slider != null) slider.onValueChanged.AddListener(Show);
        }

        private void OnEnable()
        {
            if (slider != null) Show(slider.value);
        }

        private void Show(float value)
        {
            if (_text == null) _text = GetComponent<Text>();
            switch (format)
            {
                case Format.Multiplier: _text.text = value.ToString("0.0") + "x"; break;
                case Format.Degrees: _text.text = Mathf.RoundToInt(value) + "°"; break;
                default: _text.text = Mathf.RoundToInt(value * 100f) + "%"; break;
            }
        }
    }
}
