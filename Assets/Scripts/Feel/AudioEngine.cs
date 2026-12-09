using System.Collections.Generic;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// All game sound. A looping scrape layer follows blade speed in volume and
    /// pitch; short snaps play for every cube or few millimetres of curl with the
    /// pitch varied by plus or minus 8 percent, never the same sample twice in a
    /// row, and panned to the finger. Drops and slides have their own samples.
    /// Each soap family (creamy, dry and crunchy, glassy, foamy) has its own set.
    /// </summary>
    public sealed class AudioEngine : MonoBehaviour
    {
        const int VoiceCount = 14;
        const float PitchJitter = 0.08f;

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, int> lastIndex = new Dictionary<string, int>();
        AudioSource[] voices;
        int nextVoice;
        AudioSource scrape, shimmer, ambience;

        GameDatabase db;
        SettingsData settings;
        SoundFamilyDef family;
        Camera cam;

        float scrapeVolume, scrapeTargetVolume, scrapePitch = 1f, scrapeTargetPitch = 1f, scrapePan;
        float shimmerVolume, shimmerTarget;
        float dropBudget;
        float maxDropsPerSecond = 14f;

        public void Init(GameDatabase database, SettingsData settingsData, Camera camera)
        {
            db = database;
            settings = settingsData;
            cam = camera;
            maxDropsPerSecond = db.Balance.feel.maxDropSoundsPerSecond;
            voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++) voices[i] = NewSource("Voice" + i, false);
            scrape = NewSource("Scrape", true);
            shimmer = NewSource("FlowShimmer", true);
            ambience = NewSource("Ambience", true);
        }

        AudioSource NewSource(string sourceName, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        /// <summary>A real recording in Resources/Audio wins; otherwise the placeholder is generated.</summary>
        public AudioClip Clip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            AudioClip clip;
            if (clips.TryGetValue(clipName, out clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>("Audio/" + clipName);
            if (clip == null) clip = ProceduralAudio.Generate(clipName);
            clips[clipName] = clip;
            return clip;
        }

        /// <summary>Loads a family's sounds ahead of the first cut, so nothing is generated mid stroke.</summary>
        public void SetFamily(string familyId)
        {
            family = db.Family(familyId);
            if (family == null && db.Sounds.families.Length > 0) family = db.Sounds.families[0];
            if (family == null) return;
            Clip(family.scrape);
            foreach (var n in family.snaps) Clip(n);
            foreach (var n in family.drops) Clip(n);
            foreach (var n in family.slides) Clip(n);
            scrape.Stop();
            scrape.clip = Clip(family.scrape);
            scrapeVolume = 0f; scrapeTargetVolume = 0f;
        }

        public void PreloadGlobals(params string[] names) { foreach (var n in names) Clip(n); }

        /// <summary>
        /// Generates the remaining sounds one per frame after start-up, so the long ones
        /// (fanfare, shimmer) are never generated in the middle of a stroke or a reveal,
        /// and start-up itself stays fast.
        /// </summary>
        public void PreloadGradually(string[] names)
        {
            if (names != null && names.Length > 0) StartCoroutine(PreloadRoutine(names));
        }

        System.Collections.IEnumerator PreloadRoutine(string[] names)
        {
            yield return null;
            yield return null;
            foreach (var n in names)
            {
                Clip(n);
                yield return null;
            }
        }

        public void SetAmbience(string clipName)
        {
            var clip = Clip(clipName);
            if (ambience.clip == clip && ambience.isPlaying) return;
            ambience.clip = clip;
            ambience.volume = 0f;
            if (clip != null) ambience.Play();
        }

        /// <summary>Drives the scrape loop. Intensity is how hard the blade bites, speed01 its speed, pan -1..1.</summary>
        public void SetScrape(float intensity, float speed01, float pan)
        {
            intensity = Mathf.Clamp01(intensity);
            speed01 = Mathf.Clamp01(speed01);
            scrapeTargetVolume = intensity * Mathf.Lerp(0.3f, 1f, speed01);
            scrapeTargetPitch = Mathf.Lerp(0.8f, 1.25f, speed01);
            scrapePan = pan * 0.7f;
        }

        public void StopScrape() { scrapeTargetVolume = 0f; }

        /// <summary>At full flow a shimmering layer joins the mix.</summary>
        public void SetFlow(bool inFlow) { shimmerTarget = inFlow ? 0.5f : 0f; }

        int PickNoRepeat(string key, int count)
        {
            if (count <= 1) return 0;
            int last;
            if (!lastIndex.TryGetValue(key, out last)) last = -1;
            int pick = Random.Range(0, count - (last >= 0 ? 1 : 0));
            if (last >= 0 && pick >= last) pick++;
            lastIndex[key] = pick;
            return pick;
        }

        void PlayVoice(AudioClip clip, float volume, float pan, float pitch)
        {
            if (clip == null || volume <= 0.001f) return;
            var v = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            v.Stop();
            v.clip = clip;
            v.volume = Mathf.Clamp01(volume);
            v.panStereo = Mathf.Clamp(pan, -1f, 1f);
            v.pitch = pitch;
            v.Play();
        }

        static float Jitter() { return 1f + Random.Range(-PitchJitter, PitchJitter); }

        float PanFor(Vector3 world)
        {
            if (cam == null) return 0f;
            Vector3 vp = cam.WorldToViewportPoint(world);
            return Mathf.Clamp(vp.x * 2f - 1f, -1f, 1f) * 0.7f;
        }

        public void PlaySnap(float pan, float intensity)
        {
            if (family == null || family.snaps == null || family.snaps.Length == 0) return;
            int i = PickNoRepeat(family.id + "/snap", family.snaps.Length);
            PlayVoice(Clip(family.snaps[i]), settings.cutVolume * Mathf.Lerp(0.45f, 0.9f, Mathf.Clamp01(intensity)), pan * 0.7f, Jitter());
        }

        public void PlayDrop(Vector3 world, float intensity)
        {
            if (family == null || family.drops == null || family.drops.Length == 0 || dropBudget < 1f) return;
            dropBudget -= 1f;
            int i = PickNoRepeat(family.id + "/drop", family.drops.Length);
            PlayVoice(Clip(family.drops[i]), settings.dropVolume * Mathf.Lerp(0.25f, 0.85f, intensity), PanFor(world), Jitter());
        }

        public void PlaySlide(Vector3 world, float intensity)
        {
            if (family == null || family.slides == null || family.slides.Length == 0 || dropBudget < 1f) return;
            dropBudget -= 1f;
            int i = PickNoRepeat(family.id + "/slide", family.slides.Length);
            PlayVoice(Clip(family.slides[i]), settings.dropVolume * Mathf.Lerp(0.15f, 0.5f, intensity), PanFor(world), Jitter());
        }

        /// <summary>Interface sounds and chimes. They follow the music slider.</summary>
        public void PlayUi(string clipName, float volume = 1f, float pitch = 1f, float pan = 0f)
        {
            PlayVoice(Clip(clipName), settings.musicVolume * volume, pan, pitch);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            dropBudget = Mathf.Min(4f, dropBudget + maxDropsPerSecond * dt);

            // Fast attack so the scrape is heard within a frame, slower release so it does not chop.
            float rate = scrapeTargetVolume > scrapeVolume ? 40f : 9f;
            scrapeVolume = Mathf.Lerp(scrapeVolume, scrapeTargetVolume, 1f - Mathf.Exp(-rate * dt));
            scrapePitch = Mathf.Lerp(scrapePitch, scrapeTargetPitch, 1f - Mathf.Exp(-10f * dt));
            if (scrape.clip != null)
            {
                float v = scrapeVolume * settings.cutVolume * (1f + 0.15f * shimmerVolume);
                if (v > 0.002f && !scrape.isPlaying) scrape.Play();
                else if (v <= 0.002f && scrape.isPlaying && scrapeTargetVolume <= 0f) scrape.Pause();
                scrape.volume = Mathf.Clamp01(v);
                scrape.pitch = scrapePitch;
                scrape.panStereo = scrapePan;
            }

            shimmerVolume = Mathf.Lerp(shimmerVolume, shimmerTarget, 1f - Mathf.Exp(-3f * dt));
            float sv = shimmerVolume * settings.musicVolume;
            if (sv > 0.003f)
            {
                if (shimmer.clip == null) shimmer.clip = Clip("flow_shimmer_loop");
                if (!shimmer.isPlaying) shimmer.Play();
                shimmer.volume = sv;
            }
            else if (shimmer.isPlaying) shimmer.Stop();

            if (ambience.clip != null)
                ambience.volume = Mathf.Lerp(ambience.volume, settings.ambienceVolume * 0.6f, 1f - Mathf.Exp(-2f * dt));
        }
    }
}
