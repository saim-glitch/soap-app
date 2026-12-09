using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>
    /// Particle effects: soap dust puffs, tiny flakes, sparkle glints and confetti.
    /// Each kind is one pooled particle system fed with Emit calls, so there are no
    /// allocations while cutting.
    /// </summary>
    public sealed class FxDirector : MonoBehaviour
    {
        ParticleSystem dust, flakes, glints, confetti;
        bool reduceMotion;

        static readonly Color32[] ConfettiColors =
        {
            new Color32(255, 107, 107, 255), new Color32(255, 210, 63, 255), new Color32(72, 199, 116, 255),
            new Color32(63, 167, 240, 255), new Color32(176, 124, 255, 255), new Color32(255, 143, 184, 255)
        };

        public void Init()
        {
            dust = Make("Dust", Materials.Fx(false, Materials.SoftDot), 220, -0.02f, 0.9f, true);
            flakes = Make("Flakes", Materials.Fx(false, Materials.White), 500, 1f, 1f, false);
            glints = Make("Glints", Materials.Fx(true, Materials.SoftDot), 200, 0f, 1f, true);
            confetti = Make("Confetti", Materials.Fx(false, Materials.White), 400, 0.55f, 1f, false);
        }

        public void SetReduceMotion(bool on) { reduceMotion = on; }

        ParticleSystem Make(string systemName, Material material, int max, float gravity, float endAlphaStart, bool grow)
        {
            var go = new GameObject("Fx_" + systemName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = 0.05f;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(endAlphaStart, 0f), new GradientAlphaKey(endAlphaStart, 0.6f), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(fade);

            if (grow)
            {
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.6f));
            }
            else
            {
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void Update() { Shader.SetGlobalFloat(Materials.SoapTimeId, Time.time); }

        static Vector3 RandomDir(float upBias)
        {
            Vector3 d = Random.insideUnitSphere;
            d.y = Mathf.Abs(d.y) + upBias;
            return d;
        }

        /// <summary>Soft puff of soap dust.</summary>
        public void Dust(Vector3 position, Color color, int count = 2)
        {
            if (reduceMotion) count = Mathf.Min(count, 1);
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = position + Random.insideUnitSphere * 0.04f;
                p.velocity = RandomDir(0.3f) * 0.25f;
                p.startSize = Random.Range(0.1f, 0.22f);
                p.startLifetime = Random.Range(0.5f, 0.9f);
                Color c = color; c.a = 0.35f;
                p.startColor = c;
                dust.Emit(p, 1);
            }
        }

        /// <summary>Tiny flakes. The particle set chooses their look: flakes, crumbs or droplets.</summary>
        public void Flakes(Vector3 position, Vector3 travel, Color color, string particleSet, int count = 4)
        {
            if (reduceMotion) count = Mathf.Max(1, count / 2);
            float sizeMin = 0.012f, sizeMax = 0.03f, speed = 0.9f;
            if (particleSet == "crumbs") { sizeMin = 0.02f; sizeMax = 0.05f; speed = 1.4f; count += 3; }
            else if (particleSet == "droplets") { sizeMin = 0.01f; sizeMax = 0.022f; speed = 1.1f; }
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = position + Random.insideUnitSphere * 0.05f;
                p.velocity = RandomDir(0.6f) * speed * Random.Range(0.5f, 1f) + travel * 0.4f;
                p.startSize = Random.Range(sizeMin, sizeMax);
                p.startLifetime = Random.Range(0.7f, 1.3f);
                p.rotation = Random.Range(0f, 360f);
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));
                flakes.Emit(p, 1);
            }
            if (particleSet == "droplets") Glints(position, 1, new Color(0.8f, 1f, 0.95f, 1f));
        }

        /// <summary>Sparkle glints.</summary>
        public void Glints(Vector3 position, int count, Color color, float spread = 0.12f)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = position + Random.insideUnitSphere * spread + Vector3.up * 0.03f;
                p.velocity = RandomDir(0.2f) * 0.15f;
                p.startSize = Random.Range(0.03f, 0.08f);
                p.startLifetime = Random.Range(0.25f, 0.55f);
                p.startColor = color;
                glints.Emit(p, 1);
            }
        }

        public void Confetti(Vector3 position, int count = 120)
        {
            if (reduceMotion) count = 24;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = RandomDir(1.4f).normalized;
                p.position = position + Random.insideUnitSphere * 0.1f;
                p.velocity = dir * Random.Range(1.5f, 3.6f);
                p.startSize = Random.Range(0.03f, 0.065f);
                p.startLifetime = Random.Range(1.8f, 3f);
                p.rotation = Random.Range(0f, 360f);
                p.startColor = ConfettiColors[Random.Range(0, ConfettiColors.Length)];
                confetti.Emit(p, 1);
            }
        }

        public void ClearAll()
        {
            dust.Clear(); flakes.Clear(); glints.Clear(); confetti.Clear();
        }
    }
}
