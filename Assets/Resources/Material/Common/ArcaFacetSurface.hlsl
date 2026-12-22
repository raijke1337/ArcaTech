#ifndef ARCA_FACET_SURFACE_INCLUDED
#define ARCA_FACET_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "ArcaLighting.hlsl"

TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

struct ArcaFacetAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
#if defined(ARCA_BIOCRYSTAL)
    float2 emissionUV : TEXCOORD1;
#endif
};

struct ArcaFacetVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD2;
    half fogFactor : TEXCOORD3;
#if defined(ARCA_BIOCRYSTAL)
    float2 emissionUV : TEXCOORD4;
#endif
};

ArcaFacetVaryings ArcaFacetVert(ArcaFacetAttributes input)
{
    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    ArcaFacetVaryings output;
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
#if defined(ARCA_BIOCRYSTAL)
    output.emissionUV = input.emissionUV;
#endif
    output.fogFactor = ComputeFogFactor(position.positionCS.z);
    return output;
}

half4 ArcaFacetFrag(ArcaFacetVaryings input) : SV_Target
{
    ArcaClipOcclusion(input.positionCS, input.positionWS, 0.0, true);

    half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    float2 emissionUV = input.uv;
#if defined(ARCA_BIOCRYSTAL)
    if (_PaletteMode > 0.5)
        emissionUV = input.emissionUV;
#endif
    half3 emissionMap = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, emissionUV).rgb;
    half3 albedoTint = _BaseColor.rgb;
    half3 emission = emissionMap * _EmissionColor.rgb;
    ArcaSurface surface;
    surface.occlusion = 1.0h;
    surface.positionWS = input.positionWS;
    surface.normalWS = normalize(input.normalWS);
    surface.positionCS = input.positionCS;

    ArcaToonParams toon = ArcaDefaultToonParams();
    toon.stepThreshold = _StepThreshold;
    toon.shadowColor = _ShadowColor.rgb;
    toon.specColor = _ArcaSpecColor.rgb;
    toon.specSize = _SpecSize;
    toon.rimColor = _RimColor.rgb;
    toon.rimThreshold = _RimThreshold;
    toon.rimPower = _RimPower;

    surface.albedo = baseSample.rgb * albedoTint;
#if defined(ARCA_BIOCRYSTAL)
    half specStrength = Max3(toon.specColor.r, toon.specColor.g, toon.specColor.b);
    half rimStrength = Max3(toon.rimColor.r, toon.rimColor.g, toon.rimColor.b);
    // A world-space object phase keeps individual crystal clusters out of sync.
    float3 crystalOrigin = GetObjectToWorldMatrix()._m03_m13_m23;
    float pulsePhase = _Time.y * _ResonancePulseFrequency * TWO_PI
                     + dot(crystalOrigin, float3(1.37, 0.71, 1.91));
    half pulse = 1.0h + _ResonancePulseDepth * sin(pulsePhase);
    float playerDistance = distance(crystalOrigin, _ArcaCrystalResonanceOrigin.xyz);
    half proximity = 1.0h - smoothstep(_ArcaCrystalResonanceNear,
        max(_ArcaCrystalResonanceNear + 0.01, _ArcaCrystalResonanceOrigin.w), playerDistance);
    half proximityResonance = _ArcaCrystalResonance * proximity * step(0.01, _ArcaCrystalResonanceOrigin.w);

    if (_PaletteMode > 0.5)
    {
        // UV0 points at the bottom palette row. The aligned upper row stores
        // the resonant tint and its alpha is the per-swatch live mask.
        half4 resonantSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv + float2(0, 0.5));
        half resonance = saturate(max(_Resonance, proximityResonance)) * _CanResonate * resonantSample.a;
        half3 paletteTint = lerp(baseSample.rgb, resonantSample.rgb, resonance);
        surface.albedo = paletteTint * _BaseColor.rgb;

        // The palette determines which surfaces can resonate. The second UV set
        // lets the emission map place a localized glow inside each crystal facet.
        half coreMask = saturate(emissionMap.r);
        half3 idleGlow = baseSample.rgb * baseSample.a * _PaletteIdleEmission * coreMask;
        half3 coreTint = lerp(resonantSample.rgb, half3(1, 1, 1), coreMask * coreMask * 0.6h);
        half3 resonanceGlow = coreTint * (_ResonanceEmission * coreMask * pulse);
        emission = lerp(idleGlow, resonanceGlow, resonance);

        toon.specColor = paletteTint * specStrength;
        toon.rimColor = paletteTint * rimStrength;
    }
    else
    {
        half resonance = saturate(max(_Resonance, proximityResonance)) * _CanResonate * saturate(emissionMap.r);
        albedoTint = lerp(albedoTint, _ResonanceColor.rgb, resonance);
        half3 resonanceGlow = _ResonanceColor.rgb * (_ResonanceEmission * pulse);
        emission = lerp(emission, resonanceGlow, resonance);
        surface.albedo = baseSample.rgb * albedoTint;

        toon.specColor = lerp(toon.specColor, _ResonanceColor.rgb * specStrength, resonance);
        toon.rimColor = lerp(toon.rimColor, _ResonanceColor.rgb * rimStrength, resonance);
    }
#endif
    half3 color = ArcaToonLighting(surface, toon);
    float vision = ArcaVisionFactor(input.positionWS, input.positionCS);
    color = ArcaApplyCatVision(color, vision) + ArcaVisionEmission(emission, vision);
    color = MixFog(color, input.fogFactor);

#if defined(ARCA_TRANSLUCENT_ARMOR)
    float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
    float grazing = 1.0 - saturate(dot(surface.normalWS, viewDir));
    half coverage = lerp(_FaceOpacity, _EdgeOpacity, pow(grazing, _FacingPower));
    half alpha = saturate(baseSample.a * _BaseColor.a * coverage);
    return half4(color * alpha, alpha);
#else
    return half4(color, 1.0h);
#endif
}

#endif
