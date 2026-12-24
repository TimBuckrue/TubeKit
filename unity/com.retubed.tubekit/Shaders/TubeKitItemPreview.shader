// TubeKit's preview of a package material (docs\ITEM_PACKAGE.md, "A material"). The properties are the description,
// one to one, and the textures are in the game's layout. It is our own approximation of how the game draws an item,
// built on URP's public lighting functions. The game itself uses its own standard shader.
//
// Opaque: PBR lit (main light, additional lights, ambient, reflection probes, fog). Smoothness = 1 - roughness.
// Transparent and additive: an unlit glow, as in the game. Cutout clips on the base map's alpha times the color's alpha.
// Lit Transparent (format 9): lit as opaque, the base alpha times the color's alpha its opacity, premultiplied.
// Vertex Colors (format 9): how much the mesh's vertex colors tint the base color of opaque, cut-out, and lit transparent.
// Normal maps need no mesh tangents: the tangent frame comes from screen-space derivatives of position and uv.
//
// Render state (_SrcBlend, _DstBlend, _ZWrite, _Cull, the queue, the keywords) is set by TubeKitItemPreviewGUI.Apply
// from _Blend, _TwoSided, _Cutout, _DecalOrder, and the textures.
Shader "TubeKit/Item Preview"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)

        [NoScaleOffset] _NormalMap("Normal Map (game layout)", 2D) = "gray" {}
        _NormalScale("Normal Scale", Float) = 1.0

        [NoScaleOffset] _PackedMap("Packed Map (occlusion, roughness, metal)", 2D) = "white" {}
        _Roughness("Roughness", Range(0.0, 1.0)) = 0.6
        _Metal("Metal", Range(0.0, 1.0)) = 0.0

        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)

        _Cutout("Cutout", Range(0.0, 1.0)) = 0.0
        [ToggleUI] _TwoSided("Two Sided", Float) = 0.0
        [Enum(Opaque, 0, Transparent, 1, Additive, 2, LitTransparent, 3)] _Blend("Blend", Float) = 0.0
        _VertexColors("Vertex Colors", Range(0.0, 1.0)) = 0.0
        [IntRange] _DecalOrder("Decal Order", Range(-1, 30)) = -1

        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // One layout for every pass: the SRP Batcher needs it.
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _EmissionColor;
        half _NormalScale;
        half _Roughness;
        half _Metal;
        half _Cutout;
        half _TwoSided;
        half _Blend;
        half _VertexColors;
        half _DecalOrder;
        CBUFFER_END

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);      SAMPLER(sampler_NormalMap);
        TEXTURE2D(_PackedMap);      SAMPLER(sampler_PackedMap);
        TEXTURE2D(_EmissionMap);    SAMPLER(sampler_EmissionMap);

        // base map times color, alpha included
        half4 TubeKitBase(float2 uv)
        {
            return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv)) * _BaseColor;
        }

        void TubeKitClip(half alpha)
        {
        #if defined(_ALPHATEST_ON)
            clip(alpha - _Cutout);
        #endif
        }

        // The world normal at a pixel. The tangent frame is the cotangent frame of position and uv derivatives, so no
        // vertex tangents are needed. The normal map is in the game's layout: y in RGB, x in alpha (UnpackNormalAG).
        float3 TubeKitNormalWS(float3 normalWS, float3 positionWS, float2 uv, bool isFront)
        {
            float3 n = normalize(normalWS);
        #if defined(_NORMALMAP)
            half3 normalTS = UnpackNormalAG(half4(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv)), _NormalScale);
            float3 dp1 = ddx(positionWS);
            float3 dp2 = ddy(positionWS);
            float2 duv1 = ddx(uv);
            float2 duv2 = ddy(uv);
            float3 dp2perp = cross(dp2, n);
            float3 dp1perp = cross(n, dp1);
            float3 t = dp2perp * duv1.x + dp1perp * duv2.x;
            float3 b = dp2perp * duv1.y + dp1perp * duv2.y;
            // the determinant's sign keeps the frame right when the screen's y runs the other way (render targets)
            float det = dot(dp1, dp2perp);
            float s = det < 0.0 ? -1.0 : 1.0;
            float scale = s * rsqrt(max(max(dot(t, t), dot(b, b)), 1e-30));
            float3x3 tangentToWorld = float3x3(t * scale, b * scale, n);
            n = normalize(mul(float3(normalTS), tangentToWorld));
        #endif
            // a back face of a two-sided material faces the other way
            if (!isFront && _TwoSided > 0.5)
                n = -n;
            return n;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex TubeKitForwardVertex
            #pragma fragment TubeKitForwardFragment

            // the material's own switches
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _PACKEDMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local _TUBEKIT_GLOW
            #pragma shader_feature_local_fragment _TUBEKIT_LIT_TRANSPARENT

            // URP: lights, shadows, reflection probes, fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 texcoord : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                half4 color : TEXCOORD7;
                half3 vertexSH : TEXCOORD4;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3 vertexLight : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings TubeKitForwardVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionWS = vertexInput.positionWS;
                output.normalWS = normalInput.normalWS;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                output.color = input.color;
            #if !defined(_TUBEKIT_GLOW)
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(vertexInput.positionWS);
                output.vertexSH = SampleProbeSHVertex(vertexInput.positionWS, normalInput.normalWS, viewDirWS);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                output.vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
                #endif
            #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            void TubeKitForwardFragment(
                Varyings input
                , FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 surfaceBase = TubeKitBase(input.uv);
                half fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);

            #if defined(_TUBEKIT_GLOW)
                // transparent (SrcAlpha, OneMinusSrcAlpha) or additive (SrcAlpha, One): unlit, as in the game
                half3 glow = surfaceBase.rgb;
                if (_Blend > 1.5)
                    glow = MixFogColor(glow, half3(0.0, 0.0, 0.0), fogCoord);
                else
                    glow = MixFog(glow, fogCoord);
                outColor = half4(glow, surfaceBase.a);
            #else
            #if !defined(_TUBEKIT_LIT_TRANSPARENT)
                TubeKitClip(surfaceBase.a);
            #endif
                bool isFront = IS_FRONT_VFACE(frontFace, true, false);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = surfaceBase.rgb * lerp(half3(1.0, 1.0, 1.0), input.color.rgb, _VertexColors);
                surfaceData.alpha = 1.0;
                surfaceData.specular = half3(0.0, 0.0, 0.0);
                surfaceData.normalTS = half3(0.0, 0.0, 1.0);
            #if defined(_PACKEDMAP)
                half3 orm = half3(SAMPLE_TEXTURE2D(_PackedMap, sampler_PackedMap, input.uv).rgb);
                surfaceData.occlusion = orm.r;
                surfaceData.smoothness = 1.0 - orm.g;
                surfaceData.metallic = orm.b;
            #else
                surfaceData.occlusion = 1.0;
                surfaceData.smoothness = 1.0 - _Roughness;
                surfaceData.metallic = _Metal;
            #endif
            #if defined(_EMISSION)
                surfaceData.emission = half3(SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb) * _EmissionColor.rgb;
            #endif

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = TubeKitNormalWS(input.normalWS, input.positionWS, input.uv, isFront);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = fogCoord;
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                inputData.vertexLighting = input.vertexLight;
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SampleSHPixel(input.vertexSH, inputData.normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
            #if defined(_TUBEKIT_LIT_TRANSPARENT)
                // premultiplied, as the game's own lit transparent material (One, OneMinusSrcAlpha)
                outColor = half4(color.rgb * surfaceBase.a, surfaceBase.a);
            #else
                outColor = half4(color.rgb, 1.0);
            #endif
            #endif

            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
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
            #pragma target 3.5
            #pragma vertex TubeKitShadowVertex
            #pragma fragment TubeKitShadowFragment

            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // set by URP for each shadow-casting light (ShadowUtils.SetupShadowCasterConstantBuffer)
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings TubeKitShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 TubeKitShadowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                TubeKitClip(TubeKitBase(input.uv).a);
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
            #pragma target 3.5
            #pragma vertex TubeKitDepthVertex
            #pragma fragment TubeKitDepthFragment

            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings TubeKitDepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half TubeKitDepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                TubeKitClip(TubeKitBase(input.uv).a);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex TubeKitDepthNormalsVertex
            #pragma fragment TubeKitDepthNormalsFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings TubeKitDepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionWS = vertexInput.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            void TubeKitDepthNormalsFragment(
                Varyings input
                , FRONT_FACE_TYPE frontFace : FRONT_FACE_SEMANTIC
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                TubeKitClip(TubeKitBase(input.uv).a);
                bool isFront = IS_FRONT_VFACE(frontFace, true, false);
                float3 normalWS = TubeKitNormalWS(input.normalWS, input.positionWS, input.uv, isFront);
                outNormalWS = half4(NormalizeNormalPerPixel(normalWS), 0.0);
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
    CustomEditor "TubeKit.Unity.Editor.TubeKitItemPreviewGUI"
}
