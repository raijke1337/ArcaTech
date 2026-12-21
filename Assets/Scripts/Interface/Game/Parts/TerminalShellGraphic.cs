using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class TerminalShellGraphic : MaskableGraphic
    {
        [SerializeField, Min(0f)] private float cornerCut = 17f;
        private Color accent;
        private readonly Vector2[] outline = new Vector2[6];

        private TerminalShellGraphic() => useLegacyMeshGeneration = false;

        public void SetCornerCut(float size)
        {
            cornerCut = Mathf.Max(0f, size);
            SetVerticesDirty();
        }

        public void SetAccent(Color tint)
        {
            if (accent == tint) return;
            accent = tint;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            float cut = Mathf.Min(cornerCut, Mathf.Min(r.width, r.height) * 0.5f);
            outline[0] = new Vector2(r.xMin, r.yMin);
            outline[1] = new Vector2(r.xMin, r.yMax - cut);
            outline[2] = new Vector2(r.xMin + cut, r.yMax);
            outline[3] = new Vector2(r.xMax, r.yMax);
            outline[4] = new Vector2(r.xMax, r.yMin + cut);
            outline[5] = new Vector2(r.xMax - cut, r.yMin);
            foreach (var vertex in outline)
                mesh.AddVert(vertex, color, Vector2.zero);
            for (int i = 1; i < outline.Length - 1; i++)
                mesh.AddTriangle(0, i, i + 1);

            Color edge = accent;
            edge.a *= 0.52f;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[(i + 1) % outline.Length];
                bool chamfer = i == 1 || i == 4;
                Vector2 delta = b - a;
                Vector2 inward = new Vector2(delta.y, -delta.x).normalized *
                    (chamfer ? Mathf.Min(3f, cornerCut * 0.25f) : 1f);
                int index = mesh.currentVertCount;
                Color tint = chamfer ? accent : edge;
                mesh.AddVert(a, tint, Vector2.zero);
                mesh.AddVert(b, tint, Vector2.zero);
                mesh.AddVert(b + inward, tint, Vector2.zero);
                mesh.AddVert(a + inward, tint, Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index, index + 2, index + 3);
            }
        }
    }
}
