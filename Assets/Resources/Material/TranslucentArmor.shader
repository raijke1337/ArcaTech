Shader "ARCA/TranslucentArmor"
{
    Properties
    {
        [Header(Surface)]
        _BaseMap ("Albedo (A: Opacity)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (.29, .13, .34, 1)
        [NoScaleOffset] _EmissionMap ("Emission Map (uses Albedo UV)", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)

        [Header(Toon Lighting)]
        _StepThreshold ("Step Threshold", Range(0.0, 1.0)) = .45
        _ShadowColor ("Shadow Tint", Color) = (.54, .49, .67, 1)
        [HDR] _ArcaSpecColor ("Specular Color", Color) = (.34, .28, .47, 1)
        _SpecSize ("Specular Size", Range(0.0, 1.0)) = .28
        [HDR] _RimColor ("Rim Color", Color) = (.41, .29, .60, 1)
        _RimThreshold ("Rim Threshold", Range(0.0, 1.0)) = .36
        _RimPower ("Rim Power", Range(0.5, 8.0)) = 2.0

        [Header(Transparency)]
        _FaceOpacity ("Face Opacity", Range(0.0, 1.0)) = 0.7
        _EdgeOpacity ("Edge Opacity", Range(0.0, 1.0)) = 1.0
        _FacingPower ("Edge Falloff", Range(0.5, 8.0)) = 2.0

        [HideInInspector] _ArcaOccluder ("Camera Cutout", Float) = 0.0
        [HideInInspector] _FadeAmount ("Fade Amount", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }

        HLSLINCLUDE
        #define _SURFACE_TYPE_TRANSPARENT 1
        #define ARCA_TRANSLUCENT_ARMOR 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _ShadowColor;
            float4 _ArcaSpecColor;
            float4 _RimColor;
            float _StepThreshold;
            float _SpecSize;
            float _RimThreshold;
            float _RimPower;
            float _ArcaOccluder;
            float _FadeAmount;
            float _FaceOpacity;
            float _EdgeOpacity;
            float _FacingPower;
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
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex ArcaFacetVert
            #pragma fragment ArcaFacetFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Common/ArcaFacetSurface.hlsl"
            ENDHLSL
        }
    }
}
