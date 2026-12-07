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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                float2 uv          : TEXCOORD4;
            };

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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                OUT.tangentWS = float4(nrm.tangentWS, IN.tangentOS.w);
                OUT.shadowCoord = GetShadowCoord(pos);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float r = length(IN.positionWS.xz);

                // Sample our 2K Hand-Painted Celestial Sanctuary Medallion directly via planar deck UVs!
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseTint.rgb;
                half4 mask   = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uv);
                half3 tN     = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                half3 T = normalize(IN.tangentWS.xyz);
                half3 B = cross(N, T) * IN.tangentWS.w;
                N = normalize(T * tN.x + B * tN.y + N * tN.z);

                half texAO      = lerp(0.55h, 1.0h, mask.r);
                half roughness  = saturate(mask.g);
                half metallic   = saturate(mask.b);
                half runeMask   = saturate(mask.a);
                half smoothness = 1.0h - roughness;

                // Real URP SSAO + Cast Shadows (grounds every hero boot, statue & gate column!)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half ssao = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                    ssao = aoFactor.indirectAmbientOcclusion;
                #endif
                half ao = texAO * lerp(0.48h, 1.0h, ssao);

                Light mainLight = GetMainLight(IN.shadowCoord);
                half3 L = normalize(mainLight.direction);
                half ndotl = saturate(dot(N, L));
                half litShadow = smoothstep(0.06h, 0.52h, ndotl) * mainLight.shadowAttenuation;

                // Crisp luminous Genshin / Honkai: Star Rail sapphire-periwinkle cast shadows!
                half3 shadowCol = lerp(_StoneShadowColor.rgb, _StoneShadowColor.rgb * 0.42h, saturate(_BTB_DomainDim));
                half3 lightTerm = lerp(shadowCol, mainLight.color * 0.96h, litShadow);
                half3 col = albedo * (1.0h - metallic * 0.58h) * (lightTerm + SampleSH(N) * 0.24h) * ao;

                // Anime Sky IBL Specular Reflections across Polished Lapis, Alabaster & Antique Gold (HDR-clamped!)
                half3 R = reflect(-V, N);
                half3 envSpec = GlossyEnvironmentReflection(R, roughness, ao);
                envSpec = min(envSpec / (1.0h + envSpec * 0.65h), half3(1.45h, 1.45h, 1.55h));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 4.0h);
                half3 F0 = lerp(half3(0.04h, 0.05h, 0.07h), _GoldTrimColor.rgb, metallic);
                col += envSpec * lerp(F0, half3(0.95h, 0.98h, 1.0h), fresnel * smoothness) * _EnvReflectStrength * lerp(0.45h, 1.35h, metallic);

                // Direct Sun Specular Gleam on Inlaid Gold Compass Star & Rings
                half3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), lerp(28.0h, 92.0h, metallic)) * lerp(0.16h, 1.45h, metallic) * litShadow;
                col += mainLight.color * lerp(half3(1.0h, 0.98h, 0.92h), _GoldTrimColor.rgb, metallic) * spec;

                // Forward+ Additional Lights (Crystal Braziers & Combat VFX!)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
                inputData.normalizedScreenSpaceUV = screenUV;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, IN.positionWS, half4(1,1,1,1));
                        half addNdotL = smoothstep(0.02h, 0.35h, dot(N, addLight.direction));
                        col += albedo * addLight.color * (addLight.distanceAttenuation * addLight.shadowAttenuation * addNdotL * 0.85h);
                    LIGHT_LOOP_END
                    #endif
                #endif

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
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings DepthVert(Attributes IN) { Varyings OUT; OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz); return OUT; }
            half DepthFrag(Varyings IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 DNFrag(Varyings IN) : SV_Target { return half4(normalize(IN.normalWS), 0.0h); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
