Shader "ARCA/Biocrystal"
{
    Properties
    {
        [Header(Surface)]
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Idle Tint", Color) = (0.160784, 0.843137, 1, 1)
        [NoScaleOffset] _EmissionMap ("Emission Map (R: Glow Mask, UV1 in Palette Mode)", 2D) = "white" {}
        [HDR] _EmissionColor ("Idle Emission", Color) = (0, 0, 0, 1)

        [Header(Palette)]
        [ToggleUI] _PaletteMode ("Palette Mode", Float) = 0.0
        _PaletteIdleEmission ("Palette Idle Emission", Range(0.0, 4.0)) = 1.0

        [Header(Resonance)]
        _Resonance ("Resonance", Range(0.0, 1.0)) = 0.0
        _ResonanceColor ("Resonance Tint", Color) = (1, 0.309804, 0.639216, 1)
        _ResonanceEmission ("Resonance Emission", Range(0.0, 4.0)) = 0.75
        _ResonancePulseFrequency ("Pulse Frequency (Hz)", Range(0.0, 3.0)) = 0.65
        _ResonancePulseDepth ("Pulse Depth", Range(0.0, 1.0)) = 0.55
        [ToggleUI] _CanResonate ("Can Resonate", Float) = 1.0

        [Header(Toon Lighting)]
        _StepThreshold ("Step Threshold", Range(0.0, 1.0)) = .5
        _ShadowColor ("Shadow Tint", Color) = (.42, .44, .46, 1)
        [HDR] _ArcaSpecColor ("Specular Color", Color) = (.12, .38, .49, 1)
        _SpecSize ("Specular Size", Range(0.0, 1.0)) = .25
        [HDR] _RimColor ("Rim Color", Color) = (.10, .42, .55, 1)
        _RimThreshold ("Rim Threshold", Range(0.0, 1.0)) = .42
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 2.0

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.04, 0.045, 0.08, 1)
        _OutlineWidthPx ("Outline Width (px)", Range(0.0, 6.0)) = 1.0
        [Toggle(_OUTLINE_SMOOTHNORMALS)] _OutlineSmoothNormals ("Smoothed Normals (UV3)", Float) = 0

        [ToggleUI] _ArcaOccluder ("Camera Cutout", Float) = 0.0
        [HideInInspector] _FadeAmount ("Fade Amount", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _ShadowColor;
            float4 _ArcaSpecColor;
            float4 _RimColor;
            float4 _ResonanceColor;
            float _PaletteMode;
            float _PaletteIdleEmission;
            float _Resonance;
            float _ResonanceEmission;
            float _ResonancePulseFrequency;
            float _ResonancePulseDepth;
            float _CanResonate;
            float _StepThreshold;
            float _SpecSize;
            float _RimThreshold;
            float _RimPower;
            float4 _OutlineColor;
            float _OutlineWidthPx;
            float _ArcaOccluder;
            float _FadeAmount;
        CBUFFER_END

        #include "Common/ArcaGlobals.hlsl"
        #include "Common/ARCADither.hlsl"
        #include "Common/ArcaVision.hlsl"
        #include "Common/ArcaOcclusion.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex ArcaFacetVert
            #pragma fragment ArcaFacetFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #define ARCA_BIOCRYSTAL 1
            #include "Common/ArcaFacetSurface.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _OUTLINE_SMOOTHNORMALS
            #pragma multi_compile_fog
            #include "Common/ArcaOutline.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float3 smoothNormalOS : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 normalOS = input.normalOS;
                #if defined(_OUTLINE_SMOOTHNORMALS)
                    // Fall back to the mesh normal if a mesh has no baked outline normals.
                    if (dot(input.smoothNormalOS, input.smoothNormalOS) > 0.0001)
                        normalOS = input.smoothNormalOS;
                #endif
                output.positionCS = ArcaOutlinePositionCS(input.positionOS.xyz, normalOS, _OutlineWidthPx);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                clip(_OutlineWidthPx - 0.001);
                ArcaClipOcclusion(input.positionCS, input.positionWS, 0.0, true);
                float vision = ArcaVisionFactor(input.positionWS, input.positionCS);
                half3 color = ArcaVisionOutline(_OutlineColor.rgb, vision);
                return half4(MixFog(color, input.fogFactor), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ArcaShadowVert
            #pragma fragment ArcaShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Common/ArcaPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex ArcaDepthVert
            #pragma fragment ArcaDepthFrag
            #include "Common/ArcaPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex ArcaDepthVert
            #pragma fragment ArcaDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Common/ArcaPasses.hlsl"
            ENDHLSL
        }
    }
}
