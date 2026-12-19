using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Builds the 3D pieces of an item and lays a stack of them out in a rectangle: tidy rows, layers when it would overflow. Long things (stick, knife, axe) lie down,
    /// the rest stand. Used by the blanket for item spots, crafting slots and the piece being dragged.
    /// </summary>
    internal static class ItemPiles
    {
        /// <summary>
        /// Heaps <paramref name="count"/> pieces of <paramref name="def"/> in a <paramref name="cw"/> x <paramref name="cd"/> rectangle centred on the group, resting at <paramref name="baseY"/>,
        /// like the loot on the blanket in Sons of the Forest: a tight bottom layer with the rest piled on top of it, each layer smaller than the one below and turned a little,
        /// sticks criss-crossed, rocks and tins heaped. Long things (stick, knife, axe) lie down, the rest stand (or sit on the layer below).
        /// </summary>
        public static void Build(Transform group, ItemDefinition def, int count, float cw, float cd, float baseY)
        {
            cw *= 0.94f; cd *= 0.94f;
            var probe = MakePiece(def, out Vector3 size, out bool lying);
            float fx = lying ? size.y : size.x, fz = lying ? size.z * 1.1f : size.z, layerH = lying ? size.x * 0.8f : size.y * 0.78f;
            float s = Mathf.Min(1f, cw / Mathf.Max(0.01f, fx), cd / Mathf.Max(0.01f, fz));
            // bottom layer: pieces nearly touching
            int cols = Mathf.Max(1, Mathf.FloorToInt(cw / (fx * s * 0.92f))), rows = Mathf.Max(1, Mathf.FloorToInt(cd / (fz * s * 0.92f)));
            int perLayer = cols * rows;
            // a pile of more than two is piled up rather than spread: the bottom layer holds about half, each layer above about 60% of the one below
            var layers = new System.Collections.Generic.List<int>();
            int left = count, cap = count > 2 ? Mathf.Min(perLayer, Mathf.CeilToInt(count * 0.55f)) : Mathf.Min(perLayer, count);
            while (left > 0) { int n = Mathf.Min(left, Mathf.Max(1, cap)); layers.Add(n); left -= n; cap = Mathf.Max(1, Mathf.CeilToInt(n * 0.6f)); }

            var rng = new System.Random(def.Id.GetHashCode());
            int made = 0;
            for (int layer = 0; layer < layers.Count; layer++)
            {
                int inLayer = layers[layer];
                int usedCols = Mathf.Min(cols, inLayer), usedRows = Mathf.CeilToInt(inLayer / (float)usedCols);
                float stepX = Mathf.Min(fx * s * 0.95f, cw / usedCols), stepZ = Mathf.Min(fz * s * 0.95f, cd / usedRows);
                for (int k = 0; k < inLayer; k++, made++)
                {
                    var piece = made == 0 ? probe : MakePiece(def, out _, out _);
                    int col = k % usedCols, row = k / usedCols;
                    float jitter = 0.012f + 0.01f * layer;
                    float x = (col - (usedCols - 1) * 0.5f) * stepX + ((float)rng.NextDouble() - 0.5f) * jitter * 2f;
                    float z = (row - (usedRows - 1) * 0.5f) * stepZ + ((float)rng.NextDouble() - 0.5f) * jitter * 2f;
                    float yaw = ((float)rng.NextDouble() - 0.5f) * (lying ? 30f + layer * 25f : 360f);
                    float y = baseY + layer * layerH * s + (lying ? size.x * s * 0.5f : 0f) + (layer > 0 ? 0.004f : 0f);
                    piece.SetParent(group, false);
                    piece.localScale = Vector3.one * s;
                    piece.localPosition = new Vector3(x, y, z);
                    piece.localRotation = Quaternion.Euler(0f, yaw, 0f) * (lying ? Quaternion.AngleAxis(-90f, Vector3.forward) : Quaternion.identity);
                }
            }
        }

        /// <summary>One piece, resting on its base (standing) or lying on its side, its origin at the middle of the footprint, scaled down to fit a square of <paramref name="fit"/> metres.</summary>
        public static Transform Single(ItemDefinition def, float fit)
        {
            var g = new GameObject(def.Id).transform;
            Build(g, def, 1, fit, fit, 0f);
            return g;
        }

        /// <summary>One model of the item, wrapped so its origin is the middle of its base (standing) or the middle of the model (lying). Size is in the model's own axes.</summary>
        private static Transform MakePiece(ItemDefinition def, out Vector3 size, out bool lying)
        {
            var holder = new GameObject(def.Id + " piece").transform;
            var model = BackpackRig.LoadModel(def).transform;
            model.SetParent(holder, false);
            model.localScale = Vector3.one * Mathf.Max(0.05f, def.ModelScale);
            var rends = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends) BackpackRig.Skin(r);

            Bounds b = Measure(holder, rends);
            lying = b.size.y >= 0.22f;
            if (lying && b.size.x > b.size.z) { model.localRotation = Quaternion.Euler(0f, 90f, 0f); b = Measure(holder, rends); }   // thin side up
            model.localPosition = lying ? -b.center : new Vector3(-b.center.x, -b.min.y, -b.center.z);
            size = b.size;
            return holder;
        }

        private static Bounds Measure(Transform holder, Renderer[] rends)
        {
            Bounds bb = default; bool any = false;
            foreach (var r in rends)
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = holder.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p);
                }
            }
            return any ? bb : new Bounds(Vector3.zero, Vector3.one * 0.05f);
        }
    }
}
