Shader "BeyondTheBlue/SkyStoneArena"
{
    Properties
    {
        _BaseMap ("2K Hand-Painted Celestial Medallion Albedo", 2D) = "white" {}
        _BumpMap ("2K Celestial Medallion Normal", 2D) = "bump" {}
        _MaskMap ("2K Medallion Mask (R=AO, G=Rough, B=Metallic, A=RuneGlow)", 2D) = "white" {}
        _BumpScale ("Relief Normal Scale", Range(0, 2.0)) = 0.78
        _BaseTint ("Alabaster Deck Tint", Color) = (1.00, 1.00, 1.00, 1)
        _StoneShadowColor ("Luminous Anime Sapphire Shadow", Color) = (0.34, 0.46, 0.76, 1)
        _GoldTrimColor ("Antique Brushed Sanctuary Gold", Color) = (0.96, 0.79, 0.36, 1)
        [HDR] _RuneGlowColor ("Meridian Conduit Glow (HDR)", Color) = (0.32, 1.85, 2.85, 1)
        _ArenaRadius ("Arena Deck Radius", Float) = 8.05
        _RunePulse ("Meridian Pulse Intensity", Range(0, 2)) = 0.85
        _EnvReflectStrength ("Polished Marble & Gold IBL", Range(0, 2.5)) = 0.92
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half   _BumpScale;
                half4  _BaseTint;
                half4  _StoneShadowColor;
                half4  _GoldTrimColor;
                half4  _RuneGlowColor;
                half   _ArenaRadius;
                half   _RunePulse;
                half   _EnvReflectStrength;
            CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "SkyStoneArenaForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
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
                half3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float r = length(IN.positionWS.xz);

                // Sample 2K Hand-Painted Celestial Sanctuary Medallion directly via planar deck UVs
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseTint.rgb;
                half4 mask   = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uv);
                half3 tN     = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                half3 T = SafeNormalize(IN.tangentWS.xyz);
                half3 B = cross(geoN, T) * IN.tangentWS.w;
                half3 N = SafeNormalize(T * tN.x + B * tN.y + geoN * tN.z);

                half texAO      = lerp(0.55h, 1.0h, mask.r);
                half roughness  = saturate(mask.g);
                half metallic   = saturate(mask.b);
                half runeMask   = saturate(mask.a);
                half smoothness = 1.0h - roughness;

                // Separated direct vs indirect URP SSAO (crisp hero & column grounding without sunlit mud!)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                AmbientOcclusionFactor aoFactor;
                aoFactor.indirectAmbientOcclusion = 1.0h;
                aoFactor.directAmbientOcclusion = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                #endif
                half indirectAO = texAO * aoFactor.indirectAmbientOcclusion;
                half directAO   = lerp(0.76h, 1.0h, texAO) * aoFactor.directAmbientOcclusion;

                // Per-pixel 4-cascade shadow sampling with smooth distance fade
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half3 L = normalize(mainLight.direction);
                half ndotl = saturate(dot(N, L));
                half litShadow = lerp(smoothstep(0.06h, 0.52h, ndotl), ndotl, 0.32h) * mainLight.shadowAttenuation;

                // Crisp luminous Honkai Amphoreus sapphire-periwinkle cast shadows vs warm sunlit travertine
                half3 shadowCol = lerp(_StoneShadowColor.rgb, _StoneShadowColor.rgb * 0.42h, saturate(_BTB_DomainDim));
                half3 directDiffuse = lerp(shadowCol * 0.65h * indirectAO, mainLight.color * 0.94h * directAO, litShadow);
                half3 ambient = SampleSH(N) * 0.18h * indirectAO;
                half3 col = albedo * (1.0h - metallic * 0.58h) * (directDiffuse + ambient);

                // Forward+ 5-arg Skybox/Probe IBL across Polished Lapis, Travertine & Antique Gold (shadow-gated!)
                half3 R = reflect(-V, N);
                half3 envSpec = GlossyEnvironmentReflection(R, IN.positionWS, roughness, indirectAO, screenUV);
                envSpec = min(envSpec, half3(2.8h, 2.8h, 3.0h));
                half envLum = dot(envSpec, half3(0.28h, 0.58h, 0.14h));
                half3 metalEnv = lerp(envSpec, half3(envLum, envLum, envLum) * half3(1.16h, 1.04h, 0.84h), metallic * 0.74h);
                half fresnel = pow(1.0h - saturate(dot(N, V)), 4.0h);
                half3 F0 = lerp(half3(0.04h, 0.05h, 0.07h), _GoldTrimColor.rgb * 1.15h, metallic);
                col += metalEnv * lerp(F0, lerp(half3(0.96h, 0.99h, 1.0h), _GoldTrimColor.rgb * 1.25h, metallic * 0.75h), fresnel * smoothness) * _EnvReflectStrength * lerp(0.45h, 1.22h, metallic) * lerp(0.22h, 1.0h, litShadow);

                // Subtle shadow-gated cool-sky Fresnel sheen across polished alabaster marble deck
                half3 skySheenCol = lerp(half3(0.42h, 0.72h, 1.00h), half3(0.12h, 0.22h, 0.50h), saturate(_BTB_DomainDim));
                half marbleSheen = fresnel * smoothness * (1.0h - metallic) * indirectAO * lerp(0.20h, 1.0h, litShadow);
                col += skySheenCol * marbleSheen * 0.15h;

                // Crisp Direct Sun Specular + Stylized Warm-Gold Metallic Sheen on Inlaid Compass Star & Rings
                half3 H = SafeNormalize(L + V);
                half ndoth = saturate(dot(N, H));
                half coreSpec = pow(ndoth, lerp(28.0h, 96.0h, smoothness)) * lerp(0.20h, 1.48h, metallic);
                half goldBroadLobe = smoothstep(0.72h, 0.94h, ndoth) * 0.45h * metallic * (0.55h + 0.45h * smoothness);
                half3 specTint = lerp(half3(1.0h, 0.98h, 0.92h), _GoldTrimColor.rgb, metallic);
                col += mainLight.color * specTint * (coreSpec + goldBroadLobe) * litShadow * directAO;

                // Forward+ & Classic Forward Additional Cel Lights (Crystal Braziers & Combat VFX)
                col += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, albedo * (1.0h - metallic * 0.45h), smoothness) * directAO;

                // Pulsing Aqua-Cyan Meridian Energy Conduits
                half pulse = (0.76h + 0.24h * sin(_Time.y * 2.4 - r * 0.55)) * _RunePulse * (1.0h + _BTB_DomainDim * 0.85h);
                col += _RuneGlowColor.rgb * runeMask * pulse;

                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.42h, 0.36h, _BTB_DomainDim);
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
