using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoapStudio
{
    /// <summary>In-level interface: level name, progress, the flow bar, coins and short toasts.</summary>
    public sealed class HudScreen
    {
        readonly RectTransform root, playGroup;
        readonly Text levelLabel, subLabel, cutCoinsLabel, strokesLabel, toastLabel, flowLabel, debugLabel;
        readonly Image progressFill, flowFill, flowBack;
        readonly RectTransform settingsButton, flowBar, toast;
        public CoinCounter Coins { get; private set; }
        TweenHandle toastTween;
        int shownCutCoins = -1;
        float debugTimer;

        public HudScreen(RectTransform parent, Action onSettings)
        {
            root = UIFactory.NewRect("Hud", parent);
            UIFactory.Stretch(root);

            Text unused;
            var settings = UIFactory.Btn("SettingsButton", root, Game.T("home.settings"), new Color(1f, 1f, 1f, 0.92f), UIFactory.Ink, 34, onSettings, out unused);
            settingsButton = (RectTransform)settings.transform;

            Coins = new CoinCounter(root, Game.Economy.Coins);

            levelLabel = UIFactory.Label("Level", root, "", 50, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(levelLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(420f, 70f));
            AddShadow(levelLabel);

            playGroup = UIFactory.NewRect("Play", root);
            UIFactory.Stretch(playGroup);

            subLabel = UIFactory.Label("Soap", playGroup, "", 34, Color.white);
            UIFactory.PinCentered(subLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(700f, 50f));
            AddShadow(subLabel);

            var bar = UIFactory.Panel("Progress", playGroup, new Color(0f, 0f, 0f, 0.22f));
            bar.raycastTarget = false;
            UIFactory.PinCentered(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -188f), new Vector2(640f, 30f));
            progressFill = UIFactory.Panel("Fill", bar.transform, UIFactory.Mint);
            progressFill.raycastTarget = false;
            SetBar(progressFill.rectTransform, 0f, true);

            cutCoinsLabel = UIFactory.Label("CutCoins", playGroup, "", 36, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddShadow(cutCoinsLabel);

            flowBack = UIFactory.Panel("Flow", playGroup, new Color(0f, 0f, 0f, 0.22f));
            flowBack.raycastTarget = false;
            flowBar = flowBack.rectTransform;
            flowFill = UIFactory.Panel("Fill", flowBar, UIFactory.Sky);
            flowFill.raycastTarget = false;
            SetBar(flowFill.rectTransform, 0f, false);
            flowLabel = UIFactory.Label("FlowLabel", flowBar, Game.T("hud.flow"), 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(flowLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -30f), new Vector2(120f, 36f));
            AddShadow(flowLabel);

            strokesLabel = UIFactory.Label("Strokes", playGroup, "", 30, new Color(1f, 1f, 1f, 0.85f));
            UIFactory.PinCentered(strokesLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(500f, 44f));
            AddShadow(strokesLabel);

            var toastPanel = UIFactory.Panel("Toast", root, new Color(1f, 1f, 1f, 0.95f));
            toast = toastPanel.rectTransform;
            toastPanel.raycastTarget = false;
            UIFactory.PinCentered(toast, new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(620f, 96f));
            toastLabel = UIFactory.Label("Text", toast, "", 44, UIFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Stretch(toastLabel.rectTransform, 16f, 0f, 16f, 0f);
            toast.gameObject.SetActive(false);

            // Development aid: shows what the mock haptics are doing, so timing can be checked without a phone.
            if (Application.isEditor || Debug.isDebugBuild)
            {
                debugLabel = UIFactory.Label("HapticDebug", root, "", 24, new Color(1f, 1f, 1f, 0.8f), TextAnchor.LowerLeft);
                UIFactory.Pin(debugLabel.rectTransform, new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(520f, 40f));
            }

            SetVisible(true);
        }

        static void AddShadow(Text t)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.35f);
            s.effectDistance = new Vector2(0f, -3f);
        }

        static void SetBar(RectTransform fill, float value, bool horizontal)
        {
            value = Mathf.Clamp01(value);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = horizontal ? new Vector2(Mathf.Max(0.06f, value), 1f) : new Vector2(1f, Mathf.Max(0.06f, value));
            fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(value > 0.001f);
        }

        /// <summary>Left hand mode mirrors the controls that sit at the screen edges.</summary>
        public void ApplyHandedness(bool leftHanded)
        {
            float side = leftHanded ? 1f : 0f; // settings side
            UIFactory.Pin(settingsButton, new Vector2(side, 1f), new Vector2(leftHanded ? -24f : 24f, -30f), new Vector2(220f, 84f));
            UIFactory.Pin(Coins.Root, new Vector2(1f - side, 1f), new Vector2(leftHanded ? 24f : -24f, -30f), new Vector2(260f, 84f));
            UIFactory.PinCentered(cutCoinsLabel.rectTransform, new Vector2(1f - side, 1f), new Vector2(leftHanded ? 154f : -154f, -150f), new Vector2(260f, 50f));
            // The flow bar sits on the side away from the cutting hand.
            UIFactory.PinCentered(flowBar, new Vector2(side, 0.5f), new Vector2(leftHanded ? -56f : 56f, 0f), new Vector2(40f, 560f));
        }

        public void BeginLevel(int number, LevelDef level, SoapDef soap)
        {
            levelLabel.text = Game.T("hud.level", number);
            string sub = soap.name;
            if (level.IsGolden) sub = Game.T("hud.golden");
            else if (level.IsGiant) sub = Game.T("hud.giant") + ": " + soap.name;
            subLabel.text = sub;
            shownCutCoins = -1;
            SetProgress(0f, 0f, false, 0);
            SetStrokes(0);
            SetVisible(true);
        }

        public void SetVisible(bool on) { playGroup.gameObject.SetActive(on); }

        public void SetStrokes(int strokes) { strokesLabel.text = strokes > 0 ? Game.T("hud.strokes", strokes) : ""; }

        public void SetProgress(float progress, float flow, bool inFlow, int cutCoins)
        {
            SetBar(progressFill.rectTransform, progress, true);
            SetBar(flowFill.rectTransform, flow, false);
            Color flowColor = UIFactory.Sky;
            if (inFlow) flowColor = Color.Lerp(UIFactory.Gold, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f));
            flowFill.color = flowColor;
            if (cutCoins != shownCutCoins)
            {
                shownCutCoins = cutCoins;
                cutCoinsLabel.text = cutCoins > 0 ? "+" + cutCoins : "";
            }
            if (debugLabel != null)
            {
                debugTimer -= Time.unscaledDeltaTime;
                if (debugTimer <= 0f)
                {
                    debugTimer = 0.1f;
                    var mock = Game.Haptics != null ? Game.Haptics.Service as MockHapticsService : null;
                    debugLabel.text = mock != null ? "haptic: " + mock.LastEvent + "  ticks " + mock.TickCount : "";
                }
            }
        }

        public void Toast(string text)
        {
            toastLabel.text = text;
            toast.gameObject.SetActive(true);
            if (toastTween != null) toastTween.Kill();
            Tween.PopIn(toast, 0.3f);
            toastTween = Tween.Delay(1.4f, () => toast.gameObject.SetActive(false), true, toast);
        }
    }
}
