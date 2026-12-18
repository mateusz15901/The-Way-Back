using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Scales the forest's cost to the player's quality setting so it still runs on a weak PC: fewer and nearer grass blades
    /// and detail, shorter LOD distances, and no ground mist on the lowest levels. Applies when the scene starts and puts the
    /// global LOD bias back when the scene is unloaded.
    /// </summary>
    public class ForestQuality : MonoBehaviour
    {
        [SerializeField] private Terrain terrain;
        [Tooltip("Cheap sheets of ground mist; switched off on the lowest quality levels.")]
        [SerializeField] private GameObject[] atmosphere = new GameObject[0];
        [SerializeField] private Light[] extraShadowCasters = new Light[0];

        private float _oldLodBias;

        private void Awake()
        {
            _oldLodBias = QualitySettings.lodBias;
            int levels = Mathf.Max(1, QualitySettings.names.Length);
            float q = levels <= 1 ? 1f : QualitySettings.GetQualityLevel() / (float)(levels - 1);   // 0 = lowest, 1 = highest
            bool low = q < 0.34f, mid = q < 0.67f;

            QualitySettings.lodBias = low ? 0.55f : mid ? 0.85f : 1.1f;
            if (terrain != null)
            {
                terrain.detailObjectDensity = low ? 0.25f : mid ? 0.6f : 1f;
                terrain.detailObjectDistance = low ? 30f : mid ? 50f : 70f;
                terrain.heightmapPixelError = low ? 12f : mid ? 8f : 5f;
            }
            foreach (var g in atmosphere) if (g != null) g.SetActive(!low);
            foreach (var l in extraShadowCasters) if (l != null && low) l.shadows = LightShadows.None;
        }

        private void OnDestroy() => QualitySettings.lodBias = _oldLodBias;
    }
}
