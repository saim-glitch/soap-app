using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoapStudio
{
    /// <summary>
    /// End of level panel. Stars pop in one by one, the reward number rolls up and
    /// coins fly to the counter. The rewarded video is optional and clearly labelled;
    /// "Next soap" is always there.
    /// </summary>
    public sealed class ResultsScreen
    {
        readonly RectTransform canvasRoot;
        RectTransform panel;
        Text rewardLabel;
        int shownReward;

        public bool IsOpen { get { return panel != null; } }

        public ResultsScreen(RectTransform canvasRoot) { this.canvasRoot = canvasRoot; }

        public void Show(LevelResult result, Action<LevelResult, Action<bool>> onTriple, Action onNext)
        {
            Hide();
            Modal.Push();
            var bg = UIFactory.Panel("Results", canvasRoot, UIFactory.Cream);
            panel = bg.rectTransform;
            panel.anchorMin = new Vector2(0f, 0f); panel.anchorMax = new Vector2(1f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.sizeDelta = new Vector2(-40f, 990f);
            panel.anchoredPosition = new Vector2(0f, -1010f);
            Tween.To(-1010f, 24f, 0.4f, v => panel.anchoredPosition = new Vector2(0f, v), Ease.OutCubic, null, 0f, true, panel);

            // Stars.
            for (int i = 0; i < 3; i++)
            {
                bool earned = i < result.stars;
                var back = UIFactory.Icon("StarBack" + i, panel, SpriteLib.Star, new Color(0f, 0f, 0f, 0.1f));
                UIFactory.PinCentered(back.rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 170f, i == 1 ? -100f : -120f), new Vector2(150f, 150f));
                if (!earned) continue;
                var star = UIFactory.Icon("Star" + i, panel, SpriteLib.Star, UIFactory.Gold);
                UIFactory.PinCentered(star.rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 170f, i == 1 ? -100f : -120f), new Vector2(150f, 150f));
                string sound = "ui_star_0" + (i + 1);
                Tween.PopIn(star.transform, 0.4f, 0.35f + i * 0.28f, () => { if (Game.Audio != null) Game.Audio.PlayUi(sound); if (Game.Haptics != null) Game.Haptics.Tick(0.8f); });
            }

            var title = UIFactory.Label("Title", panel, Game.T("results.title"), 54, UIFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -235f), new Vector2(900f, 70f));

            // Prize card with a shine sweep.
            float y = -330f;
            if (result.prize != null)
            {
                Color rarityColor = RarityColor(result.prize.rarity);
                var card = UIFactory.Panel("PrizeCard", panel, Color.Lerp(rarityColor, Color.white, 0.75f));
                UIFactory.PinCentered(card.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(860f, 120f));
                card.gameObject.AddComponent<RectMask2D>();
                var prizeName = UIFactory.Label("Name", card.transform, result.prize.name, 42, UIFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIFactory.Stretch(prizeName.rectTransform, 30f, 0f, 300f, 0f);
                string status = result.prizeDuplicate ? Game.T("results.prize_dup", result.duplicateCoins) : Game.T("results.prize_new");
                var info = UIFactory.Label("Info", card.transform, Game.T("rarity." + result.prize.rarity) + "\n" + status, 28, UIFactory.Ink, TextAnchor.MiddleRight);
                UIFactory.Stretch(info.rectTransform, 500f, 0f, 30f, 0f);
                var shine = UIFactory.Icon("Shine", card.transform, SpriteLib.SoftBar, new Color(1f, 1f, 1f, 0.85f));
                RectTransform srt = shine.rectTransform;
                UIFactory.PinCentered(srt, new Vector2(0f, 0.5f), new Vector2(-120f, 0f), new Vector2(160f, 260f));
                srt.localRotation = Quaternion.Euler(0f, 0f, -20f);
                Tween.To(-120f, 1000f, 0.8f, v => srt.anchoredPosition = new Vector2(v, 0f), Ease.InOutQuad, () => shine.gameObject.SetActive(false), 0.6f, true, srt);
                y -= 130f;
            }

            // Reward, rolling up.
            var rewardTitle = UIFactory.Label("RewardTitle", panel, Game.T("results.reward"), 34, UIFactory.Ink);
            UIFactory.PinCentered(rewardTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(600f, 44f));
            var coinIcon = UIFactory.Icon("RewardCoin", panel, SpriteLib.Circle, UIFactory.Gold);
            UIFactory.PinCentered(coinIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(-110f, y - 70f), new Vector2(64f, 64f));
            rewardLabel = UIFactory.Label("Reward", panel, "0", 76, UIFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIFactory.PinCentered(rewardLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(120f, y - 70f), new Vector2(360f, 90f));
            shownReward = 0;
            RollRewardTo(result.reward.total, 1.0f, coinIcon.rectTransform);

            string notes = "";
            if (result.perfectLayers > 0) notes += Game.T("hud.perfect") + " x" + result.perfectLayers + "   ";
            notes += Game.T("hud.strokes", result.strokes);
            if (!string.IsNullOrEmpty(result.unlockedSoapName)) notes += "\n" + Game.T("results.unlocked_soap", result.unlockedSoapName);
            if (!string.IsNullOrEmpty(result.unlockedToolName)) notes += "\n" + Game.T("results.unlocked_tool", result.unlockedToolName);
            var notesLabel = UIFactory.Label("Notes", panel, notes, 28, new Color(0.35f, 0.4f, 0.47f, 1f), TextAnchor.UpperCenter);
            UIFactory.PinCentered(notesLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - 175f), new Vector2(900f, 110f));

            // Buttons. The video offer is plain about what it is and what it gives.
            int mult = Game.Balance.economy.rewardedMultiplier;
            bool offerTriple = onTriple != null && mult > 1
                               && (Services.Remote == null || Services.Remote.GetBool("rewarded_triple_enabled", true))
                               && AdsFlow.RewardedAvailable(AdsFlow.PlacementTripleReward);
            Button tripleButton = null;
            Text tripleText = null;
            if (offerTriple)
            {
                tripleButton = UIFactory.Btn("Triple", panel, Game.T("results.triple", mult), UIFactory.Gold, UIFactory.Ink, 38, null, out tripleText);
                UIFactory.PinCentered((RectTransform)tripleButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 220f), new Vector2(760f, 110f));
                Button captured = tripleButton;
                Text capturedText = tripleText;
                tripleButton.onClick.AddListener(() =>
                {
                    captured.interactable = false;
                    onTriple(result, earned =>
                    {
                        if (panel == null) return;
                        if (!earned) { captured.interactable = true; return; }
                        capturedText.text = Game.T("results.tripled", mult);
                        RollRewardTo(result.reward.total * mult, 0f, coinIcon.rectTransform);
                    });
                });
                Tween.PopIn(tripleButton.transform, 0.3f, 1.3f);
            }

            var next = UIFactory.Btn("Next", panel, Game.T("results.next"), UIFactory.Mint, () => { if (onNext != null) onNext(); });
            UIFactory.PinCentered((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(760f, 120f));
            Tween.PopIn(next.transform, 0.3f, 1.0f);
        }

        void RollRewardTo(int value, float delay, RectTransform coinSource)
        {
            int from = shownReward;
            shownReward = value;
            float lastTick = 0f;
            Text label = rewardLabel;
            Tween.To(from, value, 0.8f, v =>
            {
                label.text = Mathf.RoundToInt(v).ToString();
                if (Time.unscaledTime - lastTick > 0.06f && Game.Audio != null)
                {
                    lastTick = Time.unscaledTime;
                    Game.Audio.PlayUi("ui_rollup_tick", 0.5f, 1f + Mathf.InverseLerp(from, value, v) * 0.3f);
                }
            }, Ease.OutCubic, () => Tween.Punch(label.transform, 0.12f), delay, true, label);
            Tween.Delay(delay + 0.1f, () =>
            {
                if (panel != null && Game.UI != null)
                    CoinFlyer.Fly(Game.UI.Root, coinSource, Game.UI.Coins, Mathf.Clamp((value - from) / 12, 4, 12));
            }, true, label);
        }

        public static Color RarityColor(int rarity)
        {
            switch (rarity)
            {
                case 1: return UIFactory.Sky;
                case 2: return new Color(0.69f, 0.49f, 1f, 1f);
                case 3: return UIFactory.Gold;
                default: return UIFactory.Grey;
            }
        }

        public void Hide()
        {
            if (panel == null) return;
            UnityEngine.Object.Destroy(panel.gameObject);
            panel = null;
            Modal.Pop();
        }
    }
}
