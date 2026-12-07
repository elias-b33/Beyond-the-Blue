Shader "BeyondTheBlue/AnimeToon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.14
        _ORMMap ("ORM Map (R:AO G:Rough B:Metal)", 2D) = "white" {}

        [Header(AAA Gacha ILM and MultiRow Toon Ramp)]
        [NoScaleOffset] _ILMMap ("ILM Map (R:Spec G:ShadowAO B:Metal A:RampRow)", 2D) = "gray" {}
        _UseILMMap ("Enable ILM LightMap", Range(0, 1)) = 0
        [NoScaleOffset] _RampTex ("Multi-Row Anime Toon Ramp LUT (256x16)", 2D) = "white" {}
        _UseRampTex ("Enable Toon Ramp LUT", Range(0, 1)) = 1
        _RampRow ("Default Ramp Row (0:Skin 0.25:Cloth 0.5:Hair 0.75:Metal 0.95:Boss)", Range(0, 1)) = 0.25

        [Header(Anime Metal MatCap and Hair AngelRing)]
        [NoScaleOffset] _MetalMatCapTex ("Stylized Metal MatCap", 2D) = "gray" {}
        _MatCapIntensity ("Metal MatCap Intensity", Range(0, 2)) = 0.85
        _HairRingStrength ("Hair Angel-Ring Highlight", Range(0, 1.5)) = 0.0

        [Header(Cel Shading Fallback and Tint)]
        _ShadowColor ("Warm Shadow Tint", Color) = (0.76, 0.74, 0.86, 1)
        _ShadowThreshold ("Shadow Threshold", Range(-0.5, 0.5)) = 0.02
        _ShadowFeather ("Shadow Softness", Range(0.005, 0.25)) = 0.055
        _AmbientLift ("Anime Ambient Lift", Range(0, 0.6)) = 0.28

        [Header(Depth Buffer Rim and Specular)]
        _RimColor ("Rim Color", Color) = (0.86, 0.94, 1.0, 1)
        _RimThreshold ("Fresnel Rim Threshold", Range(0.3, 0.95)) = 0.72
        _RimIntensity ("Fresnel Rim Intensity", Range(0, 2)) = 0.48
        _DepthRimWidth ("Screen-Space Depth Rim Width (px)", Range(0, 5)) = 2.0
        _DepthRimThreshold ("Depth Rim Sensitivity", Range(0.02, 0.5)) = 0.12
        _DepthRimIntensity ("Depth Rim Intensity", Range(0, 2)) = 0.78
        _SpecColor ("Specular Tint", Color) = (1.0, 0.95, 0.84, 1)
        _SpecThreshold ("Specular Threshold", Range(0.5, 0.99)) = 0.86
        _SpecIntensity ("Specular Intensity", Range(0, 2)) = 0.52

        [Header(Inverted Hull Anime Ink Outline)]
        _OutlineColor ("Outline Base Ink Color", Color) = (0.14, 0.09, 0.16, 1)
        _OutlineAlbedoTint ("Outline Albedo Color Bleed", Range(0, 1)) = 0.62
        _OutlineWidth ("Outline Width", Range(0, 0.015)) = 0.0028
        _UseBakedSmoothNormals ("Use Vertex Color Smooth Normals", Range(0, 1)) = 1
        _UseUV7SmoothNormals ("Use Tangent-Space UV7 Smooth Normals", Range(0, 1)) = 0

        [Header(Beyond The Blue Combat FX and Emission)]
        [NoScaleOffset] _EmissionMap ("Emissive Rune Mask", 2D) = "black" {}
        [HDR] _EmissionMapColor ("Emissive Rune HDR Tint", Color) = (0, 0, 0, 1)
        _TemperAmount ("Temper Coating Amount", Range(0, 1)) = 0
        [HDR] _TemperColor ("Temper Molten Tint", Color) = (1.6, 0.78, 0.16, 1)
        _HitEffectBlend ("Combat Hit Flash Blend", Range(0, 1)) = 0
        [HDR] _HitEffectColor ("Combat Hit Flash Color", Color) = (2.4, 2.2, 1.9, 1)
        [HDR] _EmissionColor ("Hit Flash / Emission", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _UseILMMap;
            half _UseRampTex;
            half _RampRow;
            half _MatCapIntensity;
            half _HairRingStrength;
            half4 _ShadowColor;
            half _ShadowThreshold;
            half _ShadowFeather;
            half _AmbientLift;
            half4 _RimColor;
            half _RimThreshold;
            half _RimIntensity;
            float _DepthRimWidth;
            float _DepthRimThreshold;
            half _DepthRimIntensity;
            half4 _SpecColor;
            half _SpecThreshold;
            half _SpecIntensity;
            half4 _OutlineColor;
            half _OutlineAlbedoTint;
            float _OutlineWidth;
            half _UseBakedSmoothNormals;
            half _UseUV7SmoothNormals;
            half4 _EmissionMapColor;
            half _TemperAmount;
            half4 _TemperColor;
            half _HitEffectBlend;
            half4 _HitEffectColor;
            half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        // ============================================================
        // PASS 1: HSR / Genshin Stylized Cel Forward Pass (URP 17.6!)
        // ============================================================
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);        SAMPLER(sampler_BumpMap);
            TEXTURE2D(_ORMMap);         SAMPLER(sampler_ORMMap);
            TEXTURE2D(_ILMMap);         SAMPLER(sampler_ILMMap);
            TEXTURE2D(_RampTex);        SAMPLER(sampler_RampTex);
            TEXTURE2D(_MetalMatCapTex); SAMPLER(sampler_MetalMatCapTex);
            TEXTURE2D(_EmissionMap);    SAMPLER(sampler_EmissionMap);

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
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  eyeDepth   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.eyeDepth = -TransformWorldToView(posInputs.positionWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, IN.uv).rgb;
                half4 ilm = SAMPLE_TEXTURE2D(_ILMMap, sampler_ILMMap, IN.uv);

                // Resolve material properties cleanly whether ILM LightMap is active or legacy ORM is used
                half specStrength = lerp(0.50h, ilm.r, _UseILMMap);
                half ilmAO        = lerp(lerp(0.68h, 1.0h, orm.r), ilm.g, _UseILMMap);
                half metalMask    = lerp(saturate(orm.b * 0.85h), ilm.b, _UseILMMap);
                half rampRowV     = lerp(_RampRow, ilm.a, _UseILMMap);
                half roughness    = lerp(orm.g, saturate(1.0h - ilm.b * 0.78h), _UseILMMap);

                // Normal map perturbation (kept broad and crisp for stylized anime form)
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = normalize(cross(N, T) * IN.tangentWS.w);
                half3 worldNormal = normalize(half3(T * normalTS.x + B * normalTS.y + N * normalTS.z));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 H = SafeNormalize(L + V);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);

                // Half-Lambert biased by ILM permanent crevice AO (G channel: <0.5 forces shadow in neck/armor folds!)
                half NdotL = dot(worldNormal, L);
                half halfLambert = NdotL * 0.5h + 0.5h;
                half shadowBias = (ilmAO - 0.5h) * 0.72h;
                half shadowReceive = lerp(0.55h, 1.0h, mainLight.shadowAttenuation * aoFactor.directAmbientOcclusion);
                half rampU = saturate((halfLambert + shadowBias - _ShadowThreshold * 0.5h) * shadowReceive);

                // Sample Multi-Row Toon Ramp LUT (delivers coral-peach skin SSS stripe, cool cloth shadows & crisp metal steps!)
                half3 rampSample = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, float2(rampU, rampRowV)).rgb;
                half litFallback = smoothstep(_ShadowThreshold - _ShadowFeather, _ShadowThreshold + _ShadowFeather, NdotL + shadowBias) * shadowReceive;
                half3 celTint = lerp(lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), litFallback), rampSample, _UseRampTex);

                // Hemisphere GI + Main Light (never flat grey!)
                half3 shGI = SampleSH(worldNormal) * 0.34h;
                half3 directIllum = mainLight.color * 0.88h + shGI + half3(_AmbientLift, _AmbientLift, _AmbientLift) * 0.72h;
                half3 diffuse = albedo * celTint * directIllum * lerp(0.76h, 1.0h, aoFactor.indirectAmbientOcclusion);

                // Stylized Anime Metal MatCap (shimmering hand-painted sky/horizon/gold reflection on armor & blades!)
                half3 normalVS = normalize(mul((float3x3)UNITY_MATRIX_V, worldNormal));
                float2 matcapUV = normalVS.xy * 0.46 + 0.5;
                half3 matcapSample = SAMPLE_TEXTURE2D(_MetalMatCapTex, sampler_MetalMatCapTex, matcapUV).rgb;
                half metalFactor = smoothstep(0.45h, 0.82h, metalMask);
                half3 metallicCol = albedo * matcapSample * (1.28h * _MatCapIntensity) * lerp(0.55h, 1.10h, litFallback);
                half3 baseLit = lerp(diffuse, metallicCol, metalFactor * 0.82h);

                // Crisp stepped anime specular highlight (strictly on gleaming metal & glossy hair — zero plastic dots on matte cloth!)
                half NdotH = saturate(dot(worldNormal, H));
                half specPower = lerp(16.0h, 72.0h, 1.0h - roughness);
                half specVal = pow(NdotH, specPower * 0.35h);
                half specStep = smoothstep(_SpecThreshold, _SpecThreshold + 0.045h, specVal);
                half glossyMask = smoothstep(0.35h, 0.65h, specStrength);
                half3 specular = _SpecColor.rgb * specStep * _SpecIntensity * glossyMask * (0.45h + metalFactor * 1.15h) * litFallback;

                // Optional Genshin/HSR Hair Angel-Ring curved highlight
                if (_HairRingStrength > 0.01h)
                {
                    half ringBand = 1.0h - abs(normalVS.y - 0.32h) * 3.8h;
                    half ringMask = smoothstep(0.35h, 0.72h, ringBand) * saturate(NdotL * 0.5h + 0.65h);
                    specular += _SpecColor.rgb * albedo * (ringMask * _HairRingStrength * 0.65h);
                }

                // 2px Screen-Space Depth-Buffer Silhouette Rim Light (HSR / Genshin signature crisp edge rim!)
                half depthRim = 0.0h;
                if (_DepthRimIntensity > 0.01h && _DepthRimWidth > 0.01)
                {
                    float2 rimDir = normalize(normalVS.xy + float2(1e-4, 0.0));
                    float2 offsetUV = saturate(screenUV + rimDir * (_DepthRimWidth * _ScreenParams.zw - _DepthRimWidth * float2(1.0, 1.0) * 0.0));
                    // _ScreenParams.zw is (1 + 1/w, 1 + 1/h), so pixel step = (_ScreenParams.zw - 1.0)
                    float2 pixelSize = _ScreenParams.zw - 1.0;
                    offsetUV = saturate(screenUV + rimDir * pixelSize * _DepthRimWidth);
                    float neighborRaw = SampleSceneDepth(offsetUV);
                    float neighborEye = LinearEyeDepth(neighborRaw, _ZBufferParams);
                    float depthDiff = neighborEye - IN.eyeDepth;
                    depthRim = smoothstep(_DepthRimThreshold, _DepthRimThreshold * 2.4, depthDiff);
                }

                // Blend Depth Rim (razor crisp on silhouettes) + soft directional Fresnel Rim
                half fresnel = 1.0h - saturate(dot(worldNormal, V));
                half fresnelRim = smoothstep(_RimThreshold, _RimThreshold + 0.10h, fresnel) * _RimIntensity;
                half sunFacing = saturate(NdotL * 0.55h + 0.55h);
                half3 rimCol = _RimColor.rgb * max(depthRim * _DepthRimIntensity, fresnelRim) * sunFacing * lerp(1.0h, 0.45h, _BTB_DomainDim);

                // Forward+ Additional Lights (braziers & combat VFX!)
                half3 addLights = BTB_ComputeAdditionalCelLights(IN.positionWS, worldNormal, V, screenUV, albedo, 1.0h - roughness);

                half3 finalColor = baseLit + specular + rimCol + addLights;

                // HDR Emissive Rune Map (Boss glowing armor veins & hero accents!)
                half3 runeMask = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;
                finalColor += runeMask * _EmissionMapColor.rgb;

                // Live Beyond-the-Blue Temper (molten gold & crimson lacquer) overlay
                if (_TemperAmount > 0.001h)
                {
                    half temperFresnel = pow(fresnel, 2.2h);
                    half3 lacquerBase = half3(0.14h, 0.04h, 0.07h) + _TemperColor.rgb * (0.48h + temperFresnel * 1.65h);
                    finalColor = lerp(finalColor, lacquerBase, _TemperAmount * 0.78h);
                }

                // Crisp Combat Hit Flash
                if (_HitEffectBlend > 0.001h)
                {
                    finalColor = lerp(finalColor, _HitEffectColor.rgb, _HitEffectBlend * (0.65h + 0.35h * fresnel));
                }

                finalColor += _EmissionColor.rgb;
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 2: Seamless Albedo-Tinted Inverted-Hull Anime Ink Outline
        // ============================================================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_instancing

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct OutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float3 smoothUV7  : TEXCOORD7;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            OutlineVaryings vertOutline(OutlineAttributes IN)
            {
                OutlineVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                // Decode smooth outline normal from either Tangent-Space UV7 OR Vertex Color RGB!
                float3 extrudeN = IN.normalOS;
                if (_UseUV7SmoothNormals > 0.5h && dot(IN.smoothUV7, IN.smoothUV7) > 0.01)
                {
                    float3 nOS = normalize(IN.normalOS);
                    float3 tOS = normalize(IN.tangentOS.xyz);
                    float3 bOS = normalize(cross(nOS, tOS) * IN.tangentOS.w);
                    extrudeN = normalize(tOS * IN.smoothUV7.x + bOS * IN.smoothUV7.y + nOS * IN.smoothUV7.z);
                }
                else if (_UseBakedSmoothNormals > 0.5h)
                {
                    float3 vcN = IN.color.rgb * 2.0 - 1.0;
                    if (dot(vcN, vcN) > 0.05)
                        extrudeN = normalize(vcN);
                }

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(extrudeN));
                float dist = length(_WorldSpaceCameraPos - posWS);
                // Distance & FOV-clamped adaptive width (razor clean in close-ups AND wide battle shots!)
                float vThick = lerp(0.55, 1.0, saturate(IN.color.a));
                float adaptiveWidth = _OutlineWidth * clamp(dist * 0.30, 0.50, 2.0) * vThick;

                posWS += normWS * adaptiveWidth;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 fragOutline(OutlineVaryings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                // Albedo-tinted warm/cool anime ink (never harsh flat black MS-Paint outlines!)
                half3 inkCol = lerp(_OutlineColor.rgb, albedo * albedo * 0.42h + _OutlineColor.rgb * 0.25h, _OutlineAlbedoTint);
                inkCol = lerp(inkCol, _TemperColor.rgb * 0.85h, _TemperAmount);
                inkCol = lerp(inkCol, _HitEffectColor.rgb, _HitEffectBlend * 0.75h);
                return half4(inkCol, 1.0h);
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 3: URP 17.6 Shadow Caster Pass
        // ============================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings vertShadow(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                OUT.positionCS = ApplyShadowClamping(posCS);
                return OUT;
            }

            half4 fragShadow(ShadowVaryings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // ============================================================
        // PASS 4: URP 17.6 DepthOnly Pass (Enables 2px Depth Rim Light!)
        // ============================================================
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

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_TARGET { return 0; }
            ENDHLSL
        }

        // ============================================================
        // PASS 5: URP 17.6 DepthNormals Pass (Enables Real Character SSAO!)
        // ============================================================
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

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
                outNormalWS = half4(NormalizeNormalPerPixel(IN.normalWS), 0.0h);
                #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
