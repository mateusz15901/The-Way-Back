using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheWayBack.Chapter01
{
    /// <summary>
    /// Draws thousands of copies of a few meshes (trees, ferns, rocks...) with GPU instancing, without a GameObject
    /// per copy. Copies are grouped into grid cells so only cells near and in front of each camera are drawn.
    /// Draws for every camera, including the Scene view, so the forest is visible while editing.
    /// Materials must have "Enable GPU Instancing" ticked.
    /// </summary>
    [ExecuteAlways]
    public class InstancedScatter : MonoBehaviour
    {
        [Serializable]
        public struct Instance
        {
            public Vector3 position;
            public Quaternion rotation;
            public float scale;
        }

        [Serializable]
        public class Batch
        {
            public string name;
            public Mesh mesh;
            [Tooltip("One per submesh.")] public Material[] materials;
            public ShadowCastingMode shadows = ShadowCastingMode.On;
            public List<Instance> instances = new List<Instance>();
        }

        [SerializeField] private List<Batch> batches = new List<Batch>();
        [SerializeField, Min(5f)] private float cellSize = 40f;
        [SerializeField, Tooltip("Cells further than this from the camera are skipped (fog hides them anyway).")]
        private float drawDistance = 170f;

        private const int MaxPerCall = 1023;

        private class Cell
        {
            public Bounds bounds;
            public Matrix4x4[] matrices;
        }

        private readonly List<List<Cell>> _cells = new List<List<Cell>>();
        private readonly Plane[] _planes = new Plane[6];
        private readonly Matrix4x4[] _scratch = new Matrix4x4[MaxPerCall];
        private bool _dirty = true;

        public IReadOnlyList<Batch> Batches => batches;

        /// <summary>Replaces everything to draw (used by the editor builder).</summary>
        public void SetBatches(List<Batch> newBatches)
        {
            batches = newBatches ?? new List<Batch>();
            _dirty = true;
        }

        private void OnEnable()
        {
            _dirty = true;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        private void OnValidate() => _dirty = true;

        private void Rebuild()
        {
            _dirty = false;
            _cells.Clear();
            foreach (var batch in batches)
            {
                var cells = new List<Cell>();
                _cells.Add(cells);
                if (batch?.mesh == null || batch.instances == null) continue;
                var groups = new Dictionary<Vector2Int, List<Matrix4x4>>();
                var bounds = new Dictionary<Vector2Int, Bounds>();
                Bounds local = batch.mesh.bounds;
                foreach (var inst in batch.instances)
                {
                    var key = new Vector2Int(Mathf.FloorToInt(inst.position.x / cellSize), Mathf.FloorToInt(inst.position.z / cellSize));
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Matrix4x4>();
                    var m = Matrix4x4.TRS(inst.position, inst.rotation, Vector3.one * inst.scale);
                    list.Add(m);
                    var world = new Bounds(inst.position + inst.rotation * (local.center * inst.scale), local.size * inst.scale * 1.5f);
                    if (bounds.TryGetValue(key, out var b)) { b.Encapsulate(world); bounds[key] = b; }
                    else bounds[key] = world;
                }
                foreach (var pair in groups)
                    cells.Add(new Cell { bounds = bounds[pair.Key], matrices = pair.Value.ToArray() });
            }
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (_dirty) Rebuild();
            if (camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            Vector3 eye = camera.transform.position;
            float maxSqr = drawDistance * drawDistance;

            for (int b = 0; b < batches.Count && b < _cells.Count; b++)
            {
                var batch = batches[b];
                if (batch?.mesh == null || batch.materials == null) continue;
                foreach (var cell in _cells[b])
                {
                    if (cell.bounds.SqrDistance(eye) > maxSqr) continue;
                    if (!GeometryUtility.TestPlanesAABB(_planes, cell.bounds)) continue;
                    for (int sub = 0; sub < batch.mesh.subMeshCount && sub < batch.materials.Length; sub++)
                    {
                        var material = batch.materials[sub];
                        if (material == null) continue;
                        var rp = new RenderParams(material)
                        {
                            camera = camera,
                            layer = gameObject.layer,
                            shadowCastingMode = batch.shadows,
                            receiveShadows = true,
                            worldBounds = cell.bounds,
                        };
                        for (int start = 0; start < cell.matrices.Length; start += MaxPerCall)
                        {
                            int count = Mathf.Min(MaxPerCall, cell.matrices.Length - start);
                            Array.Copy(cell.matrices, start, _scratch, 0, count);
                            Graphics.RenderMeshInstanced(rp, batch.mesh, sub, _scratch, count);
                        }
                    }
                }
            }
        }
    }
}
