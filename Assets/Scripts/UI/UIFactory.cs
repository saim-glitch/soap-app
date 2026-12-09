using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoapStudio
{
    /// <summary>Sprites drawn in code, so the interface needs no image files.</summary>
    public static class SpriteLib
    {
        static Sprite rounded, circle, star, softBar;

        public static Sprite Rounded { get { if (rounded == null) rounded = MakeRounded(64, 22); return rounded; } }
        public static Sprite Circle { get { if (circle == null) circle = MakeRounded(64, 32); return circle; } }
        public static Sprite Star { get { if (star == null) star = MakeStar(128); return star; } }
        public static Sprite SoftBar { get { if (softBar == null) softBar = MakeSoftBar(64); return softBar; } }

        static Texture2D NewTexture(int size, string textureName)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = textureName, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = NewTexture(size, "Rounded" + radius);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float border = Mathf.Min(radius, size / 2 - 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        static Sprite MakeStar(int size)
        {
            var tex = NewTexture(size, "Star");
            var poly = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = (i % 2 == 0 ? 0.48f : 0.21f) * size;
                poly[i] = new Vector2(size * 0.5f + Mathf.Cos(angle) * r, size * 0.47f + Mathf.Sin(angle) * r);
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int inside = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (InPolygon(poly, x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) inside++;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(inside * 255 / 9));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool InPolygon(Vector2[] poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > y) != (poly[j].y > y) &&
                    x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Vertical bar that fades out to both sides. Used for the shine sweep.</summary>
        static Sprite MakeSoftBar(int size)
        {
            var tex = NewTexture(size, "SoftBar");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float t = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                    float a = Mathf.Clamp01(1f - t);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>Keeps a panel inside the phone's safe area (notches, rounded corners, home bar).</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect applied;
        RectTransform rt;

        void Awake() { rt = (RectTransform)transform; Apply(); }
        void Update() { if (applied != Screen.safeArea) Apply(); }

        void Apply()
        {
            applied = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 min = applied.position, max = applied.position + applied.size;
            min.x /= Screen.width; min.y /= Screen.height;
            max.x /= Screen.width; max.y /= Screen.height;
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Builds interface elements from code. Reference size is 1080 x 1920 (portrait).</summary>
    public static class UIFactory
    {
        public static readonly Color Ink = new Color(0.16f, 0.2f, 0.27f, 1f);
        public static readonly Color Cream = new Color(1f, 0.98f, 0.94f, 1f);
        public static readonly Color Mint = new Color(0.36f, 0.8f, 0.66f, 1f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.25f, 1f);
        public static readonly Color Rose = new Color(1f, 0.56f, 0.66f, 1f);
        public static readonly Color Sky = new Color(0.4f, 0.68f, 0.95f, 1f);
        public static readonly Color Grey = new Color(0.72f, 0.75f, 0.8f, 1f);

        static Font font;

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                    catch (Exception) { font = null; }
                    if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 32);
                }
                return font;
            }
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
            UnityEngine.Object.DontDestroyOnLoad(go);
        }

        /// <summary>New overlay canvas. Returns the safe-area panel to build on.</summary>
        public static RectTransform CreateCanvas(string canvasName, int sortOrder, out Canvas canvas)
        {
            EnsureEventSystem();
            var go = new GameObject(canvasName);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            var safe = NewRect("SafeArea", go.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeArea>();
            return safe;
        }

        public static RectTransform NewRect(string rectName, Transform parent)
        {
            var go = new GameObject(rectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Fixed size element pinned to an anchor point (0..1) with an offset in reference pixels.</summary>
        public static void Pin(RectTransform rt, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = offset; rt.sizeDelta = size;
        }

        public static void PinCentered(RectTransform rt, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset; rt.sizeDelta = size;
        }

        public static Image Panel(string panelName, Transform parent, Color color, bool rounded = true)
        {
            var rt = NewRect(panelName, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (rounded) { img.sprite = SpriteLib.Rounded; img.type = Image.Type.Sliced; }
            return img;
        }

        public static Image Icon(string iconName, Transform parent, Sprite sprite, Color color)
        {
            var rt = NewRect(iconName, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(string labelName, Transform parent, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect(labelName, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Button with a soft bounce and a tap sound.</summary>
        public static Button Btn(string buttonName, Transform parent, string label, Color background, Color textColor,
            int fontSize, Action onClick, out Text labelText)
        {
            var img = Panel(buttonName, parent, background);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.6f);
            button.colors = colors;
            var nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            labelText = Label("Label", img.transform, label, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(labelText.rectTransform, 12f, 6f, 12f, 6f);
            labelText.resizeTextForBestFit = true;
            labelText.resizeTextMinSize = 18;
            labelText.resizeTextMaxSize = fontSize;
            Transform t = img.transform;
            button.onClick.AddListener(() =>
            {
                Tween.Punch(t);
                if (Game.Audio != null) Game.Audio.PlayUi("ui_tap", 0.8f);
                if (onClick != null) onClick();
            });
            return button;
        }

        public static Button Btn(string buttonName, Transform parent, string label, Color background, Action onClick)
        {
            Text unused;
            return Btn(buttonName, parent, label, background, Color.white, 44, onClick, out unused);
        }

        /// <summary>Horizontal slider, 0..1.</summary>
        public static Slider MakeSlider(string sliderName, Transform parent, float value, Action<float> onChanged)
        {
            var root = NewRect(sliderName, parent);
            var slider = root.gameObject.AddComponent<Slider>();

            var bg = Panel("Background", root, new Color(0f, 0f, 0f, 0.12f));
            bg.rectTransform.anchorMin = new Vector2(0f, 0.35f); bg.rectTransform.anchorMax = new Vector2(1f, 0.65f);
            bg.rectTransform.offsetMin = Vector2.zero; bg.rectTransform.offsetMax = Vector2.zero;

            var fillArea = NewRect("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.35f); fillArea.anchorMax = new Vector2(1f, 0.65f);
            fillArea.offsetMin = new Vector2(0f, 0f); fillArea.offsetMax = new Vector2(-20f, 0f);
            var fill = Panel("Fill", fillArea, Mint);
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero; fill.rectTransform.offsetMax = new Vector2(20f, 0f);

            var handleArea = NewRect("Handle Slide Area", root);
            Stretch(handleArea, 26f, 0f, 26f, 0f);
            var handle = Icon("Handle", handleArea, SpriteLib.Circle, Color.white);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(52f, 0f);
            handle.rectTransform.anchorMin = new Vector2(0f, 0f); handle.rectTransform.anchorMax = new Vector2(0f, 1f);

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f;
            slider.value = Mathf.Clamp01(value);
            var nav = slider.navigation;
            nav.mode = Navigation.Mode.None;
            slider.navigation = nav;
            slider.onValueChanged.AddListener(v => { if (onChanged != null) onChanged(v); });
            return slider;
        }

        /// <summary>Screen position (in the given canvas panel's local space) of a UI element's centre.</summary>
        public static Vector2 LocalPointIn(RectTransform space, RectTransform element)
        {
            Vector3 world = element.TransformPoint(element.rect.center);
            Vector3 local = space.InverseTransformPoint(world);
            return new Vector2(local.x, local.y);
        }
    }
}
