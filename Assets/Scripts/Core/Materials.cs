using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SoapStudio
{
    /// <summary>
    /// Creates every material at runtime. Shaders are loaded from
    /// Assets/Resources/Shaders (so they are always part of the build) with
    /// Shader.Find as a second try. "Soap > Setup Project" also puts them in the
    /// Always Included Shaders list.
    /// </summary>
    public static class Materials
    {
        static Shader lit, fx;
        static Texture2D softDot, whiteTex;
        static readonly Dictionary<Color32, Material> plainCache = new Dictionary<Color32, Material>();

        static readonly int[] LayerIds =
        {
            Shader.PropertyToID("_Layer0"), Shader.PropertyToID("_Layer1"), Shader.PropertyToID("_Layer2"),
            Shader.PropertyToID("_Layer3"), Shader.PropertyToID("_Layer4")
        };
        static readonly int LayerTopsId = Shader.PropertyToID("_LayerTops");
        static readonly int SoapHeightId = Shader.PropertyToID("_SoapHeight");
        static readonly int VertexColorMixId = Shader.PropertyToID("_VertexColorMix");
        static readonly int SwirlColorId = Shader.PropertyToID("_SwirlColor");
        static readonly int SwirlId = Shader.PropertyToID("_Swirl");
        static readonly int SwirlScaleId = Shader.PropertyToID("_SwirlScale");
        static readonly int GlitterId = Shader.PropertyToID("_Glitter");
        static readonly int SssColorId = Shader.PropertyToID("_SSSColor");
        static readonly int SssId = Shader.PropertyToID("_SSS");
        static readonly int GlossId = Shader.PropertyToID("_Gloss");
        static readonly int WetGlossId = Shader.PropertyToID("_WetGloss");
        static readonly int DullTimeId = Shader.PropertyToID("_DullTime");
        static readonly int UseCutTimeId = Shader.PropertyToID("_UseCutTime");
        static readonly int EmissionId = Shader.PropertyToID("_Emission");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        static readonly int CullId = Shader.PropertyToID("_Cull");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int SoapTimeId = Shader.PropertyToID("_SoapTime");
        public static readonly int SoapAmbientId = Shader.PropertyToID("_SoapAmbient");

        public static Shader LitShader { get { if (lit == null) lit = LoadShader("SoapLit", "SoapStudio/SoapLit"); return lit; } }
        public static Shader FxShader { get { if (fx == null) fx = LoadShader("SoapFx", "SoapStudio/SoapFx"); return fx; } }

        static Shader LoadShader(string fileName, string shaderName)
        {
            Shader s = Resources.Load<Shader>("Shaders/" + fileName);
            if (s == null) s = Shader.Find(shaderName);
            if (s == null)
            {
                Debug.LogError("[Materials] Shader " + shaderName + " is missing. Run Soap > Setup Project and check Assets/Resources/Shaders.");
                s = Shader.Find("Universal Render Pipeline/Unlit");
                if (s == null) s = Shader.Find("Sprites/Default");
            }
            else if (!s.isSupported)
            {
                Debug.LogError("[Materials] Shader " + shaderName + " is not supported on this device or failed to compile.");
            }
            return s;
        }

        /// <summary>Colours of a soap's layers, bottom to top. A golden level swaps in the golden look.</summary>
        public static Color[] LayerColors(SoapDef soap, GoldenLook golden)
        {
            string[] hex = golden != null ? golden.layerColors : soap.layerColors;
            if (hex == null || hex.Length == 0) return new[] { Color.white };
            int n = Mathf.Min(5, hex.Length);
            var colors = new Color[n];
            for (int i = 0; i < n; i++) colors[i] = ColorUtil.Hex(hex[i]);
            return colors;
        }

        /// <summary>Layer colour at a height from 0 (bottom) to 1 (top).</summary>
        public static Color LayerColorAt(Color[] layers, float height01)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(height01) * layers.Length), 0, layers.Length - 1);
            return layers[i];
        }

        static void ApplySoapLook(Material m, SoapDef soap, GoldenLook golden)
        {
            m.SetColor(SwirlColorId, ColorUtil.Hex(soap.swirlColor));
            m.SetFloat(SwirlId, golden != null ? 0f : soap.swirl);
            m.SetFloat(SwirlScaleId, 3f);
            m.SetFloat(GlitterId, golden != null ? golden.glitter : soap.glitter);
            m.SetColor(SssColorId, ColorUtil.Hex(golden != null ? golden.sssColor : soap.sssColor));
            m.SetFloat(SssId, soap.sss);
            m.SetFloat(GlossId, golden != null ? golden.gloss : soap.gloss);
            SetOpacity(m, soap.opacity);
        }

        static void SetOpacity(Material m, float opacity)
        {
            bool transparent = opacity < 0.995f;
            m.SetFloat(OpacityId, Mathf.Clamp01(opacity));
            m.SetFloat(SrcBlendId, transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            m.SetFloat(DstBlendId, transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            m.SetFloat(ZWriteId, transparent ? 0f : 1f);
            m.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
        }

        /// <summary>Material for the soap bar: colours come from height, fresh cuts are wet.</summary>
        public static Material SoapBar(SoapDef soap, GoldenLook golden, float soapHeight, float dullSeconds)
        {
            var m = new Material(LitShader) { name = "SoapBar_" + soap.id, enableInstancing = true };
            Color[] layers = LayerColors(soap, golden);
            var tops = new Vector4(2f, 2f, 2f, 2f);
            for (int i = 0; i < 5; i++)
            {
                m.SetColor(LayerIds[i], layers[Mathf.Min(i, layers.Length - 1)]);
                if (i < 4 && i < layers.Length - 1) tops[i] = (i + 1f) / layers.Length;
            }
            m.SetVector(LayerTopsId, tops);
            m.SetFloat(SoapHeightId, soapHeight);
            m.SetFloat(VertexColorMixId, 0f);
            m.SetFloat(UseCutTimeId, 1f);
            m.SetFloat(WetGlossId, 0.8f);
            m.SetFloat(DullTimeId, dullSeconds);
            ApplySoapLook(m, soap, golden);
            return m;
        }

        /// <summary>Material for pieces cut from a soap (curls, cubes): colour comes from the mesh.</summary>
        public static Material SoapPiece(SoapDef soap, GoldenLook golden, bool twoSided)
        {
            var m = new Material(LitShader) { name = "SoapPiece_" + soap.id, enableInstancing = true };
            m.SetFloat(VertexColorMixId, 1f);
            m.SetFloat(UseCutTimeId, 0f);
            m.SetFloat(SoapHeightId, 1f);
            ApplySoapLook(m, soap, golden);
            m.SetFloat(GlossId, Mathf.Clamp01((golden != null ? golden.gloss : soap.gloss) + 0.2f)); // freshly cut faces
            m.SetFloat(CullId, twoSided ? (float)CullMode.Off : (float)CullMode.Back);
            return m;
        }

        /// <summary>Simple lit material in one colour (table, tools, prizes). Vertex colours tint it.</summary>
        public static Material Plain(Color color, float gloss = 0.3f, float sss = 0.15f)
        {
            var m = new Material(LitShader) { name = "Plain", enableInstancing = true };
            for (int i = 0; i < 5; i++) m.SetColor(LayerIds[i], color);
            m.SetVector(LayerTopsId, new Vector4(2f, 2f, 2f, 2f));
            m.SetFloat(VertexColorMixId, 0f);
            m.SetFloat(UseCutTimeId, 0f);
            m.SetFloat(SssId, sss);
            m.SetColor(SssColorId, Color.Lerp(color, Color.white, 0.5f));
            m.SetFloat(GlossId, gloss);
            m.SetFloat(SwirlId, 0f);
            m.SetFloat(GlitterId, 0f);
            SetOpacity(m, 1f);
            return m;
        }

        /// <summary>Shared plain material per colour, so repeated colours batch together.</summary>
        public static Material PlainShared(Color color, float gloss = 0.3f)
        {
            Color32 key = color;
            key.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(gloss) * 255f);
            Material m;
            if (plainCache.TryGetValue(key, out m) && m != null) return m;
            m = Plain(color, gloss);
            plainCache[key] = m;
            return m;
        }

        /// <summary>Lit material that takes its colour from mesh vertex colours.</summary>
        public static Material VertexColored(float gloss = 0.45f, float sss = 0.3f)
        {
            var m = Plain(Color.white, gloss, sss);
            m.name = "VertexColored";
            m.SetFloat(VertexColorMixId, 1f);
            return m;
        }

        public static void SetGlow(Material m, Color glow) { if (m != null) m.SetColor(EmissionId, glow); }

        /// <summary>Unlit effect material. Additive for glints and trails, alpha blended for dust and flakes.</summary>
        public static Material Fx(bool additive, Texture texture = null, int renderQueue = (int)RenderQueue.Transparent)
        {
            var m = new Material(FxShader) { name = additive ? "FxAdditive" : "FxBlend" };
            m.SetTexture(BaseMapId, texture != null ? texture : White);
            m.SetColor(BaseColorId, Color.white);
            m.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            m.SetFloat(DstBlendId, additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.renderQueue = renderQueue;
            return m;
        }

        public static Texture2D White
        {
            get
            {
                if (whiteTex == null)
                {
                    whiteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "White" };
                    whiteTex.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
                    whiteTex.Apply(false, true);
                }
                return whiteTex;
            }
        }

        /// <summary>Soft round dot used by dust puffs and glints.</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (softDot == null)
                {
                    const int size = 64;
                    softDot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
                    var px = new Color32[size * size];
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                            a = a * a * (3f - 2f * a);
                            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                        }
                    softDot.SetPixels32(px);
                    softDot.Apply(false, true);
                }
                return softDot;
            }
        }
    }
}
