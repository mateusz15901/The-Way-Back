using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TheWayBack.Menu
{
    /// <summary>
    /// Adds tracking (extra space between letters) to a legacy UI Text, which has no such setting.
    /// Built for single-line text without rich-text tags: each visible character is one quad (4 vertices),
    /// moved sideways by its index, then the whole line is re-centred around its anchor.
    /// Change <see cref="Spacing"/> at runtime for effects such as the title settling in.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class LetterSpacing : BaseMeshEffect
    {
        [SerializeField, Tooltip("Extra pixels between letters (canvas units).")]
        private float spacing = 6f;

        private readonly List<UIVertex> _verts = new List<UIVertex>();

        public float Spacing
        {
            get => spacing;
            set
            {
                if (Mathf.Approximately(spacing, value)) return;
                spacing = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;

            vh.GetUIVertexStream(_verts);
            // The stream is 6 vertices per quad (two triangles).
            int quads = _verts.Count / 6;
            if (quads < 2) return;

            var text = graphic as Text;
            float alignShift = 0f;
            if (text != null)
            {
                bool centre = text.alignment == TextAnchor.UpperCenter || text.alignment == TextAnchor.MiddleCenter || text.alignment == TextAnchor.LowerCenter;
                bool right = text.alignment == TextAnchor.UpperRight || text.alignment == TextAnchor.MiddleRight || text.alignment == TextAnchor.LowerRight;
                float total = spacing * (quads - 1);
                alignShift = centre ? -total * 0.5f : right ? -total : 0f;
            }

            for (int i = 0; i < _verts.Count; i++)
            {
                var v = _verts[i];
                v.position.x += spacing * (i / 6) + alignShift;
                _verts[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(_verts);
        }
    }
}
