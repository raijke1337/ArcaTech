using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    // The parent Image's stencil mask clips these lines to the equipped sprite.
    public sealed class TerminalActionHatch : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Color tint = color;
            tint.a *= 0.7f;
            const float spacing = 4f;
            const float thickness = 0.8f;
            for (float x = rect.xMin - rect.height; x < rect.xMax; x += spacing)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(new Vector2(x, rect.yMin), tint, Vector2.zero);
                mesh.AddVert(new Vector2(x + rect.height, rect.yMax), tint, Vector2.zero);
                mesh.AddVert(new Vector2(x + rect.height + thickness, rect.yMax), tint, Vector2.zero);
                mesh.AddVert(new Vector2(x + thickness, rect.yMin), tint, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
