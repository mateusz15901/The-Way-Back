using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TheWayBack.Narrative
{
    /// <summary>
    /// Gives the "Six hours later" card in the hospital scene the same typewriter look and sound as the intro cards
    /// (<see cref="ChapterCards"/>). It finds the scene's "Time Jump Card" canvas at load, restyles its texts (Courier
    /// Prime, smaller) and types them out when the Timeline fades the card in. Needs no scene rebuild and no changes to
    /// the scene builder; if the card isn't in the scene it does nothing.
    /// </summary>
    public class TimeJumpTypewriter : MonoBehaviour
    {
        private const string CardName = "Time Jump Card";
        private const int MainSize = 32, SubSize = 22;

        private CanvasGroup _group;
        private Text[] _texts;
        private string[] _full;
        private bool _typed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Spawn()
        {
            var go = new GameObject("[TimeJumpTypewriter]");
            DontDestroyOnLoad(go);
            var self = go.AddComponent<TimeJumpTypewriter>();
            SceneManager.sceneLoaded += self.OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _group = null;
            _typed = false;
            foreach (var g in FindObjectsByType<CanvasGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g.gameObject.name != CardName || g.gameObject.scene != scene) continue;
                _group = g;
                _texts = g.GetComponentsInChildren<Text>(true);
                _full = new string[_texts.Length];
                var font = ChapterCards.LoadFont();
                for (int i = 0; i < _texts.Length; i++)
                {
                    _full[i] = _texts[i].text;
                    _texts[i].font = font;
                    _texts[i].fontSize = _texts[i].gameObject.name == "Time" ? MainSize : SubSize;
                    _texts[i].supportRichText = true;
                    _texts[i].text = ""; // typed in once the card appears
                }
                break;
            }
        }

        private void Update()
        {
            if (_group == null || _typed || _group.alpha < 0.05f) return;
            _typed = true;
            StartCoroutine(TypeAll());
        }

        private IEnumerator TypeAll()
        {
            for (int i = 0; i < _texts.Length; i++)
            {
                if (_texts[i] == null) continue;
                yield return ChapterCards.Type(_texts[i], _full[i], ChapterCards.CharsPerSecond);
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }
    }
}
