using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>One loose soap cube. Pooled.</summary>
    public sealed class CubePiece : MonoBehaviour
    {
        public MeshFilter filter;
        public Rigidbody body;

        public static CubePiece Create(Transform parent, Material material)
        {
            var go = new GameObject("Cube");
            go.transform.SetParent(parent, false);
            var piece = go.AddComponent<CubePiece>();
            piece.filter = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.On;
            go.AddComponent<BoxCollider>().size = Vector3.one;
            piece.body = go.AddComponent<Rigidbody>();
            piece.body.mass = 0.08f;
            piece.body.angularDamping = 0.4f;
            piece.body.maxDepenetrationVelocity = 1.5f; // cubes breaking under the blade slide out, not pop
            go.AddComponent<PieceImpact>();
            return piece;
        }

        public void ResetForPool()
        {
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
    }

    /// <summary>
    /// Cube mode. The soap is scored into small cubes. As the blade passes, the cubes
    /// under it break away one after another in a ripple, tumble and pile up.
    /// Cubes still on the bar are drawn with GPU instancing (one draw per layer);
    /// a cube only becomes a physics object when it breaks off.
    /// </summary>
    public sealed class CubeMode : MonoBehaviour, ICutMode
    {
        struct Pending
        {
            public float time;
            public int x, y, z;
            public Vector3 travel;
            public float speed;
        }

        LevelContext ctx;
        Transform root;
        int nx, ny, nz;
        float size, drawSize;
        bool[] alive;      // [y][z][x]
        bool[] scheduled;
        int[] columnHeight; // alive cubes in each column, counted from the bottom
        int[] layerAlive;
        int aliveCount, total;

        Mesh[] layerMesh;
        Color[] layerColor;
        Matrix4x4[][] layerMatrices;
        int[] layerCount;
        bool[] layerDirty;
        Material material;
        RenderParams renderParams;
        Matrix4x4 lastRootMatrix;

        BoxCollider[] columnColliders;
        ObjectPool<CubePiece> pieces;
        readonly List<Pending> pending = new List<Pending>(64);
        readonly JellyWobble wobble = new JellyWobble();
        Rng rng = new Rng(777);
        int planeLayer = -1;
        int lastMinLevel;

        public int AliveCount { get { return aliveCount; } }
        public int Total { get { return total; } }

        int Index(int x, int y, int z) { return (y * nz + z) * nx + x; }
        int Column(int x, int z) { return z * nx + x; }

        Vector3 LocalCenter(int x, int y, int z)
        {
            return new Vector3((x + 0.5f) * size - nx * size * 0.5f, (y + 0.5f) * size, (z + 0.5f) * size - nz * size * 0.5f);
        }

        public void Build(LevelContext context)
        {
            ctx = context;
            var b = ctx.balance.cube;
            bool giant = ctx.level.IsGiant;
            nx = Mathf.Clamp(giant ? b.giantCountX : b.countX, 1, 30);
            nz = Mathf.Clamp(giant ? b.giantCountZ : b.countZ, 1, 34);
            ny = Mathf.Clamp(ctx.level.goal, 1, 6);
            size = b.cubeSize;
            drawSize = size * (1f - Mathf.Clamp(b.gap, 0f, 0.5f));
            total = nx * ny * nz;
            aliveCount = total;

            alive = new bool[total];
            scheduled = new bool[total];
            for (int i = 0; i < total; i++) alive[i] = true;
            columnHeight = new int[nx * nz];
            for (int i = 0; i < columnHeight.Length; i++) columnHeight[i] = ny;
            strokeStamp = new int[nx * nz];
            strokeBaseTop = new int[nx * nz];
            layerAlive = new int[ny];
            for (int y = 0; y < ny; y++) layerAlive[y] = nx * nz;

            root = new GameObject("CubeSoap").transform;
            root.SetParent(ctx.parent, false);

            material = Materials.SoapPiece(ctx.soap, ctx.golden, false);
            Color[] layers = Materials.LayerColors(ctx.soap, ctx.golden);
            layerMesh = new Mesh[ny];
            layerColor = new Color[ny];
            layerMatrices = new Matrix4x4[ny][];
            layerCount = new int[ny];
            layerDirty = new bool[ny];
            for (int y = 0; y < ny; y++)
            {
                layerColor[y] = Materials.LayerColorAt(layers, (y + 0.5f) / ny);
                layerMesh[y] = MeshLib.ColoredCube(layerColor[y]);
                layerMatrices[y] = new Matrix4x4[nx * nz];
                layerDirty[y] = true;
            }
            renderParams = new RenderParams(material)
            {
                shadowCastingMode = ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = WorldBounds
            };

            // One collider per column so loose cubes rest on what is left of the bar.
            var colliderRoot = new GameObject("Columns").transform;
            colliderRoot.SetParent(root, false);
            columnColliders = new BoxCollider[nx * nz];
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    var c = colliderRoot.gameObject.AddComponent<BoxCollider>();
                    columnColliders[Column(x, z)] = c;
                    UpdateColumnCollider(x, z);
                }

            wobble.Amount = ctx.soap.wobble;
            pieces = new ObjectPool<CubePiece>(() => CubePiece.Create(ctx.piecesRoot, material), b.maxPieces, null, p => p.ResetForPool());
            pieces.Prewarm(Mathf.Min(total, b.maxPieces));
        }

        void UpdateColumnCollider(int x, int z)
        {
            var c = columnColliders[Column(x, z)];
            int h = columnHeight[Column(x, z)];
            if (h <= 0) { c.enabled = false; return; }
            Vector3 center = LocalCenter(x, 0, z);
            c.center = new Vector3(center.x, h * size * 0.5f, center.z);
            c.size = new Vector3(size, h * size, size);
        }

        Vector2 ToLocal(Vector3 world)
        {
            Vector3 l = root.InverseTransformPoint(world);
            return new Vector2(l.x, l.z);
        }

        public void StrokeBegin(BladePose pose) { planeLayer = -1; strokeId++; }

        // Each column can lose at most its top cube per stroke: its height when the
        // current stroke first reached it.
        int[] strokeStamp;
        int[] strokeBaseTop;
        int strokeId = 1;

        static float SqrDistanceToSegment(Vector2 p, Vector2 a, Vector2 b, out float along)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            along = len2 > 1e-10f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            return (p - (a + ab * along)).sqrMagnitude;
        }

        public float StrokeMove(BladePose from, BladePose to, float dt)
        {
            if (aliveCount == 0) return 0f;
            Vector2 a = ToLocal(from.position), b = ToLocal(to.position);
            Vector2 edge = new Vector2(to.edge.x, to.edge.z).normalized;
            float half = to.width * 0.5f;
            float radius = size * 0.5f;
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / (size * 0.4f)), 1, 32);
            int hit = 0, covered = 0;

            for (int i = 1; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, (float)i / steps);
                Vector2 e0 = p - edge * half, e1 = p + edge * half;
                float minX = Mathf.Min(e0.x, e1.x) - radius, maxX = Mathf.Max(e0.x, e1.x) + radius;
                float minZ = Mathf.Min(e0.y, e1.y) - radius, maxZ = Mathf.Max(e0.y, e1.y) + radius;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((minX + nx * size * 0.5f) / size));
                int x1 = Mathf.Min(nx - 1, Mathf.FloorToInt((maxX + nx * size * 0.5f) / size));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((minZ + nz * size * 0.5f) / size));
                int z1 = Mathf.Min(nz - 1, Mathf.FloorToInt((maxZ + nz * size * 0.5f) / size));

                if (planeLayer < 0)
                {
                    // The stroke works on the highest layer under the blade when it first touches soap.
                    int top = -1;
                    for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++)
                        {
                            Vector3 c = LocalCenter(x, 0, z);
                            float along;
                            if (SqrDistanceToSegment(new Vector2(c.x, c.z), e0, e1, out along) > radius * radius) continue;
                            top = Mathf.Max(top, columnHeight[Column(x, z)] - 1);
                        }
                    if (top < 0) continue;
                    planeLayer = top;
                }

                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector3 c = LocalCenter(x, 0, z);
                        float along;
                        if (SqrDistanceToSegment(new Vector2(c.x, c.z), e0, e1, out along) > radius * radius) continue;
                        covered++;
                        int col = Column(x, z);
                        int topY = columnHeight[col] - 1;
                        if (strokeStamp[col] != strokeId) { strokeStamp[col] = strokeId; strokeBaseTop[col] = topY; }
                        int lowest = Mathf.Max(planeLayer, strokeBaseTop[col]);
                        float fromCentre = Mathf.Abs(along - 0.5f) * to.width / size; // cubes out from the middle of the blade
                        for (int y = topY; y >= lowest && y >= 0; y--)
                        {
                            int idx = Index(x, y, z);
                            if (!alive[idx] || scheduled[idx]) continue;
                            scheduled[idx] = true;
                            hit++;
                            pending.Add(new Pending
                            {
                                time = Time.time + (fromCentre + (topY - y)) * ctx.balance.cube.rippleDelay,
                                x = x, y = y, z = z, travel = to.travel, speed = to.speed
                            });
                        }
                    }
            }
            if (covered == 0) return 0f;
            return hit > 0 ? 1f : 0f;
        }

        public void StrokeEnd(BladePose pose) { planeLayer = -1; }

        void Break(Pending p)
        {
            int idx = Index(p.x, p.y, p.z);
            if (!alive[idx]) return;
            alive[idx] = false;
            scheduled[idx] = false;
            aliveCount--;
            layerAlive[p.y]--;
            layerDirty[p.y] = true;
            int col = Column(p.x, p.z);
            columnHeight[col] = Mathf.Min(columnHeight[col], p.y);
            UpdateColumnCollider(p.x, p.z);

            Vector3 world = root.TransformPoint(LocalCenter(p.x, p.y, p.z));
            var piece = pieces.Get();
            piece.filter.sharedMesh = layerMesh[p.y];
            piece.transform.SetPositionAndRotation(world, root.rotation);
            piece.transform.localScale = Vector3.one * drawSize;
            float pop = ctx.balance.cube.popImpulse;
            Vector3 side = new Vector3(rng.NextSigned(), 0f, rng.NextSigned()) * 0.45f;
            piece.body.linearVelocity = Vector3.up * pop * rng.Range(0.8f, 1.3f) + p.travel * Mathf.Min(p.speed, 3f) * 0.3f + side;
            piece.body.angularVelocity = new Vector3(rng.NextSigned(), rng.NextSigned(), rng.NextSigned()) * 9f;

            wobble.Kick(1.5f);
            ctx.listener.OnCutTick(world, 1f, layerColor[p.y]);
            ctx.listener.OnUnitsRemoved(1);
            if (layerAlive[p.y] == 0) ReportLevels(world);
        }

        void ReportLevels(Vector3 world)
        {
            int tallest = 0, shortest = ny;
            for (int i = 0; i < columnHeight.Length; i++)
            {
                if (columnHeight[i] > tallest) tallest = columnHeight[i];
                if (columnHeight[i] < shortest) shortest = columnHeight[i];
            }
            int minLevel = ny - tallest, maxLevel = ny - shortest;
            if (minLevel == lastMinLevel) return;
            lastMinLevel = minLevel;
            ctx.listener.OnLevelsChanged(minLevel, maxLevel, world);
        }

        public void Tick(float dt)
        {
            float now = Time.time;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pending[i].time > now) continue;
                var p = pending[i];
                pending.RemoveAt(i);
                Break(p);
            }

            if (wobble.Amount > 0.001f) root.localScale = wobble.Step(dt);

            // Recycle cubes that fell off the table.
            CubePiece lost = null;
            foreach (var piece in pieces.Live) if (piece.transform.position.y < -3f) { lost = piece; break; }
            if (lost != null) pieces.Release(lost);

            Draw();
        }

        void Draw()
        {
            if (aliveCount == 0) return;
            Matrix4x4 rootMatrix = root.localToWorldMatrix;
            bool moved = rootMatrix != lastRootMatrix;
            lastRootMatrix = rootMatrix;
            Vector3 scale = Vector3.one * drawSize;
            for (int y = 0; y < ny; y++)
            {
                if (layerAlive[y] == 0) continue;
                if (layerDirty[y] || moved)
                {
                    // Only layers that changed are refilled.
                    var matrices = layerMatrices[y];
                    int n = 0;
                    for (int z = 0; z < nz; z++)
                        for (int x = 0; x < nx; x++)
                            if (alive[Index(x, y, z)])
                                matrices[n++] = rootMatrix * Matrix4x4.TRS(LocalCenter(x, y, z), Quaternion.identity, scale);
                    layerCount[y] = n;
                    layerDirty[y] = false;
                }
                if (layerCount[y] > 0)
                    Graphics.RenderMeshInstanced(renderParams, layerMesh[y], 0, layerMatrices[y], layerCount[y]);
            }
        }

        public float SurfaceY(Vector3 worldPosition, bool stroking)
        {
            float localY;
            if (stroking && planeLayer >= 0) localY = (planeLayer + 0.3f) * size;
            else
            {
                Vector2 l = ToLocal(worldPosition);
                int x = Mathf.Clamp(Mathf.FloorToInt((l.x + nx * size * 0.5f) / size), 0, nx - 1);
                int z = Mathf.Clamp(Mathf.FloorToInt((l.y + nz * size * 0.5f) / size), 0, nz - 1);
                int h = columnHeight[Column(x, z)];
                localY = stroking ? Mathf.Max(0, h - 1) * size + size * 0.3f : h * size;
            }
            return root.position.y + localY;
        }

        public float Progress { get { return total == 0 ? 1f : 1f - (float)aliveCount / total; } }
        public bool IsComplete { get { return aliveCount == 0; } }

        public Bounds WorldBounds
        {
            get
            {
                var s = new Vector3(nx * size, ny * size, nz * size);
                Vector3 origin = root != null ? root.position : Vector3.zero;
                return new Bounds(origin + Vector3.up * s.y * 0.5f, s);
            }
        }

        public Vector3 PrizeAnchor { get { return root.position; } }
        public float PrizeHiddenHeight { get { return ny * size * 0.86f; } }

        public void Dissolve(float seconds)
        {
            // Every cube has already been cut away; only the colliders are left to switch off.
            if (columnColliders != null) foreach (var c in columnColliders) if (c != null) c.enabled = false;
        }

        public void Teardown()
        {
            pending.Clear();
            if (pieces != null) pieces.ReleaseAll();
            if (ctx != null && ctx.piecesRoot != null)
                for (int i = ctx.piecesRoot.childCount - 1; i >= 0; i--) Destroy(ctx.piecesRoot.GetChild(i).gameObject);
            if (root != null) Destroy(root.gameObject);
            if (layerMesh != null) foreach (var m in layerMesh) if (m != null) Destroy(m);
            if (material != null) Destroy(material);
            Destroy(this);
        }
    }
}
