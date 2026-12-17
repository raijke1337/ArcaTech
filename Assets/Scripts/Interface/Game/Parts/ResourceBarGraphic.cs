using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    [DisallowMultipleComponent]
    public sealed class ResourceBarGraphic : MaskableGraphic
    {
        public enum Shape { Linear, Segmented, Ring, SegmentedRing }

        [SerializeField] private Shape shape = Shape.Segmented;
        [SerializeField, Range(1, 64)] private int segmentCount = 20;
        [SerializeField, Range(0f, 0.5f)] private float segmentGap = 0.15f;
        [SerializeField, Range(0.01f, 1f)] private float ringThickness = 0.25f;
        [SerializeField, Range(0f, 1f)] private float trackAlpha = 0.12f;
        [SerializeField, Range(0f, 1f)] private float trailAlpha = 0.42f;
        [SerializeField] private Color markerColor = Color.white;

        private float fill;
        private float trail;
        private float? marker;

        private ResourceBarGraphic() => useLegacyMeshGeneration = false;

        public void Configure(Shape displayShape, int segments)
        {
            shape = displayShape;
            segmentCount = segments;
            SetVerticesDirty();
        }

        public void SetProgress(float normalizedFill, float normalizedTrail)
        {
            normalizedFill = Mathf.Clamp01(normalizedFill);
            normalizedTrail = Mathf.Clamp(normalizedTrail, normalizedFill, 1f);
            if (fill == normalizedFill && trail == normalizedTrail) return;
            fill = normalizedFill;
            trail = normalizedTrail;
            SetVerticesDirty();
        }

        public void SetMarker(float? normalizedPosition)
        {
            float? position = normalizedPosition.HasValue ? Mathf.Clamp01(normalizedPosition.Value) : null;
            if (marker == position) return;
            marker = position;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) return;

            bool circular = shape == Shape.Ring || shape == Shape.SegmentedRing;
            bool segmented = shape == Shape.Segmented || shape == Shape.SegmentedRing;
            int count = segmented ? Mathf.Clamp(segmentCount, 1, 64) : 1;
            float gap = segmented ? segmentGap / count : 0f;
            Color track = color;
            track.a *= trackAlpha;
            Color delayed = color;
            delayed.a *= trailAlpha;

            for (int i = 0; i < count; i++)
            {
                float start = (float)i / count + gap * 0.5f;
                float end = (float)(i + 1) / count - gap * 0.5f;
                AddRange(mesh, rect, circular, start, end, track);
                // A segment's full value maps to its painted width, excluding the gap.
                float part = Mathf.Clamp01(fill * count - i);
                float painted = Mathf.Lerp(start, end, part);
                float delayedEnd = Mathf.Lerp(start, end, Mathf.Clamp01(trail * count - i));
                AddRange(mesh, rect, circular, painted, delayedEnd, delayed);
                AddRange(mesh, rect, circular, start, painted, color);
            }

            if (marker.HasValue)
            {
                float length = circular ? Mathf.PI * Mathf.Min(rect.width, rect.height) : rect.width;
                float width = Mathf.Min(1f, 2f / length);
                float start = Mathf.Clamp(marker.Value - width * 0.5f, 0f, 1f - width);
                AddRange(mesh, rect, circular, start, start + width, markerColor);
            }
        }

        private void AddRange(VertexHelper mesh, Rect rect, bool circular, float start, float end, Color32 tint)
        {
            if (end <= start || tint.a == 0) return;
            if (!circular)
            {
                float left = Mathf.Lerp(rect.xMin, rect.xMax, start);
                float right = Mathf.Lerp(rect.xMin, rect.xMax, end);
                AddQuad(mesh, new Vector2(left, rect.yMin), new Vector2(left, rect.yMax),
                    new Vector2(right, rect.yMax), new Vector2(right, rect.yMin), tint);
                return;
            }

            float outer = Mathf.Min(rect.width, rect.height) * 0.5f;
            float inner = outer * (1f - ringThickness);
            int steps = Mathf.CeilToInt((end - start) * 96f);
            Vector2 first = Direction(start);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 next = Direction(Mathf.Lerp(start, end, (float)i / steps));
                AddQuad(mesh, rect.center + first * inner, rect.center + first * outer,
                    rect.center + next * outer, rect.center + next * inner, tint);
                first = next;
            }
        }

        private static Vector2 Direction(float progress)
        {
            float angle = 2f * Mathf.PI * progress;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(a, tint, Vector2.zero);
            mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero);
            mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index + 2, index + 3, index);
        }
    }
}
