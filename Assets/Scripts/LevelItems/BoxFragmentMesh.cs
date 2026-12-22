using System.Collections.Generic;
using Arcatech.Stats;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arcatech
{
    internal sealed class BoxFragmentMesh
    {
        private readonly List<Surface> _surfaces = new();
        private readonly Bounds _box;
        private readonly Material _cutMaterial;
        private readonly bool _fillBoxCuts;
        private readonly bool _rimCuts;

        internal Vector3 Size => _box.size;
        internal bool IncludesSkinnedMeshes { get; }

        internal BoxFragmentMesh(Transform root, Vector3 center, Quaternion rotation, Vector3 size, Material cutMaterial)
        {
            _box = new Bounds(Vector3.zero, size);
            _cutMaterial = cutMaterial != null ? cutMaterial :
                GraphicsSettings.currentRenderPipeline?.defaultMaterial ?? Resources.GetBuiltinResource<Material>("Default-Material.mat");

            var worldToBox = Matrix4x4.TRS(center, rotation, Vector3.one).inverse;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh != null && filter.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled)
                    CaptureSurface(filter.sharedMesh, DamageFeedbackComponent.GetFragmentMaterials(renderer),
                        worldToBox * filter.transform.localToWorldMatrix);
            }

            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh) continue;
                var baked = new Mesh();
                try
                {
                    skin.BakeMesh(baked);
                    CaptureSurface(baked, DamageFeedbackComponent.GetFragmentMaterials(skin),
                        worldToBox * skin.transform.localToWorldMatrix);
                    IncludesSkinnedMeshes = true;
                }
                finally
                {
                    if (Application.isPlaying) Object.Destroy(baked);
                    else Object.DestroyImmediate(baked);
                }
            }

            if (IncludesSkinnedMeshes)
            {
                // A gameplay hitbox may cover only part of an animated model. Keep all
                // visible surfaces, including static attachments, in the slicing volume.
                var extents = _box.extents;
                foreach (var surface in _surfaces)
                    foreach (var vertex in surface.Vertices)
                    {
                        var p = vertex.Position;
                        extents = Vector3.Max(extents, new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)));
                    }
                _box = new Bounds(Vector3.zero, extents * 2f);
                _rimCuts = cutMaterial != null;
            }
            else
                _fillBoxCuts = _surfaces.Count == 0 || CoversBoxFaces();
        }

        internal BoxFragmentMesh(SkinnedMeshRenderer skin, Mesh baked, Vector3 center, Vector3 size, Material cutMaterial)
        {
            _box = new Bounds(Vector3.zero, size);
            _cutMaterial = cutMaterial ? cutMaterial : GraphicsSettings.currentRenderPipeline?.defaultMaterial;
            var worldToBox = Matrix4x4.TRS(center, skin.transform.rotation, Vector3.one).inverse;
            CaptureSurface(baked, DamageFeedbackComponent.GetFragmentMaterials(skin),
                worldToBox * skin.transform.localToWorldMatrix);
            // Rectangular caps would bridge empty space between paired armor pieces.
            _rimCuts = cutMaterial != null;
        }

        private void CaptureSurface(Mesh source, Material[] materials, Matrix4x4 toBox)
        {
#if UNITY_EDITOR
            using var meshData = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(source);
#else
            if (!source.isReadable)
            {
                Debug.LogWarning($"Enable Read/Write on '{source.name}' to preserve its UVs on fragments.", source);
                return;
            }
            using var meshData = Mesh.AcquireReadOnlyMeshData(source);
#endif
            var data = meshData[0];
            bool hasNormals = data.HasVertexAttribute(VertexAttribute.Normal);
            bool hasUvs = data.HasVertexAttribute(VertexAttribute.TexCoord0);
            bool hasColors = data.HasVertexAttribute(VertexAttribute.Color);
            using var positions = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(hasNormals ? data.vertexCount : 0, Allocator.Temp);
            using var uvs = new NativeArray<Vector2>(hasUvs ? data.vertexCount : 0, Allocator.Temp);
            using var colors = new NativeArray<Color>(hasColors ? data.vertexCount : 0, Allocator.Temp);
            data.GetVertices(positions);
            if (hasNormals) data.GetNormals(normals);
            if (hasUvs) data.GetUVs(0, uvs);
            if (hasColors) data.GetColors(colors);

            var normalToBox = toBox.inverse.transpose;
            var vertices = new Vertex[data.vertexCount];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vertex(toBox.MultiplyPoint3x4(positions[i]),
                    hasNormals ? normalToBox.MultiplyVector(normals[i]).normalized : Vector3.zero,
                    hasUvs ? uvs[i] : Vector2.zero, hasColors ? colors[i] : Color.white);
            }

            bool mirrored = toBox.determinant < 0f;
            for (int subMesh = 0; subMesh < data.subMeshCount; subMesh++)
            {
                var descriptor = data.GetSubMesh(subMesh);
                if (descriptor.topology != MeshTopology.Triangles || descriptor.indexCount == 0) continue;

                using var sourceIndices = new NativeArray<int>(descriptor.indexCount, Allocator.Temp);
                data.GetIndices(sourceIndices, subMesh);
                var indices = sourceIndices.ToArray();
                if (mirrored)
                    for (int i = 0; i < indices.Length; i += 3)
                        (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);

                var material = subMesh < materials.Length && materials[subMesh] != null ? materials[subMesh] : _cutMaterial;
                _surfaces.Add(new Surface(vertices, indices, material, hasNormals));
            }
        }

        internal Mesh Build(Bounds fragment, out Material[] materials)
        {
            var geometry = Slice(fragment);
            materials = System.Array.Empty<Material>();
            return geometry.HasTriangles ? geometry.Build(out materials) : null;
        }

        // All vertex data is copied before slicing. Only Build touches Unity mesh objects.
        internal Geometry Slice(Bounds fragment)
        {
            var geometry = new Geometry(fragment.center);
            var rim = _rimCuts ? new List<int>() : null;
            var polygon = new List<Vertex>(9);
            var clipped = new List<Vertex>(9);
            var min = fragment.min;
            var max = fragment.max;
            var boxMin = _box.min;
            var boxMax = _box.max;
            // The outer faces can differ slightly from the box after transforming vertices.
            var tolerance = _box.size.magnitude * 0.00001f;
            var clipMin = min;
            var clipMax = max;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Approximately(min[axis], boxMin[axis])) clipMin[axis] -= tolerance;
                if (Mathf.Approximately(max[axis], boxMax[axis])) clipMax[axis] += tolerance;
            }

            Vertex[] previous = null;
            byte[] codes = null;
            int[] remap = null;
            foreach (var surface in _surfaces)
            {
                var vertices = surface.Vertices;
                if (vertices != previous)
                {
                    previous = vertices;
                    codes = new byte[vertices.Length];
                    remap = new int[vertices.Length];
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var p = vertices[i].Position;
                        codes[i] = (byte)((p.x < clipMin.x ? 1 : p.x > clipMax.x ? 2 : 0) |
                                          (p.y < clipMin.y ? 4 : p.y > clipMax.y ? 8 : 0) |
                                          (p.z < clipMin.z ? 16 : p.z > clipMax.z ? 32 : 0));
                    }
                }
                var indices = new List<int>();
                var src = surface.Indices;
                for (int i = 0; i < src.Length; i += 3)
                {
                    int ia = src[i], ib = src[i+1], ic = src[i+2];
                    if ((codes[ia] & codes[ib] & codes[ic]) != 0) continue;
                    int planes = codes[ia] | codes[ib] | codes[ic];
                    if (planes == 0 && surface.HasNormals)
                    {
                        indices.Add(geometry.Map(vertices, remap, ia));
                        indices.Add(geometry.Map(vertices, remap, ib));
                        indices.Add(geometry.Map(vertices, remap, ic));
                        continue;
                    }
                    var a = vertices[ia];
                    var b = vertices[ib];
                    var c = vertices[ic];
                    if (!surface.HasNormals)
                    {
                        var normal = Vector3.Cross(b.Position - a.Position, c.Position - a.Position).normalized;
                        a = a.WithNormal(normal);
                        b = b.WithNormal(normal);
                        c = c.WithNormal(normal);
                    }

                    polygon.Clear();
                    polygon.Add(a);
                    polygon.Add(b);
                    polygon.Add(c);
                    for (int axis = 0; axis < 3 && polygon.Count >= 3; axis++)
                    {
                        if ((planes & (3 << (2 * axis))) == 0) continue;
                        Clip(polygon, clipped, axis, clipMin[axis], 1f);
                        Clip(clipped, polygon, axis, clipMax[axis], -1f);
                    }

                    geometry.AddPolygon(polygon, indices);
                    if (rim != null && planes != 0 && polygon.Count >= 3)
                        geometry.AddCutEdges(polygon, rim, planes, min, max, tolerance);
                }

                geometry.AddSubMesh(indices, surface.Material);
            }

            // Full rectangular caps are appropriate for box-shaped meshes. On racks and
            // shelves they would create solid faces across openings in the source model.
            if (_fillBoxCuts)
            {
                var capIndices = new List<int>();
                for (int axis = 0; axis < 3; axis++)
                {
                    if (_surfaces.Count == 0 || !Mathf.Approximately(min[axis], boxMin[axis]))
                        AddCap(geometry, capIndices, polygon, min, max, axis, false);
                    if (_surfaces.Count == 0 || !Mathf.Approximately(max[axis], boxMax[axis]))
                        AddCap(geometry, capIndices, polygon, min, max, axis, true);
                }
                geometry.AddSubMesh(capIndices, _cutMaterial);
            }

            if (rim != null) geometry.AddSubMesh(rim, _cutMaterial);
            return geometry;
        }

        private bool CoversBoxFaces()
        {
            var areas = new float[6];
            var min = _box.min;
            var max = _box.max;
            var size = _box.size;
            foreach (var surface in _surfaces)
            {
                for (int i = 0; i < surface.Indices.Length; i += 3)
                {
                    var a = surface.Vertices[surface.Indices[i]].Position;
                    var b = surface.Vertices[surface.Indices[i + 1]].Position;
                    var c = surface.Vertices[surface.Indices[i + 2]].Position;
                    var projectedArea = Vector3.Cross(b - a, c - a) * 0.5f;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        float tolerance = size[axis] * 0.02f;
                        float low = Mathf.Min(a[axis], Mathf.Min(b[axis], c[axis]));
                        float high = Mathf.Max(a[axis], Mathf.Max(b[axis], c[axis]));
                        if (low >= min[axis] - tolerance && high <= min[axis] + tolerance)
                            areas[axis * 2] += Mathf.Abs(projectedArea[axis]);
                        if (low >= max[axis] - tolerance && high <= max[axis] + tolerance)
                            areas[axis * 2 + 1] += Mathf.Abs(projectedArea[axis]);
                    }
                }
            }

            for (int axis = 0; axis < 3; axis++)
            {
                float halfFaceArea = 0.5f * size[(axis + 1) % 3] * size[(axis + 2) % 3];
                if (areas[axis * 2] < halfFaceArea || areas[axis * 2 + 1] < halfFaceArea) return false;
            }
            return true;
        }

        private static void Clip(List<Vertex> input, List<Vertex> output, int axis, float plane, float inward)
        {
            output.Clear();
            if (input.Count < 3) return;

            var previous = input[input.Count - 1];
            float previousDistance = (previous.Position[axis] - plane) * inward;
            foreach (var current in input)
            {
                float distance = (current.Position[axis] - plane) * inward;
                if ((previousDistance < 0f && distance > 0f) || (previousDistance > 0f && distance < 0f))
                    output.Add(Vertex.Lerp(previous, current, previousDistance / (previousDistance - distance)));
                if (distance >= 0f) output.Add(current);

                previous = current;
                previousDistance = distance;
            }
        }

        private static void AddCap(Geometry geometry, List<int> indices, List<Vertex> polygon,
            Vector3 min, Vector3 max, int axis, bool positive)
        {
            int u = (axis + 1) % 3;
            int v = (axis + 2) % 3;
            var a = min;
            a[axis] = positive ? max[axis] : min[axis];
            var b = a;
            b[u] = max[u];
            var c = b;
            c[v] = max[v];
            var d = a;
            d[v] = max[v];
            if (!positive) (b, d) = (d, b);

            var normal = Vector3.zero;
            normal[axis] = positive ? 1f : -1f;
            polygon.Clear();
            polygon.Add(new Vertex(a, normal, new Vector2(a[u], a[v]), Color.white));
            polygon.Add(new Vertex(b, normal, new Vector2(b[u], b[v]), Color.white));
            polygon.Add(new Vertex(c, normal, new Vector2(c[u], c[v]), Color.white));
            polygon.Add(new Vertex(d, normal, new Vector2(d[u], d[v]), Color.white));
            geometry.AddPolygon(polygon, indices);
        }

        internal readonly struct Vertex
        {
            public readonly Vector3 Position;
            public readonly Vector3 Normal;
            public readonly Vector2 Uv;
            public readonly Color Color;

            public Vertex(Vector3 position, Vector3 normal, Vector2 uv, Color color)
            {
                Position = position;
                Normal = normal;
                Uv = uv;
                Color = color;
            }

            public Vertex WithNormal(Vector3 normal) => new Vertex(Position, normal, Uv, Color);

            public static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex(
                Vector3.LerpUnclamped(a.Position, b.Position, t), Vector3.LerpUnclamped(a.Normal, b.Normal, t),
                Vector2.LerpUnclamped(a.Uv, b.Uv, t), Color.LerpUnclamped(a.Color, b.Color, t));
        }

        private readonly struct Surface
        {
            public readonly Vertex[] Vertices;
            public readonly int[] Indices;
            public readonly Material Material;
            public readonly bool HasNormals;

            public Surface(Vertex[] vertices, int[] indices, Material material, bool hasNormals)
            {
                Vertices = vertices;
                Indices = indices;
                Material = material;
                HasNormals = hasNormals;
            }
        }

        internal sealed class Geometry
        {
            private readonly Vector3 _center;
            private readonly List<Vector3> _positions = new();
            private readonly List<Vector3> _normals = new();
            private readonly List<Vector2> _uvs = new();
            private readonly List<Color> _colors = new();
            private readonly List<List<int>> _subMeshes = new();
            private readonly List<Material> _materials = new();

            public Geometry(Vector3 center) => _center = center;
            public bool HasTriangles => _subMeshes.Count > 0;

            internal int Map(Vertex[] source, int[] remap, int index)
            {
                if (remap[index] == 0)
                {
                    var v = source[index];
                    _positions.Add(v.Position - _center);
                    _normals.Add(v.Normal);
                    _uvs.Add(v.Uv);
                    _colors.Add(v.Color);
                    remap[index] = _positions.Count;
                }
                return remap[index] - 1;
            }

            // Give thin armor a two-sided lip only where a triangle crosses a split plane.
            internal void AddCutEdges(List<Vertex> polygon, List<int> rim, int planes,
                Vector3 min, Vector3 max, float tolerance)
            {
                var a = polygon[polygon.Count - 1];
                foreach (var b in polygon)
                {
                    for (int side = 0; side < 6; side++)
                    {
                        if ((planes & (1 << side)) == 0) continue;
                        int axis = side / 2;
                        float plane = (side % 2 == 0 ? min : max)[axis];
                        if (Mathf.Abs(a.Position[axis] - plane) > tolerance ||
                            Mathf.Abs(b.Position[axis] - plane) > tolerance) continue;
                        var edge = b.Position - a.Position;
                        if (edge.sqrMagnitude < 1e-12f) break;
                        var normal = Vector3.Cross(edge, a.Normal + b.Normal).normalized;
                        const float thickness = 0.012f;
                        int start = _positions.Count;
                        var pa = a.Position - _center;
                        var pb = b.Position - _center;
                        _positions.Add(pa);
                        _positions.Add(pb);
                        _positions.Add(pb - b.Normal.normalized * thickness);
                        _positions.Add(pa - a.Normal.normalized * thickness);
                        _uvs.Add(Vector2.zero);
                        _uvs.Add(Vector2.right);
                        _uvs.Add(Vector2.one);
                        _uvs.Add(Vector2.up);
                        for (int k = 0; k < 4; k++)
                        {
                            _normals.Add(normal);
                            _colors.Add(Color.white);
                        }
                        for (int k = 1; k <= 2; k++)
                        {
                            rim.Add(start); rim.Add(start + k); rim.Add(start + k + 1);
                            rim.Add(start); rim.Add(start + k + 1); rim.Add(start + k);
                        }
                        break;
                    }
                    a = b;
                }
            }

            public void AddPolygon(List<Vertex> polygon, List<int> indices)
            {
                if (polygon.Count < 3) return;

                int start = _positions.Count;
                int indexCount = indices.Count;
                for (int i = 1; i < polygon.Count - 1; i++)
                {
                    var first = polygon[i].Position - polygon[0].Position;
                    var second = polygon[i + 1].Position - polygon[0].Position;
                    if (Vector3.Cross(first, second).sqrMagnitude == 0f) continue;
                    indices.Add(start);
                    indices.Add(start + i);
                    indices.Add(start + i + 1);
                }
                if (indices.Count == indexCount) return;

                foreach (var vertex in polygon)
                {
                    _positions.Add(vertex.Position - _center);
                    _normals.Add(vertex.Normal.normalized);
                    _uvs.Add(vertex.Uv);
                    _colors.Add(vertex.Color);
                }
            }

            public void AddSubMesh(List<int> indices, Material material)
            {
                if (indices.Count == 0) return;
                _subMeshes.Add(indices);
                _materials.Add(material);
            }

            public Mesh Build(out Material[] materials)
            {
                var mesh = new Mesh { name = "Destructible Fragment" };
                if (_positions.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_positions);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uvs);
                mesh.SetColors(_colors);
                mesh.subMeshCount = _subMeshes.Count;
                for (int i = 0; i < _subMeshes.Count; i++) mesh.SetTriangles(_subMeshes[i], i, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();

                materials = _materials.ToArray();
                return mesh;
            }
        }
    }
}
