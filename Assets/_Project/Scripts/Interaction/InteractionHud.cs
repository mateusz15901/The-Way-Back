using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TheWayBack.Core;

namespace TheWayBack.Interaction
{
    /// <summary>
    /// Minimal diegetic-feeling HUD: a faint centre dot that brightens over interactables, the prompt verb,
    /// and short hint lines ("It's locked."). Hidden during cinematics. Lives on the Systems prefab canvas.
    /// </summary>
    public class InteractionHud : MonoBehaviour
    {
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private Graphic crosshairDot;
        [SerializeField] private Text promptText;
        [SerializeField] private Text hintText;
        [SerializeField] private CanvasGroup hintGroup;

        [SerializeField] private Color idleDotColor = new Color(1f, 1f, 1f, 0.15f);
        [SerializeField] private Color focusDotColor = new Color(1f, 1f, 1f, 0.85f);

        private InteractionPromptView _promptView;
        private Coroutine _hintRoutine;
        private bool _inCinematic;
        private bool _isPlayableSegment;

        private void Refresh()
        {
            if (rootGroup != null) rootGroup.alpha = _isPlayableSegment && !_inCinematic ? 1f : 0f;
        }

        private void Awake()
        {
            // The old plain-text prompt is replaced by the key-cap prompt, built in code under the same HUD.
            if (promptText != null) promptText.gameObject.SetActive(false);
            if (rootGroup != null) _promptView = InteractionPromptView.Create((RectTransform)rootGroup.transform);
        }

        private void OnEnable()
        {
            EventBus<InteractionFocusChanged>.Subscribe(OnFocusChanged);
            EventBus<HintRequested>.Subscribe(OnHint);
            EventBus<CinematicStateChanged>.Subscribe(OnCinematic);
            EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnSceneChanged;
            OnFocusChanged(default);
            Refresh();
            if (hintGroup != null) hintGroup.alpha = 0f;
        }

        private void OnDisable()
        {
            EventBus<InteractionFocusChanged>.Unsubscribe(OnFocusChanged);
            EventBus<HintRequested>.Unsubscribe(OnHint);
            EventBus<CinematicStateChanged>.Unsubscribe(OnCinematic);
            EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnSceneChanged;
        }

        // Hidden by default in every new scene (menus, cinematics) until a playable segment starts.
        private void OnSceneChanged(UnityEngine.SceneManagement.Scene from, UnityEngine.SceneManagement.Scene to)
        {
            _isPlayableSegment = false;
            Refresh();
        }

        private void OnSegmentStarted(SegmentStarted evt)
        {
            _isPlayableSegment = evt.IsPlayable;
            Refresh();
        }

        private void OnCinematic(CinematicStateChanged evt)
        {
            _inCinematic = evt.IsPlaying;
            Refresh();
        }

        private void OnFocusChanged(InteractionFocusChanged evt)
        {
            bool hasFocus = evt.Target != null && !_inCinematic;
            if (crosshairDot != null) crosshairDot.color = hasFocus ? focusDotColor : idleDotColor;
            if (_promptView != null) _promptView.Show(hasFocus ? evt.Prompt : null);
            else if (promptText != null) promptText.text = hasFocus ? evt.Prompt : string.Empty;
        }

        private void OnHint(HintRequested evt)
        {
            if (hintText == null) return;
            if (_hintRoutine != null) StopCoroutine(_hintRoutine);
            _hintRoutine = StartCoroutine(ShowHint(evt.Text, evt.Duration));
        }

        private IEnumerator ShowHint(string text, float duration)
        {
            hintText.text = text;
            if (hintGroup == null) yield break;
            for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { hintGroup.alpha = t / 0.25f; yield return null; }
            hintGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(duration);
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) { hintGroup.alpha = 1f - t / 0.6f; yield return null; }
            hintGroup.alpha = 0f;
            _hintRoutine = null;
        }
    }
}
