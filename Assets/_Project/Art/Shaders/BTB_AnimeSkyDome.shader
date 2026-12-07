Shader "BeyondTheBlue/AnimeSkyDome"
{
    Properties
    {
        _ZenithColor ("Zenith Sky Color", Color) = (0.10, 0.34, 0.78, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.26, 0.62, 0.96, 1)
        _HorizonColor ("Horizon Glow Color", Color) = (0.76, 0.91, 1.0, 1)
        _BelowHorizonColor ("Below Cloud Mist Color", Color) = (0.48, 0.74, 0.96, 1)
        _SunDirection ("Sun Direction", Vector) = (0.35, 0.42, 0.84, 0)
        [HDR] _SunColor ("Sun Core & Halo Color", Color) = (2.2, 1.95, 1.45, 1)
        _CloudColor ("High Cloud Lit Color", Color) = (0.98, 0.99, 1.0, 1)
        _CloudShadowColor ("High Cloud Shadow Color", Color) = (0.54, 0.76, 0.95, 1)
        _DomainDim ("Ultimate Decree Domain Dim (0..1)", Range(0, 1)) = 0
        _DomainZenith ("Domain Midnight Zenith", Color) = (0.04, 0.06, 0.18, 1)
        _DomainHorizon ("Domain Molten Horizon", Color) = (0.28, 0.14, 0.24, 1)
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

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _BelowHorizonColor;
                float4 _SunDirection;
                half4 _SunColor;
                half4 _CloudColor;
                half4 _CloudShadowColor;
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

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                for (int k = 0; k < 4; k++)
                {
                    v += amp * vnoise(p);
                    p = p * 2.06 + float2(11.3, 7.1);
                    amp *= 0.5;
                }
                return v;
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

                // Daylight High-Blue gradient
                half3 daySky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, saturate(pow(max(0.0, y), 0.52)));
                daySky = lerp(daySky, _ZenithColor.rgb, saturate(pow(max(0.0, y), 1.35)));
                daySky = lerp(_BelowHorizonColor.rgb, daySky, smoothstep(-0.14, 0.04, y));

                // Sun disc + warm atmospheric scattering halo
                float3 sunDir = normalize(_SunDirection.xyz);
                float sunDot = saturate(dot(d, sunDir));
                half sunHalo = pow(sunDot, 12.0) * 0.42h + pow(sunDot, 140.0) * 0.95h;
                half sunDisc = smoothstep(0.9965, 0.9985, sunDot);
                daySky += _SunColor.rgb * (sunHalo * 0.55h + sunDisc * 1.1h);

                // Stylized anime high-altitude drifting cumulus bands
                if (y > 0.01)
                {
                    float2 cloudUV = d.xz / (y + 0.24) * 1.15 + float2(_Time.y * 0.012, _Time.y * 0.005);
                    float n = fbm(cloudUV);
                    float nLit = fbm(cloudUV + float2(0.08, 0.06));
                    half cloudMask = smoothstep(0.50, 0.66, n) * smoothstep(0.01, 0.16, y) * smoothstep(0.92, 0.28, y);
                    half celLit = smoothstep(0.46, 0.62, nLit);
                    half3 cCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, celLit);
                    cCol += _SunColor.rgb * pow(sunDot, 6.0) * 0.18h;
                    daySky = lerp(daySky, cCol, cloudMask * 0.85h);
                }

                // Ultimate Decree Domain sky shift (dramatic indigo sky + crisp circular twinkling stars!)
                if (_DomainDim > 0.001h)
                {
                    half3 domSky = lerp(_DomainHorizon.rgb, _DomainZenith.rgb, saturate(pow(max(0.0, y + 0.08), 0.65)));
                    float2 starUV = (d.xz / (abs(y) + 0.35)) * 26.0;
                    float2 starCell = floor(starUV);
                    float2 starLocal = frac(starUV) - 0.5;
                    float starSeed = hash21(starCell);
                    float starDot = smoothstep(0.16, 0.02, length(starLocal)) * step(0.94, starSeed) * smoothstep(0.06, 0.35, y);
                    domSky += half3(1.5h, 1.25h, 0.80h) * starDot;
                    daySky = lerp(daySky, domSky, _DomainDim);
                }

                return half4(daySky, 1.0h);
            }
            ENDHLSL
        }
    }
}
