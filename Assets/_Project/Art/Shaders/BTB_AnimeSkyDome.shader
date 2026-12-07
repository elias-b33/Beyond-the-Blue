Shader "BeyondTheBlue/AnimeSkyDome"
{
    Properties
    {
        _ZenithColor ("Zenith Deep Cobalt", Color) = (0.07, 0.30, 0.78, 1)
        _MidSkyColor ("Mid Cerulean Sky", Color) = (0.22, 0.58, 0.96, 1)
        _HorizonColor ("Luminous Horizon Cyan", Color) = (0.72, 0.92, 1.00, 1)
        _SunHorizonGlow ("Azimuthal Sun Horizon Cream", Color) = (1.00, 0.94, 0.80, 1)
        _BelowHorizonColor ("Below Cloud Mist Color", Color) = (0.52, 0.78, 0.98, 1)
        _SunDirection ("Sun Direction (Fallback)", Vector) = (0.35, 0.42, 0.84, 0)
        [HDR] _SunColor ("Sun Core & Halo Color", Color) = (2.6, 2.25, 1.65, 1)
        _CloudPanoramaTex ("Painterly Cirrus & Horizon Cloud Map", 2D) = "black" {}
        _CloudColor ("High Cloud Lit Cream", Color) = (1.00, 0.99, 0.97, 1)
        _CloudShadowColor ("High Cloud Periwinkle Shadow", Color) = (0.50, 0.72, 0.95, 1)
        _CloudDriftSpeed ("High Cloud Drift Speed", Float) = 0.004
        _DomainDim ("Ultimate Decree Domain Dim (0..1)", Range(0, 1)) = 0
        _DomainZenith ("Domain Midnight Zenith", Color) = (0.03, 0.05, 0.16, 1)
        _DomainHorizon ("Domain Molten Violet Horizon", Color) = (0.28, 0.14, 0.28, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CloudPanoramaTex); SAMPLER(sampler_CloudPanoramaTex);

            float _BTB_DomainDim;

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _SunHorizonGlow;
                half4 _BelowHorizonColor;
                float4 _SunDirection;
                half4 _SunColor;
                float4 _CloudPanoramaTex_ST;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                float _CloudDriftSpeed;
                half _DomainDim;
                half4 _DomainZenith;
                half4 _DomainHorizon;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float y = d.y;

                // Automatically track directional sun light when present!
                float3 mainSun = _MainLightPosition.xyz;
                float3 sunDir = dot(mainSun, mainSun) > 0.01 ? normalize(mainSun) : normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(d, sunDir));
                float sunAzimuth = saturate(dot(normalize(float3(d.x, 0.0, d.z) + 1e-5), normalize(float3(sunDir.x, 0.0, sunDir.z) + 1e-5)));

                // Makoto Shinkai / Relink vertical + azimuthal Mie scattering gradient
                half3 horizonMix = lerp(_HorizonColor.rgb, _SunHorizonGlow.rgb, pow(sunAzimuth, 2.2) * 0.72h);
                half3 daySky = lerp(horizonMix, _MidSkyColor.rgb, saturate(pow(max(0.0, y), 0.44)));
                daySky = lerp(daySky, _ZenithColor.rgb, saturate(pow(max(0.0, y), 1.25)));
                // Subtle warm Mie inscattering bloom wrapping around sun hemisphere
                daySky += _SunHorizonGlow.rgb * pow(sunDot, 5.0) * 0.24h * smoothstep(-0.1, 0.45, y);
                daySky = lerp(_BelowHorizonColor.rgb, daySky, smoothstep(-0.14, 0.04, y));

                // Crisp stylized sun disc + radiant multi-band halo
                half sunHalo = pow(sunDot, 16.0) * 0.36h + pow(sunDot, 160.0) * 1.15h;
                half sunDisc = smoothstep(0.9968, 0.9988, sunDot);
                daySky += _SunColor.rgb * (sunHalo * 0.48h + sunDisc * 1.35h);

                // Authored 2K Painterly Panorama Cirrus + Distant Horizon Cumulus Belt
                if (y > -0.02)
                {
                    float u = frac(atan2(d.x, d.z) / TWO_PI + 0.5 + _Time.y * _CloudDriftSpeed);
                    // Map elevation y in [-0.02 .. 0.85] smoothly to panorama V [0..1]
                    float v = saturate((y + 0.02) / 0.86);
                    half4 cloudSample = SAMPLE_TEXTURE2D(_CloudPanoramaTex, sampler_CloudPanoramaTex, float2(u, v));
                    // R = cloud alpha/density, G = painted sunlit crest shading, B = wispy cirrus highlights
                    half density = cloudSample.r * smoothstep(-0.02, 0.05, y) * smoothstep(0.88, 0.55, y);
                    half celShade = smoothstep(0.28h, 0.68h, cloudSample.g);
                    half3 cCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, celShade);
                    // Sunlit golden silver-lining along clouds near the sun!
                    half silverLine = pow(sunDot, 6.0) * (0.35h + 0.65h * (1.0h - density)) + cloudSample.b * 0.22h;
                    cCol += _SunColor.rgb * silverLine * 0.32h;
                    daySky = lerp(daySky, cCol, saturate(density * 0.92h));
                }

                // Ultimate Decree Domain sky shift (dramatic indigo cosmos + crisp multi-tier twinkling stars!)
                half dim = max(_DomainDim, _BTB_DomainDim);
                if (dim > 0.001h)
                {
                    half3 domSky = lerp(_DomainHorizon.rgb, _DomainZenith.rgb, saturate(pow(max(0.0, y + 0.08), 0.62)));
                    // Subtle golden-magenta celestial rift band across zenith
                    float rift = exp(-abs(d.x * 0.55 - d.y * 0.8 + 0.18) * 6.5);
                    domSky += half3(0.22h, 0.16h, 0.36h) * rift * smoothstep(0.0, 0.35, y);

                    // Crisp two-layer starfield
                    float2 starUV1 = (d.xz / (abs(y) + 0.38)) * 28.0;
                    float2 cell1 = floor(starUV1);
                    float2 loc1 = frac(starUV1) - 0.5;
                    float seed1 = hash21(cell1);
                    half twinkle = 0.72h + 0.28h * sin(_Time.y * 3.0 + seed1 * 40.0);
                    float star1 = smoothstep(0.14, 0.015, length(loc1)) * step(0.935, seed1) * smoothstep(0.04, 0.32, y);

                    float2 starUV2 = (d.xz / (abs(y) + 0.28)) * 52.0 + float2(17.3, 9.1);
                    float2 cell2 = floor(starUV2);
                    float2 loc2 = frac(starUV2) - 0.5;
                    float seed2 = hash21(cell2);
                    float star2 = smoothstep(0.11, 0.02, length(loc2)) * step(0.955, seed2) * smoothstep(0.02, 0.24, y);

                    domSky += half3(1.65h, 1.38h, 0.85h) * star1 * twinkle;
                    domSky += half3(0.85h, 1.25h, 1.80h) * star2;
                    daySky = lerp(daySky, domSky, dim);
                }

                return half4(daySky, 1.0h);
            }
            ENDHLSL
        }
    }
}
