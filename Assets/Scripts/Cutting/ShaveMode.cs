using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Shave mode. The blade removes one thin layer along its path; a ribbon grows
    /// from each blade and rolls into a curl, then falls when the stroke ends.
    /// A stroke works at one depth: one layer below the highest soap under the
    /// blade when it first touches. Soap already at that depth is left alone, so
    /// going over a cleared area does not dig deeper.
    /// </summary>
    public sealed class ShaveMode : MonoBehaviour, ICutMode
    {
        LevelContext ctx;
        HeightGrid grid;
        SoapHeightfield field;
        Transform root;
        ObjectPool<SoapCurl> curlPool;
        SoapCurl[] activeCurls = new SoapCurl[0];
        float[] curlLimit = new float[0];
        Material pieceMaterial;
        Material barMaterial;
        Color[] layers;
        readonly JellyWobble wobble = new JellyWobble();
        Rng rng = new Rng(12345);

        int planeLevel = -1;
        float tickAccum;
        float scale = 1f;
        bool dissolving;
        Vector3 baseScale = Vector3.one;

        public HeightGrid Grid { get { return grid; } }
        public SoapHeightfield Field { get { return field; } }

        public void Build(LevelContext context)
        {
            ctx = context;
            var b = ctx.balance.shave;
            scale = ctx.level.IsGiant ? b.giantScale : 1f;
            float height = b.baseThickness + ctx.level.goal * b.layerThickness;
            grid = new HeightGrid(b.sizeX, b.sizeZ, height, b.layerThickness, ctx.level.goal);
            layers = Materials.LayerColors(ctx.soap, ctx.golden);

            root = new GameObject("ShaveSoap").transform;
            root.SetParent(ctx.parent, false);
            baseScale = Vector3.one * scale;
            root.localScale = baseScale;

            field = root.gameObject.AddComponent<SoapHeightfield>();
            barMaterial = Materials.SoapBar(ctx.soap, ctx.golden, height, ctx.balance.feel.wetDullSeconds);
            field.Build(grid, barMaterial);
            pieceMaterial = Materials.SoapPiece(ctx.soap, ctx.golden, true);
            wobble.Amount = ctx.soap.wobble;

            curlPool = new ObjectPool<SoapCurl>(() => SoapCurl.Create(ctx.piecesRoot), b.maxCurls, null, c => c.ResetForPool());
            curlPool.CanRecycle = c => !c.Attached; // never take a curl away from a blade
            curlPool.Prewarm(6);
        }

        Vector2 ToLocal(Vector3 world)
        {
            Vector3 l = root.InverseTransformPoint(world);
            return new Vector2(l.x, l.z);
        }

        void EnsureBlades(int blades)
        {
            if (activeCurls.Length == blades) return;
            activeCurls = new SoapCurl[blades];
            curlLimit = new float[blades];
        }

        public void StrokeBegin(BladePose pose)
        {
            planeLevel = -1;
            grid.BeginStroke();
            // Give feedback on the very first bite instead of after a full tick spacing.
            tickAccum = ctx.balance.shave.tickSpacing;
            EnsureBlades(Mathf.Max(1, pose.blades));
        }

        public float StrokeMove(BladePose from, BladePose to, float dt)
        {
            if (dissolving || grid.IsComplete) return 0f;
            int blades = Mathf.Max(1, to.blades);
            EnsureBlades(blades);

            Vector2 a = ToLocal(from.position), b = ToLocal(to.position);
            Vector2 edge = new Vector2(to.edge.x, to.edge.z).normalized;
            float localWidth = to.width / scale;
            float half = localWidth * 0.5f;
            float radius = Mathf.Max(grid.cellX, grid.cellZ) * 0.8f;
            float distLocal = Vector2.Distance(a, b);
            int steps = Mathf.Clamp(Mathf.CeilToInt(distLocal / (radius * 0.75f)), 1, 64);
            float bladeWidth = localWidth / blades;
            float sampleArea = grid.cellX * grid.cellZ;

            int removedTotal = 0;
            float biteSum = 0f, grownSum = 0f;
            for (int k = 0; k < blades; k++)
            {
                float offset = -half + bladeWidth * (k + 0.5f);
                int removed = 0;
                for (int i = 1; i <= steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)i / steps);
                    if (planeLevel < 0)
                    {
                        int top = grid.MinLevelUnder(p - edge * half, p + edge * half, radius);
                        if (top < 0) continue; // not over the soap yet
                        planeLevel = Mathf.Min(top + 1, grid.goalLevel);
                    }
                    Vector2 c = p + edge * offset;
                    int touched;
                    removed += grid.Cut(c - edge * (bladeWidth * 0.5f), c + edge * (bladeWidth * 0.5f), radius, planeLevel, Time.time, out touched);
                }
                removedTotal += removed;
                // Soap is conserved: the ribbon is as long as the area removed divided by its width.
                float grown = removed * sampleArea / bladeWidth * scale;
                float moved = distLocal * scale;
                float bite = removed == 0 ? 0f : (moved > 1e-4f ? Mathf.Clamp01(grown / moved) : 1f);
                biteSum += bite;
                grownSum += grown;
                GrowCurl(k, bite, grown, to, half * scale, bladeWidth * scale);
            }

            float avgBite = biteSum / blades;
            if (removedTotal > 0)
            {
                ctx.listener.OnUnitsRemoved(removedTotal);
                ctx.listener.OnLevelsChanged(grid.MinLevel, grid.MaxLevel, to.position);
                tickAccum += grownSum / blades;
                float spacing = Mathf.Max(0.01f, ctx.balance.shave.tickSpacing);
                int guard = 0;
                while (tickAccum >= spacing && guard++ < 4)
                {
                    tickAccum -= spacing;
                    ctx.listener.OnCutTick(to.position, Mathf.Max(0.3f, avgBite), CurrentColor());
                    wobble.Kick(2.2f);
                }
                if (tickAccum > spacing) tickAccum = spacing;
            }
            return avgBite;
        }

        Color CurrentColor()
        {
            int lvl = Mathf.Max(1, planeLevel);
            float y = grid.LevelY(lvl) + grid.layerThickness * 0.5f;
            return Materials.LayerColorAt(layers, y / grid.height);
        }

        void GrowCurl(int k, float bite, float grown, BladePose pose, float halfWidth, float bladeWidth)
        {
            if (!ctx.soap.curls) return;
            var curl = activeCurls[k];
            if (grown > 0f)
            {
                if (curl == null)
                {
                    curl = curlPool.Get();
                    curl.Begin(bladeWidth * 0.94f, ctx.soap.curlTightness, ctx.balance.shave.curlSegment, pieceMaterial);
                    activeCurls[k] = curl;
                    curlLimit[k] = ctx.soap.curlMaxLength * rng.Range(0.8f, 1.15f);
                }
                curl.Grow(grown, CurrentColor());
            }
            if (curl == null) return;
            Vector3 edgePoint = pose.position + pose.edge * (-halfWidth + bladeWidth * (k + 0.5f));
            curl.Place(edgePoint, pose.travel, pose.edge);
            if (curl.Length >= curlLimit[k]) Release(k, pose);
        }

        void Release(int k, BladePose pose)
        {
            var curl = activeCurls[k];
            if (curl == null) return;
            activeCurls[k] = null;
            if (curl.Length < 0.02f) { curlPool.Release(curl); return; }
            float side = rng.NextSigned();
            Vector3 velocity = pose.travel * Mathf.Min(pose.speed, 2.5f) * 0.35f + Vector3.up * rng.Range(0.6f, 1.1f) + pose.edge * side * 0.5f;
            Vector3 spin = pose.edge * rng.Range(2f, 6f) + Vector3.up * rng.NextSigned() * 2f;
            curl.Detach(velocity, spin);
        }

        public void StrokeEnd(BladePose pose)
        {
            for (int k = 0; k < activeCurls.Length; k++) Release(k, pose);
            planeLevel = -1;
        }

        public void Tick(float dt)
        {
            field.Flush();
            if (!dissolving && wobble.Amount > 0.001f)
                root.localScale = Vector3.Scale(baseScale, wobble.Step(dt));
            // Pieces that fall off the table are returned to the pool.
            SoapCurl lost = null;
            foreach (var c in curlPool.Live) if (c.transform.position.y < -3f) { lost = c; break; }
            if (lost != null) curlPool.Release(lost);
        }

        public float SurfaceY(Vector3 worldPosition, bool stroking)
        {
            float localY;
            if (stroking && planeLevel >= 0) localY = grid.LevelY(planeLevel);
            else
            {
                Vector2 l = ToLocal(worldPosition);
                float x = Mathf.Clamp(l.x, -grid.sizeX * 0.5f, grid.sizeX * 0.5f);
                float z = Mathf.Clamp(l.y, -grid.sizeZ * 0.5f, grid.sizeZ * 0.5f);
                localY = grid.HeightAtLocal(x, z);
                if (stroking) localY -= grid.layerThickness; // about to bite one layer down
            }
            return root.position.y + localY * scale;
        }

        public float Progress { get { return grid.Progress; } }
        public bool IsComplete { get { return grid.IsComplete; } }

        public Bounds WorldBounds
        {
            get
            {
                var size = new Vector3(grid.sizeX, grid.height, grid.sizeZ) * scale;
                return new Bounds(root.position + Vector3.up * size.y * 0.5f, size);
            }
        }

        public Vector3 PrizeAnchor { get { return root.position; } }

        public float PrizeHiddenHeight
        {
            // The top of the figure starts to show through the last layer or two.
            get { return (ctx.balance.shave.baseThickness + grid.layerThickness * 1.3f) * scale; }
        }

        public void Dissolve(float seconds)
        {
            if (dissolving) return;
            dissolving = true;
            field.SetColliderEnabled(false);
            Vector3 start = root.localScale;
            Tween.To(1f, 0f, seconds, v =>
            {
                if (root == null) return;
                root.localScale = new Vector3(start.x * Mathf.Lerp(0.85f, 1f, v), start.y * Mathf.Max(0.001f, v), start.z * Mathf.Lerp(0.85f, 1f, v));
            }, Ease.InQuad, () => { if (root != null) root.gameObject.SetActive(false); }, 0f, true, this);
        }

        public void Teardown()
        {
            if (curlPool != null)
            {
                var all = new System.Collections.Generic.List<SoapCurl>(curlPool.Live);
                curlPool.ReleaseAll();
                foreach (var c in all) if (c != null) Destroy(c.gameObject);
            }
            if (ctx != null && ctx.piecesRoot != null)
                for (int i = ctx.piecesRoot.childCount - 1; i >= 0; i--) Destroy(ctx.piecesRoot.GetChild(i).gameObject);
            if (root != null) Destroy(root.gameObject);
            if (barMaterial != null) Destroy(barMaterial);
            if (pieceMaterial != null) Destroy(pieceMaterial);
            Destroy(this);
        }
    }
}
