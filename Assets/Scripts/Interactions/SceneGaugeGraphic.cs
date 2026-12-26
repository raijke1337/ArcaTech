using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.Lewding
{
    public sealed class SceneGaugeGraphic : MaskableGraphic
    {
        private SceneControls controls;
        private static readonly Color Ink = new(.025f, .055f, .11f, .94f);
        private static readonly Color Cyan = new(.22f, .96f, 1);
        private static readonly Color Gold = new(1, .72f, .25f);

        public void Draw(SceneControls value)
        {
            controls = value;
            SetVerticesDirty();
        }

        private static Vector2 Point(float t) => new(24 - 45 * Mathf.Sin(t * Mathf.PI), -110 + 270 * t);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (controls == null || controls.Prompt == ScenePrompt.Hidden) return;
            bool gauge = controls.Prompt == ScenePrompt.Gauge;
            Bar(vh, new(-98, -156), new(98, -156), 62, Ink);
            if (controls.Prompt == ScenePrompt.FreeEscape) return;
            var accent = gauge ? Cyan : Gold;
            Bar(vh, new(-90, -178), new(90, -178), 6, new Color(.17f,.26f,.34f));
            Bar(vh, new(-90, -178), new(-90 + 180 * Mathf.Clamp01(controls.Progress), -178), 6, accent);
            if (!gauge) return;
            for (int i = 0; i < 64; i++)
            {
                float t = i / 64f;
                var a = Point(t);
                var b = Point(t + 1 / 64f);
                Bar(vh, a, b, 26, Ink);
                Bar(vh, a, b, 12, t >= controls.Low && t <= controls.High ? Cyan : new Color(.21f,.34f,.43f));
            }
            var p = Point(controls.Marker);
            Bar(vh, p - Vector2.right * 24, p + Vector2.right * 24, 14, Ink);
            Bar(vh, p - Vector2.right * 21, p + Vector2.right * 21, 7, controls.Charging ? Gold : Color.white);
        }

        private static void Bar(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            int n = vh.currentVertCount;
            var offset = Vector2.Perpendicular((b - a).normalized) * (width * .5f);
            vh.AddVert(a + offset, color, Vector2.zero);
            vh.AddVert(b + offset, color, Vector2.zero);
            vh.AddVert(b - offset, color, Vector2.zero);
            vh.AddVert(a - offset, color, Vector2.zero);
            vh.AddTriangle(n, n + 1, n + 2);
            vh.AddTriangle(n, n + 2, n + 3);
        }
    }
}
