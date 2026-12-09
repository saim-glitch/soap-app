using System;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Age question, consent and tracking permission. Until the age answer and (where
    /// needed) consent are in, analytics events are only queued and the ads kit is
    /// not started, so no event and no advertising identifier leaves the device.
    /// </summary>
    public sealed class PrivacyManager
    {
        readonly SaveData save;
        readonly PrivacyBalance tuning;
        bool flowRunning;

        public PrivacyManager(SaveData save, PrivacyBalance tuning)
        {
            this.save = save;
            this.tuning = tuning;
        }

        PrivacyData P { get { return save.privacy; } }

        /// <summary>True once the age is known and consent is answered where it is required.</summary>
        public bool IsResolved { get { return P.ageAnswered && (!P.consentRequired || P.consentAnswered); } }
        public bool IsFlowRunning { get { return flowRunning; } }
        public bool IsChild { get { return P.ageAnswered && P.isChild; } }

        public bool AnalyticsAllowed
        {
            get
            {
                if (!IsResolved) return false;
                if (P.isChild) return tuning.analyticsForChildren;
                return !P.consentRequired || P.analyticsConsent;
            }
        }

        public bool PersonalizedAdsAllowed
        {
            get
            {
                if (!IsResolved || P.isChild) return false;
                if (P.consentRequired && !P.personalizedAds) return false;
                // Where the platform has a tracking prompt, personalised ads wait for a yes.
                bool prompt = Services.Consent != null && Services.Consent.IsTrackingPromptAvailable;
                return !prompt || (P.trackingAsked && P.trackingAllowed);
            }
        }

        /// <summary>Call at start. Opens analytics and ads only if the choices are already known.</summary>
        public void ApplyAtBoot() { if (IsResolved) Apply(); }

        void Apply()
        {
            if (Services.Analytics != null) Services.Analytics.Open(AnalyticsAllowed, save.installId);
            if (Services.Ads != null)
            {
                var privacy = new AdPrivacy { personalized = PersonalizedAdsAllowed, childDirected = P.isChild };
                if (!Services.Ads.IsInitialized) Services.Ads.Initialize(privacy);
                else Services.Ads.UpdatePrivacy(privacy);
            }
        }

        /// <summary>Neutral age question, then the consent form for players in regions that need one.</summary>
        public void RunFirstTimeFlow(Action onDone)
        {
            if (IsResolved || flowRunning) { if (onDone != null && !flowRunning) onDone(); return; }
            flowRunning = true;
            Action finish = () =>
            {
                flowRunning = false;
                Game.Persist();
                Apply();
                if (onDone != null) onDone();
            };
            Action afterAge = () =>
            {
                if (P.isChild)
                {
                    // Children cannot give consent: no form, no personalised ads.
                    P.consentRequired = false;
                    P.consentAnswered = true;
                    P.analyticsConsent = false;
                    P.personalizedAds = false;
                    finish();
                    return;
                }
                P.consentRequired = Services.Consent != null && Services.Consent.IsConsentRequired;
                if (!P.consentRequired)
                {
                    P.consentAnswered = true;
                    P.analyticsConsent = true;
                    P.personalizedAds = true;
                    finish();
                    return;
                }
                Services.Consent.ShowConsentForm(result =>
                {
                    P.consentAnswered = true;
                    P.analyticsConsent = result.analytics;
                    P.personalizedAds = result.personalizedAds;
                    finish();
                });
            };
            if (P.ageAnswered) { afterAge(); return; }
            AgeGateScreen.Show(age =>
            {
                P.ageAnswered = true;
                P.isChild = age < tuning.childAgeBelow;
                afterAge();
            });
        }

        /// <summary>Lets an adult in a consent region change their choices from Settings.</summary>
        public bool CanReopenConsent { get { return IsResolved && !P.isChild && P.consentRequired; } }

        public void ReopenConsent(Action onDone)
        {
            if (!CanReopenConsent) { if (onDone != null) onDone(); return; }
            Services.Consent.ShowConsentForm(result =>
            {
                P.analyticsConsent = result.analytics;
                P.personalizedAds = result.personalizedAds;
                Game.Persist();
                Apply();
                if (onDone != null) onDone();
            });
        }

        /// <summary>The Apple tracking permission prompt, shown once after the configured level.</summary>
        public void MaybeAskTracking(int completedLevel, Action onDone)
        {
            bool ask = IsResolved && !P.isChild && !P.trackingAsked
                       && completedLevel >= tuning.attPromptAfterLevel
                       && (!P.consentRequired || P.personalizedAds)
                       && Services.Consent != null && Services.Consent.IsTrackingPromptAvailable;
            if (!ask) { if (onDone != null) onDone(); return; }
            Services.Consent.RequestTrackingAuthorization(allowed =>
            {
                P.trackingAsked = true;
                P.trackingAllowed = allowed;
                Game.Persist();
                Apply();
                if (onDone != null) onDone();
            });
        }
    }
}
