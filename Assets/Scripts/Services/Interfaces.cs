using System;
using System.Collections.Generic;

namespace SoapStudio
{
    // Every outside kit sits behind one of these interfaces. The game ships with
    // working mock versions, so it runs with no external kits installed. To plug
    // in a real kit, write a class that implements the interface and assign it in
    // GameBootstrap.CreateServices().

    public struct AdPrivacy
    {
        public bool personalized;   // false = only non personalised ads
        public bool childDirected;  // true for players under the child age
    }

    public interface IAdsService
    {
        bool IsInitialized { get; }
        /// <summary>Must not be called before the age answer and consent are known.</summary>
        void Initialize(AdPrivacy privacy);
        void UpdatePrivacy(AdPrivacy privacy);
        bool IsRewardedReady(string placement);
        /// <summary>Calls back with true when the reward was earned.</summary>
        void ShowRewarded(string placement, Action<bool> onFinished);
        bool IsInterstitialReady(string placement);
        void ShowInterstitial(string placement, Action onClosed);
    }

    public interface IPurchaseService
    {
        void Initialize(ProductDef[] products, Action<bool> onReady);
        bool IsReady { get; }
        string GetPrice(string productId);
        bool Owns(string productId);
        void Purchase(string productId, Action<bool> onFinished);
        void Restore(Action<string[]> onRestored);
    }

    public interface IAnalyticsService
    {
        /// <summary>Called once, and only after the player has allowed analytics.</summary>
        void Initialize(string userId);
        void Track(string eventName, Dictionary<string, object> parameters);
        void Flush();
    }

    public interface IRemoteConfigService
    {
        void Initialize(string userId, Action onReady);
        string GetString(string key, string fallback);
        int GetInt(string key, int fallback);
        float GetFloat(string key, float fallback);
        bool GetBool(string key, bool fallback);
        /// <summary>Name of the variant this player is in for an A/B test, or an empty string.</summary>
        string GetVariant(string testName);
        IEnumerable<KeyValuePair<string, string>> ActiveVariants { get; }
    }

    public interface IHapticsService
    {
        bool IsSupported { get; }
        void Initialize();
        /// <summary>Short soft tick. Intensity and sharpness are 0..1.</summary>
        void Tick(float intensity, float sharpness);
        /// <summary>Continuous light vibration. Call every frame while scraping; pass 0 to stop.</summary>
        void SetContinuous(float intensity, float sharpness);
        /// <summary>Strong single pulse.</summary>
        void Pulse(float intensity, float seconds);
        void StopAll();
    }

    public interface ICloudSaveService
    {
        bool IsAvailable { get; }
        void Push(string json, Action<bool> onFinished);
        void Pull(Action<bool, string> onFinished);
    }

    public struct ConsentResult
    {
        public bool analytics;
        public bool personalizedAds;
    }

    public interface IConsentService
    {
        /// <summary>True when the player's region needs a consent form (European players).</summary>
        bool IsConsentRequired { get; }
        void ShowConsentForm(Action<ConsentResult> onFinished);
        /// <summary>True when the platform has a tracking permission prompt (Apple).</summary>
        bool IsTrackingPromptAvailable { get; }
        void RequestTrackingAuthorization(Action<bool> onFinished);
    }

    /// <summary>The one place the game reaches services from.</summary>
    public static class Services
    {
        public static IAdsService Ads;
        public static IPurchaseService Purchases;
        public static GatedAnalytics Analytics;
        public static IRemoteConfigService Remote;
        public static IHapticsService Haptics;
        public static ICloudSaveService Cloud;
        public static IConsentService Consent;
    }
}
