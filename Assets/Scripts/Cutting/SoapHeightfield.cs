using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>
    /// Draws a HeightGrid as a soap bar. The surface is split into chunks of 16 x 16
    /// quads; after a cut only the chunks that contain changed samples are rebuilt,
    /// and each rebuild only rewrites vertex data (the triangles never change).
    /// Border chunks also carry the side walls of the bar.
    /// </summary>
    public sealed class SoapHeightfield : MonoBehaviour
    {
        public const int ChunkQuads = 16;

        sealed class Chunk
        {
            public Mesh mesh;
            public int x0, z0, x1, z1;    // inclusive sample range
            public Vector3[] vertices;
            public Vector3[] normals;
            public Vector2[] uvs;
            public int[] sample;          // grid sample for each vertex
            public byte[] kind;           // 0 top, 1 wall top, 2 wall bottom
        }

        public HeightGrid Grid { get; private set; }
        public int ChunkCount { get { return chunks.Count; } }
        /// <summary>Chunks rebuilt by the last Flush. Useful for the performance checklist.</summary>
        public int LastRebuiltChunks { get; private set; }

        readonly List<Chunk> chunks = new List<Chunk>();
        BoxCollider body;
        int colliderLevel = -1;

        public void Build(HeightGrid grid, Material material)
        {
            Grid = grid;
            int quadsX = grid.nx - 1, quadsZ = grid.nz - 1;
            for (int cz = 0; cz * ChunkQuads < quadsZ; cz++)
                for (int cx = 0; cx * ChunkQuads < quadsX; cx++)
                {
                    int x0 = cx * ChunkQuads, z0 = cz * ChunkQuads;
                    int x1 = Mathf.Min(x0 + ChunkQuads, quadsX), z1 = Mathf.Min(z0 + ChunkQuads, quadsZ);
                    var chunk = CreateChunk(x0, z0, x1, z1);
                    chunks.Add(chunk);

                    var go = new GameObject("Chunk_" + cx + "_" + cz);
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = chunk.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = material;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    Rebuild(chunk);
                }

            body = gameObject.AddComponent<BoxCollider>();
            UpdateCollider();
            grid.ClearDirty();
        }

        Chunk CreateChunk(int x0, int z0, int x1, int z1)
        {
            var g = Grid;
            var chunk = new Chunk { x0 = x0, z0 = z0, x1 = x1, z1 = z1 };
            int vx = x1 - x0 + 1, vz = z1 - z0 + 1;
            var sample = new List<int>(vx * vz + 4 * (vx + vz));
            var kind = new List<byte>(sample.Capacity);
            var wallNormal = new List<Vector3>(sample.Capacity);
            var tris = new List<int>((vx - 1) * (vz - 1) * 6 + 24 * (vx + vz));

            for (int iz = z0; iz <= z1; iz++)
                for (int ix = x0; ix <= x1; ix++)
                {
                    sample.Add(g.Index(ix, iz));
                    kind.Add(0);
                    wallNormal.Add(Vector3.up);
                }
            for (int j = 0; j < vz - 1; j++)
                for (int i = 0; i < vx - 1; i++)
                {
                    int a = j * vx + i, b = a + 1, c = a + vx, d = c + 1;
                    // (a, c, b) faces +Y in Unity's clockwise winding.
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }

            // Side walls on the outer edges of the bar.
            if (x0 == 0) AddWall(chunk, sample, kind, wallNormal, tris, true, 0, z0, z1, Vector3.left);
            if (x1 == g.nx - 1) AddWall(chunk, sample, kind, wallNormal, tris, true, g.nx - 1, z0, z1, Vector3.right);
            if (z0 == 0) AddWall(chunk, sample, kind, wallNormal, tris, false, 0, x0, x1, Vector3.back);
            if (z1 == g.nz - 1) AddWall(chunk, sample, kind, wallNormal, tris, false, g.nz - 1, x0, x1, Vector3.forward);

            int count = sample.Count;
            chunk.sample = sample.ToArray();
            chunk.kind = kind.ToArray();
            chunk.vertices = new Vector3[count];
            chunk.normals = wallNormal.ToArray();
            chunk.uvs = new Vector2[count];
            for (int k = 0; k < count; k++)
            {
                int s = chunk.sample[k];
                chunk.vertices[k] = new Vector3(g.SampleX(s % g.nx), chunk.kind[k] == 2 ? 0f : g.height, g.SampleZ(s / g.nx));
                chunk.uvs[k] = new Vector2(HeightGrid.UncutTime, 0f);
            }

            var mesh = new Mesh { name = "SoapChunk" };
            mesh.MarkDynamic();
            mesh.SetVertices(chunk.vertices);
            mesh.SetNormals(chunk.normals);
            mesh.SetUVs(0, chunk.uvs);
            mesh.SetTriangles(tris, 0, false);
            var min = new Vector3(g.SampleX(x0), 0f, g.SampleZ(z0));
            var max = new Vector3(g.SampleX(x1), g.height, g.SampleZ(z1));
            mesh.bounds = new Bounds((min + max) * 0.5f, max - min);
            chunk.mesh = mesh;
            return chunk;
        }

        void AddWall(Chunk chunk, List<int> sample, List<byte> kind, List<Vector3> normals, List<int> tris,
            bool alongZ, int fixedIndex, int from, int to, Vector3 normal)
        {
            var g = Grid;
            int first = sample.Count;
            for (int k = from; k <= to; k++)
            {
                int s = alongZ ? g.Index(fixedIndex, k) : g.Index(k, fixedIndex);
                sample.Add(s); kind.Add(1); normals.Add(normal);
                sample.Add(s); kind.Add(2); normals.Add(normal);
            }
            for (int k = 0; k < to - from; k++)
            {
                int top0 = first + k * 2, bottom0 = top0 + 1, top1 = top0 + 2, bottom1 = top0 + 3;
                Vector3 p0 = WallPoint(sample[top0], false), p1 = WallPoint(sample[top1], false), pb = WallPoint(sample[bottom0], true);
                // Pick the winding that faces outwards.
                bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, pb - p0), normal) < 0f;
                if (!flip)
                {
                    tris.Add(top0); tris.Add(top1); tris.Add(bottom0);
                    tris.Add(top1); tris.Add(bottom1); tris.Add(bottom0);
                }
                else
                {
                    tris.Add(top0); tris.Add(bottom0); tris.Add(top1);
                    tris.Add(top1); tris.Add(bottom0); tris.Add(bottom1);
                }
            }
        }

        Vector3 WallPoint(int sampleIndex, bool bottom)
        {
            var g = Grid;
            return new Vector3(g.SampleX(sampleIndex % g.nx), bottom ? 0f : g.height, g.SampleZ(sampleIndex / g.nx));
        }

        void Rebuild(Chunk chunk)
        {
            var g = Grid;
            float invX = 1f / (2f * g.cellX), invZ = 1f / (2f * g.cellZ);
            for (int k = 0; k < chunk.sample.Length; k++)
            {
                byte kind = chunk.kind[k];
                if (kind == 2) continue;
                int s = chunk.sample[k];
                float y = g.LevelY(g.level[s]);
                chunk.vertices[k].y = y;
                if (kind != 0) continue;
                int ix = s % g.nx, iz = s / g.nx;
                float dx = (g.HeightAt(ix + 1, iz) - g.HeightAt(ix - 1, iz)) * invX;
                float dz = (g.HeightAt(ix, iz + 1) - g.HeightAt(ix, iz - 1)) * invZ;
                chunk.normals[k] = new Vector3(-dx, 1f, -dz).normalized;
                chunk.uvs[k].x = g.cutTime[s];
            }
            chunk.mesh.SetVertices(chunk.vertices);
            chunk.mesh.SetNormals(chunk.normals);
            chunk.mesh.SetUVs(0, chunk.uvs);
        }

        /// <summary>Rebuilds the chunks touched since the last call. Call once per frame after cutting.</summary>
        public void Flush()
        {
            LastRebuiltChunks = 0;
            var g = Grid;
            if (g == null || !g.HasDirty) return;
            // Normals read one sample to each side, so grow the rectangle by one.
            int minX = g.DirtyMinX - 1, maxX = g.DirtyMaxX + 1, minZ = g.DirtyMinZ - 1, maxZ = g.DirtyMaxZ + 1;
            for (int i = 0; i < chunks.Count; i++)
            {
                var c = chunks[i];
                if (c.x1 < minX || c.x0 > maxX || c.z1 < minZ || c.z0 > maxZ) continue;
                Rebuild(c);
                LastRebuiltChunks++;
            }
            g.ClearDirty();
            UpdateCollider();
        }

        void UpdateCollider()
        {
            // The collider follows the lowest part of the surface so loose pieces never float.
            if (body == null || colliderLevel == Grid.MaxLevel) return;
            colliderLevel = Grid.MaxLevel;
            float h = Mathf.Max(0.02f, Grid.LevelY(colliderLevel));
            body.center = new Vector3(0f, h * 0.5f, 0f);
            body.size = new Vector3(Grid.sizeX, h, Grid.sizeZ);
        }

        public void SetColliderEnabled(bool on) { if (body != null) body.enabled = on; }

        void OnDestroy()
        {
            for (int i = 0; i < chunks.Count; i++) if (chunks[i].mesh != null) Destroy(chunks[i].mesh);
            chunks.Clear();
        }
    }
}
