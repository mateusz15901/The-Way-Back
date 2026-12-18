using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheWayBack.Menu
{
    /// <summary>
    /// A "‹ value ›" settings row: Left/Right (keyboard, d-pad) or a click on the left/right half steps through
    /// the options, wrapping round. It is a Selectable so Up/Down navigation and hover highlighting work.
    /// Call <see cref="SetOptions"/> then listen to <see cref="IndexChanged"/>.
    /// </summary>
    public class OptionRow : Selectable, IPointerClickHandler, ISubmitHandler
    {
        [SerializeField] private Text valueLabel;
        [SerializeField, Tooltip("Options when none are supplied from code (Off / On rows).")]
        private string[] defaultOptions = new string[0];

        private readonly List<string> _options = new List<string>();
        private int _index;

        /// <summary>Raised when the player changes the selection (not when set from code).</summary>
        public event Action<int> IndexChanged;

        public int Index => _index;
        public int Count => _options.Count;

        protected override void Awake()
        {
            base.Awake();
            if (_options.Count == 0 && defaultOptions != null) _options.AddRange(defaultOptions);
            Refresh();
        }

        /// <summary>Replaces the options and selects 'index' without raising <see cref="IndexChanged"/>.</summary>
        public void SetOptions(IList<string> options, int index)
        {
            _options.Clear();
            _options.AddRange(options);
            SetIndex(index);
        }

        /// <summary>Selects an option without raising <see cref="IndexChanged"/>.</summary>
        public void SetIndex(int index)
        {
            _index = _options.Count == 0 ? 0 : Mathf.Clamp(index, 0, _options.Count - 1);
            Refresh();
        }

        public void Step(int direction)
        {
            if (_options.Count == 0 || !IsInteractable()) return;
            _index = (_index + direction + _options.Count) % _options.Count;
            Refresh();
            TheWayBack.Menu.MenuAudio.PlayHover();
            IndexChanged?.Invoke(_index);
        }

        private void Refresh()
        {
            if (valueLabel != null) valueLabel.text = _options.Count == 0 ? string.Empty : _options[_index];
        }

        public override void OnMove(AxisEventData eventData)
        {
            switch (eventData.moveDir)
            {
                case MoveDirection.Left: Step(-1); break;
                case MoveDirection.Right: Step(1); break;
                default: base.OnMove(eventData); break;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            var rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, eventData.position, eventData.pressEventCamera, out var local);
            // Clicking the left half of the value area steps back; anywhere else steps forward.
            bool left = valueLabel != null
                ? local.x < valueLabel.transform.localPosition.x
                : local.x < 0f;
            Step(left ? -1 : 1);
        }

        public void OnSubmit(BaseEventData eventData) => Step(1);
    }
}
