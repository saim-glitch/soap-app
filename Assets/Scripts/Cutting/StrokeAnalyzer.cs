using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Measures how smooth the player's cutting is and turns a finished level into
    /// stars. Smoothness rewards steady, unhurried motion: sudden changes of speed
    /// or direction lower it, and so does frantic speed. Raw speed never raises it.
    /// Pure logic, tested in Edit Mode.
    /// </summary>
    public sealed class StrokeAnalyzer
    {
        readonly StrokeBalance tuning;

        Vector2 lastVelocity;
        bool hasVelocity;
        double smoothSum, smoothTime;

        public int StrokeCount { get; private set; }
        public bool InStroke { get; private set; }
        /// <summary>Live smoothness, 0 (jerky) to 1 (silky).</summary>
        public float CurrentSmoothness { get; private set; }
        public int LayersCompleted { get; private set; }
        public int PerfectLayers { get; private set; }
        int lastMinLevel;

        /// <summary>Smoothness averaged over all time spent cutting.</summary>
        public float AverageSmoothness { get { return smoothTime > 0.0 ? (float)(smoothSum / smoothTime) : 1f; } }

        public StrokeAnalyzer(StrokeBalance tuning)
        {
            this.tuning = tuning ?? new StrokeBalance();
            CurrentSmoothness = 1f;
        }

        public void BeginStroke()
        {
            InStroke = true;
            hasVelocity = false;
            StrokeCount++;
        }

        public void EndStroke()
        {
            InStroke = false;
            hasVelocity = false;
        }

        /// <summary>
        /// Feed one movement sample. delta is the blade movement over dt seconds;
        /// cutting says whether soap was actually removed.
        /// </summary>
        public void AddSample(Vector2 delta, float dt, bool cutting)
        {
            if (dt <= 1e-5f) return;
            Vector2 velocity = delta / dt;
            float speed = velocity.magnitude;
            if (speed < tuning.minSpeed) { hasVelocity = false; return; }

            float instant = 1f;
            if (hasVelocity)
            {
                // Relative change of velocity, scaled to a 60 Hz sample so the result
                // does not depend on frame rate.
                float reference = Mathf.Max(0.5f * (speed + lastVelocity.magnitude), tuning.minSpeed);
                float change = (velocity - lastVelocity).magnitude / reference;
                float per60 = change / (dt * 60f);
                instant = 1f - Mathf.Clamp01(per60 * tuning.jerkSensitivity);
            }
            if (speed > tuning.franticSpeed)
                instant *= Mathf.Clamp01(1f - (speed - tuning.franticSpeed) / Mathf.Max(0.01f, tuning.franticSpeed));

            lastVelocity = velocity;
            hasVelocity = true;

            float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, tuning.smoothTau));
            CurrentSmoothness = Mathf.Lerp(CurrentSmoothness, instant, k);
            if (cutting)
            {
                smoothSum += CurrentSmoothness * dt;
                smoothTime += dt;
            }
        }

        /// <summary>
        /// Call after every cut with the grid's lowest and highest level numbers.
        /// A layer is complete when no sample is left above it. It is perfect when,
        /// at that moment, nothing has been cut deeper: a flat surface with no
        /// leftover strips and no early start on the next layer.
        /// Returns the number of layers completed by this call.
        /// </summary>
        public int NotifyLevels(int minLevel, int maxLevel, out bool perfect)
        {
            perfect = false;
            if (minLevel <= lastMinLevel) return 0;
            int completed = minLevel - lastMinLevel;
            lastMinLevel = minLevel;
            LayersCompleted += completed;
            if (maxLevel == minLevel)
            {
                perfect = true;
                PerfectLayers++;
            }
            return completed;
        }

        /// <summary>Share of completed layers that were perfect, 0..1.</summary>
        public static float ShaveCleanliness(int perfectLayers, int layersCompleted)
        {
            if (layersCompleted <= 0) return 0f;
            return Mathf.Clamp01((float)perfectLayers / layersCompleted);
        }

        /// <summary>1 when the level was cleared within par strokes, falling to 0 at three times par.</summary>
        public static float StrokeEfficiency(int strokes, int par)
        {
            par = Mathf.Max(1, par);
            if (strokes <= par) return 1f;
            return Mathf.Clamp01(1f - (strokes - par) / (2f * par));
        }

        public static float Score(float cleanliness, float smoothness, StarBalance b)
        {
            float wSum = Mathf.Max(0.0001f, b.cleanWeight + b.smoothWeight);
            return Mathf.Clamp01((Mathf.Clamp01(cleanliness) * b.cleanWeight + Mathf.Clamp01(smoothness) * b.smoothWeight) / wSum);
        }

        /// <summary>Stars for a finished level. There is no fail state: the least is one star.</summary>
        public static int ComputeStars(float cleanliness, float smoothness, StarBalance b)
        {
            float score = Score(cleanliness, smoothness, b);
            if (score >= b.threeStar) return 3;
            if (score >= b.twoStar) return 2;
            return 1;
        }
    }

    /// <summary>
    /// The flow bar. Fills while cutting smoothly, drains while cutting roughly and
    /// leaks slowly when idle. Full flow stays on until the bar falls below the
    /// exit threshold, so it does not flicker.
    /// </summary>
    public sealed class FlowMeter
    {
        readonly FlowBalance tuning;
        float idleTime;

        public float Value { get; private set; }
        public bool InFlow { get; private set; }
        /// <summary>Set on the update in which full flow was reached.</summary>
        public bool JustEntered { get; private set; }
        public float FlowSeconds { get; private set; }

        public FlowMeter(FlowBalance tuning) { this.tuning = tuning ?? new FlowBalance(); }

        public void Update(float dt, bool cutting, float smoothness)
        {
            JustEntered = false;
            if (cutting)
            {
                idleTime = 0f;
                float t = Mathf.InverseLerp(tuning.smoothLow, tuning.smoothHigh, smoothness);
                float rate = Mathf.Lerp(-tuning.drainPerSecond, tuning.fillPerSecond, t);
                Value = Mathf.Clamp01(Value + rate * dt);
            }
            else
            {
                idleTime += dt;
                if (idleTime > tuning.idleGraceSeconds) Value = Mathf.Clamp01(Value - tuning.idleDrainPerSecond * dt);
            }

            if (!InFlow && Value >= 1f) { InFlow = true; JustEntered = true; }
            else if (InFlow && Value < tuning.exitThreshold) InFlow = false;
            if (InFlow && cutting) FlowSeconds += dt;
        }

        public void Reset() { Value = 0f; InFlow = false; JustEntered = false; idleTime = 0f; FlowSeconds = 0f; }
    }
}
