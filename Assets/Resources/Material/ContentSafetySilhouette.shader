Shader "ARCA/ContentSafetySilhouette"
{
    Properties
    {
        _SafetyFillColor ("Fill", Color) = (0.141, 0.227, 0.314, 1)
        [HDR] _SafetyRimColor ("Arc-Rim Light", Color) = (0, 0.94, 1, 1)
        _SafetyRimIntensity ("Rim intensity", Range(0, 4)) = 1.5
        _SafetyRimThreshold ("Rim threshold", Range(0, 1)) = 0.72
        _SafetyRimSoftness ("Rim softness", Range(0.001, 0.3)) = 0.08
        _SafetyOutlineWidth ("Outline width (px)", Range(0, 5)) = 1.25
        _SafetyScanlineStrength ("Scanline strength", Range(0, 0.3)) = 0.065
        _SafetyScanlinePeriod ("Scanline period (px)", Range(3, 12)) = 5
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _SafetyFillColor;
            float4 _SafetyRimColor;
            float _SafetyRimIntensity;
            float _SafetyRimThreshold;
            float _SafetyRimSoftness;
            float _SafetyOutlineWidth;
            float _SafetyScanlineStrength;
            float _SafetyScanlinePeriod;
        CBUFFER_END

        // The silhouette is always opaque, including when a source material used a fade.
        #define _FadeAmount 0.0
        #define _ArcaOccluder 0.0

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };

        Varyings SilhouetteVert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex SilhouetteVert
            #pragma fragment SilhouetteFrag

            half4 SilhouetteFrag(Varyings input) : SV_Target
            {
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float facing = abs(dot(normalize(input.normalWS), view));
                float rim = smoothstep(_SafetyRimThreshold - _SafetyRimSoftness,
                    _SafetyRimThreshold, 1.0 - facing);

                float scanline = 0.5 + 0.5 * cos(input.positionCS.y * TWO_PI / _SafetyScanlinePeriod);
                half3 fill = _SafetyFillColor.rgb * (1.0 - scanline * _SafetyScanlineStrength);
                half3 glow = _SafetyRimColor.rgb * _SafetyRimIntensity;
                return half4(lerp(fill, glow, rim), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #include "Common/ArcaOutline.hlsl"

            float4 OutlineVert(Attributes input) : SV_POSITION
            {
                return ArcaOutlinePositionCS(input.positionOS.xyz, input.normalOS, _SafetyOutlineWidth);
            }

            half4 OutlineFrag() : SV_Target
            {
                clip(_SafetyOutlineWidth - 0.001);
                return half4(_SafetyRimColor.rgb * _SafetyRimIntensity, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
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
            Cull Off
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
            Cull Off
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
