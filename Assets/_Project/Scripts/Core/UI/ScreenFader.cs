using System.Collections;
using UnityEngine;

namespace TheWayBack.Core
{
    /// <summary>
    /// Full-screen black overlay used for every scene transition and by the Timeline "Screen Fade" track.
    /// Requires: a CanvasGroup on a full-screen black Image, on the top-most canvas of the Systems prefab.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField, Range(0f, 1f)] private float startAlpha = 1f;

        private Coroutine _fadeRoutine;

        public float Alpha => canvasGroup.alpha;

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            SetAlpha(startAlpha);
            Services.Register(this);
        }

        private void OnDestroy() => Services.Unregister(this);

        /// <summary>Sets opacity immediately and cancels any running fade. 0 = clear, 1 = black.</summary>
        public void SetAlpha(float alpha)
        {
            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
                _fadeRoutine = null;
            }
            canvasGroup.alpha = Mathf.Clamp01(alpha);
        }

        /// <summary>Fades to the target opacity. Yield on the returned Coroutine to wait for it.</summary>
        public Coroutine FadeTo(float targetAlpha, float duration)
        {
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            _fadeRoutine = StartCoroutine(FadeRoutine(Mathf.Clamp01(targetAlpha), duration));
            return _fadeRoutine;
        }

        public Coroutine FadeToBlack(float duration) => FadeTo(1f, duration);
        public Coroutine FadeFromBlack(float duration) => FadeTo(0f, duration);

        private IEnumerator FadeRoutine(float target, float duration)
        {
            float start = canvasGroup.alpha;
            if (duration <= 0f)
            {
                canvasGroup.alpha = target;
            }
            else
            {
                for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
                {
                    // Smoothstep gives a gentler, more cinematic ease than a linear ramp.
                    canvasGroup.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
                    yield return null;
                }
                canvasGroup.alpha = target;
            }
            _fadeRoutine = null;
        }
    }
}
