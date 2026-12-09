using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// The top of a soap bar as a grid of height samples (128 x 48 by default).
    /// Heights move in whole layers: sample level 0 is the untouched top and each
    /// level is one layer thickness lower. Pure data, no Unity objects, so it can
    /// be tested in Edit Mode.
    /// Local space: X across the bar, Z along the bar, Y up, origin at the centre
    /// of the bottom face.
    /// </summary>
    public sealed class HeightGrid
    {
        public const int DefaultNX = 48;
        public const int DefaultNZ = 128;

        public readonly int nx, nz;
        public readonly float sizeX, sizeZ, cellX, cellZ;
        public readonly float height, layerThickness;
        public readonly int goalLevel;

        public readonly byte[] level;
        public readonly float[] cutTime; // time of the last cut per sample, for the wet highlight
        readonly int[] histogram;

        public int MinLevel { get; private set; }
        public int MaxLevel { get; private set; }
        public long RemovedUnits { get; private set; }
        public long TotalUnits { get { return (long)nx * nz * goalLevel; } }
        public float Progress { get { return TotalUnits == 0 ? 1f : (float)((double)RemovedUnits / TotalUnits); } }
        public bool IsComplete { get { return MinLevel >= goalLevel; } }

        // Samples changed since the last ClearDirty call (inclusive rectangle).
        public bool HasDirty { get; private set; }
        public int DirtyMinX { get; private set; }
        public int DirtyMaxX { get; private set; }
        public int DirtyMinZ { get; private set; }
        public int DirtyMaxZ { get; private set; }

        public const float UncutTime = -1000f;

        public HeightGrid(float sizeX, float sizeZ, float height, float layerThickness, int goalLevel,
            int nx = DefaultNX, int nz = DefaultNZ)
        {
            this.nx = Mathf.Max(2, nx);
            this.nz = Mathf.Max(2, nz);
            this.sizeX = sizeX;
            this.sizeZ = sizeZ;
            this.height = height;
            this.layerThickness = layerThickness;
            this.goalLevel = Mathf.Clamp(goalLevel, 1, 250);
            cellX = sizeX / (this.nx - 1);
            cellZ = sizeZ / (this.nz - 1);
            level = new byte[this.nx * this.nz];
            cutTime = new float[this.nx * this.nz];
            for (int i = 0; i < cutTime.Length; i++) cutTime[i] = UncutTime;
            histogram = new int[this.goalLevel + 1];
            histogram[0] = level.Length;
            strokeStamp = new int[level.Length];
            strokeBase = new byte[level.Length];
            strokeId = 1;
            ClearDirty();
        }

        // Each sample can lose at most one layer per stroke: these remember its level
        // when the current stroke first reached it.
        int[] strokeStamp;
        byte[] strokeBase;
        int strokeId;

        /// <summary>Starts a new stroke. Every sample may lose one more layer in it.</summary>
        public void BeginStroke() { strokeId++; }

        public int Index(int ix, int iz) { return iz * nx + ix; }
        public float SampleX(int ix) { return -sizeX * 0.5f + ix * cellX; }
        public float SampleZ(int iz) { return -sizeZ * 0.5f + iz * cellZ; }
        public float LevelY(int lvl) { return height - lvl * layerThickness; }
        public float HeightAt(int ix, int iz) { return LevelY(level[Index(Mathf.Clamp(ix, 0, nx - 1), Mathf.Clamp(iz, 0, nz - 1))]); }

        /// <summary>Height of the surface at a local position (nearest sample).</summary>
        public float HeightAtLocal(float x, float z)
        {
            int ix = Mathf.RoundToInt((x + sizeX * 0.5f) / cellX);
            int iz = Mathf.RoundToInt((z + sizeZ * 0.5f) / cellZ);
            return HeightAt(ix, iz);
        }

        public bool ContainsLocal(float x, float z, float margin = 0f)
        {
            return Mathf.Abs(x) <= sizeX * 0.5f + margin && Mathf.Abs(z) <= sizeZ * 0.5f + margin;
        }

        public void ClearDirty()
        {
            HasDirty = false;
            DirtyMinX = int.MaxValue; DirtyMinZ = int.MaxValue;
            DirtyMaxX = int.MinValue; DirtyMaxZ = int.MinValue;
        }

        void SampleRange(Vector2 a, Vector2 b, float radius, out int x0, out int x1, out int z0, out int z1)
        {
            float minX = Mathf.Min(a.x, b.x) - radius, maxX = Mathf.Max(a.x, b.x) + radius;
            float minZ = Mathf.Min(a.y, b.y) - radius, maxZ = Mathf.Max(a.y, b.y) + radius;
            x0 = Mathf.Max(0, Mathf.CeilToInt((minX + sizeX * 0.5f) / cellX));
            x1 = Mathf.Min(nx - 1, Mathf.FloorToInt((maxX + sizeX * 0.5f) / cellX));
            z0 = Mathf.Max(0, Mathf.CeilToInt((minZ + sizeZ * 0.5f) / cellZ));
            z1 = Mathf.Min(nz - 1, Mathf.FloorToInt((maxZ + sizeZ * 0.5f) / cellZ));
        }

        static float SqrDistanceToSegment(float px, float pz, Vector2 a, Vector2 b)
        {
            float abx = b.x - a.x, abz = b.y - a.y;
            float apx = px - a.x, apz = pz - a.y;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 1e-12f ? Mathf.Clamp01((apx * abx + apz * abz) / len2) : 0f;
            float dx = apx - abx * t, dz = apz - abz * t;
            return dx * dx + dz * dz;
        }

        /// <summary>
        /// Lowest level number (highest surface) under a blade edge. The edge runs from a
        /// to b in local XZ; radius is half the thickness of the footprint. Returns -1
        /// when the edge is not over the soap.
        /// </summary>
        public int MinLevelUnder(Vector2 a, Vector2 b, float radius)
        {
            int x0, x1, z0, z1;
            SampleRange(a, b, radius, out x0, out x1, out z0, out z1);
            float r2 = radius * radius;
            int min = int.MaxValue;
            for (int iz = z0; iz <= z1; iz++)
            {
                float pz = SampleZ(iz);
                for (int ix = x0; ix <= x1; ix++)
                {
                    if (SqrDistanceToSegment(SampleX(ix), pz, a, b) > r2) continue;
                    int l = level[iz * nx + ix];
                    if (l < min) min = l;
                }
            }
            return min == int.MaxValue ? -1 : min;
        }

        /// <summary>
        /// Lowers every sample under the blade edge to planeLevel (never raises one).
        /// Returns the number of layer units removed and reports how many samples the
        /// edge touched, so callers can tell a full bite from a glancing one.
        /// </summary>
        public int Cut(Vector2 a, Vector2 b, float radius, int planeLevel, float time, out int touched)
        {
            touched = 0;
            planeLevel = Mathf.Clamp(planeLevel, 0, goalLevel);
            int x0, x1, z0, z1;
            SampleRange(a, b, radius, out x0, out x1, out z0, out z1);
            float r2 = radius * radius;
            int removed = 0;
            for (int iz = z0; iz <= z1; iz++)
            {
                float pz = SampleZ(iz);
                for (int ix = x0; ix <= x1; ix++)
                {
                    if (SqrDistanceToSegment(SampleX(ix), pz, a, b) > r2) continue;
                    touched++;
                    int i = iz * nx + ix;
                    int old = level[i];
                    if (strokeStamp[i] != strokeId) { strokeStamp[i] = strokeId; strokeBase[i] = (byte)old; }
                    int target = Mathf.Min(planeLevel, strokeBase[i] + 1);
                    if (old >= target) continue;
                    histogram[old]--;
                    histogram[target]++;
                    level[i] = (byte)target;
                    cutTime[i] = time;
                    removed += target - old;
                    if (ix < DirtyMinX) DirtyMinX = ix;
                    if (ix > DirtyMaxX) DirtyMaxX = ix;
                    if (iz < DirtyMinZ) DirtyMinZ = iz;
                    if (iz > DirtyMaxZ) DirtyMaxZ = iz;
                    HasDirty = true;
                }
            }
            if (removed > 0)
            {
                RemovedUnits += removed;
                RefreshMinMax();
            }
            return removed;
        }

        void RefreshMinMax()
        {
            int min = 0;
            while (min < goalLevel && histogram[min] == 0) min++;
            int max = goalLevel;
            while (max > 0 && histogram[max] == 0) max--;
            MinLevel = min;
            MaxLevel = max;
        }

        /// <summary>Number of samples still above the given level.</summary>
        public int SamplesAbove(int lvl)
        {
            int count = 0;
            for (int l = 0; l < lvl && l <= goalLevel; l++) count += histogram[l];
            return count;
        }
    }
}
