using UnityEngine;

namespace TheWayOut.Blake.Cinematics
{
    /// <summary>
    /// Shows what a "broadcast" camera sees on an in-world TV screen: renders the camera into a RenderTexture made at
    /// runtime and puts it on the screen renderer's material. The broadcast set (studio, news footage) sits out of
    /// sight of the main camera. Other components read <see cref="Texture"/>, e.g. <see cref="ScreenLightSpill"/>.
    /// </summary>
    public class BroadcastFeed : MonoBehaviour
    {
        [SerializeField, Tooltip("Camera that films the broadcast. It must not be the main camera.")]
        private Camera feedCamera;
        [SerializeField, Tooltip("The TV's screen. Its material should be unlit (e.g. URP Unlit).")]
        private Renderer screen;
        [SerializeField] private Vector2Int resolution = new Vector2Int(1280, 720);
        [SerializeField, Range(0f, 4f), Tooltip("Screen brightness. Above 1 the screen blooms a little.")]
        private float brightness = 1.3f;
        [SerializeField] private string textureProperty = "_BaseMap";
        [SerializeField] private string colorProperty = "_BaseColor";

        private RenderTexture _texture;

        /// <summary>The live broadcast picture, or null before Awake.</summary>
        public RenderTexture Texture => _texture;

        private void Awake()
        {
            if (feedCamera == null) return;
            _texture = new RenderTexture(Mathf.Max(16, resolution.x), Mathf.Max(16, resolution.y), 24)
            {
                name = "Broadcast Feed",
            };
            _texture.Create();
            feedCamera.targetTexture = _texture;

            if (screen == null) return;
            var block = new MaterialPropertyBlock();
            screen.GetPropertyBlock(block);
            block.SetTexture(textureProperty, _texture);
            block.SetColor(colorProperty, Color.white * brightness);
            screen.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            if (feedCamera != null) feedCamera.targetTexture = null;
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }
    }
}
