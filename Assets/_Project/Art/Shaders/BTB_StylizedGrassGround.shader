Shader "BeyondTheBlue/StylizedGrassGround"
{
    Properties
    {
        _BaseMap ("Optional Meadow Detail Map", 2D) = "white" {}
        _BumpMap ("Optional Ground Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 1.5)) = 0.28

        _SunlitColor ("Sunlit Golden-Chartreuse Grass", Color) = (0.68, 0.89, 0.56, 1)
        _EmeraldColor ("Lush Spring Emerald Grass", Color) = (0.44, 0.76, 0.55, 1)
        _GrassShadowColor ("Cool Cerulean-Teal Anime Shadow", Color) = (0.35, 0.58, 0.70, 1)

        _PetalColor ("Scattered Sakura Petal Color", Color) = (1.00, 0.74, 0.86, 1)
        _PetalDensity ("Sakura Petal Scatter Density", Range(0, 1)) = 0.48

        _WindSpeed ("Wind Wave Speed", Float) = 1.25
        _WindWaveScale ("Macro Wind-Wave Scale", Float) = 0.14
        _WindSheenStrength ("Animated Wind Sheen", Range(0, 1)) = 0.34
        _BladeDetailScale ("Painterly Blade & Clover Scale", Float) = 3.2
        _RimStrength ("Sunlit Velvet Grazing Rim", Range(0, 1)) = 0.34
        _AerialStrength ("Aerial Perspective Strength", Range(0, 1.5)) = 0.58
        _HeightFogStrength ("Cloud-Sea Mist Strength", Range(0, 1.5)) = 0.48
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half   _BumpScale;
                half4  _SunlitColor;
                half4  _EmeraldColor;
                half4  _GrassShadowColor;
                half4  _PetalColor;
                half   _PetalDensity;
                float  _WindSpeed;
                float  _WindWaveScale;
                half   _WindSheenStrength;
                float  _BladeDetailScale;
                half   _RimStrength;
                half   _AerialStrength;
                half   _HeightFogStrength;
            CBUFFER_END

            float BTB_GrassHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 BTB_GrassHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float BTB_GrassValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = BTB_GrassHash21(i);
                float b = BTB_GrassHash21(i + float2(1.0, 0.0));
                float c = BTB_GrassHash21(i + float2(0.0, 1.0));
                float d = BTB_GrassHash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Smooth 3-octave world-space FBM with rotated octaves (zero grid alignment!)
            float BTB_GrassFBM(float2 p)
            {
                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                float v = 0.0;
                float a = 0.54;
                v += a * BTB_GrassValueNoise(p);
                p = mul(rot, p * 2.04 + float2(11.3, 5.7)); a *= 0.52;
                v += a * BTB_GrassValueNoise(p);
                p = mul(rot, p * 2.08 + float2(3.9, 17.1)); a *= 0.50;
                v += a * BTB_GrassValueNoise(p);
                return saturate(v);
            }

            // Delicate elliptical scattered sakura petals resting on grass
            half BTB_SakuraPetalLayer(float2 xz, float scale, float densityThreshold)
            {
                float2 g = xz * scale;
                float2 cell = floor(g);
                float2 f = frac(g);
                float2 rnd = BTB_GrassHash22(cell);
                float presence = BTB_GrassHash21(cell + float2(29.1, 17.4));
                if (presence < densityThreshold) return 0.0h;

                // Random petal center & rotation inside cell
                float2 center = 0.22 + 0.56 * rnd;
                float2 d = f - center;
                float ang = rnd.x * 6.2831;
                float ca = cos(ang), sa = sin(ang);
                float2 rd = float2(d.x * ca - d.y * sa, d.x * sa + d.y * ca);
                // Delicate elongated sakura petal ellipse
                float ellipseDist = length(rd * float2(1.0, 1.95));
                float size = lerp(0.085, 0.145, rnd.y);
                return (half)smoothstep(size, size * 0.42, ellipseDist);
            }
        ENDHLSL

        Pass
        {
            Name "StylizedGrassGroundForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                OUT.tangentWS = float4(nrm.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 geoN = SafeNormalize(IN.normalWS);
                half3 T = SafeNormalize(IN.tangentWS.xyz);
                half3 B = cross(geoN, T) * IN.tangentWS.w;
                half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                half3 N = SafeNormalize(T * tN.x + B * tN.y + geoN * tN.z);

                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float2 xz = IN.positionWS.xz;

                // 1. Sweeping 3-octave macro painterly meadow patches (lush spring emerald <-> sunlit golden-chartreuse)
                float macroFbm = BTB_GrassFBM(xz * _WindWaveScale);
                float broadBand = smoothstep(0.24, 0.78, macroFbm);
                half3 grassAlbedo = lerp(_EmeraldColor.rgb, _SunlitColor.rgb, (half)broadBand);

                // Optional subtle texture tint modulation (white by default -> 1.0)
                half3 texDetail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                grassAlbedo *= lerp(half3(1.0h, 1.0h, 1.0h), texDetail, 0.35h);

                // 2. High-frequency painterly blade strokes & clover texture variation
                float2 bladeCoord = mul(float2x2(0.88, -0.47, 0.47, 0.88), xz * _BladeDetailScale);
                float bladeStroke = BTB_GrassValueNoise(bladeCoord * float2(1.0, 3.6));
                float cloverPatch = BTB_GrassValueNoise(xz * (_BladeDetailScale * 0.65) + float2(7.1, 13.4));
                half microLift = lerp(0.86h, 1.13h, (half)(bladeStroke * 0.65 + cloverPatch * 0.35));
                grassAlbedo *= microLift;

                // 3. Subtle animated sweeping wind-sheen wave drifting across the garden lawn!
                float windPhase = dot(xz, float2(0.42, 0.28)) - _Time.y * _WindSpeed + macroFbm * 3.6;
                half windWave = (half)(sin(windPhase) * 0.5 + 0.5);
                half windCrest = smoothstep(0.45h, 0.94h, windWave) * _WindSheenStrength;
                half3 sunlitTipCol = _SunlitColor.rgb * half3(1.16h, 1.12h, 0.88h);
                grassAlbedo = lerp(grassAlbedo, sunlitTipCol, windCrest * 0.58h);

                // 4. Visible painterly pink sakura petals resting in natural drifts on the grass
                float driftCluster = smoothstep(0.28, 0.74, BTB_GrassFBM(xz * 0.22 + float2(19.4, 8.2)));
                float effDensity = saturate(_PetalDensity * (0.55 + 0.90 * driftCluster));
                float thresh1 = lerp(0.995, 0.62, effDensity);
                float thresh2 = lerp(0.995, 0.70, effDensity);
                half petal1 = BTB_SakuraPetalLayer(xz + float2(0.17, 0.43), 1.15, thresh1);
                half petal2 = BTB_SakuraPetalLayer(xz + float2(5.31, 2.89), 1.95, thresh2);
                half petalMask = saturate(max(petal1, petal2 * 0.88h));
                half3 petalTint = lerp(_PetalColor.rgb, half3(1.00h, 0.92h, 0.96h), petal2 * 0.45h);
                half3 albedo = lerp(grassAlbedo, petalTint, petalMask * 0.92h);

                // 5. Separated Direct / Indirect URP SSAO
                AmbientOcclusionFactor aoFactor;
                aoFactor.indirectAmbientOcclusion = 1.0h;
                aoFactor.directAmbientOcclusion = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                #endif
                half indirectAO = aoFactor.indirectAmbientOcclusion;
                half directAO   = lerp(0.84h, 1.0h, aoFactor.directAmbientOcclusion);

                // 6. Per-pixel 4-cascade shadow receiving + rich 2.3x WuWa/Honkai cerulean-teal meadow shadows!
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half3 L = normalize(mainLight.direction);
                half ndotl = dot(N, L);
                half diffBand = lerp(smoothstep(-0.10h, 0.44h, ndotl), saturate(ndotl), 0.30h);
                half shadowAtten = mainLight.shadowAttenuation;
                half litTerm = diffBand * shadowAtten;

                half dim = saturate((half)_BTB_DomainDim);
                half3 shadowCol = lerp(_GrassShadowColor.rgb, _GrassShadowColor.rgb * 0.38h, dim);
                half3 ambientSH = SampleSH(N) * 0.18h * indirectAO;
                half3 litCol = mainLight.color * 0.94h * directAO + ambientSH * 0.62h;
                half3 unlitCol = shadowCol * lerp(0.60h, 0.82h, indirectAO) + ambientSH * 0.38h;
                half3 col = albedo * lerp(unlitCol, litCol, litTerm);

                // Gentle sunlit velvet grazing rim (gives lush anime grass that soft sunlit sheen!)
                half velvetRim = pow(1.0h - saturate(dot(N, V)), 2.8h) * saturate(ndotl * 0.5h + 0.5h) * lerp(0.28h, 1.0h, shadowAtten);
                half3 rimTint = lerp(_SunlitColor.rgb * 1.15h, _PetalColor.rgb, petalMask * 0.65h);
                col += mainLight.color * rimTint * (velvetRim * _RimStrength * (0.45h + 0.55h * windCrest)) * directAO;

                // Forward+ & Classic Forward Additional Cel Lights
                col += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, albedo, 0.14h) * directAO;

                // Atmospheric Aerial Perspective & Floating-Island Chasm Mist
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, _AerialStrength, _HeightFogStrength, _BTB_DomainDim);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS)));
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = nrm.normalWS;
                OUT.tangentWS = float4(nrm.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                return OUT;
            }

            void DNFrag(
                Varyings IN,
                half facing : VFACE,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 geoN = SafeNormalize(IN.normalWS);
                half3 T = SafeNormalize(IN.tangentWS.xyz);
                half3 B = cross(geoN, T) * IN.tangentWS.w;
                half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 normalWS = SafeNormalize(T * tN.x + B * tN.y + geoN * tN.z) * faceSign;

                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    outNormalWS = half4(packedNormalWS, 0.0h);
                #else
                    outNormalWS = half4(NormalizeNormalPerPixel(normalWS), 0.0h);
                #endif

                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
