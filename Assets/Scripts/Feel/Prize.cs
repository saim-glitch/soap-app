using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>Builds collectible figures from the part lists in prizes.json.</summary>
    public static class PrizeFactory
    {
        static Vector3 V(float[] a, Vector3 fallback)
        {
            return a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : fallback;
        }

        /// <summary>
        /// Creates the figure with its base on the local origin, scaled so it is one
        /// unit tall. Scale the returned object to the size you need.
        /// </summary>
        public static GameObject Create(PrizeDef def)
        {
            var root = new GameObject("Prize_" + def.id);
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            float minY = float.MaxValue, maxY = float.MinValue;
            float gloss = 0.45f + 0.12f * def.rarity;
            foreach (var part in def.parts)
            {
                Vector3 pos = V(part.pos, Vector3.zero), scale = V(part.scale, Vector3.one), rot = V(part.rot, Vector3.zero);
                var go = new GameObject(part.p);
                go.transform.SetParent(model, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.Euler(rot);
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = MeshLib.Primitive(part.p);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Materials.PlainShared(ColorUtil.Hex(part.color), gloss);
                mr.shadowCastingMode = ShadowCastingMode.On;
                float reach = Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)) * 0.5f;
                minY = Mathf.Min(minY, pos.y - Mathf.Min(reach, scale.y * 0.5f + 0.0001f));
                maxY = Mathf.Max(maxY, pos.y + scale.y * 0.5f);
            }
            if (minY > maxY) { minY = 0f; maxY = 1f; }
            float height = Mathf.Max(0.05f, maxY - minY);
            model.localScale = Vector3.one / height;
            model.localPosition = new Vector3(0f, -minY / height, 0f);
            return root;
        }
    }

    /// <summary>Slow turntable spin on unscaled time.</summary>
    public sealed class Spinner : MonoBehaviour
    {
        public float degreesPerSecond = 70f;
        void Update() { transform.Rotate(0f, degreesPerSecond * Time.unscaledDeltaTime, 0f, Space.World); }
    }

    /// <summary>The prize reveal: the figure rises and grows, a shine sweeps across it and confetti pops.</summary>
    public static class PrizeReveal
    {
        public const float DisplaySize = 0.62f;

        public static void Play(GameObject prize, Vector3 anchor, float hiddenSize, int rarity, bool reduceMotion, Action onDone)
        {
            if (prize == null) { if (onDone != null) onDone(); return; }
            Transform t = prize.transform;
            Vector3 start = anchor;
            Vector3 end = anchor + Vector3.up * 0.28f;
            if (prize.GetComponent<Spinner>() == null) prize.AddComponent<Spinner>();

            if (Game.Cam != null) Game.Cam.RevealPose(end);
            if (Game.Audio != null) Game.Audio.PlayUi("ui_whoosh", 0.8f);

            Tween.To(0f, 1f, reduceMotion ? 0.3f : 0.9f, v =>
            {
                t.position = Vector3.LerpUnclamped(start, end, v);
                float s = Mathf.LerpUnclamped(hiddenSize, DisplaySize, v);
                t.localScale = new Vector3(s, s, s);
            }, reduceMotion ? Ease.OutQuad : Ease.OutBack, null, 0.15f, true, prize);

            Tween.Delay(reduceMotion ? 0.3f : 0.75f, () =>
            {
                if (Game.Audio != null)
                {
                    Game.Audio.PlayUi("prize_reveal_fanfare");
                    Game.Audio.PlayUi("confetti_pop", 0.9f);
                }
                if (Game.Haptics != null) Game.Haptics.FinalPulse();
                if (Game.Fx != null)
                {
                    Game.Fx.Confetti(end + Vector3.up * 0.2f, 90 + rarity * 30);
                    ShineSweep(end, reduceMotion);
                }
            }, true, prize);

            Tween.Delay(reduceMotion ? 0.9f : 1.9f, onDone, true, prize);
        }

        /// <summary>A line of glints that travels across the figure, bottom left to top right.</summary>
        static void ShineSweep(Vector3 center, bool reduceMotion)
        {
            int steps = reduceMotion ? 3 : 9;
            for (int i = 0; i < steps; i++)
            {
                float k = steps == 1 ? 0.5f : (float)i / (steps - 1);
                Vector3 p = center + new Vector3(Mathf.Lerp(-0.3f, 0.3f, k), Mathf.Lerp(0f, 0.6f, k), -0.15f);
                Tween.Delay(i * 0.035f, () => { if (Game.Fx != null) Game.Fx.Glints(p, 3, new Color(1f, 0.97f, 0.8f, 1f), 0.05f); });
            }
        }
    }
}
