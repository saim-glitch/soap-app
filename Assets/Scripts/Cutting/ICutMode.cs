using UnityEngine;

namespace SoapStudio
{
    /// <summary>Where the blade is and how it is moving, in world space.</summary>
    public struct BladePose
    {
        public Vector3 position; // centre of the cutting edge
        public Vector3 travel;   // unit direction of travel on the XZ plane
        public Vector3 edge;     // unit direction along the cutting edge on the XZ plane
        public float width;      // total width of the cutting edge
        public int blades;       // number of separate blades sharing that width
        public float speed;      // world units per second
    }

    /// <summary>Everything a cut mode needs to build one level's soap.</summary>
    public sealed class LevelContext
    {
        public LevelDef level;
        public SoapDef soap;
        public BalanceDef balance;
        public GoldenLook golden;      // null unless this is a golden level
        public Transform parent;       // soap is built under this
        public Transform piecesRoot;   // loose pieces live here
        public ICutListener listener;
    }

    /// <summary>Feedback from a cut mode. LevelController turns these into sound, haptics, effects and score.</summary>
    public interface ICutListener
    {
        /// <summary>One cube broke off, or a few millimetres of curl were cut.</summary>
        void OnCutTick(Vector3 worldPosition, float intensity, Color color);
        void OnUnitsRemoved(int units);
        /// <summary>Lowest and highest layer numbers changed (0 = untouched top).</summary>
        void OnLevelsChanged(int minLevel, int maxLevel, Vector3 worldPosition);
    }

    /// <summary>A way of cutting soap. Phase 1 has Shave and Cube; Slice, Carve and Crush plug in here later.</summary>
    public interface ICutMode
    {
        void Build(LevelContext context);
        void StrokeBegin(BladePose pose);
        /// <summary>Cuts along the blade's movement. Returns 0..1: how much of the edge is biting into soap.</summary>
        float StrokeMove(BladePose from, BladePose to, float dt);
        void StrokeEnd(BladePose pose);
        void Tick(float dt);
        /// <summary>World height the blade edge should ride at over this point.</summary>
        float SurfaceY(Vector3 worldPosition, bool stroking);
        float Progress { get; }
        bool IsComplete { get; }
        Bounds WorldBounds { get; }
        /// <summary>Where the hidden prize stands (world space, on the table).</summary>
        Vector3 PrizeAnchor { get; }
        /// <summary>Tallest the prize may be while it is still hidden inside the soap.</summary>
        float PrizeHiddenHeight { get; }
        /// <summary>Removes what is left of the soap so the prize can be shown.</summary>
        void Dissolve(float seconds);
        void Teardown();
    }

    /// <summary>Spring used for jelly soaps: a cut makes the whole bar wobble.</summary>
    public sealed class JellyWobble
    {
        float x, v;
        public float Amount;
        public bool Active { get { return Amount > 0.001f && (Mathf.Abs(x) > 0.0005f || Mathf.Abs(v) > 0.0005f); } }

        public void Kick(float strength) { v += strength * Amount; }

        public Vector3 Step(float dt)
        {
            const float stiffness = 180f, damping = 9f;
            dt = Mathf.Min(dt, 0.033f);
            v += (-stiffness * x - damping * v) * dt;
            x += v * dt;
            x = Mathf.Clamp(x, -1f, 1f);
            return new Vector3(1f + x * 0.035f, 1f - x * 0.05f, 1f + x * 0.035f);
        }
    }

    /// <summary>Plays drop and slide sounds for a loose piece.</summary>
    public sealed class PieceImpact : MonoBehaviour
    {
        float lastSlide;
        Rigidbody body;

        void Awake() { body = GetComponent<Rigidbody>(); }

        void OnCollisionEnter(Collision collision)
        {
            if (Game.Audio == null) return;
            float impact = collision.relativeVelocity.magnitude;
            if (impact < 0.6f) return;
            Game.Audio.PlayDrop(transform.position, Mathf.Clamp01(impact / 5f));
        }

        void OnCollisionStay(Collision collision)
        {
            // Runs for every touching piece every physics step: check at most four times a second.
            if (Game.Audio == null || Time.time - lastSlide < 0.25f) return;
            lastSlide = Time.time;
            if (body == null || body.isKinematic || body.IsSleeping()) return;
            Vector3 vel = body.linearVelocity;
            float lateral = new Vector2(vel.x, vel.z).magnitude;
            if (lateral < 0.5f || Mathf.Abs(vel.y) > 0.6f) return;
            Game.Audio.PlaySlide(transform.position, Mathf.Clamp01(lateral / 3f));
        }
    }
}
