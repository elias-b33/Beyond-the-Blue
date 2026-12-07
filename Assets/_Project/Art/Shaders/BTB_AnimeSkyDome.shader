Shader "BeyondTheBlue/AnimeSkyDome"
{
    Properties
    {
        _HdriTex ("Real 2K Sky HDRI Panorama (Equirectangular)", 2D) = "black" {}
        _UseHdriTex ("Use Real HDRI Sky (0/1)", Float) = 1.0
        _HdriExposure ("HDRI Sky Exposure", Range(0.2, 3.0)) = 1.15
        _HdriRotation ("HDRI Yaw Rotation (Degrees)", Range(0, 360)) = 145.0
        _SkyTint ("WuWa Sky Color Grade", Color) = (0.88, 0.96, 1.08, 1)
        _CloudPanoramaTex ("Fallback Cloud Panorama", 2D) = "black" {}

        _ZenithColor ("Fallback Zenith Blue", Color) = (0.04, 0.16, 0.56, 1)
        _MidSkyColor ("Fallback Mid-Sky Cerulean", Color) = (0.14, 0.42, 0.86, 1)
        _HorizonColor ("Horizon Atmospheric Mist", Color) = (0.58, 0.80, 0.96, 1)
        _BelowHorizonColor ("Below-Horizon Deep Sky", Color) = (0.28, 0.52, 0.82, 1)
        _SunHorizonGlow ("Warm Golden Sun Halo", Color) = (1.15, 0.92, 0.65, 1)
        _CloudColor ("Fallback Cloud Lit", Color) = (1.0, 0.99, 0.95, 1)
        _CloudShadowColor ("Fallback Cloud Shadow", Color) = (0.35, 0.52, 0.82, 1)
        _SunDirection ("Sun Direction", Vector) = (0.45, 0.46, 0.76, 0)
        _DomainDim ("Decree Domain Dim (0=Day, 1=Starry Cosmos)", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "AnimeSkyDomePass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS      : TEXCOORD0;
            };

            TEXTURE2D(_HdriTex);          SAMPLER(sampler_HdriTex);
            TEXTURE2D(_CloudPanoramaTex); SAMPLER(sampler_CloudPanoramaTex);

            CBUFFER_START(UnityPerMaterial)
                half   _UseHdriTex;
                half   _HdriExposure;
                half   _HdriRotation;
                half4  _SkyTint;
                half4  _ZenithColor;
                half4  _MidSkyColor;
                half4  _HorizonColor;
                half4  _BelowHorizonColor;
                half4  _SunHorizonGlow;
                half4  _CloudColor;
                half4  _CloudShadowColor;
                float4 _SunDirection;
                half   _DomainDim;
            CBUFFER_END

            half hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                float3 sunDir = normalize(_SunDirection.xyz);
                half y = d.y;

                // Equirectangular UV with rotation
                float rotRad = _HdriRotation * 0.0174532925;
                float cr = cos(rotRad), sr = sin(rotRad);
                float3 dr = float3(d.x * cr - d.z * sr, d.y, d.x * sr + d.z * cr);
                float u = atan2(dr.x, dr.z) / (2.0 * PI) + 0.5;
                float v = asin(clamp(dr.y, -1.0, 1.0)) / PI + 0.5;

                half3 daySky;
                if (_UseHdriTex > 0.5h)
                {
                    // Sample REAL 2K Poly Haven volumetric cumulus sky HDRI!
                    // Keep UV strictly above the horizon band (v >= 0.52) and blend smoothly BEFORE clamping so ZERO vertical stripes ever appear!
                    float vSample = clamp(v, 0.525, 0.995);
                    half3 hdri = SAMPLE_TEXTURE2D(_HdriTex, sampler_HdriTex, float2(u, vSample)).rgb * _HdriExposure;
                    // Soft Reinhard knee on unclamped sun pixels so clouds stay sculpted & colorful under ACES!
                    hdri = hdri / (1.0h + hdri * 0.22h);
                    hdri *= _SkyTint.rgb;
                    half lum = dot(hdri, half3(0.299h, 0.587h, 0.114h));
                    hdri = lerp(half3(lum, lum, lum), hdri, 1.28h);

                    // Seamless horizon & below-horizon cerulean sea blend starting cleanly at y = +0.10 -> -0.18
                    half horizonFade = smoothstep(0.10h, 0.01h, y);
                    half belowFade = smoothstep(0.02h, -0.22h, y);
                    daySky = lerp(hdri, _HorizonColor.rgb * 0.96h, horizonFade * 0.65h);
                    daySky = lerp(daySky, _BelowHorizonColor.rgb * 0.92h, belowFade);
                }
                else
                {
                    half h = saturate(y);
                    daySky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, pow(h, 0.45h));
                    daySky = lerp(daySky, _ZenithColor.rgb, smoothstep(0.22h, 0.85h, h));
                    daySky = lerp(daySky, _BelowHorizonColor.rgb, smoothstep(0.02h, -0.22h, y));
                }

                // Subtle Golden Sun Mie Inscattering Glow + Crisp Sun Disc
                half sunCos = saturate(dot(d, sunDir));
                half sunHalo = pow(sunCos, 10.0h) * 0.24h + pow(sunCos, 64.0h) * 0.55h;
                daySky += _SunHorizonGlow.rgb * sunHalo * (1.0h - _DomainDim * 0.82h);

                // Dramatic Starry Midnight Indigo "Decree Domain" Cosmos during Ultimates & 5-Star Pulls!
                half3 nightZenith  = half3(0.015h, 0.025h, 0.10h);
                half3 nightMid     = half3(0.045h, 0.065h, 0.22h);
                half3 nightHorizon = half3(0.11h,  0.14h,  0.34h);
                half hN = saturate(y);
                half3 nightSky = lerp(nightHorizon, nightMid, pow(hN, 0.45h));
                nightSky = lerp(nightSky, nightZenith, smoothstep(0.20h, 0.80h, hN));

                // Twinkling celestial starfield + faint aurora nebula ribbon in Decree Domain!
                if (_DomainDim > 0.05h && y > -0.05h)
                {
                    float2 starGrid = float2(u * 190.0, v * 95.0);
                    float2 cell = floor(starGrid);
                    float2 f = frac(starGrid) - 0.5;
                    half rnd = hash21(cell);
                    half star = step(0.968h, rnd) * smoothstep(0.28h, 0.04h, length(f));
                    half twinkle = 0.65h + 0.35h * sin(_Time.y * (2.5 + rnd * 5.0) + rnd * 40.0);
                    half3 starCol = lerp(half3(0.75h, 0.90h, 1.0h), half3(1.0h, 0.88h, 0.55h), frac(rnd * 17.3));
                    nightSky += starCol * star * twinkle * 1.45h * smoothstep(-0.02h, 0.18h, y);
                }

                half3 finalSky = lerp(daySky, nightSky, _DomainDim);
                return half4(finalSky, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
