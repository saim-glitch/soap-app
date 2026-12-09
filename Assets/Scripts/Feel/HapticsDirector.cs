using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Game-side haptics: a soft tick for every cube or curl segment, a light
    /// continuous vibration while scraping that follows speed, and a strong pulse
    /// on the final cut. Honours the on/off switch and the strength slider.
    /// </summary>
    public sealed class HapticsDirector
    {
        readonly IHapticsService service;
        readonly SettingsData settings;
        readonly HapticBalance tuning;
        float sharpness = 0.5f;
        bool scraping;

        public IHapticsService Service { get { return service; } }

        public HapticsDirector(IHapticsService service, SettingsData settings, HapticBalance tuning)
        {
            this.service = service;
            this.settings = settings;
            this.tuning = tuning;
        }

        bool Enabled { get { return service != null && settings.hapticsEnabled && settings.hapticStrength > 0.01f; } }

        /// <summary>Crunchy and glassy soaps feel sharp, creamy and foamy ones feel soft.</summary>
        public void SetFamily(string family)
        {
            switch (family)
            {
                case "dry_crunchy": sharpness = 0.9f; break;
                case "glassy": sharpness = 1f; break;
                case "foamy": sharpness = 0.2f; break;
                default: sharpness = 0.35f; break;
            }
        }

        public void Tick(float intensity = 1f)
        {
            if (!Enabled) return;
            service.Tick(Mathf.Clamp01(tuning.tickIntensity * settings.hapticStrength * Mathf.Lerp(0.6f, 1.3f, Mathf.Clamp01(intensity))), sharpness);
        }

        /// <summary>Call every frame while the blade is cutting. Level is 0..1 from blade speed and bite.</summary>
        public void Scrape(float level)
        {
            if (!Enabled || level <= 0.02f) { StopScrape(); return; }
            scraping = true;
            service.SetContinuous(Mathf.Clamp01(tuning.scrapeIntensity * settings.hapticStrength * Mathf.Lerp(0.4f, 1.4f, Mathf.Clamp01(level))), sharpness * 0.6f);
        }

        public void StopScrape()
        {
            if (!scraping || service == null) return;
            scraping = false;
            service.SetContinuous(0f, 0f);
        }

        public void FinalPulse()
        {
            if (!Enabled) return;
            service.Pulse(Mathf.Clamp01(tuning.finalPulseIntensity * settings.hapticStrength), tuning.finalPulseSeconds);
        }

        public void Preview()
        {
            if (Enabled) service.Tick(Mathf.Clamp01(0.8f * settings.hapticStrength), 0.6f);
        }

        public void StopAll()
        {
            scraping = false;
            if (service != null) service.StopAll();
        }
    }
}
