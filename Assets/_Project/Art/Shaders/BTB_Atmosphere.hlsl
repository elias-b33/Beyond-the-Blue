#ifndef BTB_ATMOSPHERE_INCLUDED
#define BTB_ATMOSPHERE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Global atmosphere controls driven by SkyArenaAtmosphereController (safe defaults if unset)
float _BTB_DomainDim;

// Unified High-Blue Anime Aerial Perspective + Lower Cloud-Sea Height Fog + Sun Mie Glow
half3 BTB_ApplyAtmosphericPerspective(
    half3 color,
    float3 positionWS,
    float3 viewDirWS,
    half aerialStrength,
    half heightFogStrength,
    half domainDim)
{
    float dist = length(_WorldSpaceCameraPos - positionWS);

    // 1. Distance Aerial Perspective (keeps foreground citadel & gate 100% crisp; kicks in smoothly beyond 44m!)
    float distFactor = saturate((dist - 44.0) / 145.0);
    distFactor = distFactor * distFactor * (3.0 - 2.0 * distFactor) * aerialStrength * 0.65;

    // 2. Lower Cloud-Sea Height Mist (softly wraps floating island under-crags below y = -8.2m so Wharf Y=-4.8 stays crystal clear!)
    float heightFactor = saturate((-8.2 - positionWS.y) / 12.0);
    heightFactor = pow(heightFactor, 1.35) * heightFogStrength;

    half fogAmount = saturate(max(distFactor, heightFactor));

    // Sun-aligned Mie inscattering warms horizon haze toward luminous cream-gold
    float3 sunDir = normalize(_MainLightPosition.xyz + float3(0.0, 0.0001, 0.0));
    float sunAlign = saturate(dot(-viewDirWS, sunDir));
    half mie = pow(sunAlign, 4.0) * 0.36h;

    half3 dayHorizon = half3(0.58h, 0.82h, 0.99h);
    half3 daySunHaze = half3(1.00h, 0.94h, 0.82h);
    half3 dayFogCol = lerp(dayHorizon, daySunHaze, mie);

    half3 domFogCol = half3(0.08h, 0.09h, 0.22h);
    half3 fogCol = lerp(dayFogCol, domFogCol, domainDim);

    return lerp(color, fogCol, fogAmount);
}

// URP 17.6 Forward+ / Cluster Light Loop helper for stylized anime additional lights
half3 BTB_ComputeAdditionalCelLights(
    float3 positionWS,
    half3 normalWS,
    half3 viewDirWS,
    float2 normalizedScreenSpaceUV,
    half3 albedo,
    half smoothness)
{
    half3 addAccum = half3(0.0h, 0.0h, 0.0h);

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = normalizedScreenSpaceUV;

    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0u; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        half ndl = saturate(dot(normalWS, light.direction));
        half band = smoothstep(0.08h, 0.45h, ndl);
        half atten = light.distanceAttenuation * light.shadowAttenuation;
        addAccum += albedo * light.color * (band * atten * 0.85h);
    }
    #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1, 1, 1, 1));
        half ndl = saturate(dot(normalWS, light.direction));
        half band = smoothstep(0.06h, 0.42h, ndl);
        half atten = light.distanceAttenuation * light.shadowAttenuation;
        half3 halfVec = SafeNormalize(light.direction + viewDirWS);
        half spec = pow(saturate(dot(normalWS, halfVec)), lerp(12.0h, 64.0h, smoothness)) * smoothness * 0.45h;
        addAccum += (albedo * band + spec) * light.color * (atten * 0.90h);
    LIGHT_LOOP_END
#endif

    return addAccum;
}

#endif
