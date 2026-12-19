using System.Collections.Generic;
using UnityEngine;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Where each kind of item lies on the blanket. The blanket is a grid of <see cref="Cols"/> x <see cref="Rows"/> spots; column 0 is on the left and row 0 is
    /// nearest to Jack. An item takes the spot written in its data (<see cref="ItemDefinition.BlanketCol"/> / <see cref="ItemDefinition.BlanketRow"/>); an item
    /// without one takes the first free spot in catalogue order. Spots depend only on the catalogue, never on what is carried, so every item always lies in the same
    /// place, and adding an item as JSON gives it a place with no code change. At most <see cref="ItemDefinition.MaxStack"/> pieces of one item are laid out.
    /// </summary>
    public static class BlanketLayout
    {
        public const int Cols = 5, Rows = 4;
        /// <summary>The blanket in metres (about the size of a poncho liner), and the edge margin no item is laid in.</summary>
        public const float Width = 2.0f, Depth = 1.25f, Margin = 0.12f;
        public static float CellW => (Width - 2f * Margin) / Cols;
        public static float CellD => (Depth - 2f * Margin) / Rows;

        private static Dictionary<string, Vector2Int> _spots;
        private static int _catalogueSize = -1;

        /// <summary>Spot of an item, or false if the grid is full (extra items beyond <see cref="Cols"/> x <see cref="Rows"/> are not laid out).</summary>
        public static bool TryGetSpot(string itemId, out Vector2Int spot)
        {
            Build();
            return _spots.TryGetValue(itemId, out spot);
        }

        /// <summary>Centre of a spot in blanket space: x to the right, z away from the player, on the blanket's centre line.</summary>
        public static Vector2 CellCentre(Vector2Int spot)
            => new Vector2(-Width * 0.5f + Margin + (spot.x + 0.5f) * CellW, -Depth * 0.5f + Margin + (spot.y + 0.5f) * CellD);

        /// <summary>The spot under a blanket-space position, or false if it is off the grid.</summary>
        public static bool CellAt(Vector2 local, out Vector2Int spot)
        {
            int c = Mathf.FloorToInt((local.x + Width * 0.5f - Margin) / CellW), r = Mathf.FloorToInt((local.y + Depth * 0.5f - Margin) / CellD);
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
