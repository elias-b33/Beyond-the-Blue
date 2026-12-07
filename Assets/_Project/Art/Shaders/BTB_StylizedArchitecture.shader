Shader "BeyondTheBlue/StylizedArchitecture"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painterly Trim BaseMap", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap ("Broad Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 1.5)) = 0.55
        [NoScaleOffset] _MaskMap ("Mask (R:Metal G:AO B:EdgeWear A:Smooth)", 2D) = "white" {}

        [Header(Material Calibration)]
        _MetallicScale ("Metallic Multiplier", Range(0, 1)) = 0.0
        _SmoothnessScale ("Smoothness Multiplier", Range(0, 1)) = 0.25
        _ShadowTint ("Cool Shadow Tint", Color) = (0.44, 0.54, 0.78, 1)
        _ShadowFloor ("Ambient Shadow Lift", Range(0.15, 0.85)) = 0.46
        _EdgeWearColor ("Chipped Sunlit Edge Color", Color) = (1.0, 0.97, 0.88, 1)
        _EdgeWearStrength ("Edge Wear Highlight", Range(0, 1)) = 0.28

        [Header(Sanctuary Moss and Weathering)]
        _MossColor ("High-Blue Moss Color", Color) = (0.34, 0.64, 0.40, 1)
        _MossStrength ("Vertex Moss Strength", Range(0, 1)) = 0.65
        _VertexAOStrength ("Vertex Crevice AO Strength", Range(0, 1)) = 0.55

        [Header(Stylized Rim and Atmosphere)]
        _RimColor ("Sky Rim Light Color", Color) = (0.85, 0.94, 1.0, 1)
        _RimPower ("Rim Sharpness", Range(1.5, 8.0)) = 4.0
        _RimStrength ("Rim Intensity", Range(0, 1)) = 0.26
        _AerialStrength ("Aerial Perspective Strength", Range(0, 1.5)) = 0.90
        _HeightFogStrength ("Cloud-Sea Height Fog", Range(0, 1.5)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _MetallicScale;
                half _SmoothnessScale;
                half4 _ShadowTint;
                half _ShadowFloor;
                half4 _EdgeWearColor;
                half _EdgeWearStrength;
                half4 _MossColor;
                half _MossStrength;
                half _VertexAOStrength;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _AerialStrength;
                half _HeightFogStrength;
            CBUFFER_END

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
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                half4  color      : TEXCOORD4;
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
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 uv = IN.uv;
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half4 maskTex = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);

                float3 nW = normalize(IN.normalWS);
                float3 tW = normalize(IN.tangentWS.xyz);
                float3 bW = normalize(cross(nW, tW) * IN.tangentWS.w);
                half3 N = normalize(half3(tW * normalTS.x + bW * normalTS.y + nW * normalTS.z));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Vertex color channels: R=crevice AO, G=moss mask, B=warm/cool slab shift, A=edge wear boost
                half vAO = lerp(1.0h, saturate(IN.color.r), _VertexAOStrength);
                half vMoss = saturate(IN.color.g) * _MossStrength;
                half slabWarmth = (IN.color.b - 0.5h) * 0.16h;
                half edgeWear = saturate(maskTex.b * 0.75h + (1.0h - IN.color.a) * 0.25h);

                half metallic = saturate(maskTex.r * _MetallicScale + max(0.0h, _MetallicScale - 0.55h) * 1.4h);
                half smoothness = saturate(maskTex.a * _SmoothnessScale + metallic * 0.45h);
                half texAO = lerp(0.55h, 1.0h, maskTex.g);

                // Base painterly albedo with warm/cool masonry tint & sunlit edge wear
                half3 albedo = baseTex.rgb * _BaseColor.rgb;
                albedo *= half3(1.0h + slabWarmth, 1.0h + slabWarmth * 0.35h, 1.0h - slabWarmth * 0.85h);
                albedo = lerp(albedo, _EdgeWearColor.rgb, edgeWear * _EdgeWearStrength * (1.0h - metallic));

                // Upward-facing sanctuary moss blend (organic weathered temple feel!)
                half upMask = smoothstep(0.45h, 0.85h, N.y);
                half mossMask = saturate(vMoss * upMask * (1.0h - metallic));
                albedo = lerp(albedo, _MossColor.rgb * (0.85h + 0.30h * baseTex.g), mossMask);

                // Shadows + Screen-Space AO
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                half combinedAO = texAO * vAO * aoFactor.indirectAmbientOcclusion;

                // Soft 2-band stylized cel shading (never muddy grey — shifts to cool sapphire/periwinkle!)
                half NdotL = dot(N, mainLight.direction);
                half litRamp = smoothstep(-0.04h, 0.28h, NdotL);
                half softWrap = saturate(NdotL * 0.5h + 0.5h);
                half directShadow = lerp(0.32h, 1.0h, mainLight.shadowAttenuation * aoFactor.directAmbientOcclusion);
                half celTerm = saturate(lerp(softWrap * 0.42h, 1.0h, litRamp) * directShadow);

                half3 shGI = SampleSH(N) * 0.52h;
                half3 coolShadow = lerp(_ShadowTint.rgb * _ShadowFloor, shGI + _ShadowTint.rgb * 0.28h, 0.48h);
                half3 directLight = mainLight.color * 0.96h + shGI * 0.35h;

                half3 diffuseCol = albedo * lerp(coolShadow, directLight, celTerm);
                // Crevice AO cools shadows into sapphire-slate instead of neutral black
                diffuseCol *= lerp(half3(0.56h, 0.66h, 0.86h), half3(1.0h, 1.0h, 1.0h), combinedAO);

                // Analytical sky-reflection & crisp anime specular for gleaming gilded brass/gold!
                half3 H = SafeNormalize(mainLight.direction + V);
                half NdotH = saturate(dot(N, H));
                half NdotV = saturate(dot(N, V));
                half specExp = lerp(18.0h, 128.0h, smoothness);
                half specPeak = pow(NdotH, specExp);
                half stylizedSpec = smoothstep(0.28h, 0.68h, specPeak) * 0.65h + specPeak * 0.55h;

                // Sky-horizon-ground reflection approximation for gleaming gold filigree
                float3 R = reflect(-V, N);
                half3 skyRefl = lerp(
                    half3(0.26h, 0.36h, 0.54h),
                    lerp(half3(0.98h, 0.96h, 0.88h), half3(0.36h, 0.68h, 1.00h), saturate(R.y * 1.4h)),
                    smoothstep(-0.22h, 0.16h, R.y));
                half fresnel = pow(1.0h - NdotV, 3.5h);

                half3 metalCol = albedo * (skyRefl * (0.72h + 0.55h * fresnel) * lerp(0.55h, 1.05h, celTerm))
                               + mainLight.color * albedo * stylizedSpec * 1.35h;

                half3 col = lerp(diffuseCol, metalCol, metallic);
                // Subtle matte dielectric specular sheen on sunlit stone edges
                col += mainLight.color * (specPeak * 0.14h * smoothness * (1.0h - metallic) * directShadow);

                // Subtle sky-tinted rim on sunlit silhouettes
                half rim = pow(1.0h - NdotV, _RimPower) * saturate(NdotL * 0.5h + 0.5h) * directShadow;
                col += _RimColor.rgb * rim * _RimStrength * lerp(1.0h, 0.35h, _BTB_DomainDim);

                // Real Forward+ / Cluster additional lights (braziers, combat VFX)
                col += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, albedo, smoothness);

                // Unified High-Blue Aerial Perspective & Lower Cloud-Sea Mist
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, _AerialStrength, _HeightFogStrength, _BTB_DomainDim);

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
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, lightDirWS));
                OUT.positionCS = ApplyShadowClamping(posCS);
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_TARGET
            {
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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

            half4 DepthFrag(Varyings IN) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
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
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(IN.normalOS));
                return OUT;
            }

            void DepthNormalsFrag(
                Varyings IN,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                float3 nWS = NormalizeNormalPerPixel(IN.normalWS);
                outNormalWS = half4(nWS, 0.0h);
                #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
