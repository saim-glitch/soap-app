using System;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// The one script in the Boot scene. It creates everything at runtime: data,
    /// save, services, camera, light, table, effects, sound, interface and the first
    /// level. Nothing is wired up in the editor.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        float sessionStart;
        bool sessionOpen;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Input.multiTouchEnabled = false; // one finger controls
            ConfigureAudioLatency();

            // Data and save.
            Game.Db = GameDatabase.LoadFromResources();
            foreach (string problem in Game.Db.Validate()) Debug.LogError("[Data] " + problem);
            Game.SaveSystem = new SaveSystem();
            SaveData save = Game.SaveSystem.Load();
            save.sessions++;

            CreateServices(save);
            Game.Economy = new Economy(Game.Db, save);
            Game.Economy.EnsureDefaults();
            Game.Privacy = new PrivacyManager(save, Game.Db.Balance.privacy);
            Game.AdPolicy = new AdPolicy(Time.realtimeSinceStartup);

            // Scene.
            Camera cam = CreateCamera();
            Game.Cam = cam.gameObject.AddComponent<CameraDirector>();
            Game.Cam.Init(cam, Game.Db.Balance.feel);
            Game.Cam.SetReduceMotion(save.settings.reduceMotion);

            Game.Audio = NewChild("Audio").AddComponent<AudioEngine>();
            Game.Audio.Init(Game.Db, save.settings, cam);
            Game.Haptics = new HapticsDirector(Services.Haptics, save.settings, Game.Db.Balance.haptics);

            Game.World = NewChild("World").AddComponent<WorldView>();
            Game.World.Init(cam);
            Game.Fx = NewChild("Fx").AddComponent<FxDirector>();
            Game.Fx.Init();
            Game.Fx.SetReduceMotion(save.settings.reduceMotion);

            Game.UI = NewChild("UI").AddComponent<UIManager>();
            Game.UI.Init();

            var blade = NewChild("Blade").AddComponent<BladeController>();
            Game.Level = NewChild("Level").AddComponent<LevelController>();
            blade.Init(Game.Level, cam, Game.Db.Balance.blade);
            Game.Level.Init(blade);

            // Privacy: if the choices are already known, analytics and ads start now.
            // Otherwise events queue and ads stay off until the player has answered.
            Game.Privacy.ApplyAtBoot();
            OpenSession();

            // Straight into a level: the first cut is possible as soon as the app is up.
            Game.Level.StartLevel(save.nextLevel);
            Game.UI.ShowHome();
            Game.Audio.PreloadGlobals("ui_tap", "chime_perfect_layer", "flow_full", "final_cut_whoosh");
        }

        GameObject NewChild(string childName)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go;
        }

        /// <summary>
        /// Every outside kit is created here. To use a real kit, replace the mock with
        /// your own class that implements the same interface.
        /// </summary>
        void CreateServices(SaveData save)
        {
            var remoteText = Resources.Load<TextAsset>("Data/remote_defaults");
            Services.Remote = new MockRemoteConfigService(remoteText != null ? remoteText.text : null);
            Services.Remote.Initialize(save.installId, null);

            Services.Analytics = new GatedAnalytics(new MockAnalyticsService());
            Services.Haptics = HapticsFactory.Create();
            Services.Cloud = new MockCloudSaveService();
            Services.Consent = new MockConsentService();
            Services.Ads = new MockAdsService(Game.Db.Balance.ads.mockAdSeconds); // started later by PrivacyManager
            Services.Purchases = new MockPurchaseService();
            Services.Purchases.Initialize(Game.Db.Balance.products, null);
        }

        static void ConfigureAudioLatency()
        {
            // A small audio buffer keeps the gap between a cut and its sound short.
            try
            {
                AudioConfiguration config = AudioSettings.GetConfiguration();
                if (config.dspBufferSize > 256)
                {
                    config.dspBufferSize = 256;
                    if (!AudioSettings.Reset(config)) Debug.LogWarning("[Audio] Could not switch to the low latency buffer.");
                }
            }
            catch (Exception e) { Debug.LogWarning("[Audio] Buffer setup skipped: " + e.Message); }
        }

        Camera CreateCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
            }
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 80f;
            cam.allowHDR = false;
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            return cam;
        }

        void OpenSession()
        {
            if (sessionOpen) return;
            sessionOpen = true;
            sessionStart = Time.realtimeSinceStartup;
            AnalyticsEvents.SessionStart(Game.Save.sessions, Services.Remote.ActiveVariants);
        }

        void CloseSession()
        {
            if (!sessionOpen || Game.Save == null) return;
            sessionOpen = false;
            float seconds = Time.realtimeSinceStartup - sessionStart;
            Game.Save.playSeconds += seconds;
            AnalyticsEvents.SessionEnd(seconds);
            if (Services.Analytics != null) Services.Analytics.Flush();
            if (Game.Haptics != null) Game.Haptics.StopAll();
            Game.Persist();
        }

        void OnApplicationPause(bool paused)
        {
            if (Game.Save == null) return;
            if (paused) CloseSession();
            else if (!sessionOpen)
            {
                Game.Save.sessions++;
                OpenSession();
            }
        }

        void OnApplicationQuit() { CloseSession(); }

        void OnDestroy()
        {
            CameraDirector.RestoreTime();
            AudioListener.pause = false;
            Modal.Reset();
            Game.Clear();
        }
    }
}
