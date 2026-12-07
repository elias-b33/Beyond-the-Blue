Shader "BeyondTheBlue/ImpactFrameV2"
{
    Properties
    {
        _SpeedlineTex ("Polar Speedlines Texture (T_GB_Speedlines_Polar)", 2D) = "black" {}
        _Intensity ("Impact Frame Intensity", Range(0.0, 1.0)) = 0.0
        _Mode ("Impact Beat Mode (0=Ink/Cream, 1=Crimson/Gold)", Float) = 0.0
        _FocusScreenUV ("Focus Screen UV (XY)", Vector) = (0.5, 0.5, 0.0, 0.0)
        _Threshold ("Luminance Contrast Threshold", Range(0.05, 0.95)) = 0.34
        _ContrastSoftness ("Contrast Edge Feather", Range(0.005, 0.25)) = 0.032
        _EdgeStrength ("Sobel Ink Edge Strength", Range(0.0, 2.0)) = 1.0
        _EdgeThreshold ("Sobel Edge Threshold", Range(0.02, 0.5)) = 0.12
        _CleaveAngleRad ("Diagonal Halberd Cleave Angle (Radians)", Float) = -0.58
        _CleaveFlash ("Halberd Cleave Flash Slit Intensity", Range(0.0, 2.0)) = 1.0
        _CleaveWidth ("Halberd Cleave Slit Width", Range(0.002, 0.08)) = 0.014
        _SpeedlinePhase ("Speedline Polar Rotation Phase", Float) = 0.0
        _SpeedlineStrength ("Speedline Composite Strength", Range(0.0, 1.5)) = 0.95
        _SpeedlineInner ("Speedline Inner Clear Radius", Range(0.0, 0.6)) = 0.14
        _VignetteStrength ("Outer Framing Ink Vignette", Range(0.0, 1.0)) = 0.42
        _OutputGain ("ACES Tonemap Compensation Gain", Range(0.5, 2.5)) = 1.35

        _BeatADarkColor ("Beat A Pitch Ink (#07060D)", Color) = (0.02745, 0.02353, 0.05098, 1.0)
        [HDR] _BeatALightColor ("Beat A Warm Cream-White (#FFF9E8)", Color) = (1.0, 0.97647, 0.90980, 1.0)
        _BeatBDarkColor ("Beat B Crimson-Obsidian (#160308)", Color) = (0.08627, 0.01176, 0.03137, 1.0)
        [HDR] _BeatBLightColor ("Beat B Molten Gold (#FFC436)", Color) = (1.0, 0.76863, 0.21176, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "AnimeImpactFrameV2Pass"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_SpeedlineTex); SAMPLER(sampler_SpeedlineTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _SpeedlineTex_ST;
                half   _Intensity;
                half   _Mode;
                float4 _FocusScreenUV;
                half   _Threshold;
                half   _ContrastSoftness;
                half   _EdgeStrength;
                half   _EdgeThreshold;
                float  _CleaveAngleRad;
                half   _CleaveFlash;
                float  _CleaveWidth;
                float  _SpeedlinePhase;
                half   _SpeedlineStrength;
                half   _SpeedlineInner;
                half   _VignetteStrength;
                half   _OutputGain;
                half4  _BeatADarkColor;
                half4  _BeatALightColor;
                half4  _BeatBDarkColor;
                half4  _BeatBLightColor;
            CBUFFER_END

            half SampleSceneToneMappedLuma(float2 uv)
            {
                float2 safeUV = clamp(uv, float2(0.001, 0.001), float2(0.999, 0.999));
                half3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, safeUV).rgb;
                half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                // Reinhard compression preserves crisp contrast across both opaque heroes and HDR transparent VFX
                return lum / (1.0h + max(0.0h, lum));
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 sceneSample = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                if (_Intensity <= 0.001h)
                {
                    return sceneSample;
                }

                // Robust texel step for 3x3 Sobel silhouette edge ink outline
                float2 baseTexel = (_BlitTexture_TexelSize.x > 1e-6)
                    ? _BlitTexture_TexelSize.xy
                    : (1.0 / max(float2(1.0, 1.0), _ScreenParams.xy));
                float2 texel = baseTexel * 1.4;

                half tl = SampleSceneToneMappedLuma(uv + float2(-texel.x,  texel.y));
                half tc = SampleSceneToneMappedLuma(uv + float2(     0.0,  texel.y));
                half tr = SampleSceneToneMappedLuma(uv + float2( texel.x,  texel.y));
                half ml = SampleSceneToneMappedLuma(uv + float2(-texel.x,      0.0));
                half mc = SampleSceneToneMappedLuma(uv);
                half mr = SampleSceneToneMappedLuma(uv + float2( texel.x,      0.0));
                half bl = SampleSceneToneMappedLuma(uv + float2(-texel.x, -texel.y));
                half bc = SampleSceneToneMappedLuma(uv + float2(     0.0, -texel.y));
                half br = SampleSceneToneMappedLuma(uv + float2( texel.x, -texel.y));

                half gx = -tl - 2.0h * ml - bl + tr + 2.0h * mr + br;
                half gy = -tl - 2.0h * tc - tr + bl + 2.0h * bc + br;
                half sobelMag = sqrt(gx * gx + gy * gy);
                half inkEdge = smoothstep(_EdgeThreshold, _EdgeThreshold + 0.16h, sobelMag) * _EdgeStrength;

                // Aspect-corrected centered polar coordinates around _FocusScreenUV (unscaled viewport 0..1 space)
                float2 safeScale = (abs(_BlitScaleBias.x) > 1e-4 && abs(_BlitScaleBias.y) > 1e-4)
                    ? _BlitScaleBias.xy
                    : float2(1.0, 1.0);
                float2 screenUV = saturate((uv - _BlitScaleBias.zw) / safeScale);
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 delta = screenUV - _FocusScreenUV.xy;
                float2 deltaCorr = float2(delta.x * aspect, delta.y);
                float dist = length(deltaCorr);
                float angle01 = frac(atan2(deltaCorr.y, deltaCorr.x) * 0.15915494 + 1.0 + _SpeedlinePhase);
                float rad01 = saturate(dist * 1.12);

                // Composite T_GB_Speedlines_Polar.png (supports both channel-packed R/G/B and grayscale speedlines)
                half4 sl = SAMPLE_TEXTURE2D(_SpeedlineTex, sampler_SpeedlineTex, float2(angle01, rad01));
                half slRadialGate = smoothstep(_SpeedlineInner, _SpeedlineInner + 0.14h, (half)dist);
                half slBright = sl.r * slRadialGate * _SpeedlineStrength;
                half slDark = saturate(sl.g - sl.r) * slRadialGate * _SpeedlineStrength;
                half slShatter = saturate(sl.b - sl.r) * (1.0h - smoothstep(0.10h, 0.45h, (half)dist)) * _SpeedlineStrength;

                // Razor diagonal halberd cleave flash slit along _CleaveAngleRad
                float sA, cA;
                sincos(_CleaveAngleRad, sA, cA);
                float alongCleave = deltaCorr.x * cA + deltaCorr.y * sA;
                float perpCleave  = -deltaCorr.x * sA + deltaCorr.y * cA;

                float slitWidth = max(0.002, _CleaveWidth) * (1.0 + 0.45 * exp(-alongCleave * alongCleave * 4.0));
                half cleaveCore = (half)(exp(-abs(perpCleave) / slitWidth) * exp(-abs(alongCleave) * 1.15));
                half cleaveHalo = (half)(exp(-abs(perpCleave) / (slitWidth * 3.8)) * exp(-abs(alongCleave) * 1.65)) * 0.42h;
                half focusPin   = (half)exp(-dist * 10.5) * 0.72h;
                half cleaveSlit = saturate((cleaveCore + cleaveHalo + focusPin) * _CleaveFlash);

                // High-contrast anime silhouette cut + outer ink framing vignette
                half bwCut = smoothstep(_Threshold - _ContrastSoftness, _Threshold + _ContrastSoftness, mc);
                half vignette = smoothstep(0.42h, 1.18h, (half)dist) * _VignetteStrength;

                half3 impactCol;
                if (_Mode < 0.5h)
                {
                    // Mode 0 (Beat A): Pitch Ink (#07060D) vs Warm Cream-White (#FFF9E8)
                    half maskA = bwCut;
                    maskA = lerp(maskA, 0.0h, saturate(inkEdge * 0.92h));
                    maskA = lerp(maskA, 0.0h, vignette);
                    maskA = saturate(maskA + slBright * 0.90h + slShatter * 0.95h + cleaveSlit - slDark * 0.85h);
                    impactCol = lerp(_BeatADarkColor.rgb, _BeatALightColor.rgb * _OutputGain, maskA);
                }
                else
                {
                    // Mode 1 (Beat B): Deep Crimson-Obsidian (#160308) background + razor-sharp inverted silhouettes & blazing fiery molten gold!
                    // Keep outer speedlines & vignette dark crimson-obsidian so Beat B has massive graphic contrast instead of flooding flat gold!
                    half coreRegion = 1.0h - smoothstep(0.16h, 0.54h, (half)dist);
                    half darkSilhouette = (1.0h - bwCut) * coreRegion * 0.48h;
                    half brightSilhouette = bwCut * 0.95h;
                    half maskB = saturate(brightSilhouette + darkSilhouette + inkEdge * 0.92h);
                    maskB = lerp(maskB, 0.0h, saturate(vignette * 1.15h));
                    maskB = saturate(maskB + slBright * 0.85h + slShatter * 0.95h + cleaveSlit * 1.15h - slDark * 0.90h);

                    // Saturated pre-ACES fiery gold->amber so ACES renders vivid blazing gold instead of desaturated beige!
                    half3 richGold = half3(2.45h, 0.82h, 0.05h) * _OutputGain;
                    half3 hotSlitWhite = half3(3.20h, 2.55h, 1.35h) * _OutputGain;
                    impactCol = lerp(_BeatBDarkColor.rgb, richGold, maskB);
                    impactCol = lerp(impactCol, hotSlitWhite, saturate(cleaveSlit * 0.88h));
                }

                return half4(lerp(sceneSample.rgb, impactCol, saturate(_Intensity)), sceneSample.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
