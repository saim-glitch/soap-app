using UnityEngine;
using UnityEngine.UI;

namespace SoapStudio
{
    /// <summary>Counts open pop-ups. While one is open the blade ignores touches.</summary>
    public static class Modal
    {
        public static int Count { get; private set; }
        public static void Push() { Count++; }
        public static void Pop() { Count = Mathf.Max(0, Count - 1); }
        public static void Reset() { Count = 0; }
    }

    /// <summary>Coin pill in the top bar. The number rolls up with ticking sounds.</summary>
    public sealed class CoinCounter
    {
        public RectTransform Root { get; private set; }
        readonly Text label;
        readonly RectTransform icon;
        float displayed;
        int target;
        TweenHandle roll;
        float lastTick;

        public RectTransform IconRect { get { return icon; } }

        public CoinCounter(Transform parent, int startValue)
        {
            var pill = UIFactory.Panel("Coins", parent, new Color(1f, 1f, 1f, 0.92f));
            pill.raycastTarget = false;
            Root = pill.rectTransform;
            var coin = UIFactory.Icon("Coin", Root, SpriteLib.Circle, UIFactory.Gold);
            icon = coin.rectTransform;
            UIFactory.PinCentered(icon, new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(56f, 56f));
            label = UIFactory.Label("Amount", Root, "0", 44, UIFactory.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
            UIFactory.Stretch(label.rectTransform, 84f, 0f, 26f, 0f);
            displayed = target = startValue;
            label.text = startValue.ToString();
        }

        public void SetTarget(int value)
        {
            if (value == target) return;
            bool up = value > target;
            target = value;
            if (roll != null) roll.Kill();
            float from = displayed;
            // Gains wait a moment so flying coins arrive first; spending shows at once.
            roll = Tween.To(from, value, up ? 0.9f : 0.3f, v =>
            {
                displayed = v;
                label.text = Mathf.RoundToInt(v).ToString();
                if (up && Time.unscaledTime - lastTick > 0.06f && Game.Audio != null)
                {
                    lastTick = Time.unscaledTime;
                    Game.Audio.PlayUi("ui_rollup_tick", 0.5f, 1f + Mathf.InverseLerp(from, value, v) * 0.3f);
                }
            }, Ease.OutCubic, () => Tween.Punch(Root, 0.1f), up ? 0.45f : 0f, true, Root);
        }

        public void Bump() { Tween.Punch(icon, 0.25f, 0.2f); }
    }

    /// <summary>Coins that fly from a point on screen into the coin counter.</summary>
    public static class CoinFlyer
    {
        public static void Fly(RectTransform canvasSpace, RectTransform from, CoinCounter counter, int count)
        {
            if (canvasSpace == null || from == null || counter == null) return;
            count = Mathf.Clamp(count, 1, 14);
            Vector2 start = UIFactory.LocalPointIn(canvasSpace, from);
            Vector2 end = UIFactory.LocalPointIn(canvasSpace, counter.IconRect);
            for (int i = 0; i < count; i++)
            {
                var coin = UIFactory.Icon("FlyingCoin", canvasSpace, SpriteLib.Circle, UIFactory.Gold);
                RectTransform rt = coin.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(46f, 46f);
                Vector2 scatter = start + Random.insideUnitCircle * 90f;
                rt.anchoredPosition = start;
                rt.localScale = Vector3.zero;
                float delay = i * 0.05f;
                Tween.To(0f, 1f, 0.75f, v =>
                {
                    Vector2 a = Vector2.Lerp(start, scatter, Mathf.Clamp01(v * 3f));
                    float k = Mathf.Clamp01((v - 0.25f) / 0.75f);
                    k = k * k;
                    rt.anchoredPosition = Vector2.Lerp(a, end, k);
                    float s = Mathf.Lerp(0f, 1f, Mathf.Clamp01(v * 5f)) * Mathf.Lerp(1f, 0.7f, k);
                    rt.localScale = new Vector3(s, s, s);
                }, Ease.Linear, () =>
                {
                    if (Game.Audio != null) Game.Audio.PlayUi("ui_coin_tick", 0.55f, 1f + Random.Range(-0.08f, 0.08f));
                    counter.Bump();
                    Object.Destroy(rt.gameObject);
                }, delay, true, rt);
            }
        }
    }

    /// <summary>Owns the main canvas and every screen on it.</summary>
    public sealed class UIManager : MonoBehaviour
    {
        public RectTransform Root { get; private set; }
        public HudScreen Hud { get; private set; }
        public ResultsScreen Results { get; private set; }
        public SettingsScreen Settings { get; private set; }
        public ToolsScreen Tools { get; private set; }
        public CoinCounter Coins { get { return Hud.Coins; } }

        RectTransform home;
        Text hint;
        Text title;
        bool titleShown;
        TweenHandle hintPulse;

        public bool ModalOpen { get { return Modal.Count > 0; } }

        public void Init()
        {
            Modal.Reset();
            Canvas canvas;
            Root = UIFactory.CreateCanvas("MainCanvas", 10, out canvas);
            canvas.transform.SetParent(transform, false);

            Hud = new HudScreen(Root, OpenSettings);
            BuildHome();
            Results = new ResultsScreen(Root);
            Settings = new SettingsScreen();
            Tools = new ToolsScreen();
            Game.Economy.CoinsChanged += Hud.Coins.SetTarget;
            ApplyHandedness();
        }

        void OnDestroy()
        {
            if (Game.Economy != null && Hud != null) Game.Economy.CoinsChanged -= Hud.Coins.SetTarget;
        }

        void BuildHome()
        {
            home = UIFactory.NewRect("Home", Root);
            UIFactory.Stretch(home);

            title = UIFactory.Label("Title", home, Game.T("app.title"), 96, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(900f, 130f));
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.25f);
            shadow.effectDistance = new Vector2(0f, -5f);

            hint = UIFactory.Label("Hint", home, Game.T("home.hint"), 60, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 420f), new Vector2(800f, 90f));
            var hintShadow = hint.gameObject.AddComponent<Shadow>();
            hintShadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            hintShadow.effectDistance = new Vector2(0f, -4f);

            var tools = UIFactory.Btn("ToolsButton", home, Game.T("home.tools"), UIFactory.Sky, () => Tools.Show());
            UIFactory.PinCentered((RectTransform)tools.transform, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(360f, 120f));
        }

        /// <summary>
        /// Shows the drag hint and the Tools button over the waiting soap, at the start of
        /// every level, so Tools can always be reached between levels. The game title only
        /// shows on the first level of a session. The first touch on the soap hides it all.
        /// </summary>
        public void ShowHome()
        {
            if (home == null) return;
            title.gameObject.SetActive(!titleShown);
            titleShown = true;
            home.gameObject.SetActive(true);
            if (hintPulse != null) hintPulse.Kill();
            Pulse();
        }

        void Pulse()
        {
            if (hint == null || !home.gameObject.activeSelf) return;
            hintPulse = Tween.To(0f, 1f, 1.4f, v =>
            {
                float s = 1f + 0.06f * Mathf.Sin(v * Mathf.PI * 2f);
                hint.rectTransform.localScale = new Vector3(s, s, 1f);
            }, Ease.Linear, Pulse, 0f, true, hint);
        }

        /// <summary>The first touch on the soap starts play and clears the home overlay.</summary>
        public void OnPlayStarted()
        {
            if (home != null && home.gameObject.activeSelf)
            {
                home.gameObject.SetActive(false);
                if (hintPulse != null) hintPulse.Kill();
            }
        }

        void OpenSettings() { Settings.Show(); }

        public void ApplyHandedness() { Hud.ApplyHandedness(Game.Save.settings.leftHanded); }
    }
}
