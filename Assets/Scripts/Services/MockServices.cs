using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>Mock ads: shows a clearly labelled placeholder screen with an honest countdown.</summary>
    public sealed class MockAdsService : IAdsService
    {
        readonly float seconds;
        public bool IsInitialized { get; private set; }
        public AdPrivacy Privacy { get; private set; }
        public int RewardedShown { get; private set; }
        public int InterstitialsShown { get; private set; }

        public MockAdsService(float seconds) { this.seconds = Mathf.Max(1f, seconds); }

        public void Initialize(AdPrivacy privacy)
        {
            Privacy = privacy;
            IsInitialized = true;
            Debug.Log("[Ads] Mock ads started. personalised=" + privacy.personalized + " childDirected=" + privacy.childDirected);
        }

        public void UpdatePrivacy(AdPrivacy privacy)
        {
            Privacy = privacy;
            Debug.Log("[Ads] Privacy updated. personalised=" + privacy.personalized + " childDirected=" + privacy.childDirected);
        }

        public bool IsRewardedReady(string placement) { return IsInitialized; }
        public bool IsInterstitialReady(string placement) { return IsInitialized; }

        public void ShowRewarded(string placement, Action<bool> onFinished)
        {
            if (!IsInitialized) { if (onFinished != null) onFinished(false); return; }
            RewardedShown++;
            MockAdOverlay.Show(true, seconds, Privacy.personalized, earned => { if (onFinished != null) onFinished(earned); });
        }

        public void ShowInterstitial(string placement, Action onClosed)
        {
            if (!IsInitialized) { if (onClosed != null) onClosed(); return; }
            InterstitialsShown++;
            MockAdOverlay.Show(false, seconds, Privacy.personalized, _ => { if (onClosed != null) onClosed(); });
        }
    }

    /// <summary>Mock store: every purchase succeeds after a short wait and is remembered on the device.</summary>
    public sealed class MockPurchaseService : IPurchaseService
    {
        const string OwnedKey = "mock_iap_owned";
        readonly Dictionary<string, ProductDef> products = new Dictionary<string, ProductDef>();
        readonly HashSet<string> owned = new HashSet<string>();

        public bool IsReady { get; private set; }

        public void Initialize(ProductDef[] defs, Action<bool> onReady)
        {
            products.Clear();
            if (defs != null) foreach (var d in defs) if (!string.IsNullOrEmpty(d.id)) products[d.id] = d;
            owned.Clear();
            foreach (var id in PlayerPrefs.GetString(OwnedKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) owned.Add(id);
            IsReady = true;
            if (onReady != null) onReady(true);
        }

        public string GetPrice(string productId)
        {
            ProductDef d;
            string remote = Services.Remote != null ? Services.Remote.GetString("price_" + productId, null) : null;
            if (!string.IsNullOrEmpty(remote)) return remote;
            return products.TryGetValue(productId, out d) ? d.price : "";
        }

        public bool Owns(string productId) { return owned.Contains(productId); }

        public void Purchase(string productId, Action<bool> onFinished)
        {
            ProductDef d;
            if (!IsReady || !products.TryGetValue(productId, out d)) { if (onFinished != null) onFinished(false); return; }
            Tween.Delay(0.5f, () =>
            {
                if (d.type != "consumable")
                {
                    owned.Add(productId);
                    PlayerPrefs.SetString(OwnedKey, string.Join(",", new List<string>(owned).ToArray()));
                    PlayerPrefs.Save();
                }
                AnalyticsEvents.Purchase(productId, GetPrice(productId));
                if (onFinished != null) onFinished(true);
            });
        }

        public void Restore(Action<string[]> onRestored)
        {
            var list = new List<string>(owned).ToArray();
            Tween.Delay(0.3f, () => { if (onRestored != null) onRestored(list); });
        }
    }

    /// <summary>Mock cloud save: a second file on the device, with a short pretend network wait.</summary>
    public sealed class MockCloudSaveService : ICloudSaveService
    {
        readonly string path;
        public bool IsAvailable { get { return true; } }

        public MockCloudSaveService(string directory = null)
        {
            path = Path.Combine(string.IsNullOrEmpty(directory) ? Application.persistentDataPath : directory, "cloud_mock.json");
        }

        public void Push(string json, Action<bool> onFinished)
        {
            Tween.Delay(0.25f, () =>
            {
                bool ok = true;
                try { File.WriteAllText(path, json ?? ""); }
                catch (Exception e) { ok = false; Debug.LogWarning("[CloudSave] Push failed: " + e.Message); }
                if (onFinished != null) onFinished(ok);
            });
        }

        public void Pull(Action<bool, string> onFinished)
        {
            Tween.Delay(0.25f, () =>
            {
                string json = null;
                try { if (File.Exists(path)) json = File.ReadAllText(path); }
                catch (Exception e) { Debug.LogWarning("[CloudSave] Pull failed: " + e.Message); }
                if (onFinished != null) onFinished(!string.IsNullOrEmpty(json), json);
            });
        }
    }

    /// <summary>
    /// Mock consent: decides from the device region whether a form is needed and shows
    /// the game's own form. A real consent kit would replace both steps.
    /// </summary>
    public sealed class MockConsentService : IConsentService
    {
        static readonly HashSet<string> ConsentRegions = new HashSet<string>
        {
            "AT","BE","BG","HR","CY","CZ","DK","EE","FI","FR","DE","GR","HU","IE","IT","LV","LT","LU","MT","NL",
            "PL","PT","RO","SK","SI","ES","SE","IS","LI","NO","GB","CH"
        };

        public bool IsConsentRequired
        {
            get
            {
                if (Services.Remote != null && Services.Remote.GetBool("force_consent_form", false)) return true;
                try { return ConsentRegions.Contains(RegionInfo.CurrentRegion.TwoLetterISORegionName.ToUpperInvariant()); }
                catch (Exception) { return true; } // unknown region: ask, to be safe
            }
        }

        public void ShowConsentForm(Action<ConsentResult> onFinished)
        {
            ConsentScreen.ShowConsent(result => { if (onFinished != null) onFinished(result); });
        }

        public bool IsTrackingPromptAvailable
        {
            get { return Application.platform == RuntimePlatform.IPhonePlayer || Application.isEditor; }
        }

        public void RequestTrackingAuthorization(Action<bool> onFinished)
        {
            ConsentScreen.ShowTracking(allowed => { if (onFinished != null) onFinished(allowed); });
        }
    }
}
