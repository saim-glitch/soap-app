using System;
using UnityEngine;
using UnityEngine.UI;

namespace SoapStudio
{
    /// <summary>A pop-up on its own canvas: dimmed background (which also blocks touches) and a centred panel.</summary>
    public sealed class ModalPanel
    {
        public GameObject CanvasObject { get; private set; }
        public RectTransform Panel { get; private set; }
        public RectTransform Safe { get; private set; }
        bool closed;

        public ModalPanel(string panelName, int sortOrder, Vector2 size, float dim = 0.55f, bool fullScreen = false)
        {
            Canvas canvas;
            Safe = UIFactory.CreateCanvas(panelName, sortOrder, out canvas);
            CanvasObject = canvas.gameObject;
            var blocker = UIFactory.Panel("Dim", canvas.transform, new Color(0f, 0f, 0f, dim), false);
            UIFactory.Stretch(blocker.rectTransform);
            blocker.transform.SetAsFirstSibling();
            if (fullScreen)
            {
                Panel = UIFactory.NewRect("Content", Safe);
                UIFactory.Stretch(Panel);
            }
            else
            {
                var bg = UIFactory.Panel("Panel", Safe, UIFactory.Cream);
                Panel = bg.rectTransform;
                UIFactory.PinCentered(Panel, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                FitWidth(Panel, size.x);
                Tween.PopIn(Panel, 0.28f);
            }
            Modal.Push();
        }

        /// <summary>On very tall phones the canvas is narrower than the panel: shrink it to fit with a margin.</summary>
        static void FitWidth(RectTransform panel, float wanted)
        {
            var parent = panel.parent as RectTransform;
            if (parent == null) return;
            Canvas.ForceUpdateCanvases();
            float available = parent.rect.width - 40f;
            if (available > 100f && available < wanted)
                panel.sizeDelta = new Vector2(available, panel.sizeDelta.y);
        }

        public void Close()
        {
            if (closed) return;
            closed = true;
            Modal.Pop();
            if (CanvasObject != null) UnityEngine.Object.Destroy(CanvasObject);
        }

        public Text Title(string text)
        {
            var t = UIFactory.Label("Title", Panel, text, 56, UIFactory.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.PinCentered(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(Panel.sizeDelta.x - 80f, 80f));
            return t;
        }
    }

    /// <summary>Comfort and sound options.</summary>
    public sealed class SettingsScreen
    {
        ModalPanel modal;
        float lastPreview;

        public void Show()
        {
            if (modal != null) return;
            var s = Game.Save.settings;
            modal = new ModalPanel("Settings", 100, new Vector2(960f, 1500f));
            modal.Title(Game.T("settings.title"));
            float y = -200f;

            SliderRow(Game.T("settings.cut_volume"), s.cutVolume, ref y, v => s.cutVolume = v);
            SliderRow(Game.T("settings.drop_volume"), s.dropVolume, ref y, v => s.dropVolume = v);
            SliderRow(Game.T("settings.ambience_volume"), s.ambienceVolume, ref y, v => s.ambienceVolume = v);
            SliderRow(Game.T("settings.music_volume"), s.musicVolume, ref y, v => s.musicVolume = v);
            ToggleRow(Game.T("settings.haptics"), s.hapticsEnabled, ref y, v =>
            {
                s.hapticsEnabled = v;
                if (!v) Game.Haptics.StopAll(); else Game.Haptics.Preview();
            });
            SliderRow(Game.T("settings.haptic_strength"), s.hapticStrength, ref y, v =>
            {
                s.hapticStrength = v;
                if (Time.unscaledTime - lastPreview > 0.15f) { lastPreview = Time.unscaledTime; Game.Haptics.Preview(); }
            });
            ToggleRow(Game.T("settings.left_hand"), s.leftHanded, ref y, v =>
            {
                s.leftHanded = v;
                Game.UI.ApplyHandedness();
                Game.Level.ApplyTool();
            });
            ToggleRow(Game.T("settings.reduce_motion"), s.reduceMotion, ref y, v =>
            {
                s.reduceMotion = v;
                Game.Cam.SetReduceMotion(v);
                Game.Fx.SetReduceMotion(v);
            });

            if (Game.Privacy.CanReopenConsent)
            {
                var privacy = UIFactory.Btn("Privacy", modal.Panel, Game.T("settings.privacy"), UIFactory.Grey, () => Game.Privacy.ReopenConsent(null));
                UIFactory.PinCentered((RectTransform)privacy.transform, new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(560f, 96f));
            }

            var close = UIFactory.Btn("Close", modal.Panel, Game.T("common.close"), UIFactory.Mint, Close);
            UIFactory.PinCentered((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(560f, 110f));
        }

        void SliderRow(string label, float value, ref float y, Action<float> onChanged)
        {
            var text = UIFactory.Label(label, modal.Panel, label, 36, UIFactory.Ink, TextAnchor.MiddleLeft);
            UIFactory.PinCentered(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(-190f, y), new Vector2(460f, 60f));
            var slider = UIFactory.MakeSlider(label + "Slider", modal.Panel, value, onChanged);
            UIFactory.PinCentered((RectTransform)slider.transform, new Vector2(0.5f, 1f), new Vector2(230f, y), new Vector2(380f, 70f));
            y -= 125f;
        }

        void ToggleRow(string label, bool value, ref float y, Action<bool> onChanged)
        {
            var text = UIFactory.Label(label, modal.Panel, label, 36, UIFactory.Ink, TextAnchor.MiddleLeft);
            UIFactory.PinCentered(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(-190f, y), new Vector2(460f, 60f));
            bool state = value;
            Text buttonText = null;
            Image buttonImage = null;
            var button = UIFactory.Btn(label + "Toggle", modal.Panel, "", UIFactory.Mint, Color.white, 36, null, out buttonText);
            buttonImage = button.GetComponent<Image>();
            Action refresh = () =>
            {
                buttonText.text = Game.T(state ? "settings.on" : "settings.off");
                buttonImage.color = state ? UIFactory.Mint : UIFactory.Grey;
            };
            button.onClick.AddListener(() => { state = !state; refresh(); onChanged(state); });
            refresh();
            UIFactory.PinCentered((RectTransform)button.transform, new Vector2(0.5f, 1f), new Vector2(300f, y), new Vector2(220f, 84f));
            y -= 125f;
        }

        void Close()
        {
            if (modal == null) return;
            modal.Close();
            modal = null;
            Game.Persist();
        }
    }

    /// <summary>Pick, buy and upgrade tools. Upgrades raise width, sharpness and the trail effect.</summary>
    public sealed class ToolsScreen
    {
        ModalPanel modal;
        RectTransform list;

        public void Show()
        {
            if (modal != null) return;
            modal = new ModalPanel("Tools", 100, new Vector2(980f, 1500f));
            modal.Title(Game.T("tools.title"));
            list = UIFactory.NewRect("List", modal.Panel);
            UIFactory.Stretch(list, 30f, 200f, 30f, 150f);
            var close = UIFactory.Btn("Close", modal.Panel, Game.T("common.close"), UIFactory.Mint, Close);
            UIFactory.PinCentered((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(560f, 110f));
            Rebuild();
        }

        void Rebuild()
        {
            for (int i = list.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(list.GetChild(i).gameObject);
            var eco = Game.Economy;
            float y = -10f;
            foreach (ToolDef tool in Game.Db.Tools)
            {
                ToolDef def = tool;
                bool owned = eco.IsToolOwned(def.id);
                bool selected = owned && Game.Save.selectedTool == def.id;
                var row = UIFactory.Panel("Row_" + def.id, list, selected ? new Color(0.86f, 0.96f, 0.92f, 1f) : Color.white);
                row.rectTransform.anchorMin = new Vector2(0f, 1f); row.rectTransform.anchorMax = new Vector2(1f, 1f);
                row.rectTransform.pivot = new Vector2(0.5f, 1f);
                row.rectTransform.anchoredPosition = new Vector2(0f, y);
                row.rectTransform.sizeDelta = new Vector2(0f, 330f);
                y -= 350f;

                var swatch = UIFactory.Icon("Swatch", row.transform, SpriteLib.Circle, ColorUtil.Hex(def.handleColor));
                UIFactory.PinCentered(swatch.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -60f), new Vector2(60f, 60f));
                var name = UIFactory.Label("Name", row.transform, def.name, 44, UIFactory.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIFactory.Pin(name.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -25f), new Vector2(600f, 70f));

                int level = eco.ToolLevel(def.id);
                ToolLevelDef stats = def.levels[Mathf.Clamp(level, 0, def.levels.Length - 1)];
                string detail = owned ? Game.T("tools.level", level + 1, def.levels.Length) + "\n" : "";
                detail += Game.T("tools.stats", stats.width.ToString("0.00"), Mathf.RoundToInt(stats.sharpness * 100f) + "%", Mathf.RoundToInt(stats.trail * 100f) + "%");
                var info = UIFactory.Label("Info", row.transform, detail, 28, new Color(0.35f, 0.4f, 0.47f, 1f), TextAnchor.UpperLeft);
                UIFactory.Pin(info.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -110f), new Vector2(840f, 90f));

                if (!owned)
                {
                    if (!eco.IsToolAvailable(def))
                    {
                        var locked = UIFactory.Label("Locked", row.transform, Game.T("tools.locked", def.unlockLevel), 34, UIFactory.Ink);
                        UIFactory.PinCentered(locked.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 65f), new Vector2(800f, 80f));
                    }
                    else
                    {
                        var buy = UIFactory.Btn("Buy", row.transform, Game.T("tools.buy", def.price), UIFactory.Gold, () =>
                        {
                            if (eco.BuyTool(def.id)) { eco.SelectTool(def.id); Changed(); }
                        });
                        buy.interactable = eco.Coins >= def.price;
                        UIFactory.PinCentered((RectTransform)buy.transform, new Vector2(0.5f, 0f), new Vector2(0f, 65f), new Vector2(520f, 96f));
                    }
                    continue;
                }

                var use = UIFactory.Btn("Use", row.transform, Game.T(selected ? "tools.selected" : "tools.select"),
                    selected ? UIFactory.Grey : UIFactory.Mint, () => { if (eco.SelectTool(def.id)) Changed(); });
                use.interactable = !selected;
                UIFactory.PinCentered((RectTransform)use.transform, new Vector2(0.25f, 0f), new Vector2(0f, 65f), new Vector2(380f, 96f));

                int cost = eco.UpgradeCost(def);
                var upgrade = UIFactory.Btn("Upgrade", row.transform, cost < 0 ? Game.T("tools.max") : Game.T("tools.upgrade", cost),
                    cost < 0 ? UIFactory.Grey : UIFactory.Gold, () => { if (eco.UpgradeTool(def.id)) Changed(); });
                upgrade.interactable = cost >= 0 && eco.Coins >= cost;
                UIFactory.PinCentered((RectTransform)upgrade.transform, new Vector2(0.75f, 0f), new Vector2(0f, 65f), new Vector2(380f, 96f));
            }
        }

        void Changed()
        {
            Game.Level.ApplyTool();
            Game.Persist();
            Rebuild();
        }

        void Close()
        {
            if (modal == null) return;
            modal.Close();
            modal = null;
        }
    }
}
