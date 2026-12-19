using UnityEngine;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// The shared player camera clears to plain black, which hides the scene's night sky. In scene 07 this switches the
    /// main camera (whenever it exists or changes) to draw the skybox, so the sky and the fog match.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkyCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null && cam.clearFlags != CameraClearFlags.Skybox) cam.clearFlags = CameraClearFlags.Skybox;
        }
    }
}
