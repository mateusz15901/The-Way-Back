using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TheWayBack.Menu
{
    /// <summary>
    /// Switches between the menu's full-screen layers (main, settings, credits) with a short cross-fade and a
    /// small upward drift, and gives keyboard/gamepad focus to each screen's first entry.
    /// Escape (or gamepad B) presses the current screen's Back button.
    /// Wire menu buttons to <see cref="Show"/> with the screen name.
    /// </summary>
    public class MenuScreenManager : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public string name;
            public CanvasGroup group;
            [Tooltip("Selected when the screen opens.")] public GameObject firstSelected;
            [Tooltip("Pressed by Escape / B. Leave empty on the main screen.")] public Button backButton;
        }

        [SerializeField] private Entry[] screens = new Entry[0];
        [SerializeField] private string startScreen = "Main";
        [SerializeField] private float fadeSeconds = 0.28f;
        [SerializeField] private float drift = 14f;

        private Entry _current;
        private Coroutine _switch;
        private readonly System.Collections.Generic.Dictionary<string, Vector2> _homes = new System.Collections.Generic.Dictionary<string, Vector2>();

        public string CurrentName => _current != null ? _current.name : null;

        private void Awake()
        {
            foreach (var s in screens)
            {
                if (s.group == null) continue;
                _homes[s.name] = ((RectTransform)s.group.transform).anchoredPosition;
                bool isStart = s.name == startScreen;
                s.group.gameObject.SetActive(isStart);
                s.group.alpha = isStart ? 1f : 0f;
                if (isStart) _current = s;
            }
        }

        private void Update()
        {
            if (_current == null || _current.backButton == null || _switch != null) return;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (back && _current.backButton.IsInteractable()) _current.backButton.onClick.Invoke();
        }

        /// <summary>Jumps straight to the named screen with no fade (used when a menu is reopened).</summary>
        public void ResetTo(string screenName)
        {
            if (_switch != null) { StopCoroutine(_switch); _switch = null; }
            foreach (var s in screens)
            {
                if (s.group == null) continue;
                bool on = s.name == screenName;
                s.group.gameObject.SetActive(on);
                s.group.alpha = on ? 1f : 0f;
                s.group.interactable = on;
                if (_homes.TryGetValue(s.name, out var home)) ((RectTransform)s.group.transform).anchoredPosition = home;
                if (on) _current = s;
            }
        }

        /// <summary>Fades to the named screen.</summary>
        public void Show(string screenName)
        {
            var target = Array.Find(screens, s => s.name == screenName);
            if (target == null || target == _current || _switch != null) return;
            _switch = StartCoroutine(SwitchTo(target));
        }

        private IEnumerator SwitchTo(Entry target)
        {
            var from = _current;
            _current = target;

            if (from != null && from.group != null)
            {
                from.group.interactable = false;
                yield return Fade(from, 1f, 0f, 0f, 0f);
                from.group.gameObject.SetActive(false);
            }

            target.group.gameObject.SetActive(true);
            target.group.interactable = false;
            yield return Fade(target, 0f, 1f, -drift, 0f);
            target.group.interactable = true;

            var events = EventSystem.current;
            if (events != null && target.firstSelected != null) events.SetSelectedGameObject(target.firstSelected);
            _switch = null;
        }

        private IEnumerator Fade(Entry screen, float from, float to, float driftFrom, float driftTo)
        {
            var rect = (RectTransform)screen.group.transform;
            Vector2 home = _homes.TryGetValue(screen.name, out var h) ? h : rect.anchoredPosition;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / fadeSeconds);
                screen.group.alpha = Mathf.Lerp(from, to, k);
                rect.anchoredPosition = home + new Vector2(0f, Mathf.Lerp(driftFrom, driftTo, k));
                yield return null;
            }
            screen.group.alpha = to;
            rect.anchoredPosition = home;
        }
    }
}
