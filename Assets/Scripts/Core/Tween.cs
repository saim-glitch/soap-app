using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoapStudio
{
    public enum Ease { Linear, InQuad, OutQuad, InOutQuad, OutCubic, InOutCubic, OutBack, OutElastic }

    /// <summary>Handle for a running tween. Call Kill() to stop it early.</summary>
    public sealed class TweenHandle
    {
        internal float from, to, duration, delay, elapsed;
        internal Ease ease;
        internal Action<float> onUpdate;
        internal Action onDone;
        internal bool unscaled, hasOwner, dead;
        internal UnityEngine.Object owner;

        public bool IsAlive { get { return !dead; } }
        public void Kill() { dead = true; }
    }

    /// <summary>
    /// Minimal tween runner. Runs on unscaled time by default so interface motion
    /// is not slowed by the slow motion used on the final cut.
    /// </summary>
    public sealed class Tween : MonoBehaviour
    {
        static Tween runner;
        readonly List<TweenHandle> active = new List<TweenHandle>(64);
        readonly List<TweenHandle> incoming = new List<TweenHandle>(16);

        static Tween Runner
        {
            get
            {
                if (runner == null)
                {
                    var go = new GameObject("TweenRunner");
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                    runner = go.AddComponent<Tween>();
                }
                return runner;
            }
        }

        public static TweenHandle To(float from, float to, float duration, Action<float> onUpdate,
            Ease ease = Ease.OutCubic, Action onDone = null, float delay = 0f, bool unscaled = true,
            UnityEngine.Object owner = null)
        {
            var h = new TweenHandle
            {
                from = from, to = to, duration = Mathf.Max(0.0001f, duration), onUpdate = onUpdate,
                ease = ease, onDone = onDone, delay = delay, unscaled = unscaled,
                owner = owner, hasOwner = owner != null
            };
            Runner.incoming.Add(h);
            return h;
        }

        public static TweenHandle Delay(float seconds, Action action, bool unscaled = true, UnityEngine.Object owner = null)
        {
            return To(0f, 1f, 0.0001f, null, Ease.Linear, action, seconds, unscaled, owner);
        }

        /// <summary>Soft bounce used on buttons and counters.</summary>
        public static void Punch(Transform t, float amount = 0.14f, float duration = 0.28f)
        {
            if (t == null) return;
            To(0f, 1f, duration, v =>
            {
                float s = 1f + Mathf.Sin(v * Mathf.PI * 2f) * amount * (1f - v);
                t.localScale = new Vector3(s, s, s);
            }, Ease.Linear, () => t.localScale = Vector3.one, 0f, true, t);
        }

        /// <summary>Scale from zero to one with a small overshoot.</summary>
        public static TweenHandle PopIn(Transform t, float duration = 0.35f, float delay = 0f, Action onShown = null)
        {
            if (t == null) return null;
            t.localScale = Vector3.zero;
            bool fired = false;
            return To(0f, 1f, duration, v =>
            {
                if (!fired) { fired = true; if (onShown != null) onShown(); }
                t.localScale = new Vector3(v, v, v);
            }, Ease.OutBack, null, delay, true, t);
        }

        public static float Evaluate(Ease ease, float t)
        {
            t = Mathf.Clamp01(t);
            switch (ease)
            {
                case Ease.InQuad: return t * t;
                case Ease.OutQuad: return 1f - (1f - t) * (1f - t);
                case Ease.InOutQuad: return t < 0.5f ? 2f * t * t : 1f - 2f * (1f - t) * (1f - t);
                case Ease.OutCubic: { float u = 1f - t; return 1f - u * u * u; }
                case Ease.InOutCubic: return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
                case Ease.OutBack: { const float c1 = 1.70158f, c3 = c1 + 1f; float u = t - 1f; return 1f + c3 * u * u * u + c1 * u * u; }
                case Ease.OutElastic:
                    if (t <= 0f) return 0f;
                    if (t >= 1f) return 1f;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
                default: return t;
            }
        }

        void Update()
        {
            if (incoming.Count > 0) { active.AddRange(incoming); incoming.Clear(); }
            float dtScaled = Time.deltaTime, dtUnscaled = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var h = active[i];
                if (h.dead || (h.hasOwner && h.owner == null)) { active.RemoveAt(i); continue; }
                float dt = h.unscaled ? dtUnscaled : dtScaled;
                if (h.delay > 0f) { h.delay -= dt; continue; }
                h.elapsed += dt;
                float k = Mathf.Clamp01(h.elapsed / h.duration);
                if (h.onUpdate != null) h.onUpdate(Mathf.LerpUnclamped(h.from, h.to, Evaluate(h.ease, k)));
                if (k >= 1f)
                {
                    h.dead = true;
                    active.RemoveAt(i);
                    if (h.onDone != null) h.onDone();
                }
            }
        }

        void OnDestroy() { if (runner == this) runner = null; }
    }
}
