Shader "BeyondTheBlue/StylizedArchitecture"
{
    Properties
    {
        _BaseMap ("Albedo Map (2K PBR)", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (0.86, 0.88, 0.92, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (0=Off, 2=Back)", Float) = 2
        _BumpMap ("Normal Map (GL)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2.5)) = 1.05
        _MaskMap ("ARM / Mask Map (R=AO, G=Roughness, B=Metallic)", 2D) = "white" {}
        _UseArmPacking ("Mask is PolyHaven ARM (0=Legacy, 1=ARM)", Float) = 1.0
        _MetallicScale ("Metallic Scale", Range(0, 1)) = 0.05
        _SmoothnessScale ("Smoothness Scale", Range(0.05, 1)) = 0.42
        _EnvReflectStrength ("Skybox IBL Reflection", Range(0, 2.5)) = 0.95

        _ShadowTint ("WuWa Cool Sapphire Shadow Tint", Color) = (0.28, 0.38, 0.62, 1)
        _ShadowFloor ("Minimum Shadow Brightness", Range(0.08, 0.55)) = 0.20
        _MossColor ("Moss / Patina Color", Color) = (0.22, 0.46, 0.28, 1)
        _MossStrength ("Upward Moss / Weathering Blend", Range(0, 1.5)) = 0.22
        _EdgeWearColor ("Warm Sunlit Edge Highlight", Color) = (1.00, 0.95, 0.85, 1)
        _EdgeWearStrength ("Edge Wear Strength", Range(0, 1)) = 0.22
        _RimStrength ("Sun-Rim Strength", Range(0, 1)) = 0.30
        _AerialStrength ("Aerial Perspective Strength", Range(0, 1.5)) = 0.85
        _HeightFogStrength ("Cloud-Sea Mist Strength", Range(0, 1.5)) = 0.85
        _MacroVarStrength ("World-Space Travertine Variation", Range(0, 1)) = 0.0
        _MacroWarmTint ("Travertine Warm Tint", Color) = (1.06, 1.01, 0.93, 1)
        _MacroCoolTint ("Travertine Cool Tint", Color) = (0.88, 0.93, 1.03, 1)
        _MacroRoughVar ("Travertine Roughness Variation", Range(0, 0.5)) = 0.18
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
                half4  _BaseColor;
                half   _BumpScale;
                half   _UseArmPacking;
                half   _MetallicScale;
                half   _SmoothnessScale;
                half   _EnvReflectStrength;
                half4  _ShadowTint;
                half   _ShadowFloor;
                half4  _MossColor;
                half   _MossStrength;
                half4  _EdgeWearColor;
                half   _EdgeWearStrength;
                half   _RimStrength;
                half   _AerialStrength;
                half   _HeightFogStrength;
                half   _MacroVarStrength;
                half4  _MacroWarmTint;
                half4  _MacroCoolTint;
                half   _MacroRoughVar;
            CBUFFER_END

            half BTB_ArchHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half BTB_ArchSmoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                half a = BTB_ArchHash21(i);
                half b = BTB_ArchHash21(i + float2(1.0, 0.0));
                half c = BTB_ArchHash21(i + float2(0.0, 1.0));
                half d = BTB_ArchHash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, (half)u.x), lerp(c, d, (half)u.x), (half)u.y);
            }

            // Smooth 2-octave interpolated value noise for organic painterly moss & stone patina
            half BTB_ArchMossNoise(float2 xz)
            {
                half n1 = BTB_ArchSmoothNoise(xz * 0.45);
                half n2 = BTB_ArchSmoothNoise(xz * 1.25 + float2(13.7, 7.3));
                return n1 * 0.65h + n2 * 0.35h;
            }
        ENDHLSL

        Pass
        {
            Name "StylizedArchForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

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
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                half4  vcol       : COLOR;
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
                OUT.vcol = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uv);

                half aoTex, roughness, metallic;
                if (_UseArmPacking > 0.5h)
                {
                    // Poly Haven ARM: R = AO, G = Roughness, B = Metallic
                    aoTex = lerp(0.45h, 1.0h, mask.r);
                    roughness = saturate(mask.g * (1.25h - _SmoothnessScale * 0.85h));
                    metallic = saturate(max(mask.b, _MetallicScale));
                }
                else
                {
                    metallic = mask.r * _MetallicScale;
                    roughness = saturate(1.0h - mask.g * _SmoothnessScale);
                    aoTex = lerp(0.50h, 1.0h, mask.b);
                }
                half smoothness = 1.0h - roughness;

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 geoN = SafeNormalize(IN.normalWS);
                half3 T = SafeNormalize(IN.tangentWS.xyz);
                half3 B = cross(geoN, T) * IN.tangentWS.w;
                half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                half3 N = SafeNormalize(T * tN.x + B * tN.y + geoN * tN.z) * faceSign;

                half3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                // Per-pixel 4-cascade shadow sampling with smooth distance fade!
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half3 L = normalize(mainLight.direction);
                half ndotl = dot(N, L);

                // Smooth 2-octave upward moss accent on rock ledges & weathered stone
                half mossNoise = BTB_ArchMossNoise(IN.positionWS.xz);
                half upMoss = smoothstep(0.62h, 0.90h, N.y) * saturate(_MossStrength * (0.35h + 0.65h * mossNoise)) * (1.0h - metallic);
                albedo = lerp(albedo, _MossColor.rgb * (0.78h + 0.30h * aoTex), upMoss * 0.72h);

                // Optional world-space warm/cool travertine macro variation (breaks repeating plaza tile grids!)
                if (_MacroVarStrength > 0.001h)
                {
                    half slabHash = BTB_ArchHash21(floor(IN.positionWS.xz * 0.50));
                    half macroFlow = BTB_ArchMossNoise(IN.positionWS.xz * 0.22 + float2(7.3, 19.1));
                    half varMix = saturate(macroFlow * 0.65h + slabHash * 0.35h);
                    half3 travTint = lerp(_MacroCoolTint.rgb, _MacroWarmTint.rgb, varMix);
                    albedo *= lerp(half3(1.0h, 1.0h, 1.0h), travTint, _MacroVarStrength * (1.0h - metallic));
                    roughness = saturate(roughness + (slabHash - 0.5h) * _MacroRoughVar * _MacroVarStrength);
                    smoothness = 1.0h - roughness;
                }

                // Grounded grout/crevice darkening + sunlit highlight ONLY on true angled convex bevels (never flat horizontal floors!)
                albedo *= lerp(0.78h, 1.0h, aoTex);
                half bevelAngleMask = smoothstep(0.35h, 0.82h, N.y) * (1.0h - smoothstep(0.92h, 0.99h, N.y));
                half convexBevel = saturate(aoTex) * bevelAngleMask * smoothstep(0.10h, 0.70h, ndotl);
                half edgeWear = saturate(convexBevel * _EdgeWearStrength * 0.45h);
                albedo = lerp(albedo, _EdgeWearColor.rgb, edgeWear * (1.0h - metallic * 0.45h));

                // Clean URP Screen-Space Ambient Occlusion separated into indirect vs direct channels!
                AmbientOcclusionFactor aoFactor;
                aoFactor.indirectAmbientOcclusion = 1.0h;
                aoFactor.directAmbientOcclusion = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                #endif
                half indirectAO = aoTex * aoFactor.indirectAmbientOcclusion;
                half directAO   = lerp(0.76h, 1.0h, aoTex) * aoFactor.directAmbientOcclusion;

                // Main Sun Key + Sculptural Honkai Amphoreus Semi-PBR Slope Gradation (separates floors from vertical columns!)
                half diff = lerp(smoothstep(-0.08h, 0.42h, ndotl), saturate(ndotl), 0.35h);
                half shadow = mainLight.shadowAttenuation;
                half litTerm = diff * shadow;

                half3 shadowTintCol = lerp(_ShadowTint.rgb, _ShadowTint.rgb * 0.44h, saturate(_BTB_DomainDim));
                half3 directDiffuse = lerp(shadowTintCol * _ShadowFloor * 1.40h * indirectAO, mainLight.color * directAO, litTerm);
                half3 ambient = SampleSH(N) * 0.22h * indirectAO;
                half3 col = albedo * (1.0h - metallic * 0.72h) * (directDiffuse + ambient);

                // Forward+ 5-arg Skybox/Probe IBL Reflection (shadow-gated so cast shadows stay rich sapphire!)
                half3 R = reflect(-V, N);
                half3 envSpec = GlossyEnvironmentReflection(R, IN.positionWS, roughness, indirectAO, screenUV);
                envSpec = min(envSpec, half3(2.4h, 2.4h, 2.6h));
                half envLum = dot(envSpec, half3(0.28h, 0.58h, 0.14h));
                half3 metalEnv = lerp(envSpec, half3(envLum, envLum, envLum) * half3(1.16h, 1.04h, 0.84h), metallic * 0.74h);
                half fresnel = pow(1.0h - saturate(dot(N, V)), 4.0h);
                half3 F0 = lerp(half3(0.05h, 0.05h, 0.06h), albedo * 1.15h, metallic);
                half3 specIBL = metalEnv * lerp(F0, lerp(half3(1.0h, 0.98h, 0.95h), albedo * 1.25h, metallic * 0.75h), fresnel * smoothness) * _EnvReflectStrength;
                col += specIBL * lerp(0.45h, 1.22h, metallic) * lerp(0.18h, 1.0h, litTerm);

                // Subtle shadow-gated cool-sky Fresnel sheen on polished alabaster marble & dielectric stonework
                half3 skySheenCol = lerp(half3(0.42h, 0.72h, 1.00h), half3(0.12h, 0.22h, 0.50h), saturate(_BTB_DomainDim));
                half marbleSheen = fresnel * smoothness * (1.0h - metallic) * (0.28h + 0.36h * saturate(N.y)) * indirectAO * lerp(0.22h, 1.0h, litTerm);
                col += skySheenCol * marbleSheen * 0.16h;

                // Crisp Direct Sun Specular + Stylized Warm-Gold Metallic Sheen Lobe
                half3 H = SafeNormalize(L + V);
                half ndoth = saturate(dot(N, H));
                half specExp = lerp(28.0h, 96.0h, smoothness);
                half coreSpec = pow(ndoth, specExp) * lerp(0.22h, 1.45h, metallic);
                half goldBroadLobe = smoothstep(0.72h, 0.94h, ndoth) * 0.42h * metallic * (0.55h + 0.45h * smoothness);
                half3 specTint = lerp(half3(1.0h, 0.97h, 0.90h), lerp(albedo, half3(1.0h, 0.86h, 0.46h), 0.35h), metallic);
                col += mainLight.color * specTint * (coreSpec + goldBroadLobe) * litTerm * directAO;

                // Forward+ & Classic Forward Additional Cel Lights (Crystal Braziers & Combat VFX)
                col += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, albedo * (1.0h - metallic * 0.50h), smoothness) * directAO;

                // Warm Sun Rim
                half rim = pow(1.0h - saturate(dot(N, V)), 3.2h) * saturate(ndotl * 0.5h + 0.5h) * _RimStrength * lerp(0.35h, 1.0h, shadow);
                col += mainLight.color * rim * lerp(0.26h, 0.68h, metallic) * directAO;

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
            Cull [_Cull]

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
            Cull [_Cull]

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
            Cull [_Cull]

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
