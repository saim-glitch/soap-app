using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoapStudio
{
    /// <summary>
    /// Neutral age question: an empty field and a number pad. Nothing is filled in
    /// beforehand and no answer is suggested.
    /// </summary>
    public static class AgeGateScreen
    {
        public static void Show(Action<int> onAnswered)
        {
            var modal = new ModalPanel("AgeGate", 500, new Vector2(900f, 1380f), 0.7f);
            modal.Title(Game.T("age.title"));
            var body = UIFactory.Label("Body", modal.Panel, Game.T("age.body"), 32, UIFactory.Ink);
            UIFactory.PinCentered(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(780f, 130f));

            var field = UIFactory.Panel("Field", modal.Panel, Color.white);
            UIFactory.PinCentered(field.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -350f), new Vector2(360f, 120f));
            var display = UIFactory.Label("Digits", field.transform, "", 72, UIFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(display.rectTransform);

            string digits = "";
            Button confirm = null;
            Action refresh = () =>
            {
                display.text = digits;
                int age;
                confirm.interactable = int.TryParse(digits, out age) && age >= 1 && age <= 120;
            };

            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "", "0", "" };
            for (int i = 0; i < keys.Length; i++)
            {
                if (keys[i].Length == 0) continue;
                string key = keys[i];
                int col = i % 3, row = i / 3;
                var b = UIFactory.Btn("Key" + key, modal.Panel, key, Color.white, UIFactory.Ink, 56, () =>
                {
                    if (digits.Length < 3) digits += key;
                    refresh();
                }, out _);
                UIFactory.PinCentered((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2((col - 1) * 220f, -520f - row * 140f), new Vector2(200f, 120f));
            }
            var clear = UIFactory.Btn("Clear", modal.Panel, Game.T("age.clear"), UIFactory.Grey, Color.white, 34, () => { digits = ""; refresh(); }, out _);
            UIFactory.PinCentered((RectTransform)clear.transform, new Vector2(0.5f, 1f), new Vector2(-220f, -940f), new Vector2(200f, 120f));

            confirm = UIFactory.Btn("Continue", modal.Panel, Game.T("common.continue"), UIFactory.Mint, () =>
            {
                int age;
                if (!int.TryParse(digits, out age)) return;
                modal.Close();
                if (onAnswered != null) onAnswered(age);
            });
            UIFactory.PinCentered((RectTransform)confirm.transform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(560f, 120f));
            refresh();
        }
    }

    /// <summary>
    /// The game's own consent form and tracking prompt, used by the mock consent
    /// service. Both choices are off until the player turns them on, and saying no
    /// is as easy as saying yes.
    /// </summary>
    public static class ConsentScreen
    {
        public static void ShowConsent(Action<ConsentResult> onFinished)
        {
            var modal = new ModalPanel("Consent", 510, new Vector2(940f, 1300f), 0.7f);
            modal.Title(Game.T("consent.title"));
            var body = UIFactory.Label("Body", modal.Panel, Game.T("consent.body"), 32, UIFactory.Ink, TextAnchor.UpperCenter);
            UIFactory.PinCentered(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(820f, 300f));

            bool analytics = false, ads = false;
            float y = -520f;
            Toggle(modal.Panel, Game.T("consent.analytics"), ref y, v => analytics = v);
            Toggle(modal.Panel, Game.T("consent.ads"), ref y, v => ads = v);

            Action<bool, bool> finish = (a, p) =>
            {
                modal.Close();
                if (onFinished != null) onFinished(new ConsentResult { analytics = a, personalizedAds = p });
            };
            // The three choices have the same size and weight: no option is pushed.
            var save = UIFactory.Btn("Save", modal.Panel, Game.T("consent.accept_selected"), UIFactory.Sky, () => finish(analytics, ads));
            UIFactory.PinCentered((RectTransform)save.transform, new Vector2(0.5f, 0f), new Vector2(0f, 370f), new Vector2(700f, 110f));
            var all = UIFactory.Btn("All", modal.Panel, Game.T("consent.accept_all"), UIFactory.Sky, () => finish(true, true));
            UIFactory.PinCentered((RectTransform)all.transform, new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(700f, 110f));
            var none = UIFactory.Btn("None", modal.Panel, Game.T("consent.reject_all"), UIFactory.Sky, () => finish(false, false));
            UIFactory.PinCentered((RectTransform)none.transform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(700f, 110f));
        }

        static void Toggle(RectTransform panel, string label, ref float y, Action<bool> onChanged)
        {
            var text = UIFactory.Label(label, panel, label, 38, UIFactory.Ink, TextAnchor.MiddleLeft);
            UIFactory.PinCentered(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(-150f, y), new Vector2(500f, 70f));
            bool state = false;
            Text buttonText;
            var button = UIFactory.Btn(label + "Toggle", panel, Game.T("settings.off"), UIFactory.Grey, Color.white, 36, null, out buttonText);
            Image image = button.GetComponent<Image>();
            button.onClick.AddListener(() =>
            {
                state = !state;
                buttonText.text = Game.T(state ? "settings.on" : "settings.off");
                image.color = state ? UIFactory.Mint : UIFactory.Grey;
                onChanged(state);
            });
            UIFactory.PinCentered((RectTransform)button.transform, new Vector2(0.5f, 1f), new Vector2(300f, y), new Vector2(220f, 90f));
            y -= 130f;
        }

        /// <summary>Stand-in for the system tracking permission prompt.</summary>
        public static void ShowTracking(Action<bool> onFinished)
        {
            var modal = new ModalPanel("Tracking", 510, new Vector2(900f, 820f), 0.7f);
            modal.Title(Game.T("att.title"));
            var body = UIFactory.Label("Body", modal.Panel, Game.T("att.body"), 34, UIFactory.Ink);
            UIFactory.PinCentered(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(780f, 240f));
            Action<bool> finish = allowed => { modal.Close(); if (onFinished != null) onFinished(allowed); };
            var deny = UIFactory.Btn("Deny", modal.Panel, Game.T("att.deny"), UIFactory.Sky, () => finish(false));
            UIFactory.PinCentered((RectTransform)deny.transform, new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(700f, 110f));
            var allow = UIFactory.Btn("Allow", modal.Panel, Game.T("att.allow"), UIFactory.Sky, () => finish(true));
            UIFactory.PinCentered((RectTransform)allow.transform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(700f, 110f));
        }
    }

    /// <summary>
    /// Placeholder advert shown by the mock ads service. The countdown is honest: a
    /// rewarded video can be left at any time (without the reward), and the close
    /// button is a real close button.
    /// </summary>
    public static class MockAdOverlay
    {
        public static void Show(bool rewarded, float seconds, bool personalized, Action<bool> onFinished)
        {
            var modal = new ModalPanel("MockAd", 1000, Vector2.zero, 0.94f, true);
            var title = UIFactory.Label("Title", modal.Panel, Game.T("ad.mock_title"), 64, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(900f, 90f));
            string detail = Game.T("ad.mock_body") + "\n" + (rewarded ? "rewarded" : "interstitial") + (personalized ? " / personalised" : " / not personalised");
            var body = UIFactory.Label("Body", modal.Panel, detail, 34, new Color(1f, 1f, 1f, 0.8f));
            UIFactory.PinCentered(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(900f, 140f));

            bool done = false, complete = false;
            Action<bool> finish = earned =>
            {
                if (done) return;
                done = true;
                modal.Close();
                if (onFinished != null) onFinished(earned);
            };

            Text closeText;
            var close = UIFactory.Btn("Close", modal.Panel, "", Color.white, UIFactory.Ink, 40, null, out closeText);
            UIFactory.PinCentered((RectTransform)close.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(620f, 120f));
            close.onClick.AddListener(() => finish(rewarded && complete));

            if (rewarded)
            {
                // Leaving early is allowed, and plainly labelled as giving up the reward.
                closeText.text = Game.T("ad.skip_no_reward");
                var status = UIFactory.Label("Status", modal.Panel, "", 44, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.PinCentered(status.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(800f, 70f));
                Tween.To(seconds, 0f, seconds, v => status.text = Game.T("ad.reward_in", Mathf.CeilToInt(v)), Ease.Linear, () =>
                {
                    complete = true;
                    status.text = "";
                    closeText.text = Game.T("ad.close");
                }, 0f, true, status);
            }
            else
            {
                close.interactable = false;
                Tween.To(seconds, 0f, seconds, v => closeText.text = Game.T("ad.close_in", Mathf.CeilToInt(v)), Ease.Linear, () =>
                {
                    complete = true;
                    close.interactable = true;
                    closeText.text = Game.T("ad.close");
                }, 0f, true, closeText);
            }
        }
    }
}
