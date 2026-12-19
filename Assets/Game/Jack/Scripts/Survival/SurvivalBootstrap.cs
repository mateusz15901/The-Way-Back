using UnityEngine;
using TheWayBack.Core;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Adds Jack's survival systems (stats, wrist watch on B, recipe book on N, Tab rucksack) to every playable segment, so scene 07 needs no
    /// scene or prefab edits. The objects live only as long as the scene; the values live in the story state
    /// and therefore in saves. Cinematic scenes (Blake, scenes 01 to 06) never get them.
    /// </summary>
    public static class SurvivalBootstrap
    {
        private static GameObject _host;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            EventBus<SegmentStarted>.Unsubscribe(OnSegmentStarted);
            EventBus<SegmentStarted>.Subscribe(OnSegmentStarted);
        }

        private static void OnSegmentStarted(SegmentStarted evt)
        {
            if (!evt.IsPlayable) return;
            if (_host != null) return;

            _host = new GameObject("Jack Survival");
            _host.AddComponent<SurvivalStats>();
            _host.AddComponent<WristWatch>();
            _host.AddComponent<RecipeBookView>();
            _host.AddComponent<DeathScreen>();
            _host.AddComponent<BackpackView>();
            _host.AddComponent<BlanketView>();
            _host.AddComponent<ThirstVignette>();
        }
    }
}
