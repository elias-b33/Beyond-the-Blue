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
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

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
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                half4  vcol        : COLOR;
            };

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
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.shadowCoord = GetShadowCoord(pos);
                OUT.vcol = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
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

                half3 N = normalize(IN.normalWS) * (facing >= 0.0h ? 1.0h : -1.0h);
                half3 T = normalize(IN.tangentWS.xyz);
                half3 B = cross(N, T) * IN.tangentWS.w;
                half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                N = normalize(T * tN.x + B * tN.y + N * tN.z);

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Upward moss accent in rock ledges/crevices
                half mossNoise = frac(sin(dot(floor(IN.positionWS.xz * 2.4), float2(12.9898, 78.233))) * 43758.5453);
                half upMoss = smoothstep(0.66h, 0.90h, N.y) * saturate(_MossStrength * (0.45h + 0.55h * mossNoise)) * (1.0h - metallic);
                albedo = lerp(albedo, _MossColor.rgb * (0.75h + 0.35h * aoTex), upMoss * 0.72h);

                // Subtle sunlit edge polish
                half edgeWear = saturate((1.0h - aoTex) * _EdgeWearStrength * 0.6h);
                albedo = lerp(albedo, _EdgeWearColor.rgb, edgeWear * (1.0h - metallic * 0.5h));

                // Real URP Screen-Space Ambient Occlusion!
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half ssao = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                    ssao = aoFactor.indirectAmbientOcclusion;
                #endif
                half ao = aoTex * lerp(0.45h, 1.0h, ssao);

                // Main Sun Key + Crisp Semi-PBR WuWa Contrast!
                Light mainLight = GetMainLight(IN.shadowCoord);
                half3 L = normalize(mainLight.direction);
                half ndotl = dot(N, L);
                half diff = smoothstep(-0.08h, 0.38h, ndotl);
                half shadow = mainLight.shadowAttenuation;
                half litTerm = diff * shadow;

                half3 directDiffuse = lerp(_ShadowTint.rgb * _ShadowFloor * 2.2h, mainLight.color, litTerm);
                half3 ambient = SampleSH(N) * 0.24h;
                half3 col = albedo * (1.0h - metallic * 0.72h) * (directDiffuse + ambient) * ao;

                // Real Skybox IBL Specular Reflection (HDR-clamped so unclamped HDRI sun pixels never blow out!)
                half3 R = reflect(-V, N);
                half3 envSpec = GlossyEnvironmentReflection(R, roughness, ao);
                envSpec = min(envSpec / (1.0h + envSpec * 0.65h), half3(1.55h, 1.55h, 1.65h));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 4.0h);
                half3 F0 = lerp(half3(0.05h, 0.05h, 0.06h), albedo, metallic);
                half3 specIBL = envSpec * lerp(F0, half3(1.0h, 0.98h, 0.95h), fresnel * smoothness) * _EnvReflectStrength;
                col += specIBL * lerp(0.55h, 1.35h, metallic);

                // Crisp Direct Sun Specular Highlight
                half3 H = normalize(L + V);
                half specExp = lerp(16.0h, 110.0h, smoothness);
                half spec = pow(saturate(dot(N, H)), specExp) * lerp(0.18h, 1.65h, metallic) * litTerm;
                col += mainLight.color * lerp(half3(1.0h, 0.97h, 0.90h), albedo, metallic) * spec;

                // Forward+ Additional Lights (Crystal Braziers!)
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

                // Warm Sun Rim
                half rim = pow(1.0h - saturate(dot(N, V)), 3.2h) * saturate(ndotl * 0.5h + 0.5h) * _RimStrength;
                col += mainLight.color * rim * lerp(0.25h, 0.65h, metallic);

                // Atmospheric Aerial Perspective & Cloud-Sea Mist
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, _AerialStrength, _HeightFogStrength, _BTB_DomainDim);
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
