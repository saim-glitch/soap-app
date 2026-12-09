using System;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// When a full screen ad may be shown. Only between levels, never in the first
    /// levels, never closer together than the minimum gap, and never for players who
    /// bought "remove ads". The numbers come from remote settings, with balance.json
    /// as the fallback.
    /// </summary>
    public sealed class AdPolicy
    {
        float lastShownTime;
        int levelsSinceAd;

        public AdPolicy(float now) { lastShownTime = now; }

        public void NoteLevelCompleted() { levelsSinceAd++; }

        public void NoteInterstitialShown(float now)
        {
            lastShownTime = now;
            levelsSinceAd = 0;
        }

        public bool ShouldShowInterstitial(int completedLevel, bool removeAds, bool adsReady, float now,
            int startLevel, int everyNLevels, float minIntervalSeconds)
        {
            if (removeAds || !adsReady) return false;
            if (completedLevel < startLevel) return false;
            if (now - lastShownTime < Mathf.Max(60f, minIntervalSeconds)) return false; // never under 60 seconds
            return levelsSinceAd >= Mathf.Max(1, everyNLevels);
        }
    }

    /// <summary>Shows ads through the ads service and records the analytics around them.</summary>
    public static class AdsFlow
    {
        public const string PlacementBetweenLevels = "between_levels";
        public const string PlacementTripleReward = "triple_level_reward";

        public static void InterstitialBetweenLevels(int completedLevel, Action then)
        {
            var ads = Services.Ads;
            var remote = Services.Remote;
            AdBalance bal = Game.Balance.ads;
            int startLevel = Mathf.Max(bal.interstitialStartLevel, 4); // none in the first three levels
            if (remote != null) startLevel = Mathf.Max(4, remote.GetInt("interstitial_start_level", startLevel));
            int everyN = remote != null ? remote.GetInt("interstitial_every_n_levels", bal.interstitialEveryNLevels) : bal.interstitialEveryNLevels;
            float gap = remote != null ? remote.GetFloat("interstitial_min_interval_sec", bal.interstitialMinIntervalSec) : bal.interstitialMinIntervalSec;
            float now = Time.realtimeSinceStartup;

            bool ready = ads != null && ads.IsInitialized && ads.IsInterstitialReady(PlacementBetweenLevels);
            if (!Game.AdPolicy.ShouldShowInterstitial(completedLevel, Game.Save.removeAds, ready, now, startLevel, everyN, gap))
            {
                if (then != null) then();
                return;
            }
            Game.AdPolicy.NoteInterstitialShown(now);
            AnalyticsEvents.AdShown("interstitial", PlacementBetweenLevels);
            AudioListener.pause = true;
            ads.ShowInterstitial(PlacementBetweenLevels, () =>
            {
                AudioListener.pause = false;
                Game.AdPolicy.NoteInterstitialShown(Time.realtimeSinceStartup);
                if (then != null) then();
            });
        }

        public static bool RewardedAvailable(string placement)
        {
            var ads = Services.Ads;
            return ads != null && ads.IsInitialized && ads.IsRewardedReady(placement);
        }

        public static void Rewarded(string placement, Action<bool> onFinished)
        {
            if (!RewardedAvailable(placement)) { if (onFinished != null) onFinished(false); return; }
            AnalyticsEvents.AdShown("rewarded", placement);
            AudioListener.pause = true;
            Services.Ads.ShowRewarded(placement, earned =>
            {
                AudioListener.pause = false;
                if (onFinished != null) onFinished(earned);
            });
        }
    }
}
