using System.Collections;
using UnityEngine;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Takes one "photo" with a camera when the scene starts and shows it on a renderer (a picture frame, a poster).
    /// The camera then switches off, so it costs nothing afterwards.
    /// </summary>
    public class RenderOnce : MonoBehaviour
    {
        [SerializeField] private Camera photoCamera;
        [SerializeField] private Renderer target;
        [SerializeField] private Vector2Int resolution = new Vector2Int(512, 640);
        [SerializeField] private string textureProperty = "_BaseMap";

        private RenderTexture _texture;

        private IEnumerator Start()
        {
            if (photoCamera == null || target == null) yield break;
            _texture = new RenderTexture(resolution.x, resolution.y, 24) { name = $"{name} (photo)" };
            _texture.Create();
            photoCamera.targetTexture = _texture;
            photoCamera.enabled = true;

            var block = new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetTexture(textureProperty, _texture);
            target.SetPropertyBlock(block);

            // A few frames so the render pipeline has drawn it at least once.
            for (int i = 0; i < 3; i++) yield return null;
            photoCamera.enabled = false;
        }

        private void OnDestroy()
        {
            if (photoCamera != null) photoCamera.targetTexture = null;
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }
    }
}
