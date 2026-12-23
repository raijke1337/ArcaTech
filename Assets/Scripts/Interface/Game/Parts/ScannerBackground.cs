using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ScannerBackground : MaskableGraphic
    {
        private static readonly Color32 Background = new(9, 17, 29, 255);
        private static readonly Color32 Grid = new(46, 90, 119, 70);
        private static readonly Color32 Cyan = new(41, 215, 255, 255);
        private int noiseFrame;
        public bool CornersOnly { get; set; }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
        }

        private void Update()
        {
            if (CornersOnly) return;
            int frame = Mathf.FloorToInt(Time.unscaledTime * 9f);
            if (frame == noiseFrame) return;
            noiseFrame = frame;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0) return;
            if (!CornersOnly)
            {
                Quad(mesh, r.xMin, r.yMin, r.width, r.height, Background);
                for (float x = r.xMin + 12; x < r.xMax; x += 24)
                    Quad(mesh, x, r.yMin, 1, r.height, Grid);
                for (float y = r.yMin + 12; y < r.yMax; y += 24)
                    Quad(mesh, r.xMin, y, r.width, 1, Grid);

                // Short, faint horizontal disturbances keep the grid readable.
                for (int i = 0; i < 8; i++)
                {
                    float y = r.yMin + Sample(i * 7 + 1) * Mathf.Max(0, r.height - 3);
                    float width = r.width * Mathf.Lerp(.08f, .45f, Sample(i * 7 + 2));
                    float x = r.xMin + Sample(i * 7 + 3) * (r.width - width);
                    float height = Sample(i * 7 + 4) > .8f ? 3 : 1;
                    byte alpha = (byte)Mathf.Lerp(7, 27, Sample(i * 7 + 5));
                    Quad(mesh, x, y, width, height, new Color32(79, 168, 205, alpha));
                }
            }

            const float cornerLength = 24;
            const float stroke = 3;
            float length = Mathf.Min(cornerLength, r.width * .25f, r.height * .25f);
            foreach (float x in new[] { r.xMin, r.xMax - stroke })
            foreach (float y in new[] { r.yMin, r.yMax - stroke })
            {
                Quad(mesh, x, y == r.yMin ? y : y + stroke - length, stroke, length, Cyan);
                Quad(mesh, x == r.xMin ? x : x + stroke - length, y, length, stroke, Cyan);
            }
        }

        private float Sample(int seed)
        {
            // Deterministic local hash, independent of gameplay random state.
            uint value = unchecked((uint)noiseFrame * 747796405u + (uint)seed * 2891336453u);
            value = (value ^ (value >> 16)) * 2246822519u;
            return (value & 65535) / 65535f;
        }

        private static void Quad(VertexHelper mesh, float x, float y, float w, float h, Color32 tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(new Vector2(x, y), tint, Vector2.zero);
            mesh.AddVert(new Vector2(x, y + h), tint, Vector2.zero);
            mesh.AddVert(new Vector2(x + w, y + h), tint, Vector2.zero);
            mesh.AddVert(new Vector2(x + w, y), tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
