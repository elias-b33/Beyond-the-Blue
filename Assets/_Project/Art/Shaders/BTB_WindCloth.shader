Shader "BeyondTheBlue/WindCloth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Sanctuary Banner Heraldry Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Banner Tint", Color) = (1, 1, 1, 1)
        _ShadowTint ("Banner Fold Shadow Tint", Color) = (0.34, 0.44, 0.72, 1)
        _GoldMaskBoost ("Gold Embroidery Specular", Range(0, 2)) = 1.15
        _WindSpeed ("Banner Flutter Speed", Float) = 3.2
        _WindStrength ("Banner Wave Amplitude", Float) = 0.24
        _Cutoff ("Swallowtail Alpha Cutoff", Range(0.1, 0.9)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _ShadowTint;
                half   _GoldMaskBoost;
                float  _WindSpeed;
                float  _WindStrength;
                half   _Cutoff;
            CBUFFER_END

            struct ClothWindResult
            {
                float3 positionWS;
                float3 normalWS;
                float3 tangentRightWS;
                float3 tangentUpWS;
                float2 waveSlope; // x = dWave/dU (across width), y = dWave/dV (along hang)
            };

            // Unified cloth flutter displacement + local tangent-space fold derivatives shared across ALL 4 passes!
            ClothWindResult ApplyClothWind(float3 positionOS, float3 normalOS, float2 uv)
            {
                ClothWindResult res;

                // Pin top crossbar (UV.y = 1) and billow smoothly down to swallowtail (UV.y = 0)
                float hang = saturate(1.0 - uv.y);
                float hangPow = hang * hang;

                float3 posWS = TransformObjectToWorld(positionOS);
                float3 nrmWS = SafeNormalize(TransformObjectToWorldNormal(normalOS));

                // Orientation-invariant local banner tangent basis (works accurately at ANY banner yaw rotation!)
                float3 upRef = abs(nrmWS.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 rightWS = normalize(cross(upRef, nrmWS));
                float3 upWS = normalize(cross(nrmWS, rightWS));

                // Spatial phase anchored in world XZ so adjacent banners ripple organically out-of-phase
                float phase = _Time.y * _WindSpeed + uv.y * 5.2 + posWS.x * 0.7 + posWS.z * 0.45;
                float phase2 = phase * 1.85 + uv.x * 3.1;
                float wave = sin(phase) * 0.70 + sin(phase2) * 0.30;

                // Displace strictly along cloth normal & cloth right axis (orientation-invariant!)
                posWS += nrmWS * (wave * _WindStrength * hangPow);
                posWS += rightWS * (cos(phase * 0.7) * (_WindStrength * 0.32 * hangPow));

                // Local tangent-space analytical wave slope for physically-coherent cloth fold shading!
                float dWaveDU = cos(phase2) * 0.30 * 3.1 * hang;
                float dWaveDV = (cos(phase) * 0.70 * 5.2 + cos(phase2) * 0.30 * 1.85 * 5.2) * hang * 0.22;

                res.positionWS = posWS;
                res.normalWS = nrmWS;
                res.tangentRightWS = rightWS;
                res.tangentUpWS = upWS;
                res.waveSlope = float2(dWaveDU, dWaveDV) * saturate(_WindStrength * 3.2);
                return res;
            }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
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
                float4 positionCS     : SV_POSITION;
                float3 positionWS     : TEXCOORD0;
                float3 normalWS       : TEXCOORD1;
                float3 tangentRightWS : TEXCOORD2;
                float3 tangentUpWS    : TEXCOORD3;
                float2 uv             : TEXCOORD4;
                float2 waveSlope      : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                ClothWindResult cw = ApplyClothWind(IN.positionOS.xyz, IN.normalOS, IN.uv);
                OUT.positionWS = cw.positionWS;
                OUT.positionCS = TransformWorldToHClip(cw.positionWS);
                OUT.normalWS = cw.normalWS;
                OUT.tangentRightWS = cw.tangentRightWS;
                OUT.tangentUpWS = cw.tangentUpWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.waveSlope = cw.waveSlope;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 geoN = SafeNormalize(IN.normalWS);
                half3 rightWS = SafeNormalize(IN.tangentRightWS);
                half3 upWS = SafeNormalize(IN.tangentUpWS);

                // True local tangent-space fold normal perturbation (works for ANY rotated banner!)
                half3 N = normalize(geoN - rightWS * ((half)IN.waveSlope.x * 0.28h) - upWS * ((half)IN.waveSlope.y * 0.40h)) * faceSign;

                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                // Per-pixel 4-cascade shadow + distance fade
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));

                half NdotL = dot(N, mainLight.direction);
                half cel = smoothstep(-0.08h, 0.34h, NdotL) * lerp(0.45h, 1.0h, mainLight.shadowAttenuation);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                // Real spherical-harmonic sky ambient instead of hardcoded gray constant!
                half3 shAmbient = SampleSH(N) * 0.32h;
                half dim = saturate((half)_BTB_DomainDim);
                half3 shadowCol = lerp(_ShadowTint.rgb, _ShadowTint.rgb * 0.42h, dim) + shAmbient * 0.45h;
                half3 litCol = mainLight.color * 1.00h + shAmbient;
                half3 col = albedo * lerp(shadowCol, litCol, cel);

                // Gold embroidery metallic specular sheen (warm yellow chroma detection)
                half goldDetect = saturate((tex.r + tex.g * 0.8h - tex.b * 1.9h) * 2.2h);
                half3 H = SafeNormalize(mainLight.direction + V);
                half spec = pow(saturate(dot(N, H)), 38.0h) * goldDetect * _GoldMaskBoost * lerp(0.25h, 1.0h, cel);
                col += mainLight.color * lerp(albedo, half3(1.0h, 0.86h, 0.48h), 0.35h) * spec;

                // Shadow-gated warm sunlit backlit cloth translucency
                half backlit = pow(saturate(dot(V, -mainLight.direction)), 2.5h) * lerp(0.30h, 1.0h, mainLight.shadowAttenuation);
                col += albedo * mainLight.color * (backlit * 0.25h * lerp(1.0h, 0.18h, dim));

                // Forward+ & Classic Forward Additional Cel Lights
                col += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, albedo, 0.18h + goldDetect * 0.55h) * 0.85h;

                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.70h, 0.50h, _BTB_DomainDim);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                ClothWindResult cw = ApplyClothWind(IN.positionOS.xyz, IN.normalOS, IN.uv);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - cw.positionWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(cw.positionWS, cw.normalWS, lightDirWS)));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                ClothWindResult cw = ApplyClothWind(IN.positionOS.xyz, IN.normalOS, IN.uv);
                OUT.positionCS = TransformWorldToHClip(cw.positionWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS     : SV_POSITION;
                float3 normalWS       : TEXCOORD0;
                float3 tangentRightWS : TEXCOORD1;
                float3 tangentUpWS    : TEXCOORD2;
                float2 uv             : TEXCOORD3;
                float2 waveSlope      : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                ClothWindResult cw = ApplyClothWind(IN.positionOS.xyz, IN.normalOS, IN.uv);
                OUT.positionCS = TransformWorldToHClip(cw.positionWS);
                OUT.normalWS = cw.normalWS;
                OUT.tangentRightWS = cw.tangentRightWS;
                OUT.tangentUpWS = cw.tangentUpWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.waveSlope = cw.waveSlope;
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
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 geoN = SafeNormalize(IN.normalWS);
                half3 rightWS = SafeNormalize(IN.tangentRightWS);
                half3 upWS = SafeNormalize(IN.tangentUpWS);
                float3 normalWS = normalize(geoN - rightWS * ((half)IN.waveSlope.x * 0.28h) - upWS * ((half)IN.waveSlope.y * 0.40h)) * faceSign;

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
}
