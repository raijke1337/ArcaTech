using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Arcatech.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LevelMapGraphic : MaskableGraphic
    {
        // A background schematic only. Selectable nodes and routes come from the scene containers.
        private static readonly Vector2[] FacilityOutline =
        {
            new(.08f, .32f), new(.08f, .63f), new(.13f, .72f), new(.21f, .72f),
            new(.21f, .83f), new(.39f, .83f), new(.39f, .72f), new(.55f, .72f),
            new(.55f, .84f), new(.76f, .84f), new(.84f, .73f), new(.84f, .63f),
            new(.93f, .63f), new(.93f, .36f), new(.86f, .28f), new(.74f, .28f),
            new(.74f, .16f), new(.55f, .16f), new(.55f, .24f), new(.37f, .24f),
            new(.37f, .17f), new(.19f, .17f), new(.19f, .32f)
        };

        private readonly List<(Vector2 Position, bool Open)> rooms = new();
        private readonly List<(Vector2 From, Vector2 To, bool Open)> connections = new();

        internal void Clear()
        {
            rooms.Clear();
            connections.Clear();
            SetVerticesDirty();
        }

        internal void AddRoom(Vector2 position, bool open) => rooms.Add((position, open));

        internal void Connect(Vector2 from, Vector2 to, bool open) => connections.Add((from, to, open));

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            var palette = UITheme.Default.Palette;
            Color grid = palette.TechnoBlue;
            grid.a = 0.09f;
            const float spacing = 52f;
            for (float x = spacing; x < rect.width; x += spacing)
                Line(mesh, new Vector2(x, 0) + rect.min, new Vector2(x, rect.height) + rect.min, 1, grid);
            for (float y = spacing; y < rect.height; y += spacing)
                Line(mesh, new Vector2(0, y) + rect.min, new Vector2(rect.width, y) + rect.min, 1, grid);

            Color blueprint = palette.Locked;
            blueprint.a = 0.42f;
            for (int i = 0; i < FacilityOutline.Length; i++)
            {
                Vector2 a = FacilityOutline[i];
                Vector2 b = FacilityOutline[(i + 1) % FacilityOutline.Length];
                Line(mesh, rect.min + Vector2.Scale(a, rect.size), rect.min + Vector2.Scale(b, rect.size), 3, blueprint);
            }

            foreach (var room in rooms)
                Room(mesh, room.Position + rect.min, room.Open ? palette.SecondarySurface : palette.BaseBackground);

            foreach (var (from, to, open) in connections)
            {
                Vector2 a = from + rect.min;
                Vector2 b = to + rect.min;
                float middle = (a.x + b.x) * 0.5f;
                Vector2 elbowA = new(middle, a.y);
                Vector2 elbowB = new(middle, b.y);
                Color tint = open ? palette.ArcaCyan : palette.Locked;
                Route(mesh, a, elbowA, tint, open);
                Route(mesh, elbowA, elbowB, tint, open);
                Route(mesh, elbowB, b, tint, open);
            }
        }

        private static void Room(VertexHelper mesh, Vector2 center, Color tint)
        {
            const float halfWidth = 160, halfHeight = 94, cut = 22;
            int start = mesh.currentVertCount;
            mesh.AddVert(center + new Vector2(-halfWidth + cut, -halfHeight), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-halfWidth, -halfHeight + cut), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-halfWidth, halfHeight - cut), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-halfWidth + cut, halfHeight), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(halfWidth - cut, halfHeight), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(halfWidth, halfHeight - cut), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(halfWidth, -halfHeight + cut), tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(halfWidth - cut, -halfHeight), tint, Vector2.zero);
            for (int i = 1; i < 7; i++) mesh.AddTriangle(start, start + i, start + i + 1);
        }

        private static void Route(VertexHelper mesh, Vector2 a, Vector2 b, Color tint, bool open)
        {
            if (open)
            {
                Line(mesh, a, b, 3, tint);
                return;
            }

            Vector2 direction = (b - a).normalized;
            float distance = Vector2.Distance(a, b);
            for (float offset = 0; offset < distance; offset += 21)
                Line(mesh, a + offset * direction, a + Mathf.Min(offset + 11, distance) * direction, 3, tint);
        }

        private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
        {
            if ((b - a).sqrMagnitude < 0.001f) return;
            Vector2 offset = Vector2.Perpendicular((b - a).normalized) * (width * 0.5f);
            int start = mesh.currentVertCount;
            mesh.AddVert(a - offset, tint, Vector2.zero);
            mesh.AddVert(a + offset, tint, Vector2.zero);
            mesh.AddVert(b + offset, tint, Vector2.zero);
            mesh.AddVert(b - offset, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
