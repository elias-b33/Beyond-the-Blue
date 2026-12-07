Shader "BeyondTheBlue/SkyBirdFlap"
{
    Properties
    {
        [MainTexture] _BaseMap ("Feather Albedo Map (Optional)", 2D) = "white" {}
        _BaseColor ("Sunlit Ivory Body Color", Color) = (0.98, 0.97, 0.94, 1)
        [HDR] _TipColor ("Warm Gold Wingtip Tint", Color) = (1.22, 0.90, 0.38, 1)
        _ShadowColor ("Cool Cerulean Underside Shade", Color) = (0.34, 0.56, 0.88, 1)
        [HDR] _RimColor ("Sunlit Feather Rim Color", Color) = (1.18, 1.08, 0.84, 1)
        _RimPower ("Sunlit Rim Power", Range(1.0, 8.0)) = 2.6
        _RimIntensity ("Sunlit Rim Intensity", Range(0.0, 2.0)) = 0.72
        _TipStart ("Gold Wingtip Start (VCol.R)", Range(0.0, 0.90)) = 0.38
        _TipEnd ("Gold Wingtip End (VCol.R)", Range(0.10, 1.0)) = 0.95
        _FlapSpeed ("Wing Flap Speed (rad/s)", Float) = 7.4
        _FlapAmplitude ("Wing Flap Amplitude (m)", Float) = 0.28
        _PhaseOffset ("Flap Phase Offset", Float) = 0.0
        _AerialStrength ("Aerial Perspective Strength", Range(0.0, 1.5)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        // Shared SRP-Batcher material layout & GPU wing-flap displacement across all passes
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _TipColor;
                half4  _ShadowColor;
                half4  _RimColor;
                half   _RimPower;
                half   _RimIntensity;
                half   _TipStart;
                half   _TipEnd;
                float  _FlapSpeed;
                float  _FlapAmplitude;
                float  _PhaseOffset;
                half   _AerialStrength;
            CBUFFER_END

            // Smooth GPU wing-flap driven by vertex color R (0 = torso, 1 = wingtips)
            // Per-instance spatial phase from object world XZ (unity_ObjectToWorld._m03_m23) keeps flockmates naturally out of phase!
            float3 BTB_ApplySkyBirdFlap(float3 posOS, half wingMask, out float flapWave)
            {
                float4x4 objToWorld = GetObjectToWorldMatrix();
                float2 instXZ = float2(objToWorld._m03, objToWorld._m23);
                float phase = dot(instXZ, float2(0.31, 0.47)) + _PhaseOffset;
                flapWave = sin(_Time.y * _FlapSpeed + phase);

                float w = saturate((float)wingMask);
                posOS.y += flapWave * _FlapAmplitude * w;
                // Subtle wing-arc foreshortening at peak upstroke/downstroke for crisp silhouette articulation
                posOS.x *= (1.0 - abs(flapWave) * 0.06 * w);
                return posOS;
            }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // R = 0 at torso -> 1 at wingtips
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half   wingWeight : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float flapWave;
                float3 posOS = BTB_ApplySkyBirdFlap(IN.positionOS.xyz, IN.color.r, flapWave);
                float3 posWS = TransformObjectToWorld(posOS);

                // Gently tilt wing normal during downstroke/upstroke so soaring wings catch sunlit glints
                float3 nrmOS = SafeNormalize(IN.normalOS);
                float wingSide = (IN.positionOS.x >= 0.0) ? 1.0 : -1.0;
                nrmOS = SafeNormalize(nrmOS + float3(-wingSide * flapWave * 0.22 * saturate((float)IN.color.r), 0.0, 0.0));

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(nrmOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.wingWeight = saturate(IN.color.r);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 N = SafeNormalize(IN.normalWS) * faceSign;
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half tipMask = smoothstep(_TipStart, _TipEnd, IN.wingWeight);
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, tipMask) * tex.rgb;

                // Per-pixel main light + shadows
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half3 L = SafeNormalize(mainLight.direction);
                half ndotl = dot(N, L);

                // Crisp anime cel shade with cool cerulean sky-bounce on wing undersides
                half undersideLift = saturate(N.y * 0.35h + 0.65h);
                half shadowTerm = lerp(0.58h, 1.0h, mainLight.shadowAttenuation);
                half celBand = smoothstep(-0.14h, 0.26h, ndotl) * shadowTerm;

                half dim = saturate((half)_BTB_DomainDim);
                half3 shGI = SampleSH(N) * 0.28h;
                half3 shadeCol = lerp(_ShadowColor.rgb, half3(0.14h, 0.24h, 0.48h), dim);
                half3 litCol = lerp(mainLight.color * 1.04h + shGI * 0.35h, half3(0.42h, 0.56h, 0.88h), dim * 0.68h);
                half3 col = albedo * lerp(shadeCol * (0.78h + 0.22h * undersideLift) + shGI * 0.30h, litCol, celBand);

                // Warm sunlit feather rim + luminous gold wingtip sheen
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half sunRimGate = 0.45h + 0.55h * saturate(ndotl * 0.5h + 0.5h);
                half3 rimTint = lerp(_RimColor.rgb, half3(0.55h, 0.82h, 1.25h), dim);
                col += rimTint * fresnel * _RimIntensity * sunRimGate;
                col += _TipColor.rgb * tipMask * 0.16h * (1.0h - dim * 0.45h);

                // Atmospheric harmony with High-Blue Citadel horizon sky
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, _AerialStrength, 0.22h, dim);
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
            #pragma target 3.0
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
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float flapWave;
                float3 posOS = BTB_ApplySkyBirdFlap(IN.positionOS.xyz, IN.color.r, flapWave);
                float3 posWS = TransformObjectToWorld(posOS);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif

                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, lightDirWS)));
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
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
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float flapWave;
                float3 posOS = BTB_ApplySkyBirdFlap(IN.positionOS.xyz, IN.color.r, flapWave);
                OUT.positionCS = TransformWorldToHClip(TransformObjectToWorld(posOS));
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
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
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float flapWave;
                float3 posOS = BTB_ApplySkyBirdFlap(IN.positionOS.xyz, IN.color.r, flapWave);
                OUT.positionCS = TransformWorldToHClip(TransformObjectToWorld(posOS));
                OUT.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(IN.normalOS));
                return OUT;
            }

            void DepthNormalsFrag(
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
                float3 normalWS = NormalizeNormalPerPixel(IN.normalWS) * faceSign;

                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    outNormalWS = half4(packedNormalWS, 0.0h);
                #else
                    outNormalWS = half4(normalWS, 0.0h);
                #endif

                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
