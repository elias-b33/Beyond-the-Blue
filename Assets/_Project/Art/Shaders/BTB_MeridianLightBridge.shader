Shader "BeyondTheBlue/MeridianLightBridge"
{
    Properties
    {
        [HDR] _CoreColor ("Golden-Champagne Crystalline Core", Color) = (1.55, 1.25, 0.58, 1)
        [HDR] _RimColor ("Luminous Cyan-Gold Edge Filigree", Color) = (0.55, 1.45, 1.85, 1)
        [HDR] _SparkleColor ("Astral Starlight Sparkle", Color) = (1.90, 1.78, 1.32, 1)
        _BaseAlpha ("Crystalline Core Opacity", Range(0.05, 1.0)) = 0.50
        _ScrollSpeed ("Astral Flow Speed", Float) = 0.48
        _PatternScale ("Diamond Filigree Scale", Float) = 2.0
        _FresnelPower ("Fresnel Rim Power", Range(0.8, 6.0)) = 2.5
        _FresnelIntensity ("Fresnel Rim Intensity", Range(0.0, 2.5)) = 1.25
        _PulseSpeed ("Breathing Pulse Speed", Float) = 1.65
        _PulseAmplitude ("Breathing Pulse Strength", Range(0.0, 0.45)) = 0.14
        _BridgeLengthUV ("Bridge Length UV Span", Float) = 8.0
        _EndFade ("Bridge End Soft Fade (UV)", Range(0.05, 2.5)) = 0.72
        _SoftDepth ("Soft Bridgehead Depth Fade (m)", Float) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                half4 _SparkleColor;
                half  _BaseAlpha;
                float _ScrollSpeed;
                float _PatternScale;
                half  _FresnelPower;
                half  _FresnelIntensity;
                float _PulseSpeed;
                half  _PulseAmplitude;
                float _BridgeLengthUV;
                float _EndFade;
                float _SoftDepth;
            CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "MeridianLightBridgeForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BTB_Atmosphere.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 BTB_BridgeHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Returns float3(cellEdgeFacet, minDistToSeed, cellIdHash) for crystalline Voronoi facets + starlight dust
            float3 BTB_BridgeVoronoi(float2 p, float t)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float md1 = 8.0;
                float md2 = 8.0;
                float bestId = 0.0;

                [unroll] for (int j = -1; j <= 1; ++j)
                {
                    [unroll] for (int i = -1; i <= 1; ++i)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 rnd = BTB_BridgeHash22(n + g);
                        float2 o = 0.5 + 0.36 * sin(t + 6.2831 * rnd);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1)
                        {
                            md2 = md1;
                            md1 = d;
                            bestId = rnd.x;
                        }
                        else if (d < md2)
                        {
                            md2 = d;
                        }
                    }
                }

                float d1 = sqrt(md1);
                float edge = sqrt(md2) - d1;
                return float3(edge, d1, bestId);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 N = SafeNormalize(IN.normalWS) * faceSign;
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // SkyBridge_MeridianLight UVs: U in [0..1] across width, V in [0..8] along 25.6m bridge length
                float uCentered = IN.uv.x - 0.5;
                float edgeDist = abs(uCentered) * 2.0; // 0 = center meridian spine, 1 = outer bridge edge
                float vLen = IN.uv.y;
                float t = _Time.y * _ScrollSpeed;

                // Subtle harmonic breathing pulse rippling gently down the hard-light span
                half pulse = 1.0h + (half)sin(_Time.y * _PulseSpeed + vLen * 0.65) * _PulseAmplitude;

                // 1. Translucent Crystalline Voronoi Facets & Refracted Hard-Light Sheen
                float3 crystalCell = BTB_BridgeVoronoi(float2(IN.uv.x * 3.2, vLen * 1.35 - t * 0.35), _Time.y * 0.45);
                half facetLine = (half)smoothstep(0.11, 0.015, crystalCell.x);
                half facetTone = lerp(0.76h, 1.08h, (half)crystalCell.z);

                // 2. Scrolling Procedural Diamond & Astral Lattice Filigree
                float2 diamondUV = float2(uCentered * 2.0 * _PatternScale, (vLen - t * 0.72) * _PatternScale * 0.85);
                float2 dg = abs(frac(diamondUV + 0.5) - 0.5);
                float diamondDist = abs(dg.x + dg.y - 0.5);
                half diamondFiligree = (half)smoothstep(0.062, 0.012, diamondDist);

                // Secondary subtle inner diamond nodes
                float innerDiamondDist = abs(dg.x + dg.y - 0.24);
                half innerDiamond = (half)smoothstep(0.045, 0.010, innerDiamondDist) * 0.55h;

                // Directional guiding chevrons streaming gently down the central meridian spine
                float chevronWave = abs(frac(vLen * 0.75 - t * 0.85 - abs(uCentered) * 1.45) - 0.5);
                half centerCorridor = (half)smoothstep(0.62, 0.14, edgeDist);
                half chevronLine = (half)smoothstep(0.055, 0.012, chevronWave) * centerCorridor;
                half centerSpine = (half)smoothstep(0.065, 0.010, edgeDist) * 0.78h;

                // 3. Twin Luminous Cyan-Gold Edge Filigree Rails + Astral Tick Notches
                half innerRail = (half)smoothstep(0.075, 0.014, abs(edgeDist - 0.82));
                half outerRail = (half)smoothstep(0.085, 0.016, abs(edgeDist - 0.95));
                float railTick = abs(frac(vLen * 2.0 - t * 0.40) - 0.5);
                half railNotches = (half)smoothstep(0.08, 0.015, railTick) * (half)smoothstep(0.72, 0.92, edgeDist);
                half edgeFiligree = saturate(innerRail * 0.85h + outerRail * 1.15h + railNotches * 0.65h);

                // 4. Dual-Layer Voronoi Sparkling Starlight Dust Drifting Along Bridge Length
                float3 starA = BTB_BridgeVoronoi(float2(IN.uv.x * 5.2, vLen * 2.1 - t * 0.62), _Time.y * 0.85);
                float3 starB = BTB_BridgeVoronoi(float2(IN.uv.x * 9.5 + 1.7, vLen * 3.8 - t * 1.05), _Time.y * 1.25);
                half twinkleA = 0.45h + 0.55h * (half)sin(_Time.y * 3.8 + starA.z * 28.0);
                half twinkleB = 0.40h + 0.60h * (half)sin(_Time.y * 5.2 + starB.z * 37.0 + 1.3);
                half dustA = (half)smoothstep(0.14, 0.025, starA.y) * step(0.42h, (half)starA.z) * twinkleA;
                half dustB = (half)smoothstep(0.12, 0.020, starB.y) * step(0.55h, (half)starB.z) * twinkleB;
                half starlightDust = saturate(dustA * 0.95h + dustB * 0.85h);

                // 5. Crisp Grazing Fresnel Rim & Flowing Energy Wave
                half fresnel = pow(1.0h - saturate(dot(N, V)), _FresnelPower);
                half energyRipple = 0.88h + 0.12h * (half)sin(vLen * 3.14159 - t * 3.2);

                // Combine Golden-Champagne Crystalline Core + Luminous Cyan-Gold Edge Filigree + Starlight Sparkles
                half3 crystalBody = _CoreColor.rgb * facetTone * energyRipple;
                // Subtle cyan crystal refraction sheen across facets & grazing angles
                half rimMix = saturate(edgeFiligree * 0.72h + fresnel * 0.68h + facetLine * 0.25h);
                half3 col = lerp(crystalBody, _RimColor.rgb, rimMix * 0.68h);

                // Add radiant filigree line work (gold-white diamond lattice + cyan-gold edge trim)
                half latticeMask = saturate(diamondFiligree * 0.85h + innerDiamond * 0.55h + chevronLine * 0.72h + centerSpine * 0.65h);
                half3 filigreeGold = lerp(_CoreColor.rgb * 1.25h, _SparkleColor.rgb, 0.42h);
                col += filigreeGold * latticeMask * 0.58h;
                col += _RimColor.rgb * (edgeFiligree * 0.72h + fresnel * _FresnelIntensity * 0.65h);
                col += _SparkleColor.rgb * (starlightDust * 1.15h + facetLine * 0.24h);

                col *= pulse;

                // Slight astral luminescence boost during Decree Domain nocturnal sky
                half dim = saturate((half)_BTB_DomainDim);
                col = lerp(col, col * half3(0.92h, 1.04h, 1.18h), dim * 0.55h);

                // Atmospheric harmony with High-Blue Citadel sky
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.34h, 0.24h, dim);

                // 6. Soft End Fade Into Marble Bridgeheads + Side Feather + Guarded Scene-Depth Contact Softening
                half endFade = (half)(smoothstep(0.0, _EndFade, vLen)
                                    * smoothstep(0.0, _EndFade, max(0.001, _BridgeLengthUV) - vLen));
                half sideFeather = (half)smoothstep(1.06, 0.96, edgeDist);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    bool hasValidDepth = rawDepth > 0.0001;
                #else
                    bool hasValidDepth = rawDepth < 0.9999;
                #endif
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                half depthFade = hasValidDepth
                    ? saturate((half)((sceneEyeDepth - IN.eyeDepth) / max(0.08, _SoftDepth)))
                    : 1.0h;
                // Keep shallow surface glow visible while feathering hard stone intersections
                depthFade = lerp(0.35h, 1.0h, smoothstep(0.0h, 0.75h, depthFade));

                // Translucent crystalline center -> crisp bright filigree rails & Fresnel rim
                half centerGlass = _BaseAlpha * lerp(0.74h, 1.02h, (half)smoothstep(0.15, 0.85, edgeDist));
                half structuralAlpha = saturate(centerGlass
                    + latticeMask * 0.30h
                    + edgeFiligree * 0.42h
                    + fresnel * 0.36h
                    + starlightDust * 0.32h);

                half alpha = saturate(structuralAlpha * endFade * sideFeather * depthFade);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
