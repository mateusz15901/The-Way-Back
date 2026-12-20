using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Draws what Jack holds up in front of his face (arms, watch, open book and its pages, pickup hands) on top of the world, so
    /// standing close to a wall never pushes the book or hand into the wall. Those objects sit on <see cref="Layer"/>; the main
    /// camera no longer draws that layer and a URP overlay camera (same FOV, depth cleared) draws it instead. The overlay camera is
    /// only switched on while something on the layer is visible. Created on demand by <see cref="ArmAssets.Spawn"/>.
    /// </summary>
    internal sealed class ViewModelLayer : MonoBehaviour
    {
        public const int Layer = 29;
        public const int Mask = 1 << Layer;

        private static ViewModelLayer _instance;
        private readonly List<GameObject> _roots = new List<GameObject>();
        private Camera _overlay, _base;

        /// <summary>Moves <paramref name="root"/> and everything under it onto the view-model layer and makes sure the overlay camera exists for <paramref name="baseCamera"/>.</summary>
        public static void Adopt(GameObject root, Camera baseCamera)
        {
            if (root == null) return;
            SetLayer(root);
            if (baseCamera == null) return;
            if (_instance == null)
            {
                var go = new GameObject("[ViewModel Camera]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<ViewModelLayer>();
            }
            _instance.Track(root, baseCamera);
        }

        /// <summary>Puts a hierarchy on the view-model layer (for children added later, e.g. a canvas built after spawning).</summary>
        public static void SetLayer(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
        }

        private void Track(GameObject root, Camera baseCamera)
        {
            if (!_roots.Contains(root)) _roots.Add(root);
            if (_base != baseCamera || _overlay == null) Rebuild(baseCamera);
        }

        private void Rebuild(Camera baseCamera)
        {
            if (_overlay != null) Destroy(_overlay.gameObject);
            _base = baseCamera;
            var go = new GameObject("View Model Camera");
            go.transform.SetParent(baseCamera.transform, false);
            _overlay = go.AddComponent<Camera>();
            _overlay.cullingMask = Mask;
            _overlay.clearFlags = CameraClearFlags.Depth;
            _overlay.nearClipPlane = 0.01f;
            _overlay.farClipPlane = 5f;
            _overlay.allowHDR = baseCamera.allowHDR;
            _overlay.enabled = false;
            var data = _overlay.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            var baseData = baseCamera.GetUniversalAdditionalCameraData();
            if (!baseData.cameraStack.Contains(_overlay)) baseData.cameraStack.Add(_overlay);
        }

        private void LateUpdate()
        {
            if (_base == null) { _roots.Clear(); if (_overlay != null) _overlay.enabled = false; return; }
            _base.cullingMask &= ~Mask;
            bool any = false;
            for (int i = _roots.Count - 1; i >= 0; i--)
            {
                if (_roots[i] == null) { _roots.RemoveAt(i); continue; }
                if (_roots[i].activeInHierarchy) any = true;
            }
            if (_overlay == null) return;
            _overlay.fieldOfView = _base.fieldOfView;
            _overlay.enabled = any;
        }
    }
}
