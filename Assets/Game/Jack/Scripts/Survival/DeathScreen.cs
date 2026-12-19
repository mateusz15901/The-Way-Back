using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Core.Flow;
using TheWayBack.Core.Save;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// When Jack's health reaches zero: the screen fades to black, a plain line says how he died, and the player can
    /// retry from the last save or quit to the main menu. Built in code, so no scene or prefab changes are needed.
    /// Runs on unscaled time and locks player control while it is up.
    /// </summary>
    public class DeathScreen : MonoBehaviour
    {
        private SurvivalStats _stats;
        private bool _shown;
        private GameObject _eventSystem;

        private void Start()
        {
            _stats = GetComponent<SurvivalStats>();
            if (_stats != null) _stats.Died += OnDied;
        }

        private void OnDestroy()
        {
            if (_stats != null) _stats.Died -= OnDied;
            if (_shown)
            {
                ControlLocks.Remove(this);
                PauseState.OpeningBlocked = false;
            }
        }

        private void OnDied(DeathCause cause)
        {
            if (_shown) return;
            _shown = true;
            ControlLocks.Add(this);
            PauseState.OpeningBlocked = true;
            StartCoroutine(Show(cause));
        }

        private IEnumerator Show(DeathCause cause)
        {
            var canvasGo = new GameObject("Death Screen", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32500;   // above the fader, the HUD and every other overlay
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var black = MakeImage(canvasGo.transform, "Black", Color.black);
            Stretch((RectTransform)black.transform);
            black.color = new Color(0f, 0f, 0f, 0f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var message = MakeText(canvasGo.transform, "Message", cause.Message, font, 54, new Vector2(0f, 90f), new Vector2(1400f, 120f));
            var group = new GameObject("Buttons", typeof(RectTransform), typeof(CanvasGroup));
            group.transform.SetParent(canvasGo.transform, false);
            var buttonsGroup = group.GetComponent<CanvasGroup>();
            buttonsGroup.alpha = 0f;
            buttonsGroup.interactable = false;
            var groupRt = (RectTransform)group.transform;
            groupRt.anchorMin = groupRt.anchorMax = groupRt.pivot = new Vector2(0.5f, 0.5f);
            groupRt.sizeDelta = new Vector2(600f, 200f);
            groupRt.anchoredPosition = new Vector2(0f, -110f);

            var flow = Services.Get<GameFlowManager>();
            var saves = Services.Get<SaveManager>();
            bool canRetry = flow != null && saves != null && saves.HasAnySave();
            var retry = MakeButton(group.transform, "Retry from last save", font, new Vector2(0f, 45f), canRetry, () =>
            {
                Lock(buttonsGroup);
                if (!flow.ContinueGame()) Unlock(buttonsGroup);
            });
            var menu = MakeButton(group.transform, "Quit to main menu", font, new Vector2(0f, -45f), flow != null, () =>
            {
                Lock(buttonsGroup);
                flow.ReturnToMainMenu();
            });

            message.color = new Color(0.8f, 0.8f, 0.78f, 0f);

            // Fade to black over about two seconds, then the line, then the choices.
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 2f)
            {
                black.color = new Color(0f, 0f, 0f, t);
                yield return null;
            }
            black.color = Color.black;
            yield return new WaitForSecondsRealtime(0.8f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.6f)
            {
                message.color = new Color(0.8f, 0.8f, 0.78f, t);
                yield return null;
            }
            message.color = new Color(0.8f, 0.8f, 0.78f, 1f);
            yield return new WaitForSecondsRealtime(1.2f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.8f)
            {
                buttonsGroup.alpha = t;
                yield return null;
            }
            buttonsGroup.alpha = 1f;
            buttonsGroup.interactable = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureEventSystem();
            EventSystem.current?.SetSelectedGameObject((canRetry ? retry : menu).gameObject);
        }

        private static void Lock(CanvasGroup g) => g.interactable = false;
        private static void Unlock(CanvasGroup g) => g.interactable = true;

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            _eventSystem = new GameObject("Death EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _eventSystem.transform.SetParent(transform, false);
        }

        // ------------------------------------------------------------------ small UI helpers

        private static Image MakeImage(Transform parent, string name, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = colour;
            return image;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Text MakeText(Transform parent, string name, string content, Font font, int size, Vector2 position, Vector2 area)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = area;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

        private static Button MakeButton(Transform parent, string label, Font font, Vector2 position, bool enabled, UnityEngine.Events.UnityAction onClick)
        {
            var image = MakeImage(parent, label, new Color(1f, 1f, 1f, 0.06f));
            var rt = (RectTransform)image.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(520f, 70f);
            rt.anchoredPosition = position;

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colours = button.colors;
            colours.normalColor = new Color(1f, 1f, 1f, 0.06f);
            colours.highlightedColor = new Color(1f, 1f, 1f, 0.2f);
            colours.selectedColor = new Color(1f, 1f, 1f, 0.2f);
            colours.pressedColor = new Color(1f, 1f, 1f, 0.32f);
            colours.disabledColor = new Color(1f, 1f, 1f, 0.02f);
            button.colors = colours;
            button.interactable = enabled;
            button.onClick.AddListener(onClick);

            var text = MakeText(rt, "Label", label, font, 30, Vector2.zero, rt.sizeDelta);
            Stretch((RectTransform)text.transform);
            text.color = enabled ? new Color(0.85f, 0.85f, 0.82f) : new Color(0.4f, 0.4f, 0.4f);
            return button;
        }
    }
}
