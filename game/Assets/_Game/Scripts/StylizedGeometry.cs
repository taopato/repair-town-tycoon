using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Reuses a small chamfered mesh for repeated display objects. The geometry
    // is created at the requested size so bevels stay consistent on wide signs.
    internal static class StylizedGeometry
    {
        private static readonly Dictionary<Vector3, Mesh> Meshes = new Dictionary<Vector3, Mesh>();
        private static Mesh awningPanel;
        private static Mesh cone;

        public static Mesh CurvedAwningPanel()
        {
            if (awningPanel != null) return awningPanel;
            const int columns = 4;
            const int rows = 5;
            var vertices = new List<Vector3>(columns * rows * 2);
            var triangles = new List<int>(columns * rows * 12);
            for (int layer = 0; layer < 2; layer++)
            {
                for (int row = 0; row < rows; row++)
                {
                    float t = row / (float)(rows - 1);
                    for (int column = 0; column < columns; column++)
                    {
                        float across = column / (float)(columns - 1);
                        float scallop = row == rows - 1 ? 0.075f * Mathf.Sin(across * Mathf.PI) : 0f;
                        float height = 0.13f - 0.29f * t + 0.045f * Mathf.Sin(t * Mathf.PI) - scallop;
                        vertices.Add(new Vector3((across - 0.5f) * 0.8f, height - layer * 0.055f, 0.48f - t * 0.96f));
                    }
                }
            }
            int layerCount = columns * rows;
            for (int row = 0; row < rows - 1; row++)
            for (int column = 0; column < columns - 1; column++)
            {
                int a = row * columns + column;
                int b = a + 1;
                int c = a + columns;
                int d = c + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
                triangles.Add(layerCount + a); triangles.Add(layerCount + c); triangles.Add(layerCount + b);
                triangles.Add(layerCount + b); triangles.Add(layerCount + c); triangles.Add(layerCount + d);
            }
            for (int column = 0; column < columns - 1; column++)
            {
                int a = (rows - 1) * columns + column;
                int b = a + 1;
                triangles.Add(a); triangles.Add(layerCount + a); triangles.Add(b);
                triangles.Add(b); triangles.Add(layerCount + a); triangles.Add(layerCount + b);
            }
            awningPanel = new Mesh { name = "Curved striped workshop awning" };
            awningPanel.SetVertices(vertices);
            awningPanel.SetTriangles(triangles, 0);
            awningPanel.RecalculateNormals();
            awningPanel.RecalculateBounds();
            return awningPanel;
        }

        public static Mesh RoundedBox(Vector3 size)
        {
            if (Meshes.TryGetValue(size, out Mesh existing)) return existing;
            // Up to 32 cm round edges with two steps per corner: furniture and buildings stop looking like crates.
            float radius = Mathf.Min(0.32f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.34f);
            Vector3 half = size * 0.5f;
            var vertices = new List<Vector3>(96);
            var normals = new List<Vector3>(96);
            var triangles = new List<int>(324);
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3;
                int v = (axis + 2) % 3;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int start = vertices.Count;
                    for (int row = 0; row < GridCount; row++)
                    {
                        for (int column = 0; column < GridCount; column++)
                        {
                            Vector3 point = Vector3.zero;
                            point[axis] = sign * half[axis];
                            point[u] = GridPoint(half[u], radius, column);
                            point[v] = GridPoint(half[v], radius, row);
                            Vector3 inner = new Vector3(
                                Mathf.Clamp(point.x, -half.x + radius, half.x - radius),
                                Mathf.Clamp(point.y, -half.y + radius, half.y - radius),
                                Mathf.Clamp(point.z, -half.z + radius, half.z - radius));
                            Vector3 direction = (point - inner).normalized;
                            vertices.Add(inner + direction * radius);
                            normals.Add(direction);
                        }
                    }
                    for (int row = 0; row < GridCount - 1; row++)
                    {
                        for (int column = 0; column < GridCount - 1; column++)
                        {
                            int a = start + row * GridCount + column;
                            int b = a + 1;
                            int c = a + GridCount;
                            int d = c + 1;
                            if (sign > 0) { triangles.Add(a); triangles.Add(b); triangles.Add(c); triangles.Add(b); triangles.Add(d); triangles.Add(c); }
                            else { triangles.Add(a); triangles.Add(c); triangles.Add(b); triangles.Add(b); triangles.Add(c); triangles.Add(d); }
                        }
                    }
                }
            }
            Mesh mesh = new Mesh { name = "Soft display box " + size };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Meshes.Add(size, mesh);
            return mesh;
        }

        // Same footprint as Unity's cylinder (radius 0.5, height 2, centred) so callers keep their scale.
        public static Mesh Cone()
        {
            if (cone != null) return cone;
            const int segments = 16;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            float slope = 0.5f / 2f;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 rim = new Vector3(Mathf.Cos(angle) * 0.5f, -1f, Mathf.Sin(angle) * 0.5f);
                Vector3 normal = new Vector3(Mathf.Cos(angle), slope, Mathf.Sin(angle)).normalized;
                vertices.Add(rim); normals.Add(normal);
                vertices.Add(new Vector3(0f, 1f, 0f)); normals.Add(normal);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 2);
            }
            int centre = vertices.Count;
            vertices.Add(new Vector3(0f, -1f, 0f)); normals.Add(Vector3.down);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                vertices.Add(new Vector3(Mathf.Cos(angle) * 0.5f, -1f, Mathf.Sin(angle) * 0.5f)); normals.Add(Vector3.down);
            }
            for (int i = 0; i < segments; i++) { triangles.Add(centre); triangles.Add(centre + 2 + i); triangles.Add(centre + 1 + i); }
            cone = new Mesh { name = "Soft cone" };
            cone.SetVertices(vertices);
            cone.SetNormals(normals);
            cone.SetTriangles(triangles, 0);
            cone.RecalculateBounds();
            return cone;
        }

        private const int GridCount = 6;

        // Six points across a face: the edge, half-way round the corner, the flat start, and the same mirrored.
        private static float GridPoint(float half, float radius, int index)
        {
            switch (index)
            {
                case 0: return -half;
                case 1: return -half + radius * 0.38f;
                case 2: return -half + radius;
                case 3: return half - radius;
                case 4: return half - radius * 0.38f;
                default: return half;
            }
        }
    }
}
