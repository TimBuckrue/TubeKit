// Reads any Unity texture, whatever its compression and import type, into a readable render texture, for TubeKit's
// texture files. Used with Graphics.Blit(source, target, material, pass): source is _MainTex. Every pass samples mip 0.
//
// A sampled value is what Unity's shaders see: an sRGB texture is decoded to linear, a linear texture is raw. The
// render target then decides the bytes that are read back:
//   an sRGB target (GraphicsFormat.R8G8B8A8_SRGB) encodes the value to sRGB on write,
//   a linear target (GraphicsFormat.R8G8B8A8_UNorm) stores it as it is.
// Read back with Texture2D.ReadPixels into a texture of the same GraphicsFormat, then GetPixels32: no conversion.
//
// Pass 0, Copy: color as sampled.
//   Color, color with alpha, and emission: an sRGB target. An sRGB source comes back as its own bytes, a linear
//   source as the sRGB encoding of what URP showed.
//   A texture already in a linear layout (the game's normal or packed layout): a linear target. A linear source
//   comes back as its own bytes.
// Pass 1, Normal: a Unity normal map (DXT5nm, BC5, or plain RGB) through UnpackNormal into the game's layout, y in
//   RGB and x in alpha. A linear target. The normal scale is not applied: the description keeps it.
// Pass 2, Pack: URP Lit's metallic map (metal in red, smoothness in alpha), occlusion map (green), and scalars into
//   one map, occlusion in red, roughness in green, metal in blue, alpha 1. URP Lit's own rules: smoothness is the
//   metallic map's alpha (or the base map's alpha) times _Smoothness, occlusion is lerp(1, map, _OcclusionStrength).
//   A linear target.
// Pass 3, CopyAlpha: color from _MainTex, alpha from _AlphaTex: alpha = dot(_AlphaTex, _AlphaMask) + _AlphaConst.
//   For color: an sRGB target (alpha is never sRGB encoded).
Shader "Hidden/TubeKit/Convert"
{
    Properties
    {
        _MainTex("Source", 2D) = "white" {}
        _OcclusionTex("Occlusion", 2D) = "white" {}
        _SmoothnessTex("Smoothness", 2D) = "white" {}
        _AlphaTex("Alpha", 2D) = "white" {}
    }

    SubShader
    {
        ZTest Always
        ZWrite Off
        Cull Off
        Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);        SAMPLER(sampler_MainTex);
        TEXTURE2D(_OcclusionTex);   SAMPLER(sampler_OcclusionTex);
        TEXTURE2D(_SmoothnessTex);  SAMPLER(sampler_SmoothnessTex);
        TEXTURE2D(_AlphaTex);       SAMPLER(sampler_AlphaTex);

        // Pack: 1 when the map is there
        float _HasMetalMap;
        float _HasOcclusionMap;
        float _SmoothnessFromBase;
        float _Metallic;
        float _Smoothness;
        float _OcclusionStrength;
        // CopyAlpha
        float4 _AlphaMask;
        float _AlphaConst;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        // Graphics.Blit draws a quad with its own matrices, so the usual transform puts it over the whole target
        // the right way up on every graphics API.
        Varyings ConvertVertex(Attributes input)
        {
            Varyings output;
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.uv = input.uv;
            return output;
        }

        float4 ConvertSample(TEXTURE2D_PARAM(tex, samp), float2 uv)
        {
            return SAMPLE_TEXTURE2D_LOD(tex, samp, uv, 0);
        }
        ENDHLSL

        Pass
        {
            Name "Copy"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConvertVertex
            #pragma fragment CopyFragment

            float4 CopyFragment(Varyings input) : SV_Target
            {
                return ConvertSample(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), input.uv);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Normal"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConvertVertex
            #pragma fragment NormalFragment

            float4 NormalFragment(Varyings input) : SV_Target
            {
                float3 n = UnpackNormal(ConvertSample(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), input.uv));
                n = normalize(n);
                float x = saturate(n.x * 0.5 + 0.5);
                float y = saturate(n.y * 0.5 + 0.5);
                return float4(y, y, y, x);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Pack"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConvertVertex
            #pragma fragment PackFragment

            float4 PackFragment(Varyings input) : SV_Target
            {
                float4 metalGloss = ConvertSample(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), input.uv);
                float metal = _HasMetalMap > 0.5 ? metalGloss.r : _Metallic;
                float gloss = _HasMetalMap > 0.5 ? metalGloss.a : 1.0;
                if (_SmoothnessFromBase > 0.5)
                    gloss = ConvertSample(TEXTURE2D_ARGS(_SmoothnessTex, sampler_SmoothnessTex), input.uv).a;
                float smoothness = gloss * _Smoothness;
                float occlusion = 1.0;
                if (_HasOcclusionMap > 0.5)
                    occlusion = lerp(1.0, ConvertSample(TEXTURE2D_ARGS(_OcclusionTex, sampler_OcclusionTex), input.uv).g, _OcclusionStrength);
                return float4(saturate(occlusion), saturate(1.0 - smoothness), saturate(metal), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "CopyAlpha"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ConvertVertex
            #pragma fragment CopyAlphaFragment

            float4 CopyAlphaFragment(Varyings input) : SV_Target
            {
                float3 rgb = ConvertSample(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), input.uv).rgb;
                float a = dot(ConvertSample(TEXTURE2D_ARGS(_AlphaTex, sampler_AlphaTex), input.uv), _AlphaMask) + _AlphaConst;
                return float4(rgb, saturate(a));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
