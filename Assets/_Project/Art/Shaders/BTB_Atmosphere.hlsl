#ifndef BTB_ATMOSPHERE_INCLUDED
#define BTB_ATMOSPHERE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Global atmosphere controls driven by SkyArenaAtmosphereController (safe defaults if unset)
float _BTB_DomainDim;

// Computes true Linear-space vibrant Makoto Shinkai / Genshin horizon haze + warm golden Mie sun glow
half3 BTB_GetHorizonFogColor(float3 viewDirWS, half domainDim)
{
    Light mainLight = GetMainLight();
    float3 sunDir = SafeNormalize(mainLight.direction + float3(0.0, 0.0001, 0.0));
    float sunAlign = saturate(dot(-viewDirWS, sunDir));
    half mie = pow(sunAlign, 4.0h) * 0.42h;

    // True Linear-space vibrant anime cerulean & warm golden Mie sun-haze (zero milky wash!)
    half3 dayHorizon    = half3(0.20h, 0.48h, 0.88h);
    half3 daySunHaze    = half3(1.00h, 0.80h, 0.50h);
    half3 dayFogCol     = lerp(dayHorizon, daySunHaze, mie);

    half3 domainHorizon = half3(0.020h, 0.048h, 0.135h);
    half3 domainSunHaze = half3(0.085h, 0.145h, 0.340h);
    half3 domainFogCol  = lerp(domainHorizon, domainSunHaze, mie * 0.78h);

    return lerp(dayFogCol, domainFogCol, saturate(domainDim));
}

// Unified High-Blue Anime Aerial Perspective + Floating-Island Chasm Height Mist + Sun Mie Glow
half3 BTB_ApplyAtmosphericPerspective(
    half3 color,
    float3 positionWS,
    float3 viewDirWS,
    half aerialStrength,
    half heightFogStrength,
    half domainDim)
{
    float dist = length(_WorldSpaceCameraPos - positionWS);

    // 1. Distance Aerial Perspective: starts at 66m and caps at 0.58 * aerialStrength
    //    so the 114m Citadel stays crisp & high-contrast while distant islets dissolve poetically!
    float distT = saturate((dist - 66.0) / 175.0);
    float distSmooth = distT * distT * (3.0 - 2.0 * distT);
    float distFactor = min(distSmooth * 0.58 * aerialStrength, 0.58 * aerialStrength);

    // 2. Gentle Chasm Height Mist: starts below Y = -6.4m so Wharf (Y = -4.8m) is 100% crystal-clear
    //    while cliff undersides & deep chasms glow softly with airy sky mist!
    float heightT = saturate((-6.4 - positionWS.y) / 9.0);
    float heightFactor = pow(heightT, 1.35) * heightFogStrength * 0.78;

    half fogAmount = saturate((half)max(distFactor, heightFactor));

    half3 fogCol = BTB_GetHorizonFogColor(viewDirWS, domainDim);

    // Subtle airy sky-mist lift on floating-island undersides & chasm depths
    half3 chasmMistCol = lerp(half3(0.32h, 0.62h, 0.94h), half3(0.032h, 0.068h, 0.175h), saturate(domainDim));
    half chasmMix = saturate((half)(heightFactor - distFactor * 0.5)) * 0.42h;
    fogCol = lerp(fogCol, chasmMistCol, chasmMix);

    return lerp(color, fogCol, fogAmount);
}

// URP 17.6 Forward+ (Cluster Light Loop) AND Classic Forward stylized anime additional lights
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
    #if USE_CLUSTER_LIGHT_LOOP
        InputData inputData = (InputData)0;
        inputData.positionWS = positionWS;
        inputData.normalWS = normalWS;
        inputData.viewDirectionWS = viewDirWS;
        inputData.normalizedScreenSpaceUV = normalizedScreenSpaceUV;

        // Forward+ additional directional lights
        [loop] for (uint dirLightIndex = 0u; dirLightIndex < min((uint)URP_FP_DIRECTIONAL_LIGHTS_COUNT, (uint)MAX_VISIBLE_LIGHTS); ++dirLightIndex)
        {
            uint lightIndex = dirLightIndex;
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
            Light light = GetAdditionalLight(lightIndex, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
            half ndl = saturate(dot(normalWS, light.direction));
            half band = smoothstep(0.08h, 0.45h, ndl);
            half atten = light.distanceAttenuation * light.shadowAttenuation;
            half3 halfVec = SafeNormalize(light.direction + viewDirWS);
            half spec = pow(saturate(dot(normalWS, halfVec)), lerp(14.0h, 64.0h, smoothness)) * smoothness * 0.35h;
            addAccum += (albedo * band + spec) * light.color * (atten * 0.85h);
        }

        // Forward+ clustered punctual lights
        LIGHT_LOOP_BEGIN(0u)
            Light light = GetAdditionalLight(lightIndex, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
            half ndl = saturate(dot(normalWS, light.direction));
            half band = smoothstep(0.06h, 0.42h, ndl);
            half atten = light.distanceAttenuation * light.shadowAttenuation;
            half3 halfVec = SafeNormalize(light.direction + viewDirWS);
            half spec = pow(saturate(dot(normalWS, halfVec)), lerp(12.0h, 64.0h, smoothness)) * smoothness * 0.42h;
            addAccum += (albedo * band + spec) * light.color * (atten * 0.90h);
        LIGHT_LOOP_END
    #else
        // Classic Forward per-object additional lights
        uint pixelLightCount = (uint)GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(pixelLightCount)
            Light light = GetAdditionalLight(lightIndex, positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
            half ndl = saturate(dot(normalWS, light.direction));
            half band = smoothstep(0.06h, 0.42h, ndl);
            half atten = light.distanceAttenuation * light.shadowAttenuation;
            half3 halfVec = SafeNormalize(light.direction + viewDirWS);
            half spec = pow(saturate(dot(normalWS, halfVec)), lerp(12.0h, 64.0h, smoothness)) * smoothness * 0.42h;
            addAccum += (albedo * band + spec) * light.color * (atten * 0.90h);
        LIGHT_LOOP_END
    #endif
#endif

    return addAccum;
}

// 4-arg overload returning stylized cel additional-light irradiance
half3 BTB_ComputeAdditionalCelLights(
    float3 positionWS,
    half3 normalWS,
    half3 viewDirWS,
    float2 normalizedScreenSpaceUV)
{
    return BTB_ComputeAdditionalCelLights(positionWS, normalWS, viewDirWS, normalizedScreenSpaceUV, half3(1.0h, 1.0h, 1.0h), 0.25h);
}

#endif
