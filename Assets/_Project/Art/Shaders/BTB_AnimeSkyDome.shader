Shader "BeyondTheBlue/AnimeSkyDome"
{
    Properties
    {
        _HdriTex ("Real 2K Sky HDRI Panorama (Equirectangular)", 2D) = "black" {}
        _UseHdriTex ("Use Real HDRI Sky (0/1)", Float) = 1.0
        _HdriExposure ("HDRI Sky Exposure", Range(0.2, 3.0)) = 1.15
        _HdriRotation ("HDRI Yaw Rotation (Degrees)", Range(0, 360)) = 145.0
        _SkyTint ("WuWa Sky Color Grade", Color) = (0.88, 0.96, 1.08, 1)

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

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS      : TEXCOORD0;
            };

            TEXTURE2D(_HdriTex); SAMPLER(sampler_HdriTex);
            float _BTB_DomainDim;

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

            float2 BTB_SkyHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            half BTB_SkyHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return (half)frac(p.x * p.y);
            }

            // Equal-area octahedral projection of upper hemisphere (ZERO zenith pinching or pole stretching!)
            float2 BTB_OctUpperHemi(float3 n)
            {
                float denom = max(0.0001, abs(n.x) + abs(n.y) + abs(n.z));
                float2 oct = n.xz / denom;
                if (n.y < 0.0)
                {
                    float2 signXZ = float2(n.x >= 0.0 ? 1.0 : -1.0, n.z >= 0.0 ? 1.0 : -1.0);
                    oct = (1.0 - abs(oct.yx)) * signXZ;
                }
                return oct;
            }

            // Isotropic star layer with jittered cell positions (zero grid lines, zero zenith pinching!)
            half3 BTB_StarLayer(float2 octUV, float gridScale, half threshold, half brightness)
            {
                float2 st = octUV * gridScale;
                float2 cell = floor(st);
                float2 f = frac(st);
                half rnd = BTB_SkyHash21(cell);
                if (rnd < threshold) return half3(0.0h, 0.0h, 0.0h);

                float2 jitter = 0.22 + 0.56 * BTB_SkyHash22(cell + float2(11.7, 23.4));
                float dist = length(f - jitter);
                half core = (half)smoothstep(0.24, 0.02, dist);
                half twinkle = 0.62h + 0.38h * (half)sin(_Time.y * (2.2 + (float)rnd * 4.8) + (float)rnd * 52.0);
                half3 starCol = lerp(half3(0.72h, 0.88h, 1.00h), half3(1.00h, 0.88h, 0.58h), frac(rnd * 19.7h));
                return starCol * (core * twinkle * brightness);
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
                float3 sunDir = SafeNormalize(_SunDirection.xyz + float3(0.0, 0.0001, 0.0));
                half y = (half)d.y;
                half dim = max(_DomainDim, saturate((half)_BTB_DomainDim));

                // Equirectangular UV with yaw rotation
                float rotRad = (float)_HdriRotation * 0.0174532925;
                float cr = cos(rotRad), sr = sin(rotRad);
                float3 dr = float3(d.x * cr - d.z * sr, d.y, d.x * sr + d.z * cr);
                float u = atan2(dr.x, dr.z) / (2.0 * PI) + 0.5;
                float v = asin(clamp(dr.y, -1.0, 1.0)) / PI + 0.5;

                // Luminous Linear-space Shinkai cerulean horizon mist -> rich azure-cobalt cloud-sea nadir gradient
                // Matches Sky_HighBlue_IBL.png and BTB_Atmosphere.hlsl seamlessly (ZERO white lower-hemisphere wash!)
                half sunAzimuth = pow(saturate((half)dot(SafeNormalize(float3(d.x, 0.0, d.z)), SafeNormalize(float3(sunDir.x, 0.0, sunDir.z)))), 3.0h);
                half3 horizonMistCol = lerp(half3(0.20h, 0.48h, 0.88h), half3(0.42h, 0.64h, 0.92h), sunAzimuth * 0.45h);
                half3 midLowerAzure  = lerp(half3(0.10h, 0.29h, 0.68h), _BelowHorizonColor.rgb * 0.68h, 0.32h);
                half3 nadirCobalt    = half3(0.038h, 0.115h, 0.340h);
                half nadirT = smoothstep(0.02h, -0.58h, y);
                half3 lowerHemiCol = lerp(horizonMistCol, midLowerAzure, smoothstep(0.0h, 0.42h, nadirT));
                lowerHemiCol = lerp(lowerHemiCol, nadirCobalt, smoothstep(0.35h, 1.0h, nadirT));

                half3 daySky;
                if (_UseHdriTex > 0.5h)
                {
                    // Sample 2K Anime Sky Panorama cleanly above horizon (clamped v >= 0.495 prevents lower white wash bleed!)
                    float vUpper = clamp(v, 0.495, 0.996);
                    half3 hdri = SAMPLE_TEXTURE2D(_HdriTex, sampler_HdriTex, float2(u, vUpper)).rgb * _HdriExposure;
                    hdri *= _SkyTint.rgb;
                    hdri = pow(max(hdri, half3(0.001h, 0.001h, 0.001h)), 1.08h);
                    half lum = dot(hdri, half3(0.299h, 0.587h, 0.114h));
                    hdri = lerp(half3(lum, lum, lum), hdri, 1.20h);

                    // Seamlessly transition across horizon into luminous horizon-mist -> azure-cobalt cloud-sea nadir!
                    half lowerReplace = smoothstep(0.035h, -0.095h, y);
                    daySky = lerp(hdri, lowerHemiCol, lowerReplace);
                }
                else
                {
                    half h = saturate(y);
                    daySky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, pow(h, 0.45h));
                    daySky = lerp(daySky, _ZenithColor.rgb, smoothstep(0.22h, 0.85h, h));
                    daySky = lerp(daySky, lowerHemiCol, smoothstep(0.03h, -0.10h, y));
                }

                // Crisp warm sun core + tight corona + luminous golden Mie aureole!
                half sunCos = saturate((half)dot(d, sunDir));
                half mieAureole = pow(sunCos, 8.0h) * 0.20h + pow(sunCos, 42.0h) * 0.44h;
                half sunCorona  = pow(sunCos, 280.0h) * 0.95h;
                half sunCore    = smoothstep(0.9985h, 0.9995h, sunCos) * 2.40h;
                half aboveHorizonSun = smoothstep(-0.06h, 0.04h, y);
                half3 sunContribution = _SunHorizonGlow.rgb * mieAureole
                                      + half3(1.00h, 0.93h, 0.78h) * (sunCorona + sunCore) * aboveHorizonSun;
                daySky += sunContribution * (1.0h - dim * 0.88h);

                // Dramatic Starry Midnight Indigo "Decree Domain" Cosmos during Ultimates & 5-Star Pulls
                half3 nightZenith  = half3(0.008h, 0.016h, 0.065h);
                half3 nightMid     = half3(0.018h, 0.038h, 0.125h);
                half3 nightHorizon = half3(0.025h, 0.056h, 0.155h);
                half3 nightNadir   = half3(0.008h, 0.018h, 0.058h);
                half hN = saturate(y);
                half3 nightSky = lerp(nightHorizon, nightMid, pow(hN, 0.48h));
                nightSky = lerp(nightSky, nightZenith, smoothstep(0.22h, 0.82h, hN));
                nightSky = lerp(nightSky, nightNadir, smoothstep(0.02h, -0.35h, y));

                // Zero-pinching isotropic octahedral twinkling starfield + faint celestial aurora ribbon!
                if (dim > 0.02h && y > -0.05h)
                {
                    float2 octUV = BTB_OctUpperHemi(d);
                    half horizonStarFade = smoothstep(-0.02h, 0.16h, y);
                    half3 stars = BTB_StarLayer(octUV, 88.0,  0.962h, 1.55h)
                                + BTB_StarLayer(octUV + float2(0.37, 0.61), 172.0, 0.955h, 0.92h);
                    // Faint dreamy celestial aurora ribbon across upper dome
                    half auroraWave = (half)sin(octUV.x * 7.5 + sin(octUV.y * 5.0 + _Time.y * 0.25) * 1.4);
                    half auroraBand = smoothstep(0.55h, 0.98h, auroraWave * 0.5h + 0.5h) * smoothstep(0.12h, 0.55h, y) * smoothstep(0.92h, 0.45h, y);
                    half3 auroraCol = half3(0.08h, 0.24h, 0.52h) * auroraBand * 0.28h;
                    nightSky += (stars + auroraCol) * horizonStarFade;
                }

                half3 finalSky = lerp(daySky, nightSky, dim);
                return half4(finalSky, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
