using System.Collections.Generic;
using UnityEngine;

namespace Ovion
{
    /// <summary>
    /// Procedural mesh construction helper producing vertex-coloured meshes. Used for vegetation,
    /// rocks, buildings, floating islands and creature/character parts. Parts never share vertices,
    /// so RecalculateNormals gives smooth spheres but crisp edges between parts.
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(512);
        public readonly List<Color32> Colors = new List<Color32>(512);
        public readonly List<int> Triangles = new List<int>(1536);
        public readonly List<Vector2> Uvs = new List<Vector2>(512);

        public int VertexCount => Vertices.Count;

        public void Clear()
        {
            Vertices.Clear();
            Colors.Clear();
            Triangles.Clear();
            Uvs.Clear();
        }

        public int AddVertex(Vector3 p, Color c, Vector2 uv = default)
        {
            Vertices.Add(p);
            Colors.Add(c);
            Uvs.Add(uv);
            return Vertices.Count - 1;
        }

        public void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int i0 = AddVertex(a, color, new Vector2(0, 0));
            int i1 = AddVertex(b, color, new Vector2(0, 1));
            int i2 = AddVertex(c, color, new Vector2(1, 1));
            int i3 = AddVertex(d, color, new Vector2(1, 0));
            // Unity treats clockwise triangles as front faces; quads are specified counter-clockwise
            // when viewed from the front, so the triangle order is flipped here.
            AddTriangle(i0, i2, i1);
            AddTriangle(i0, i3, i2);
        }

        /// <summary>Axis-aligned (then rotated) box with flat faces.</summary>
        public void AddBox(Vector3 center, Vector3 size, Color color, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
            AddQuad(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), color);    // front (+z)
            AddQuad(P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), P(-1, -1, -1), color); // back
            AddQuad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), color);     // top
            AddQuad(P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1), color); // bottom
            AddQuad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), color); // left
            AddQuad(P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), P(1, -1, -1), color);     // right
        }

        public void AddBox(Vector3 center, Vector3 size, Color color) => AddBox(center, size, color, Quaternion.identity);

        /// <summary>Tapered cylinder (cone when topRadius is 0) along +Y from basePoint.</summary>
        public void AddCylinder(Vector3 basePoint, float height, float bottomRadius, float topRadius, int segments, Color color, bool caps = true, Quaternion? rotation = null)
        {
            Quaternion rot = rotation ?? Quaternion.identity;
            segments = Mathf.Max(3, segments);
            int start = Vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                AddVertex(basePoint + rot * new Vector3(cx * bottomRadius, 0f, cz * bottomRadius), color, new Vector2(i / (float)segments, 0));
                AddVertex(basePoint + rot * new Vector3(cx * topRadius, height, cz * topRadius), color, new Vector2(i / (float)segments, 1));
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = start + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                AddTriangle(b0, t0, t1);
                AddTriangle(b0, t1, b1);
            }
            if (!caps) return;
            if (topRadius > 0.001f)
            {
                int c = AddVertex(basePoint + rot * new Vector3(0, height, 0), color);
                int ring = Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    AddVertex(basePoint + rot * new Vector3(Mathf.Cos(a) * topRadius, height, Mathf.Sin(a) * topRadius), color);
                }
                for (int i = 0; i < segments; i++) AddTriangle(c, ring + i + 1, ring + i);
            }
            if (bottomRadius > 0.001f)
            {
                int c = AddVertex(basePoint, color);
                int ring = Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    AddVertex(basePoint + rot * new Vector3(Mathf.Cos(a) * bottomRadius, 0, Mathf.Sin(a) * bottomRadius), color);
                }
                for (int i = 0; i < segments; i++) AddTriangle(c, ring + i, ring + i + 1);
            }
        }

        private static readonly Dictionary<int, (Vector3[] verts, int[] tris)> IcoCache = new Dictionary<int, (Vector3[], int[])>();

        /// <summary>Returns a unit icosphere (cached by subdivision level).</summary>
        public static (Vector3[] verts, int[] tris) UnitIcosphere(int subdivisions)
        {
            subdivisions = Mathf.Clamp(subdivisions, 0, 3);
            lock (IcoCache)
            {
                if (IcoCache.TryGetValue(subdivisions, out var cached)) return cached;
            }
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var midCache = new Dictionary<long, int>();
                var newTris = new List<int>(tris.Count * 4);
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (midCache.TryGetValue(key, out int idx)) return idx;
                    verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                    idx = verts.Count - 1;
                    midCache[key] = idx;
                    return idx;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    newTris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = newTris;
            }
            var result = (verts.ToArray(), tris.ToArray());
            lock (IcoCache) { IcoCache[subdivisions] = result; }
            return result;
        }

        /// <summary>
        /// Adds a (optionally noise-deformed) ellipsoid. noise displaces vertices radially for organic
        /// rocks and foliage blobs; the deformation is deterministic per seed.
        /// </summary>
        public void AddSphere(Vector3 center, Vector3 radii, Color color, int subdivisions = 1, float noise = 0f, int seed = 0, Color? bottomColor = null)
        {
            var (uv, ut) = UnitIcosphere(subdivisions);
            int start = Vertices.Count;
            for (int i = 0; i < uv.Length; i++)
            {
                Vector3 d = uv[i];
                float n = 1f;
                if (noise > 0f)
                {
                    int hx = Mathf.RoundToInt(d.x * 1000f), hy = Mathf.RoundToInt(d.y * 1000f) + Mathf.RoundToInt(d.z * 777f);
                    n = 1f + (HashUtil.Hash01(hx, hy, seed) - 0.5f) * 2f * noise;
                }
                Vector3 p = center + Vector3.Scale(d * n, radii);
                Color c = bottomColor.HasValue ? Color.Lerp(bottomColor.Value, color, d.y * 0.5f + 0.5f) : color;
                AddVertex(p, c, new Vector2(d.x * 0.5f + 0.5f, d.y * 0.5f + 0.5f));
            }
            for (int i = 0; i < ut.Length; i += 3) AddTriangle(start + ut[i], start + ut[i + 1], start + ut[i + 2]);
        }

        /// <summary>Elongated crystal: hexagonal prism with a pointed tip.</summary>
        public void AddCrystal(Vector3 basePoint, float height, float radius, Color color, Quaternion rotation)
        {
            float bodyH = height * 0.72f;
            AddCylinder(basePoint, bodyH, radius, radius * 0.9f, 6, color, false, rotation);
            Vector3 top = basePoint + rotation * new Vector3(0, bodyH, 0);
            AddCylinder(top, height - bodyH, radius * 0.9f, 0f, 6, Color.Lerp(color, Color.white, 0.35f), false, rotation);
        }

        public Mesh ToMesh(string name, bool recalcNormals = true)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetColors(Colors);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Triangles, 0);
            if (recalcNormals) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
