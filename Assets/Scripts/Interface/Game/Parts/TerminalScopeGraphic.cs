using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    public sealed class TerminalScopeGraphic : MaskableGraphic
    {
        private float phase;
        private float amplitude;
        private float resonanceNoise;
        private float resonanceBurst;
        private Color resonanceColor;

        private TerminalScopeGraphic() => useLegacyMeshGeneration = false;

        public void SetSignal(float time, float strength, float noise = 0f, float burst = 0f,
            Color interferenceColor = default)
        {
            phase = time;
            amplitude = strength;
            resonanceNoise = Mathf.Clamp01(noise);
            resonanceBurst = Mathf.Clamp01(burst);
            resonanceColor = interferenceColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Color grid = color;
            grid.a *= 0.17f;
            for (int i = 0; i <= 8; i++)
            {
                float x = Mathf.Lerp(rect.xMin, rect.xMax, i / 8f);
                Line(mesh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), 1f, grid);
            }
            for (int i = 0; i <= 4; i++)
            {
                float y = Mathf.Lerp(rect.yMin, rect.yMax, i / 4f);
                Line(mesh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), 1f, grid);
            }

            Vector2 previous = Sample(rect, 0f);
            for (int i = 1; i <= 48; i++)
            {
                Vector2 point = Sample(rect, i / 48f);
                float interference = Mathf.Clamp01(resonanceNoise * 1.7f + BurstAt(i / 48f));
                Line(mesh, previous, point, 1.8f, Color.Lerp(color, resonanceColor, interference));
                previous = point;
            }
        }

        private Vector2 Sample(Rect rect, float t)
        {
            float wave = Mathf.Sin(t * 23f - phase) * Mathf.Cos(t * 11f - phase * 0.4f);
            float jitter = Mathf.Sin(t * 171f + phase * 4f) * Mathf.Cos(t * 119f - phase * 2.6f);
            float signal = Mathf.Clamp(wave * amplitude + jitter * (resonanceNoise + BurstAt(t)), -1f, 1f);
            return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, t), rect.center.y + signal * rect.height * 0.4f);
        }

        private float BurstAt(float t) =>
            resonanceBurst * Mathf.Clamp01(1f - Mathf.Abs(t - Mathf.Repeat(phase * 0.21f, 1f)) * 3.5f);

        private static void Line(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color32 tint)
        {
            Vector2 delta = to - from;
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * width * 0.5f;
            int first = mesh.currentVertCount;
            mesh.AddVert(from - normal, tint, Vector2.zero);
            mesh.AddVert(from + normal, tint, Vector2.zero);
            mesh.AddVert(to + normal, tint, Vector2.zero);
            mesh.AddVert(to - normal, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
