using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>
    /// One ribbon of shaved soap. While the stroke continues the ribbon grows from
    /// the blade edge and winds into a spiral (newest soap at the edge, oldest in
    /// the middle). When released it becomes a physics body and falls.
    /// Local space: X along the blade edge, Z along travel, Y up, origin at the
    /// centre of the spiral.
    /// </summary>
    public sealed class SoapCurl : MonoBehaviour
    {
        public const int MaxSegments = 160;

        Mesh mesh;
        MeshRenderer meshRenderer;
        Rigidbody body;
        CapsuleCollider capsule;
        readonly List<Color32> segmentColors = new List<Color32>(MaxSegments);
        Vector3[] vertices;
        Vector3[] normals;
        Color32[] colors;
        static int[] sharedIndices;

        float width, innerRadius, pitch, segmentLength;

        public float Length { get; private set; }
        public bool Attached { get; private set; }
        public float OuterRadius { get; private set; }

        public static SoapCurl Create(Transform parent)
        {
            var go = new GameObject("Curl");
            go.transform.SetParent(parent, false);
            var curl = go.AddComponent<SoapCurl>();
            curl.mesh = new Mesh { name = "Curl" };
            curl.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = curl.mesh;
            curl.meshRenderer = go.AddComponent<MeshRenderer>();
            curl.meshRenderer.shadowCastingMode = ShadowCastingMode.On;
            curl.body = go.AddComponent<Rigidbody>();
            curl.body.mass = 0.05f;
            curl.body.linearDamping = 0.3f;
            curl.body.angularDamping = 1.2f;
            curl.body.isKinematic = true;
            // A curl let go while it still touches the blade is nudged out gently, not shot away.
            curl.body.maxDepenetrationVelocity = 1.0f;
            curl.capsule = go.AddComponent<CapsuleCollider>();
            curl.capsule.direction = 0;
            curl.capsule.enabled = false;
            go.AddComponent<PieceImpact>();
            int count = (MaxSegments + 1) * 2;
            curl.vertices = new Vector3[count];
            curl.normals = new Vector3[count];
            curl.colors = new Color32[count];
            if (sharedIndices == null)
            {
                sharedIndices = new int[MaxSegments * 6];
                for (int i = 0; i < MaxSegments; i++)
                {
                    int v = i * 2, t = i * 6;
                    // Wound so the outside of the roll is the front face.
                    sharedIndices[t] = v; sharedIndices[t + 1] = v + 1; sharedIndices[t + 2] = v + 2;
                    sharedIndices[t + 3] = v + 1; sharedIndices[t + 4] = v + 3; sharedIndices[t + 5] = v + 2;
                }
            }
            return curl;
        }

        /// <summary>Starts a new ribbon. Tightness 0 is a loose roll, 1 a tight one.</summary>
        public void Begin(float ribbonWidth, float tightness, float segment, Material material)
        {
            width = ribbonWidth;
            innerRadius = Mathf.Lerp(0.085f, 0.03f, Mathf.Clamp01(tightness));
            pitch = Mathf.Lerp(0.011f, 0.0045f, Mathf.Clamp01(tightness));
            segmentLength = Mathf.Max(0.008f, segment);
            Length = 0f;
            OuterRadius = innerRadius;
            segmentColors.Clear();
            Attached = true;
            meshRenderer.sharedMaterial = material;
            meshRenderer.enabled = false;
            body.isKinematic = true;
            capsule.enabled = false;
            transform.localScale = Vector3.one;
        }

        /// <summary>Adds freshly cut ribbon at the blade edge.</summary>
        public void Grow(float amount, Color32 color)
        {
            if (!Attached || amount <= 0f) return;
            Length = Mathf.Min(Length + amount, MaxSegments * segmentLength);
            int needed = Mathf.Min(MaxSegments, Mathf.CeilToInt(Length / segmentLength));
            while (segmentColors.Count < needed) segmentColors.Add(color);
            RebuildMesh();
        }

        float ThetaAt(float arc)
        {
            // Arc length of r = innerRadius + pitch * theta.
            return (-innerRadius + Mathf.Sqrt(innerRadius * innerRadius + 2f * pitch * arc)) / pitch;
        }

        void RebuildMesh()
        {
            int segments = segmentColors.Count;
            if (segments < 1) { meshRenderer.enabled = false; return; }
            float thetaMax = ThetaAt(Length);
            OuterRadius = innerRadius + pitch * thetaMax;
            float half = width * 0.5f;
            for (int j = 0; j <= segments; j++)
            {
                float arc = Mathf.Min(j * segmentLength, Length);
                float theta = ThetaAt(arc);
                float radius = innerRadius + pitch * theta;
                // The newest soap (theta = thetaMax) sits straight below the centre, at the blade edge.
                float angle = -Mathf.PI * 0.5f - (thetaMax - theta);
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                var p = new Vector3(0f, radius * sin, radius * cos);
                var n = new Vector3(0f, sin, cos);
                Color32 c = segmentColors[Mathf.Min(j, segments - 1)];
                int v = j * 2;
                vertices[v] = new Vector3(-half, p.y, p.z);
                vertices[v + 1] = new Vector3(half, p.y, p.z);
                normals[v] = n; normals[v + 1] = n;
                colors[v] = c; colors[v + 1] = c;
            }
            int vertexCount = (segments + 1) * 2;
            mesh.Clear(false);
            mesh.SetVertices(vertices, 0, vertexCount);
            mesh.SetNormals(normals, 0, vertexCount);
            mesh.SetColors(colors, 0, vertexCount);
            mesh.SetIndices(sharedIndices, 0, segments * 6, MeshTopology.Triangles, 0, false);
            float r = OuterRadius + 0.01f;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(width, r * 2f, r * 2f));
            meshRenderer.enabled = true;
        }

        /// <summary>Keeps the ribbon's free end on the blade edge.</summary>
        public void Place(Vector3 edgePoint, Vector3 travel, Vector3 edge)
        {
            if (!Attached) return;
            if (travel.sqrMagnitude < 1e-6f) travel = Vector3.forward;
            transform.SetPositionAndRotation(edgePoint + Vector3.up * OuterRadius, Quaternion.LookRotation(travel, Vector3.up));
        }

        /// <summary>Lets go of the blade: the curl falls and settles with physics.</summary>
        public void Detach(Vector3 velocity, Vector3 angularVelocity)
        {
            if (!Attached) return;
            Attached = false;
            float r = Mathf.Max(0.02f, OuterRadius);
            capsule.radius = r;
            capsule.height = Mathf.Max(width, r * 2f);
            capsule.center = Vector3.zero;
            capsule.enabled = true;
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.angularVelocity = angularVelocity;
        }

        public void ResetForPool()
        {
            Attached = false;
            if (body != null)
            {
                if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                body.isKinematic = true;
            }
            if (capsule != null) capsule.enabled = false;
            if (meshRenderer != null) meshRenderer.enabled = false;
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
