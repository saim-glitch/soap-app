using System.Collections.Generic;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Collects vertices and triangles. Triangle winding is corrected from the vertex
    /// normals, so shapes face outwards whatever order their corners are given in.
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Color32> colors = new List<Color32>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> triangles = new List<int>();

        public int Add(Vector3 position, Vector3 normal, Color32 color, Vector2 uv)
        {
            vertices.Add(position);
            normals.Add(normal);
            colors.Add(color);
            uvs.Add(uv);
            return vertices.Count - 1;
        }

        public int Add(Vector3 position, Vector3 normal) { return Add(position, normal, new Color32(255, 255, 255, 255), Vector2.zero); }

        public void Tri(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            Vector3 wanted = normals[a] + normals[b] + normals[c];
            if (Vector3.Dot(face, wanted) < 0f) { int t = b; b = c; c = t; }
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }

        /// <summary>Quad from four corners given in order around its edge.</summary>
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>Flat quad with its own four vertices.</summary>
        public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color32 color)
        {
            int i0 = Add(a, normal, color, new Vector2(0, 0));
            int i1 = Add(b, normal, color, new Vector2(1, 0));
            int i2 = Add(c, normal, color, new Vector2(1, 1));
            int i3 = Add(d, normal, color, new Vector2(0, 1));
            Quad(i0, i1, i2, i3);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Procedural meshes. All unit shapes are centred on the origin and fit in a 1 x 1 x 1 box.</summary>
    public static class MeshLib
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
        static readonly Color32 White = new Color32(255, 255, 255, 255);

        static Mesh Cached(string key, System.Func<Mesh> build)
        {
            Mesh m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = build();
            cache[key] = m;
            return m;
        }

        public static Mesh UnitBox { get { return Cached("box", () => Box(Vector3.one, White)); } }
        public static Mesh UnitSphere { get { return Cached("sphere", () => Sphere(18, 12)); } }
        public static Mesh UnitCylinder { get { return Cached("cylinder", () => Cylinder(20, 0.5f, 0.5f)); } }
        public static Mesh UnitCone { get { return Cached("cone", () => Cylinder(20, 0.5f, 0.0005f)); } }

        public static Mesh Primitive(string kind)
        {
            switch (kind)
            {
                case "box": return UnitBox;
                case "cylinder": return UnitCylinder;
                case "cone": return UnitCone;
                default: return UnitSphere;
            }
        }

        public static void AppendBox(MeshBuilder b, Vector3 center, Vector3 size, Color32 color)
        {
            Vector3 e = size * 0.5f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 n = axes[axis], u = axes[(axis + 1) % 3], v = axes[(axis + 2) % 3];
                float en = Vector3.Dot(e, n), eu = Vector3.Dot(e, u), ev = Vector3.Dot(e, v);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 c = center + n * (en * sign);
                    b.FlatQuad(c - u * eu - v * ev, c + u * eu - v * ev, c + u * eu + v * ev, c - u * eu + v * ev, n * sign, color);
                }
            }
        }

        public static Mesh Box(Vector3 size, Color32 color)
        {
            var b = new MeshBuilder();
            AppendBox(b, Vector3.zero, size, color);
            return b.ToMesh("Box");
        }

        public static Mesh Sphere(int segments, int rings)
        {
            var b = new MeshBuilder();
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = 2f * Mathf.PI * s / segments;
                    var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    b.Add(n * 0.5f, n, White, new Vector2((float)s / segments, 1f - (float)r / rings));
                }
            }
            int stride = segments + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segments; s++)
                {
                    int i = r * stride + s;
                    if (r > 0) b.Tri(i, i + 1, i + stride);
                    if (r < rings - 1) b.Tri(i + 1, i + stride + 1, i + stride);
                }
            return b.ToMesh("Sphere");
        }

        /// <summary>Cylinder or cone along Y, height 1. Radii are for the bottom and top rims.</summary>
        public static Mesh Cylinder(int sides, float bottomRadius, float topRadius)
        {
            var b = new MeshBuilder();
            float slope = bottomRadius - topRadius; // outward lean of the side normal
            for (int s = 0; s <= sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 n = (dir + Vector3.up * slope).normalized;
                b.Add(dir * bottomRadius + Vector3.down * 0.5f, n, White, new Vector2((float)s / sides, 0));
                b.Add(dir * topRadius + Vector3.up * 0.5f, n, White, new Vector2((float)s / sides, 1));
            }
            for (int s = 0; s < sides; s++)
            {
                int i = s * 2;
                b.Quad(i, i + 2, i + 3, i + 1);
            }
            AppendCap(b, sides, bottomRadius, -0.5f, Vector3.down);
            if (topRadius > 0.001f) AppendCap(b, sides, topRadius, 0.5f, Vector3.up);
            return b.ToMesh("Cylinder");
        }

        static void AppendCap(MeshBuilder b, int sides, float radius, float y, Vector3 normal)
        {
            int center = b.Add(new Vector3(0, y, 0), normal, White, new Vector2(0.5f, 0.5f));
            int first = b.vertices.Count;
            for (int s = 0; s <= sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                b.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius), normal, White, new Vector2(0.5f, 0.5f));
            }
            for (int s = 0; s < sides; s++) b.Tri(center, first + s, first + s + 1);
        }

        /// <summary>Quad in the XY plane, 1 x 1, with a vertical colour gradient. Used for the backdrop.</summary>
        public static Mesh GradientQuad(Color bottom, Color top)
        {
            var b = new MeshBuilder();
            Vector3 n = Vector3.back;
            int i0 = b.Add(new Vector3(-0.5f, -0.5f, 0), n, bottom, new Vector2(0, 0));
            int i1 = b.Add(new Vector3(0.5f, -0.5f, 0), n, bottom, new Vector2(1, 0));
            int i2 = b.Add(new Vector3(0.5f, 0.5f, 0), n, top, new Vector2(1, 1));
            int i3 = b.Add(new Vector3(-0.5f, 0.5f, 0), n, top, new Vector2(0, 1));
            b.Quad(i0, i1, i2, i3);
            return b.ToMesh("GradientQuad");
        }

        /// <summary>Unit cube whose vertex colour is baked in. Used for soap cubes of one layer colour.</summary>
        public static Mesh ColoredCube(Color color) { return Box(Vector3.one, color); }
    }
}
