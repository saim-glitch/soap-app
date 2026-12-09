// Soap surface shader for the Universal Render Pipeline.
// One shader draws the soap bar, cubes, curls, prizes, tools and the table.
//  - Colour layers by height (up to five), with soft borders
//  - Soft light through the material (wrap lighting + back light transmission)
//  - Wet highlight on fresh cuts that dulls over _DullTime seconds
//    (cut time comes in through uv0.x, the clock through the global _SoapTime)
//  - Optional marble swirl, glitter, glow and see-through (glycerin) blending
Shader "SoapStudio/SoapLit"
{
    Properties
    {
        _Layer0 ("Layer 0 (bottom)", Color) = (1, 1, 1, 1)
        _Layer1 ("Layer 1", Color) = (1, 1, 1, 1)
        _Layer2 ("Layer 2", Color) = (1, 1, 1, 1)
        _Layer3 ("Layer 3", Color) = (1, 1, 1, 1)
        _Layer4 ("Layer 4 (top)", Color) = (1, 1, 1, 1)
        _LayerTops ("Top of layers 0-3 (0-1 of height)", Vector) = (2, 2, 2, 2)
        _SoapHeight ("Soap height (object units)", Float) = 1
        _VertexColorMix ("Use vertex colour instead of layers", Range(0, 1)) = 0
        _SwirlColor ("Swirl colour", Color) = (1, 1, 1, 1)
        _Swirl ("Swirl amount", Range(0, 1)) = 0
        _SwirlScale ("Swirl scale", Float) = 3
        _Glitter ("Glitter", Range(0, 1)) = 0
        _SSSColor ("Scatter colour", Color) = (1, 0.9, 0.8, 1)
        _SSS ("Scatter amount", Range(0, 1)) = 0.5
        _Gloss ("Base gloss", Range(0, 1)) = 0.3
        _WetGloss ("Fresh cut gloss", Range(0, 1)) = 0.8
        _DullTime ("Seconds until a cut dulls", Float) = 7
        _UseCutTime ("Read cut time from uv0.x", Float) = 0
        _Emission ("Glow", Color) = (0, 0, 0, 0)
        _Opacity ("Opacity", Range(0, 1)) = 1
        [HideInInspector] _SrcBlend ("Src blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst blend", Float) = 0
        [HideInInspector] _ZWrite ("Z write", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Layer0;
            half4 _Layer1;
            half4 _Layer2;
            half4 _Layer3;
            half4 _Layer4;
            float4 _LayerTops;
            float _SoapHeight;
            half _VertexColorMix;
            half4 _SwirlColor;
            half _Swirl;
            float _SwirlScale;
            half _Glitter;
            half4 _SSSColor;
            half _SSS;
            half _Gloss;
            half _WetGloss;
            float _DullTime;
            half _UseCutTime;
            half4 _Emission;
            half _Opacity;
            float _SrcBlend;
            float _DstBlend;
            float _ZWrite;
            float _Cull;
        CBUFFER_END

        // Set from script every frame (FxDirector) and per world.
        float _SoapTime;
        half4 _SoapAmbient;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half4 color : TEXCOORD3;
                float cutTime : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            half3 SoapSrgbToLinear(half3 c)
            {
                return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.color = input.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                // Mesh vertex colours are stored as sRGB; material colours are already linear.
                output.color.rgb = SoapSrgbToLinear(output.color.rgb);
                #endif
                output.cutTime = input.uv.x;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half3 LayerColor(float h)
            {
                const float e = 0.012;
                half3 c = _Layer0.rgb;
                c = lerp(c, _Layer1.rgb, smoothstep(_LayerTops.x - e, _LayerTops.x + e, h));
                c = lerp(c, _Layer2.rgb, smoothstep(_LayerTops.y - e, _LayerTops.y + e, h));
                c = lerp(c, _Layer3.rgb, smoothstep(_LayerTops.z - e, _LayerTops.z + e, h));
                c = lerp(c, _Layer4.rgb, smoothstep(_LayerTops.w - e, _LayerTops.w + e, h));
                return c;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half3 N = normalize(input.normalWS);
                N *= IS_FRONT_VFACE(facing, 1.0, -1.0);
                half3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Base colour: layers by height, or the vertex colour (curls, cubes, prizes).
                float h = saturate(input.positionOS.y / max(_SoapHeight, 0.0001));
                half3 albedo = lerp(LayerColor(h), input.color.rgb, _VertexColorMix);

                // Marble swirl.
                if (_Swirl > 0.001)
                {
                    float3 p = input.positionOS * _SwirlScale;
                    float warp = ValueNoise(p.xz * 1.3 + 7.1) + 0.5 * ValueNoise(p.xz * 2.9 - 3.7);
                    float band = sin((p.x + p.z * 0.6 + p.y * 2.0 + warp * 3.0) * 3.14159);
                    albedo = lerp(albedo, _SwirlColor.rgb, smoothstep(-0.1, 0.7, band) * _Swirl);
                }

                // Fresh cuts are wet and glossy, then slowly dull.
                half wet = 0;
                if (_UseCutTime > 0.5)
                    wet = saturate(1.0 - (_SoapTime - input.cutTime) / max(_DullTime, 0.01));
                albedo *= lerp(1.0, 0.94, wet);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = mainLight.direction;
                half shadow = lerp(1.0, mainLight.shadowAttenuation, 0.75);

                // Wrap lighting lets light creep around the form, like wax or soap.
                half wrapAmount = _SSS * 0.6;
                half ndl = dot(N, L);
                half wrap = saturate((ndl + wrapAmount) / (1.0 + wrapAmount));
                half3 diffuse = albedo * mainLight.color * wrap * shadow;

                // Light passing through thin parts, seen from the far side.
                half3 backDir = normalize(L + N * 0.45);
                half transmit = pow(saturate(dot(V, -backDir)), 3.0);
                half3 scatter = _SSSColor.rgb * albedo * mainLight.color * _SSS * (transmit * 1.2 + (1.0 - wrap) * 0.35);

                // Highlight.
                half gloss = saturate(_Gloss + wet * _WetGloss);
                half3 H = normalize(L + V);
                half specPower = lerp(10.0, 180.0, gloss);
                half spec = pow(saturate(dot(N, H)), specPower) * gloss * (0.35 + 1.4 * wet + gloss) * shadow;
                half fresnel = pow(1.0 - saturate(dot(N, V)), 4.0) * (0.06 + 0.3 * gloss);

                // Glitter: tiny facets that flash when they line up with the light.
                half3 glitter = 0;
                if (_Glitter > 0.001)
                {
                    float3 cell = floor(input.positionOS * 85.0);
                    float3 rnd = Hash33(cell);
                    half3 facet = normalize(rnd * 2.0 - 1.0 + N * 0.6);
                    half flash = pow(saturate(dot(facet, H)), 48.0) * step(0.72, rnd.x);
                    glitter = flash * _Glitter * 4.0 * mainLight.color * shadow;
                }

                half3 ambient = _SoapAmbient.rgb * albedo * (0.75 + 0.25 * N.y);
                // Soft shoulder: light soap under a bright light rolls off towards white
                // instead of clipping flat, so the shape and the wet highlight stay visible.
                half3 lit = ambient + diffuse + scatter;
                half3 over = max(lit - 0.8, 0.0);
                lit = min(lit, 0.8) + over / (1.0 + over * 5.0);
                half3 color = lit + (spec + fresnel) * mainLight.color + glitter + _Emission.rgb;
                return half4(color, _Opacity);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
