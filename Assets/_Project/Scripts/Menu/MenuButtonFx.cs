using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheWayBack.Menu
{
    /// <summary>
    /// Hover / focus animation for a menu entry (a Button, an option row or a slider): the label brightens and
    /// slides right, a thin accent line draws in from the left, and a soft glow fades up. Works for mouse and
    /// keyboard/gamepad alike (pointer-over selects the entry, so there is only ever one highlighted entry).
    /// Plays hover and click sounds through <see cref="MenuAudio"/>.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
        IPointerClickHandler, ISubmitHandler
    {
        [SerializeField] private Text label;
        [SerializeField] private RectTransform accentLine;
        [SerializeField] private Image glow;
        [SerializeField] private Color normalColor = new Color(0.62f, 0.61f, 0.58f);
        [SerializeField] private Color highlightColor = new Color(0.96f, 0.94f, 0.9f);
        [SerializeField] private float slide = 16f;
        [SerializeField] private float speed = 11f;
        [SerializeField] private float glowAlpha = 0.07f;
        [SerializeField] private bool playClick = true;

        private Selectable _selectable;
        private Vector2 _labelHome;
        private bool _pointerOver, _selected, _wasHighlighted;
        private float _t;

        private bool Highlighted => _pointerOver || _selected;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            if (label != null) _labelHome = label.rectTransform.anchoredPosition;
            Apply(0f);
        }

        private void OnEnable()
        {
            _pointerOver = _selected = _wasHighlighted = false;
            _t = 0f;
            Apply(0f);
        }

        private void Update()
        {
            bool highlighted = Highlighted && _selectable != null && _selectable.IsInteractable();
            if (highlighted && !_wasHighlighted) MenuAudio.PlayHover();
            _wasHighlighted = highlighted;

            float target = highlighted ? 1f : 0f;
            if (Mathf.Approximately(_t, target)) return;
            _t = Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime * speed);
            Apply(Mathf.SmoothStep(0f, 1f, _t));
        }

        private void Apply(float k)
        {
            if (label != null)
            {
                label.color = Color.Lerp(normalColor, highlightColor, k);
                label.rectTransform.anchoredPosition = _labelHome + new Vector2(slide * k, 0f);
            }
            if (accentLine != null) accentLine.localScale = new Vector3(k, 1f, 1f);
            if (glow != null) glow.color = new Color(1f, 1f, 1f, glowAlpha * k);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _pointerOver = true;
            // Hovering moves keyboard focus too, so two entries never look highlighted at once.
            if (_selectable != null && _selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnPointerExit(PointerEventData eventData) => _pointerOver = false;
        public void OnSelect(BaseEventData eventData) => _selected = true;
        public void OnDeselect(BaseEventData eventData) => _selected = false;

        public void OnPointerClick(PointerEventData eventData) { if (playClick && _selectable.IsInteractable()) MenuAudio.PlayClick(); }
        public void OnSubmit(BaseEventData eventData) { if (playClick && _selectable.IsInteractable()) MenuAudio.PlayClick(); }
    }
}
