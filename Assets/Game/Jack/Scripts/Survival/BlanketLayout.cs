using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Where each kind of item lies on the blanket, and where its crafting mat is. The blanket fills the screen (seen from above): three columns of item spots on
    /// the left, three on the right, and a crafting mat in the middle. Column 0 is the far left, row 0 is the top row. An item takes the spot written in its data
    /// (<see cref="ItemDefinition.BlanketCol"/> / <see cref="ItemDefinition.BlanketRow"/>); an item without one takes the first free spot in catalogue order.
    /// Spots depend only on the catalogue, never on what is carried, so every item always lies in the same place, and an item added as JSON gets a place with no
    /// code change. At most <see cref="ItemDefinition.MaxStack"/> pieces of one item are laid out. Blanket space: x to the right, z up the screen, metres.
    /// </summary>
    public static class BlanketLayout
    {
        public const int SideCols = 3, Cols = SideCols * 2, Rows = 4;
        /// <summary>The blanket (the proportions of the real blanket in the photo), the edge margin no item is laid in, and the width of the crafting mat in the middle.</summary>
        public const float Width = 2.6f, Depth = 1.65f, Margin = 0.12f, CraftWidth = 0.86f;
        public static float CellW => (Width - 2f * Margin - CraftWidth) / Cols;
        public static float CellD => (Depth - 2f * Margin) / Rows;

        /// <summary>
        /// The crafting mat in the middle: things clicked on the blanket are laid out here, one kind per cell (<see cref="MatCols"/> x <see cref="MatRows"/> cells), with the
        /// crafting gear below them. Positions are blanket space.
        /// </summary>
        public const int MatCols = 3, MatRows = 3, MatCells = MatCols * MatRows;
        public const float MatCellW = 0.27f, MatCellD = 0.28f, GearSize = 0.24f;
        public static readonly Vector2 GearPos = new Vector2(0f, -0.57f), TitlePos = new Vector2(0f, 0.74f), InfoPos = new Vector2(0f, 0.6f);

        /// <summary>Centre of a mat cell (cell 0 is top left).</summary>
        public static Vector2 MatCellCentre(int i) => new Vector2((i % MatCols - 1) * 0.28f, 0.34f - (i / MatCols) * 0.30f);

        /// <summary>The mat cell under a position, or -1.</summary>
        public static int MatCellAt(Vector2 local)
        {
            for (int i = 0; i < MatCells; i++)
            {
                var c = MatCellCentre(i);
                if (Mathf.Abs(local.x - c.x) < MatCellW * 0.5f && Mathf.Abs(local.y - c.y) < MatCellD * 0.5f) return i;
            }
            return -1;
        }

        public static bool OnGear(Vector2 local) => (local - GearPos).sqrMagnitude < GearSize * GearSize * 0.55f;

        private static Dictionary<string, Vector2Int> _spots;
        private static int _catalogueSize = -1;

        /// <summary>Spot of an item, or false if the grid is full (extra items beyond <see cref="Cols"/> x <see cref="Rows"/> are not laid out).</summary>
        public static bool TryGetSpot(string itemId, out Vector2Int spot)
        {
            Build();
            return _spots.TryGetValue(itemId, out spot);
        }

        /// <summary>Centre of an item spot in blanket space.</summary>
        public static Vector2 CellCentre(Vector2Int spot)
        {
            float left = -Width * 0.5f + Margin, right = CraftWidth * 0.5f;
            float x = spot.x < SideCols ? left + (spot.x + 0.5f) * CellW : right + (spot.x - SideCols + 0.5f) * CellW;
            return new Vector2(x, Depth * 0.5f - Margin - (spot.y + 0.5f) * CellD);
        }

        /// <summary>The item spot under a blanket-space position, or false if it is off the grid (or on the mat).</summary>
        public static bool CellAt(Vector2 local, out Vector2Int spot)
        {
            spot = default;
            float left = -Width * 0.5f + Margin, right = CraftWidth * 0.5f;
            int c;
            if (local.x >= left && local.x < -CraftWidth * 0.5f) c = Mathf.FloorToInt((local.x - left) / CellW);
            else if (local.x >= right && local.x < Width * 0.5f - Margin) c = SideCols + Mathf.FloorToInt((local.x - right) / CellW);
            else return false;
            int r = Mathf.FloorToInt((Depth * 0.5f - Margin - local.y) / CellD);
            spot = new Vector2Int(c, r);
            return c >= 0 && c < Cols && r >= 0 && r < Rows;
        }

        private static void Build()
        {
            var all = ItemCatalog.All;
            if (_spots != null && _catalogueSize == all.Count) return;
            _catalogueSize = all.Count;
            _spots = new Dictionary<string, Vector2Int>();
            var taken = new HashSet<Vector2Int>();
            foreach (var d in all)
            {
                var p = new Vector2Int(d.BlanketCol, d.BlanketRow);
                if (p.x < 0 || p.x >= Cols || p.y < 0 || p.y >= Rows || !taken.Add(p)) continue;
                _spots[d.Id] = p;
            }
            int next = 0;
            foreach (var d in all)
            {
                if (_spots.ContainsKey(d.Id)) continue;
                while (next < Cols * Rows && taken.Contains(new Vector2Int(next % Cols, next / Cols))) next++;
                if (next >= Cols * Rows) break;
                var p = new Vector2Int(next % Cols, next / Cols);
                taken.Add(p); _spots[d.Id] = p;
            }
        }
    }
}
