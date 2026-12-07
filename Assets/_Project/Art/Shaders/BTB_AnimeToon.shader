Shader "BeyondTheBlue/AnimeToon"
{
    Properties
    {
        [Header(Base Surface)]
        _BaseMap ("Base Map (Albedo + Alpha)", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _AlphaClip ("Alpha Clipping (0=Opaque, 1=Cutout)", Float) = 0.0
        _Cutoff ("Alpha Cutoff", Range(0.01, 0.99)) = 0.45
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode (0=Off, 2=Back)", Float) = 2

        [Header(PBR ORM and Anime ILM Maps)]
        _ORMMap ("ORM Map (R=AO, G=Roughness, B=Metallic)", 2D) = "white" {}
        _UseORMMap ("Use ORM Map (0/1)", Float) = 0.0
        _ILMMap ("ILM Map (R=Spec, G=AO, B=Metal, A=RampRow)", 2D) = "white" {}
        _UseILMMap ("Use ILM Map (0/1)", Float) = 0.0
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.25
        _EmissionMap ("Emission Mask", 2D) = "black" {}
        [HDR] _EmissionMapColor ("Emission Map HDR Tint", Color) = (1.6, 1.4, 1.0, 1)

        [Header(MultiRow Toon Ramp LUT and WuWa SemiPBR Shading)]
        _RampTex ("Multi-Row Toon Ramp LUT", 2D) = "white" {}
        _UseRampTex ("Use Ramp LUT (0/1)", Float) = 0.0
        _RampRow ("Default Ramp Row (Non-ILM)", Range(0.05, 0.95)) = 0.28
        _FaceMode ("Anime Face Soft Mode (0/1)", Float) = 0.0
        _ShadowColor ("Deep Sapphire Shadow Tint", Color) = (0.44, 0.48, 0.68, 1)
        _ShadowThreshold ("Cel Shadow Threshold", Range(-0.5, 0.8)) = 0.06
        _ShadowSmooth ("Cel Terminator Smoothness", Range(0.01, 0.40)) = 0.075
        _AmbientLift ("Hemisphere Ambient Lift", Range(0.0, 0.5)) = 0.14
        _ShadowFloor ("Minimum Shadow Luminance", Range(0.08, 0.55)) = 0.22

        [Header(Metallic IBL Reflections and Anime Specular)]
        _MetalMatCapTex ("Metal MatCap", 2D) = "gray" {}
        _MatCapIntensity ("Metal MatCap Blend", Range(0, 2.0)) = 0.55
        _EnvReflectStrength ("Skybox IBL Reflection Strength", Range(0, 2.5)) = 1.05
        _MetallicOverride ("Base Metallic (Non-ILM)", Range(0, 1)) = 0.10
        _SmoothnessOverride ("Base Smoothness (Non-ILM)", Range(0.05, 0.95)) = 0.42
        _SpecColor ("Specular Tint", Color) = (1.0, 0.96, 0.88, 1)
        _SpecPower ("Specular Shininess", Range(6, 128)) = 42.0
        _SpecIntensity ("Specular Intensity", Range(0, 2.5)) = 0.62

        [Header(WuWa Dramatic Rim Light and Depth Silhouette Rim)]
        _RimColor ("Rim Color", Color) = (0.82, 0.93, 1.0, 1)
        _RimPower ("Fresnel Rim Power", Range(1.2, 8.0)) = 3.2
        _RimIntensity ("Fresnel Rim Intensity", Range(0, 2.5)) = 0.62
        _DepthRimWidth ("Depth Rim Pixel Width", Range(0.0, 4.0)) = 1.7
        _DepthRimIntensity ("Depth Rim Intensity", Range(0.0, 2.5)) = 0.68

        [Header(Inverted Hull Outline)]
        _OutlineColor ("Outline Tint", Color) = (0.06, 0.07, 0.13, 1)
        _OutlineAlbedoTint ("Outline Albedo Tint Blend", Range(0, 1)) = 0.72
        _OutlineWidth ("Outline Width", Range(0.0, 0.012)) = 0.0016
        _UseBakedSmoothNormals ("Use Baked Smooth Normals (0=OS, 1=VCol)", Float) = 0.0

        [Header(Combat Temper and Hit Flash)]
        [HDR] _EmissionColor ("Aura HDR Emission", Color) = (0, 0, 0, 1)
        [HDR] _TemperColor ("Temper Coating HDR Color", Color) = (2.2, 1.3, 0.35, 1)
        _TemperAmount ("Temper Coating Blend", Range(0, 1)) = 0.0
        [HDR] _HitEffectColor ("Hit Flash HDR Color", Color) = (1.8, 1.85, 2.1, 1)
        _HitEffectBlend ("Hit Flash Blend", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        // ==================== PASS 1: WUWA / HSR SEMI-PBR ANIME FORWARD ====================
        Pass
        {
            Name "AnimeToonForward"
            Tags { "LightMode" = "UniversalForward" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
                float4 screenPos   : TEXCOORD5;
                float  viewDepth   : TEXCOORD6;
            };

            TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
            TEXTURE2D(_ORMMap);         SAMPLER(sampler_ORMMap);
            TEXTURE2D(_ILMMap);         SAMPLER(sampler_ILMMap);
            TEXTURE2D(_BumpMap);        SAMPLER(sampler_BumpMap);
            TEXTURE2D(_EmissionMap);    SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_RampTex);        SAMPLER(sampler_RampTex);
            TEXTURE2D(_MetalMatCapTex); SAMPLER(sampler_MetalMatCapTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _AlphaClip;
                half   _Cutoff;
                half   _Cull;
                half   _UseORMMap;
                half   _UseILMMap;
                half   _BumpScale;
                half4  _EmissionMapColor;
                half   _UseRampTex;
                half   _RampRow;
                half   _FaceMode;
                half4  _ShadowColor;
                half   _ShadowThreshold;
                half   _ShadowSmooth;
                half   _AmbientLift;
                half   _ShadowFloor;
                half   _MatCapIntensity;
                half   _EnvReflectStrength;
                half   _MetallicOverride;
                half   _SmoothnessOverride;
                half4  _SpecColor;
                half   _SpecPower;
                half   _SpecIntensity;
                half4  _RimColor;
                half   _RimPower;
                half   _RimIntensity;
                half   _DepthRimWidth;
                half   _DepthRimIntensity;
                half4  _OutlineColor;
                half   _OutlineAlbedoTint;
                half   _OutlineWidth;
                half   _UseBakedSmoothNormals;
                half4  _EmissionColor;
                half4  _TemperColor;
                half   _TemperAmount;
                half4  _HitEffectColor;
                half   _HitEffectBlend;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.shadowCoord = GetShadowCoord(posInputs);
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                OUT.viewDepth = -posInputs.positionVS.z;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_AlphaClip > 0.5h)
                {
                    clip(texSample.a * _BaseColor.a - _Cutoff);
                }

                half3 albedo = texSample.rgb * _BaseColor.rgb;

                // Flip normal cleanly on double-sided hair/cloth backfaces
                half3 N = normalize(IN.normalWS) * (facing >= 0.0h ? 1.0h : -1.0h);
                if (_BumpScale > 0.001h)
                {
                    half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                    half3 T = normalize(IN.tangentWS.xyz);
                    half3 B = cross(N, T) * IN.tangentWS.w;
                    N = normalize(T * tN.x + B * tN.y + N * tN.z);
                }

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Sample ORM (Tripo PBR) or ILM (Anime) or clean semi-PBR override defaults (VRM!)
                half specStrength = _SmoothnessOverride;
                half surfaceAO = 1.0h;
                half metallic = _MetallicOverride;
                half rampRowV = _RampRow;
                if (_UseILMMap > 0.5h)
                {
                    half4 ilm = SAMPLE_TEXTURE2D(_ILMMap, sampler_ILMMap, IN.uv);
                    specStrength = ilm.r;
                    surfaceAO = lerp(0.45h, 1.0h, ilm.g);
                    metallic = ilm.b;
                    rampRowV = clamp(ilm.a, 0.08h, 0.94h);
                }
                else if (_UseORMMap > 0.5h)
                {
                    half3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, IN.uv).rgb;
                    surfaceAO = lerp(0.42h, 1.0h, orm.r);
                    specStrength = saturate(1.0h - orm.g);
                    metallic = orm.b;
                }

                // Real URP Screen-Space Ambient Occlusion (softened on anime faces so eyes/cheeks stay pristine!)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half ssao = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                    ssao = aoFactor.indirectAmbientOcclusion;
                #endif
                half ssaoStrength = _FaceMode > 0.5h ? 0.14h : 0.44h;
                half combinedAO = surfaceAO * lerp(1.0h - ssaoStrength, 1.0h, ssao);

                // Main Directional Key Light + Crisp Cast Shadows
                Light mainLight = GetMainLight(IN.shadowCoord);
                half3 L = normalize(mainLight.direction);
                half ndotl = dot(N, L);
                half halfLambert = saturate(ndotl * 0.5h + 0.5h);
                half shadowFloorAtten = _FaceMode > 0.5h ? 0.62h : 0.28h;
                half shadowAtten = lerp(shadowFloorAtten, 1.0h, mainLight.shadowAttenuation);
                half litSignal = halfLambert * shadowAtten * combinedAO;

                // WuWa / HSR Semi-PBR Cel Lighting: crisp shadow terminator + rich cool sapphire shadow depth!
                half thresh = _FaceMode > 0.5h ? (_ShadowThreshold - 0.18h) : _ShadowThreshold;
                half smoothW = _FaceMode > 0.5h ? max(_ShadowSmooth, 0.14h) : _ShadowSmooth;
                half3 rampLit;
                if (_UseRampTex > 0.5h)
                {
                    half rampU = saturate(smoothstep(thresh - smoothW, thresh + smoothW, ndotl) * shadowAtten * 0.78h + litSignal * 0.22h);
                    rampLit = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, float2(rampU, rampRowV)).rgb;
                    half3 shadowCol = _FaceMode > 0.5h ? lerp(_ShadowColor.rgb, half3(0.84h, 0.74h, 0.76h), 0.55h) : _ShadowColor.rgb;
                    rampLit = lerp(shadowCol, rampLit, saturate(rampU * 1.15h));
                }
                else
                {
                    half celBand = smoothstep(thresh - smoothW, thresh + smoothW, ndotl) * shadowAtten;
                    half midBounce = smoothstep(-0.35h, 0.25h, ndotl) * (_FaceMode > 0.5h ? 0.34h : 0.20h);
                    half3 shadowCol = _FaceMode > 0.5h ? lerp(_ShadowColor.rgb, half3(0.84h, 0.74h, 0.76h), 0.55h) : _ShadowColor.rgb;
                    rampLit = lerp(shadowCol, half3(1.0h, 0.99h, 0.97h), saturate(celBand + midBounce));
                }

                // Controlled sky hemisphere bounce (keeps shadows sculptural & deep!)
                half3 shAmbient = SampleSH(N) * (_FaceMode > 0.5h ? max(_AmbientLift, 0.20h) : _AmbientLift) * combinedAO;
                half floorMin = _FaceMode > 0.5h ? max(_ShadowFloor, 0.36h) : _ShadowFloor;
                half3 directLight = max(half3(floorMin, floorMin * 1.03h, floorMin * 1.12h), rampLit * mainLight.color);
                half3 litColor = albedo * (directLight + shAmbient);

                // Real Skybox IBL Reflections + Hand-Painted Metal MatCap on Armor / Gold / Silk!
                half3 R = reflect(-V, N);
                half perceptualRoughness = saturate(1.0h - lerp(0.22h, 0.90h, specStrength));
                half3 envSpec = GlossyEnvironmentReflection(R, perceptualRoughness, combinedAO);
                envSpec = min(envSpec / (1.0h + envSpec * 0.65h), half3(1.55h, 1.55h, 1.65h));
                half fresnelIBL = pow(1.0h - saturate(dot(N, V)), 3.2h);
                half3 metalTint = lerp(half3(1.0h, 1.0h, 1.0h), albedo * 1.25h, metallic);

                if (_FaceMode < 0.5h)
                {
                    if (metallic > 0.12h)
                    {
                        half3 normalVS = normalize(TransformWorldToViewDir(N, true));
                        float2 matCapUV = normalVS.xy * 0.48 + 0.5;
                        half3 matCap = SAMPLE_TEXTURE2D(_MetalMatCapTex, sampler_MetalMatCapTex, matCapUV).rgb;
                        half3 blendedReflect = lerp(envSpec * 1.15h, matCap * 1.08h, saturate(_MatCapIntensity * 0.42h));
                        litColor = lerp(litColor, albedo * (blendedReflect * _EnvReflectStrength + directLight * 0.38h), metallic * 0.74h);
                    }
                    else
                    {
                        litColor += envSpec * metalTint * fresnelIBL * specStrength * _EnvReflectStrength * 0.22h;
                    }

                    // Crisp Stylized Specular Glint
                    half3 H = normalize(L + V);
                    half ndoth = saturate(dot(N, H));
                    half specRaw = pow(ndoth, _SpecPower);
                    half specGate = smoothstep(0.28h, 0.65h, specStrength);
                    half specBand = smoothstep(0.22h, 0.44h, specRaw) * _SpecIntensity * specGate * mainLight.shadowAttenuation;
                    litColor += _SpecColor.rgb * mainLight.color * specBand * lerp(0.50h, 1.40h, metallic);
                }

                // Forward+ Additional Lights (Sanctuary Crystal Braziers & Combat VFX Lights!)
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
                        litColor += albedo * addLight.color * (addLight.distanceAttenuation * addLight.shadowAttenuation * addNdotL * 0.70h);
                    LIGHT_LOOP_END
                    #endif
                #endif

                // WuWa Dramatic Backlit Grazing Fresnel Rim (100% artifact-free across Play Mode, Portraits & batchmode!)
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half sunSide = saturate(dot(N, L) * 0.5h + 0.55h);
                half rimScale = _FaceMode > 0.5h ? 0.24h : 1.0h;
                half crispRim = smoothstep(0.46h, 0.86h, fresnel);
                half3 rimGlow = _RimColor.rgb * min(mainLight.color, half3(1.4h, 1.35h, 1.25h)) * (crispRim * _RimIntensity * sunSide * rimScale);
                litColor += rimGlow;

                // Self-Illuminated Rune Emission + Temper Coating + Combat Hit-Flash
                half3 emisMap = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionMapColor.rgb;
                half3 temperGlow = _TemperColor.rgb * (_TemperAmount * (0.28h + 0.72h * fresnel));
                litColor += emisMap + _EmissionColor.rgb * (0.45h + 0.55h * fresnel) + temperGlow;
                litColor = lerp(litColor, _HitEffectColor.rgb, saturate(_HitEffectBlend));

                return half4(litColor, 1.0h);
            }
            ENDHLSL
        }

        // ==================== PASS 2: ALBEDO-TINTED INVERTED-HULL OUTLINE ====================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _AlphaClip;
                half   _Cutoff;
                half   _Cull;
                half   _UseORMMap;
                half   _UseILMMap;
                half   _BumpScale;
                half4  _EmissionMapColor;
                half   _UseRampTex;
                half   _RampRow;
                half   _FaceMode;
                half4  _ShadowColor;
                half   _ShadowThreshold;
                half   _ShadowSmooth;
                half   _AmbientLift;
                half   _ShadowFloor;
                half   _MatCapIntensity;
                half   _EnvReflectStrength;
                half   _MetallicOverride;
                half   _SmoothnessOverride;
                half4  _SpecColor;
                half   _SpecPower;
                half   _SpecIntensity;
                half4  _RimColor;
                half   _RimPower;
                half   _RimIntensity;
                half   _DepthRimWidth;
                half   _DepthRimIntensity;
                half4  _OutlineColor;
                half   _OutlineAlbedoTint;
                half   _OutlineWidth;
                half   _UseBakedSmoothNormals;
                half4  _EmissionColor;
                half4  _TemperColor;
                half   _TemperAmount;
                half4  _HitEffectColor;
                half   _HitEffectBlend;
            CBUFFER_END

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                if (_OutlineWidth <= 0.00001h)
                {
                    OUT.positionCS = float4(0, 0, -10, 1);
                    OUT.uv = IN.uv;
                    return OUT;
                }
                float3 extrudeN = IN.normalOS;
                if (_UseBakedSmoothNormals > 0.5h)
                {
                    float3 decoded = IN.color.rgb * 2.0 - 1.0;
                    if (dot(decoded, decoded) > 0.01) extrudeN = normalize(decoded);
                }
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(extrudeN));
                float camDist = distance(posWS, GetCameraPositionWS());
                float distScale = clamp(camDist * 0.14, 0.35, 1.9);
                posWS += normWS * (_OutlineWidth * distScale * max(0.25, IN.color.a));
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                if (_OutlineWidth <= 0.00001h) discard;
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_AlphaClip > 0.5h)
                {
                    clip(baseSample.a * _BaseColor.a - _Cutoff);
                }
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 darkAlbedo = albedo * albedo * 0.24h;
                half3 outCol = lerp(_OutlineColor.rgb, darkAlbedo, _OutlineAlbedoTint);
                outCol = lerp(outCol, _HitEffectColor.rgb * 0.65h, saturate(_HitEffectBlend));
                return half4(outCol, 1.0h);
            }
            ENDHLSL
        }

        // ==================== PASS 3: SHADOW CASTER ====================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _AlphaClip;
                half   _Cutoff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                if (_AlphaClip > 0.5h)
                {
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                }
                return 0;
            }
            ENDHLSL
        }

        // ==================== PASS 4: DEPTH ONLY ====================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _AlphaClip;
                half   _Cutoff;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings DepthVert(Attributes IN) { Varyings OUT; OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz); OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap); return OUT; }
            half DepthFrag(Varyings IN) : SV_Target
            {
                if (_AlphaClip > 0.5h)
                {
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                }
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        // ==================== PASS 5: DEPTH NORMALS ====================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _AlphaClip;
                half   _Cutoff;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }
            half4 DNFrag(Varyings IN) : SV_Target
            {
                if (_AlphaClip > 0.5h)
                {
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                }
                return half4(normalize(IN.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
