using System.Collections.Generic;
using UnityEngine;

namespace TagGame.Avatars
{
    /// <summary>
    /// Light-weight versions of Unity's sphere, capsule, cylinder and cube (same sizes, far fewer triangles),
    /// so a body made of ~50 parts stays cheap, and thousands of baked bodies can be drawn at once.
    /// </summary>
    public static class LowPoly
    {
        private static readonly Dictionary<long, Mesh> Cache = new Dictionary<long, Mesh>();

        public static Mesh Get(PrimitiveType t, int sides)
        {
            sides = Mathf.Clamp(sides, 4, 32);
            long key = (long)t * 100 + sides;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            switch (t)
            {
                case PrimitiveType.Sphere: m = Capsule(sides, 0f); break;
                case PrimitiveType.Capsule: m = Capsule(sides, 0.5f); break;
                case PrimitiveType.Cylinder: m = Cylinder(sides); break;
                default: m = Cube(); break;
            }
            m.name = t + "_" + sides;
            Cache[key] = m;
            return m;
        }

        /// <summary>Radius 0.5; the straight middle runs from -half to +half (half 0 = a sphere, 0.5 = Unity's capsule).</summary>
        private static Mesh Capsule(int sides, float half)
        {
            int rings = Mathf.Max(2, sides / 4);   // rings per hemisphere
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            // rows from top pole to bottom pole
            var rows = new List<(float y, float r, float ny)>();
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * 0.5f * (1f - i / (float)rings);   // 90° .. 0°
                rows.Add((half + Mathf.Sin(a) * 0.5f, Mathf.Cos(a) * 0.5f, Mathf.Sin(a)));
            }
            for (int i = 0; i <= rings; i++)
            {
                float a = -Mathf.PI * 0.5f * (i / (float)rings);       // 0° .. -90°
                if (i == 0 && half <= 0f) continue;                      // sphere: don't repeat the equator
                rows.Add((-half + Mathf.Sin(a) * 0.5f, Mathf.Cos(a) * 0.5f, Mathf.Sin(a)));
            }
            int cols = sides + 1;
            foreach (var row in rows)
                for (int j = 0; j <= sides; j++)
                {
                    float b = j / (float)sides * Mathf.PI * 2f;
                    float cx = Mathf.Cos(b), cz = Mathf.Sin(b);
                    v.Add(new Vector3(cx * row.r, row.y, cz * row.r));
                    float nr = Mathf.Sqrt(Mathf.Max(0f, 1f - row.ny * row.ny));
                    n.Add(new Vector3(cx * nr, row.ny, cz * nr).normalized);
                }
            for (int i = 0; i < rows.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a0 = i * cols + j, a1 = a0 + 1, b0 = a0 + cols, b1 = b0 + 1;
                    tri.Add(a0); tri.Add(a1); tri.Add(b0);
                    tri.Add(a1); tri.Add(b1); tri.Add(b0);
                }
            return Make(v, n, tri);
        }

        private static Mesh Cylinder(int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            for (int j = 0; j <= sides; j++)
            {
                float b = j / (float)sides * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                v.Add(d * 0.5f + Vector3.up); n.Add(d);
                v.Add(d * 0.5f - Vector3.up); n.Add(d);
            }
            for (int j = 0; j < sides; j++)
            {
                int a = j * 2;
                tri.Add(a); tri.Add(a + 2); tri.Add(a + 1);
                tri.Add(a + 2); tri.Add(a + 3); tri.Add(a + 1);
            }
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? 1f : -1f;
                int c = v.Count;
                v.Add(new Vector3(0f, y, 0f)); n.Add(Vector3.up * y);
                for (int j = 0; j <= sides; j++)
                {
                    float b = j / (float)sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(b) * 0.5f, y, Mathf.Sin(b) * 0.5f)); n.Add(Vector3.up * y);
                }
                for (int j = 0; j < sides; j++)
                {
                    if (cap == 0) { tri.Add(c); tri.Add(c + j + 2); tri.Add(c + j + 1); }
                    else { tri.Add(c); tri.Add(c + j + 1); tri.Add(c + j + 2); }
                }
            }
            return Make(v, n, tri);
        }

        private static Mesh Cube()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 a = Vector3.Cross(d, Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up);
                Vector3 b = Vector3.Cross(d, a);
                int c = v.Count;
                v.Add((d - a - b) * 0.5f); v.Add((d + a - b) * 0.5f); v.Add((d + a + b) * 0.5f); v.Add((d - a + b) * 0.5f);
                for (int k = 0; k < 4; k++) n.Add(d);
                tri.Add(c); tri.Add(c + 2); tri.Add(c + 1);
                tri.Add(c); tri.Add(c + 3); tri.Add(c + 2);
            }
            return Make(v, n, tri);
        }

        private static Mesh Make(List<Vector3> v, List<Vector3> n, List<int> tri)
        {
            var m = new Mesh();
            // every triangle faces outwards (the same way as its corners' normals)
            for (int k = 0; k < tri.Count; k += 3)
            {
                int i0 = tri[k], i1 = tri[k + 1], i2 = tri[k + 2];
                Vector3 fn = Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]);
                if (Vector3.Dot(fn, n[i0] + n[i1] + n[i2]) < 0f) { tri[k + 1] = i2; tri[k + 2] = i1; }
            }
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            m.UploadMeshData(false);
            return m;
        }
    }
}
