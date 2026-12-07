Shader "BeyondTheBlue/StylizedWaterfall"
{
    Properties
    {
        _FlowMap ("Cloud/Foam Noise Map", 2D) = "gray" {}
        _DeepWaterColor ("Deep Azure Cascade", Color) = (0.14, 0.56, 0.88, 1)
        _MidWaterColor ("Luminous Turquoise Water", Color) = (0.34, 0.82, 0.96, 1)
        [HDR] _FoamColor ("Sunlit Cel Foam Crest", Color) = (1.15, 1.18, 1.22, 1)
        _FlowSpeed ("Cascade Fall Speed", Float) = 1.45
        _SoftDepth ("Bottom Mist Soft Depth (m)", Float) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-40"
        }

        Pass
        {
            Name "StylizedWaterfall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_FlowMap); SAMPLER(sampler_FlowMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _FlowMap_ST;
                half4  _DeepWaterColor;
                half4  _MidWaterColor;
                half4  _FoamColor;
                float  _FlowSpeed;
                float  _SoftDepth;
            CBUFFER_END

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
            };

            float BTB_WFHash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float BTB_WFValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = BTB_WFHash(i);
                float b = BTB_WFHash(i + float2(1.0, 0.0));
                float c = BTB_WFHash(i + float2(0.0, 1.0));
                float d = BTB_WFHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                // Displace along object-space normal so rotated waterfalls (-42°/+128°) billow perpendicular to the sheet!
                float3 posOS = IN.positionOS.xyz;
                float3 nrmOS = SafeNormalize(IN.normalOS);
                float billow = sin(_Time.y * 3.5 - IN.uv.y * 8.0 + IN.uv.x * 3.2) * 0.045 * (1.0 - IN.uv.y);
                posOS += nrmOS * billow;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(nrmOS);
                OUT.uv = IN.uv;
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 geoN = SafeNormalize(IN.normalWS) * faceSign;
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float t = _Time.y * _FlowSpeed;

                // Silky vertical multi-frequency anime water streaks (high-U, stretched-V — zero polka-dots!)
                float warpX = (BTB_WFValueNoise(float2(IN.uv.x * 4.5, IN.uv.y * 1.6 + t * 0.65)) - 0.5) * 0.14;
                float uWarped = IN.uv.x + warpX;

                // 3 scrolling vertical silky ribbon frequencies
                float sCoarse = BTB_WFValueNoise(float2(uWarped * 6.5,  IN.uv.y * 1.15 + t * 0.92));
                float sMid    = BTB_WFValueNoise(float2(uWarped * 14.5 + 3.7, IN.uv.y * 1.85 + t * 1.48));
                float sFine   = BTB_WFValueNoise(float2(uWarped * 28.0 - 1.9, IN.uv.y * 2.60 + t * 2.15));

                // Stretched _FlowMap modulation preserves material texture character without dot-tiling
                float2 flowUV = float2(uWarped * 3.2, IN.uv.y * 0.72 + t * 0.75);
                half flowTex = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, flowUV).r;

                half streak = saturate((half)(sCoarse * 0.42 + sMid * 0.34 + sFine * 0.14) + flowTex * 0.18h);
                half fineRibbons = smoothstep(0.54h, 0.84h, (half)(sMid * 0.58 + sFine * 0.42));

                // Side edge foam + top spillway crest + bottom cloud-plunge frothy mist!
                half sideEdge = 1.0h - smoothstep(0.05h, 0.24h, min(IN.uv.x, 1.0h - IN.uv.x));
                half topLip   = smoothstep(0.84h, 0.98h, IN.uv.y);
                half botMist  = 1.0h - smoothstep(0.02h, 0.34h, IN.uv.y);

                // Silky anime cel water bands + frothy crest foam
                half midBand  = smoothstep(0.32h, 0.52h, streak);
                half foamMask = saturate(smoothstep(0.66h, 0.80h, streak + sideEdge * 0.34h + topLip * 0.46h + botMist * 0.42h)
                                         + fineRibbons * 0.38h);

                // Perturb normal along horizontal ribbon slope for directional sunlight & sparkling glints
                float3 upRef = abs(geoN.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                half3 tangentRight = normalize(cross(upRef, geoN));
                float slopeU = (sMid - 0.5) * 0.42 + (sFine - 0.5) * 0.24;
                half3 N = normalize(geoN + tangentRight * (half)slopeU);

                // Scene lighting via GetMainLight + SampleSH + _BTB_DomainDim!
                Light mainLight = GetMainLight();
                half3 L = SafeNormalize(mainLight.direction);
                half dim = saturate((half)_BTB_DomainDim);
                half ndotl = saturate(dot(N, L) * 0.55h + 0.45h);
                half3 shAmbient = SampleSH(N) * 0.40h;
                half3 waterLighting = lerp(shAmbient + half3(0.18h, 0.28h, 0.44h), mainLight.color * 0.92h + shAmbient * 0.65h, smoothstep(0.15h, 0.78h, ndotl));
                waterLighting = lerp(waterLighting, waterLighting * half3(0.24h, 0.32h, 0.58h) + half3(0.025h, 0.070h, 0.165h), dim);

                half3 baseWater = lerp(_DeepWaterColor.rgb, _MidWaterColor.rgb, midBand) * waterLighting;
                half3 foamLit   = _FoamColor.rgb * lerp(half3(0.26h, 0.36h, 0.60h), mainLight.color * 0.88h + shAmbient * 0.55h, 1.0h - dim * 0.72h);
                half3 col = lerp(baseWater, foamLit, foamMask);

                // Fresnel sky reflection (5-arg Forward+ IBL!)
                half3 R = reflect(-V, N);
                half3 envRefl = GlossyEnvironmentReflection(R, IN.positionWS, 0.12h, 1.0h, screenUV);
                envRefl = min(envRefl, half3(2.4h, 2.4h, 2.6h));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 3.2h);
                col = lerp(col, envRefl * lerp(half3(0.95h, 1.00h, 1.05h), half3(0.32h, 0.45h, 0.82h), dim), fresnel * 0.48h * (1.0h - foamMask * 0.65h));

                // Animated sparkling sun glints cascading down silky ribbons!
                half3 H = SafeNormalize(L + V);
                half glintSpec = pow(saturate(dot(N, H)), 72.0h) * (0.45h + 1.35h * fineRibbons);
                half sparkleDot = smoothstep(0.76h, 0.94h, (half)sFine) * smoothstep(0.55h, 0.88h, (half)sMid) * (0.5h + 0.5h * ndotl);
                col += mainLight.color * (glintSpec * 0.85h + sparkleDot * 0.95h) * (1.0h - dim * 0.80h);

                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.65h, 0.55h, _BTB_DomainDim);

                // Guarded soft-depth fade (open sky far-plane never clips cascade; stone plunge kisses softly!)
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    bool hasValidDepth = rawDepth > 0.0001;
                #else
                    bool hasValidDepth = rawDepth < 0.9999;
                #endif
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                half softDepth = hasValidDepth ? saturate((half)((sceneEyeDepth - IN.eyeDepth) / max(0.25, _SoftDepth))) : 1.0h;

                half bottomFade = smoothstep(0.0h, 0.18h, IN.uv.y);
                half sideAlpha  = smoothstep(0.0h, 0.09h, min(IN.uv.x, 1.0h - IN.uv.x));
                half alpha = saturate((0.72h + foamMask * 0.28h) * bottomFade * sideAlpha * smoothstep(0.0h, 0.45h, softDepth));

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
