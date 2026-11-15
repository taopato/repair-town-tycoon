using System.Collections.Generic;
using UnityEngine;

namespace RepairTown
{
    // Reuses a small chamfered mesh for repeated display objects. The geometry
    // is created at the requested size so bevels stay consistent on wide signs.
    internal static class StylizedGeometry
    {
        private static readonly Dictionary<Vector3, Mesh> Meshes = new Dictionary<Vector3, Mesh>();

        public static Mesh RoundedBox(Vector3 size)
        {
            if (Meshes.TryGetValue(size, out Mesh existing)) return existing;
            float radius = Mathf.Min(0.13f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.32f);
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
                    for (int row = 0; row < 4; row++)
                    {
                        for (int column = 0; column < 4; column++)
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
                    for (int row = 0; row < 3; row++)
                    {
                        for (int column = 0; column < 3; column++)
                        {
                            int a = start + row * 4 + column;
                            int b = a + 1;
                            int c = a + 4;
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

        private static float GridPoint(float half, float radius, int index)
        {
            if (index == 0) return -half;
            if (index == 1) return -half + radius;
            if (index == 2) return half - radius;
            return half;
        }
    }
}
