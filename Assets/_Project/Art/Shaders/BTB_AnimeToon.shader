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
        _TerminatorBlush ("Warm SSS Terminator Blush", Range(0, 1)) = 0.45
        _TerminatorBlushColor ("Warm SSS Blush Color", Color) = (1.0, 0.48, 0.34, 1.0)

        [Header(Anisotropic Anime Hair Angel Ring)]
        _HairMode ("Hair Anisotropic Angel Ring Mode", Range(0, 1)) = 0.0
        _HairShift ("Hair Specular Shift", Range(-0.6, 0.6)) = -0.12
        _HairSpecPower ("Hair Angel Ring Sharpness", Range(8, 128)) = 42.0
        _HairSpecIntensity ("Hair Angel Ring Intensity", Range(0, 2)) = 0.72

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
        _SkyFillIntensity ("Cool Sky Rim/Fill Bounce", Range(0, 1)) = 0.24

        [Header(Inverted Hull Outline)]
        _OutlineColor ("Outline Tint", Color) = (0.06, 0.07, 0.13, 1)
        _OutlineAlbedoTint ("Outline Albedo Tint Blend", Range(0, 1)) = 0.72
        _OutlineWidth ("Outline Width", Range(0.0, 0.012)) = 0.0016
        _OutlineZOffset ("Outline Camera Z Pushback", Range(0, 0.02)) = 0.0018
        _UseBakedSmoothNormals ("Use Baked Smooth Normals (0=OS, 1=VCol)", Float) = 0.0

        [Header(Combat Temper and Hit Flash)]
        [HDR] _EmissionColor ("Aura HDR Emission", Color) = (0, 0, 0, 1)
        [HDR] _TemperColor ("Temper Coating HDR Color", Color) = (2.2, 1.3, 0.35, 1)
        _TemperAmount ("Temper Coating Blend", Range(0, 1)) = 0.0
        [HDR] _HitEffectColor ("Hit Flash HDR Color", Color) = (1.8, 1.85, 2.1, 1)
        _HitEffectBlend ("Hit Flash Blend", Range(0, 1)) = 0.0

        [Header(Hybrid Vertex Hem and Hair Spring)]
        _EnableHemSpring ("Enable Hybrid Vertex Hem Spring (0/1)", Float) = 0.0
        _SpringLagWS ("Runtime Spring Lag VectorWS", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        // ==================== SHARED SRP-BATCHER MATERIAL LAYOUT (ALL 5 PASSES) ====================
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
            half   _TerminatorBlush;
            half4  _TerminatorBlushColor;
            half   _HairMode;
            half   _HairShift;
            half   _HairSpecPower;
            half   _HairSpecIntensity;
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
            half   _SkyFillIntensity;
            half4  _OutlineColor;
            half   _OutlineAlbedoTint;
            half   _OutlineWidth;
            half   _OutlineZOffset;
            half   _UseBakedSmoothNormals;
            half4  _EmissionColor;
            half4  _TemperColor;
            half   _TemperAmount;
            half4  _HitEffectColor;
            half   _HitEffectBlend;
            half   _EnableHemSpring;
            float4 _SpringLagWS;
        CBUFFER_END

        // Shared across ALL 5 passes (ForwardLit, Outline, ShadowCaster, DepthOnly, DepthNormals)
        // so Soraia Kael's long crimson hair & coat-tail hems billow organically with locked outlines, shadows & depth!
        void ApplyAnimeHemSpring(inout float3 posOS)
        {
            if (_EnableHemSpring > 0.5h)
            {
                float backMask = smoothstep(-0.04, -0.18, posOS.z);
                float heightMask = smoothstep(0.16, 0.34, posOS.y) * (1.0 - smoothstep(1.26, 1.40, posOS.y));
                float hemWeight = backMask * heightMask;
                if (hemWeight > 0.0001)
                {
                    float3 lagOS = mul((float3x3)GetWorldToObjectMatrix(), _SpringLagWS.xyz);
                    float lagLen = length(lagOS);
                    if (lagLen > 0.12)
                    {
                        lagOS *= (0.12 / lagLen);
                    }

                    float flutterAmp = max(0.25, _SpringLagWS.w);
                    float t = _Time.y;
                    float wave1 = sin(t * 3.1 + posOS.y * 5.2 + posOS.x * 7.5);
                    float wave2 = cos(t * 5.4 - posOS.y * 8.4 + posOS.z * 6.0);
                    float3 flutterOS = float3(
                        (wave1 * 0.011 + wave2 * 0.0045) * flutterAmp,
                        wave2 * 0.0035 * flutterAmp,
                        (wave1 * 0.0085 - abs(wave2) * 0.0045) * flutterAmp
                    );

                    float3 dispOS = (lagOS + flutterOS) * hemWeight;
                    dispOS.y -= saturate(dot(dispOS.xz, dispOS.xz) * 6.0) * 0.016 * hemWeight;
                    posOS += dispOS;
                }
            }
        }
        ENDHLSL

        // ==================== PASS 1: GENSHIN / HSR / WUWA SEMI-PBR ANIME FORWARD ====================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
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
                float  viewDepth  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posOS = IN.positionOS.xyz;
                ApplyAnimeHemSpring(posOS);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = normInputs.normalWS;
                OUT.tangentWS  = float4(normInputs.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.viewDepth  = -posInputs.positionVS.z;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_AlphaClip > 0.5h)
                {
                    clip(texSample.a * _BaseColor.a - _Cutoff);
                }

                half3 albedo = texSample.rgb * _BaseColor.rgb;

                // Flip geometric normal cleanly on double-sided hair/cloth backfaces and build NaN-safe TBN
                half3 geomN = SafeNormalize(IN.normalWS) * (facing >= 0.0h ? 1.0h : -1.0h);
                half3 rawT = IN.tangentWS.xyz - geomN * dot(IN.tangentWS.xyz, geomN);
                half tLenSq = dot(rawT, rawT);
                half3 fallbackUp = abs(geomN.y) < 0.99h ? half3(0.0h, 1.0h, 0.0h) : half3(1.0h, 0.0h, 0.0h);
                half3 T = (tLenSq > 1e-5h) ? (rawT * rsqrt(tLenSq)) : SafeNormalize(cross(fallbackUp, geomN));
                half tangentSign = abs(IN.tangentWS.w) > 0.01h ? IN.tangentWS.w : 1.0h;
                half3 B = SafeNormalize(cross(geomN, T) * tangentSign);

                half3 N = geomN;
                if (_BumpScale > 0.001h)
                {
                    half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                    N = SafeNormalize(T * tN.x + B * tN.y + geomN * tN.z);
                }

                half3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));

                // Sample ORM (Tripo PBR) or ILM (Anime) or clean semi-PBR override defaults (VRM)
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

                // Real URP Screen-Space Ambient Occlusion (softened on anime faces so eyes/cheeks stay pristine)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half ssao = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                    ssao = aoFactor.indirectAmbientOcclusion;
                #endif
                half ssaoStrength = (_FaceMode > 0.5h) ? 0.14h : 0.44h;
                half combinedAO = surfaceAO * lerp(1.0h - ssaoStrength, 1.0h, ssao);

                // Per-pixel 4-cascade shadow coord + smooth shadow distance fade
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half3 L = SafeNormalize(mainLight.direction);

                // Anime Face Mode: flatten vertical normal to erase harsh polygonal nose/brow shadows & soften hair-bang cast shadows
                half3 faceFlatN = SafeNormalize(half3(N.x, N.y * 0.26h, N.z) + half3(0.0h, 0.0001h, 0.0h));
                half3 N_lit = (_FaceMode > 0.5h) ? faceFlatN : N;
                half ndotl = dot(N_lit, L);

                half shadowAtten = (_FaceMode > 0.5h)
                    ? lerp(0.76h, 1.0h, mainLight.shadowAttenuation)
                    : mainLight.shadowAttenuation;

                // Feed linear shifted halfLambert directly into _RampTex so baked warm SSS terminator blush is preserved!
                half thresh = _ShadowThreshold;
                half halfLambert = ndotl * 0.5h + 0.5h;
                half shiftedLit = saturate((halfLambert - thresh * 0.5h) * lerp(1.0h, 0.88h, _FaceMode));
                half rampInput = saturate(min(shiftedLit, lerp(0.32h, 1.0h, shadowAtten)) * lerp(0.72h, 1.0h, combinedAO));

                half3 rampLitCol;
                half3 rampShadowCol;
                if (_UseRampTex > 0.5h)
                {
                    half3 rampSample = SAMPLE_TEXTURE2D(_RampTex, sampler_RampTex, float2(rampInput, rampRowV)).rgb;
                    rampLitCol = rampSample;
                    rampShadowCol = rampSample;
                }
                else
                {
                    half smoothW = max(_ShadowSmooth, 0.025h);
                    half celBand = smoothstep(0.50h - smoothW, 0.50h + smoothW, rampInput);
                    half3 fallbackShadow = (_FaceMode > 0.5h)
                        ? lerp(_ShadowColor.rgb, half3(0.86h, 0.72h, 0.74h), 0.50h)
                        : _ShadowColor.rgb;
                    rampLitCol = lerp(fallbackShadow, half3(1.0h, 0.99h, 0.97h), celBand);
                    rampShadowCol = fallbackShadow;
                }

                // Separate Warm Sun Direct Light from Cool Sky Shadow Color (never multiply cool shadows by warm yellow sun!)
                half domainDim = saturate((half)_BTB_DomainDim);
                half domainScale = lerp(1.0h, 0.30h, domainDim);
                half litFactor = (_FaceMode > 0.5h)
                    ? smoothstep(0.38h, 0.62h, rampInput)
                    : smoothstep(0.42h, 0.58h, rampInput);

                half3 shGI = SampleSH(N) * combinedAO;
                half shLum = dot(shGI, half3(0.2126h, 0.7152h, 0.0722h));
                half3 shBalanced = lerp(half3(shLum, shLum, shLum), shGI, 0.45h);
                half skyUp = saturate(N.y * 0.5h + 0.5h);
                half3 skyBounce = lerp(half3(0.32h, 0.35h, 0.44h), half3(0.56h, 0.66h, 0.82h), skyUp) * (0.50h + 0.50h * combinedAO);

                half ambientWeight = (_FaceMode > 0.5h) ? max(_AmbientLift, 0.14h) : _AmbientLift;
                half3 shadowTint = (_FaceMode > 0.5h)
                    ? lerp(_ShadowColor.rgb, half3(0.88h, 0.74h, 0.76h), 0.45h)
                    : _ShadowColor.rgb;
                half3 shadowColorMix = lerp(shadowTint, half3(1.0h, 1.0h, 1.0h), 0.38h);

                // Lit side: 30% white-balance preservation on anime faces + luminance-preserving soft-knee irradiance clamp!
                // Keeps sunlit skin creamy peach-porcelain (zero Bloom & zero ACES chalk-white bleach!)
                half sunLum = dot(mainLight.color, half3(0.2126h, 0.7152h, 0.0722h));
                half3 effMainColor = (_FaceMode > 0.5h)
                    ? lerp(mainLight.color, half3(sunLum, sunLum, sunLum), 0.30h)
                    : mainLight.color;
                half3 rawLitIrr = rampLitCol * effMainColor + shGI * (ambientWeight * (_FaceMode > 0.5h ? 0.55h : 0.80h));
                half isSkinOrFace = max(_FaceMode, step(rampRowV, 0.18h));
                half knee = lerp(0.96h, 0.84h, isSkinOrFace);
                half cap  = lerp(1.36h, 1.18h, isSkinOrFace);
                half irrLum = dot(rawLitIrr, half3(0.2126h, 0.7152h, 0.0722h));
                if (irrLum > knee)
                {
                    half excess = irrLum - knee;
                    half headroom = cap - knee;
                    half clampedLum = knee + headroom * (excess / (excess + headroom));
                    rawLitIrr *= (clampedLum / max(irrLum, 0.001h));
                }
                half3 litIrradiance = rawLitIrr;

                // Shadow side: cool sky-lit shadow tinted cleanly without triple-crushing chroma, preserving AO crevices
                half3 rampShadowTint = (_UseRampTex > 0.5h)
                    ? lerp(rampShadowCol, rampShadowCol * shadowColorMix, 0.48h)
                    : shadowColorMix;
                half3 shadowEnv = shBalanced * 0.65h + skyBounce * (0.72h + ambientWeight * 0.80h);
                half3 rawShadow = rampShadowTint * shadowEnv * 1.18h;
                half shadowLum = max(dot(rawShadow, half3(0.2126h, 0.7152h, 0.0722h)), 0.001h);
                half floorMin = (_FaceMode > 0.5h ? max(_ShadowFloor, 0.36h) : _ShadowFloor) * 0.88h * lerp(0.62h, 1.0h, combinedAO);
                half liftRatio = max(1.0h, floorMin / shadowLum);
                half3 liftedShadow = rawShadow * liftRatio;
                half liftedLum = dot(liftedShadow, half3(0.2126h, 0.7152h, 0.0722h));
                liftedShadow = lerp(liftedShadow, half3(liftedLum, liftedLum, liftedLum), 0.28h);
                half3 shadowIrradiance = liftedShadow * domainScale;

                half3 directLight = lerp(shadowIrradiance, litIrradiance, litFactor);
                half3 litColor = albedo * directLight;

                // Warm Subsurface-Scattering Terminator Blush right along the cel shadow boundary
                half blushDelta = (rampInput - 0.48h) * 9.5h;
                half blushMask = exp(-(blushDelta * blushDelta)) * mainLight.shadowAttenuation * _TerminatorBlush * (1.0h - metallic);
                half skinBlushWeight = (_FaceMode > 0.5h || rampRowV < 0.20h) ? 0.34h : 0.16h;
                litColor += albedo * _TerminatorBlushColor.rgb * min(mainLight.color, half3(1.45h, 1.38h, 1.28h)) * (blushMask * skinBlushWeight * domainScale);

                // 5-arg Forward+ / Forward Skybox IBL Reflection
                half3 R = reflect(-V, N);
                half perceptualRoughness = saturate(1.0h - lerp(0.22h, 0.90h, specStrength));
                half3 envSpec = GlossyEnvironmentReflection(R, IN.positionWS, perceptualRoughness, combinedAO, screenUV);
                envSpec = min(envSpec / (1.0h + envSpec * 0.65h), half3(1.55h, 1.55h, 1.65h));

                half3 H = SafeNormalize(L + V);
                half ndotv = saturate(dot(N, V));
                half ndoth = saturate(dot(N, H));
                half specShadowMod = lerp(0.38h, 1.0h, shadowAtten) * domainScale;

                if (_FaceMode < 0.5h)
                {
                    if (_HairMode > 0.5h)
                    {
                        // Stylized Kajiya-Kay Dual-Band Anisotropic Anime Hair Angel Ring (sleek narrow Honkai/Genshin halo!)
                        half strandWave = sin(IN.uv.x * 95.0h) * 0.06h + sin(IN.uv.x * 210.0h + IN.uv.y * 6.0h) * 0.025h;
                        half3 T_strand1 = SafeNormalize(B + N * (_HairShift + strandWave));
                        half dotTH1 = dot(T_strand1, H);
                        half sinTH1 = sqrt(max(0.0h, 1.0h - dotTH1 * dotTH1));
                        half ring1Raw = pow(max(sinTH1, 0.0001h), _HairSpecPower);
                        half ring1 = smoothstep(0.56h, 0.80h, ring1Raw);

                        half3 T_strand2 = SafeNormalize(B + N * (_HairShift - 0.18h + strandWave * 0.65h));
                        half dotTH2 = dot(T_strand2, H);
                        half sinTH2 = sqrt(max(0.0h, 1.0h - dotTH2 * dotTH2));
                        half ring2Raw = pow(max(sinTH2, 0.0001h), max(14.0h, _HairSpecPower * 0.55h));
                        half ring2 = smoothstep(0.66h, 0.88h, ring2Raw) * 0.28h;

                        half dirAtten = smoothstep(-0.10h, 0.35h, dot(N, H));
                        half hairSunGate = smoothstep(-0.10h, 0.35h, ndotl) * specShadowMod;
                        half3 hairTint = lerp(albedo * 1.65h + half3(0.08h, 0.08h, 0.12h), _SpecColor.rgb, 0.28h);
                        litColor += hairTint * min(mainLight.color, half3(1.40h, 1.36h, 1.28h)) * ((ring1 + ring2) * _HairSpecIntensity * _HairMode * dirAtten * hairSunGate);

                        half hairFresnel = pow(max(1.0h - ndotv, 0.0001h), 3.2h);
                        litColor += envSpec * lerp(albedo, half3(1.0h, 1.0h, 1.0h), 0.35h) * (hairFresnel * specStrength * _EnvReflectStrength * 0.16h * specShadowMod);
                    }
                    else
                    {
                        // Smooth transition from matte velvet cloth/skin (zero latex blobs!) to lustrous MatCap+IBL metal
                        half metalMask = smoothstep(0.18h, 0.42h, metallic);

                        // Matte Cloth / Skin: soft velvet grazing sheen + gentle wrap satin lift
                        half grazing = pow(max(1.0h - ndotv, 0.0001h), 2.8h);
                        half softSpec = pow(max(ndoth, 0.0001h), max(10.0h, _SpecPower * 0.55h));
                        half velvetSheen = (grazing * 0.42h + softSpec * 0.32h) * smoothstep(0.15h, 0.70h, specStrength) * _SpecIntensity * 0.45h;
                        half3 clothHighlight = lerp(albedo * 1.15h, _SpecColor.rgb, 0.55h) * min(mainLight.color, half3(1.45h, 1.38h, 1.28h)) * (velvetSheen * smoothstep(-0.10h, 0.45h, ndotl) * specShadowMod);
                        half3 clothIBL = envSpec * lerp(half3(1.0h, 1.0h, 1.0h), albedo * 1.20h, 0.35h) * (grazing * specStrength * _EnvReflectStrength * 0.16h * specShadowMod);
                        half3 nonMetalCol = litColor + clothHighlight + clothIBL;

                        // Gold Armor / Blades / Trim: view-aligned MatCap + Forward+ Skybox IBL + crisp HDR metallic glint
                        half3 normalVS = SafeNormalize(TransformWorldToViewDir(N, true));
                        half3 viewDirVS = SafeNormalize(TransformWorldToViewDir(V, true));
                        half3 viewUp = SafeNormalize(half3(0.0h, 1.0h, 0.0h) - viewDirVS * viewDirVS.y + half3(0.0h, 0.0001h, 0.0h));
                        half3 viewRight = SafeNormalize(cross(viewUp, viewDirVS));
                        float2 matCapUV = float2(dot(normalVS, viewRight), dot(normalVS, viewUp)) * 0.48 + 0.5;
                        half3 matCap = SAMPLE_TEXTURE2D(_MetalMatCapTex, sampler_MetalMatCapTex, matCapUV).rgb;

                        half3 blendedReflect = lerp(envSpec * 1.15h, matCap * 1.12h, saturate(_MatCapIntensity * 0.50h));
                        half3 metalSurface = albedo * (blendedReflect * _EnvReflectStrength * specShadowMod + directLight * 0.38h);

                        half specRaw = pow(max(ndoth, 0.0001h), _SpecPower);
                        half specGate = smoothstep(0.24h, 0.62h, specStrength);
                        half metalGlint = smoothstep(0.18h, 0.46h, specRaw) * _SpecIntensity * specGate * specShadowMod * smoothstep(-0.05h, 0.35h, ndotl);
                        half3 metalSpecCol = lerp(_SpecColor.rgb, albedo * 1.35h + _SpecColor.rgb * 0.50h, 0.45h) * mainLight.color * (metalGlint * 1.35h);
                        half3 metalCol = lerp(litColor, metalSurface, saturate(metallic * 0.78h)) + metalSpecCol;

                        litColor = lerp(nonMetalCol, metalCol, metalMask);
                    }
                }

                // Forward+ AND Classic Forward Additional Lights (softly attenuated on anime faces so braziers/lanterns never bleach skin!)
                litColor += BTB_ComputeAdditionalCelLights(IN.positionWS, N_lit, V, screenUV, albedo, specStrength * (1.0h - _FaceMode)) * lerp(0.75h, 0.35h, _FaceMode);

                // Real Screen-Space Depth-Offset Graphic Silhouette Rim + Narrow Fresnel Rim (safely guarded for mobile/portraits)
                half depthRim = 0.0h;
                if (_DepthRimWidth > 0.01h && _DepthRimIntensity > 0.01h)
                {
                    float centerRaw = SampleSceneDepth(screenUV);
                    float centerEye = LinearEyeDepth(centerRaw, _ZBufferParams);
                    if (centerEye > 0.05 && abs(centerEye - IN.viewDepth) < max(0.35, IN.viewDepth * 0.12))
                    {
                        half3 nVS = SafeNormalize(TransformWorldToViewDir(N, true));
                        float2 pixelStep = GetScaledScreenParams().zw - 1.0;
                        float2 offsetUV = saturate(screenUV + nVS.xy * (_DepthRimWidth * pixelStep * 1.4));
                        float neighborRaw = SampleSceneDepth(offsetUV);
                        float neighborEye = LinearEyeDepth(neighborRaw, _ZBufferParams);
                        if (neighborEye > 0.05)
                        {
                            depthRim = saturate(smoothstep(0.08, 0.28, neighborEye - IN.viewDepth));
                        }
                    }
                }

                half fresnel = pow(max(1.0h - ndotv, 0.0001h), _RimPower);
                half crispFresnel = smoothstep(0.50h, 0.88h, fresnel);
                half rimSunGate = smoothstep(-0.12h, 0.38h, ndotl) * lerp(0.22h, 1.0h, mainLight.shadowAttenuation) * lerp(1.0h, 0.35h, domainDim);
                half rimScale = (_FaceMode > 0.5h) ? 0.26h : 1.0h;
                half combinedRim = saturate(max(depthRim * _DepthRimIntensity, crispFresnel * _RimIntensity) + depthRim * crispFresnel * 0.22h);
                half3 rimGlow = _RimColor.rgb * min(mainLight.color, half3(1.40h, 1.35h, 1.25h)) * (combinedRim * rimSunGate * rimScale);
                litColor += rimGlow;

                // Cool Sky Back-Rim Fill opposite sun so character backs facing away from key light stay sculpted & airy
                half backMask = smoothstep(-0.15h, 0.65h, dot(N, -L));
                half backFresnel = pow(max(1.0h - ndotv, 0.0001h), 2.4h);
                half3 skyFillCol = lerp(half3(0.54h, 0.74h, 1.00h), half3(0.22h, 0.30h, 0.62h), domainDim);
                litColor += skyFillCol * lerp(albedo, half3(1.0h, 1.0h, 1.0h), 0.35h) * (backMask * (0.28h + 0.72h * backFresnel) * _SkyFillIntensity * lerp(1.0h, 0.35h, _FaceMode) * domainScale);

                // Self-Illuminated Rune Emission + Temper Coating + Combat Hit-Flash
                half3 emisMap = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionMapColor.rgb;
                half3 temperGlow = _TemperColor.rgb * (_TemperAmount * (0.28h + 0.72h * fresnel));
                litColor += emisMap + _EmissionColor.rgb * (0.45h + 0.55h * fresnel) + temperGlow;
                litColor = lerp(litColor, _HitEffectColor.rgb, saturate(_HitEffectBlend));

                // Unified distant High-Blue aerial perspective (>66m overworld fade; heightStrength=0 so PortraitStudio at Y=-240 stays razor-crisp!)
                litColor = BTB_ApplyAtmosphericPerspective(litColor, IN.positionWS, V, 0.55h, 0.0h, domainDim);

                return half4(litColor, 1.0h);
            }
            ENDHLSL
        }

        // ==================== PASS 2: CHROMATIC INVERTED-HULL ANIME OUTLINE ====================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vertOutline
            #pragma fragment fragOutline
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                if (_OutlineWidth <= 0.00001h)
                {
                    OUT.positionCS = float4(0.0, 0.0, -10.0, 1.0);
                    OUT.uv = IN.uv;
                    OUT.positionWS = float3(0.0, 0.0, 0.0);
                    return OUT;
                }

                float3 posOS = IN.positionOS.xyz;
                ApplyAnimeHemSpring(posOS);
                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                float3 posWS = posInputs.positionWS;
                float3 N_ws = SafeNormalize(normInputs.normalWS);
                float3 extrudeWS = N_ws;

                // Decode tangent-space baked smooth normal via skinned TBN (preserves skinning deformation!)
                if (_UseBakedSmoothNormals > 0.5h)
                {
                    float3 ts = IN.color.rgb * 2.0 - 1.0;
                    if (dot(ts, ts) > 0.01)
                    {
                        ts = normalize(ts);
                        float3 rawT = normInputs.tangentWS - N_ws * dot(normInputs.tangentWS, N_ws);
                        float tLenSq = dot(rawT, rawT);
                        if (tLenSq > 1e-5)
                        {
                            float3 T_ws = rawT * rsqrt(tLenSq);
                            float tangentSign = abs(IN.tangentOS.w) > 0.01 ? (IN.tangentOS.w * GetOddNegativeScale()) : 1.0;
                            float3 B_ws = SafeNormalize(cross(N_ws, T_ws) * tangentSign);
                            extrudeWS = SafeNormalize(T_ws * ts.x + B_ws * ts.y + N_ws * ts.z);
                        }
                        else
                        {
                            extrudeWS = SafeNormalize(TransformObjectToWorldNormal(ts));
                        }
                    }
                }

                // FOV-compensated screen-consistent thickness across portraits, battle mid-shots & overworld!
                float3 camPos = GetCameraPositionWS();
                float3 toVert = posWS - camPos;
                float camDist = max(length(toVert), 0.001);
                float3 viewRay = toVert / camDist;
                float fovComp = 1.0 / max(0.55, unity_CameraProjection._m11);
                float distScale = clamp(camDist * fovComp * 0.34, 0.28, 2.20);

                posWS += extrudeWS * (_OutlineWidth * distScale * max(0.25, IN.color.a));

                // Reversed-Z aware camera pushback so double-sided hair cards never Z-fight stipple!
                if (_OutlineZOffset > 0.00001h)
                {
                    posWS += viewRay * (_OutlineZOffset * clamp(camDist * 0.45, 0.6, 2.8));
                }
                float4 posCS = TransformWorldToHClip(posWS);
                if (_OutlineZOffset > 0.00001h)
                {
                    #if UNITY_REVERSED_Z
                        posCS.z = max(posCS.z - (_OutlineZOffset * 0.015), 1e-6);
                    #else
                        posCS.z = min(posCS.z + (_OutlineZOffset * 0.015), posCS.w - 1e-6);
                    #endif
                }

                OUT.positionCS = posCS;
                OUT.positionWS = posWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                if (_OutlineWidth <= 0.00001h) discard;
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_AlphaClip > 0.5h)
                {
                    clip(baseSample.a * _BaseColor.a - _Cutoff);
                }

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 chromaticInk = pow(max(albedo, half3(0.002h, 0.002h, 0.002h)), 1.35h) * 0.34h;
                half3 outCol = lerp(_OutlineColor.rgb, chromaticInk, _OutlineAlbedoTint);

                // Harmonize outline brightness with main sun luminance & Decree Domain dim
                Light mainLight = GetMainLight();
                half lightLum = clamp(dot(mainLight.color, half3(0.2126h, 0.7152h, 0.0722h)), 0.35h, 1.35h);
                half domainDim = saturate((half)_BTB_DomainDim);
                outCol *= lerp(0.55h, 1.05h, saturate(lightLum * 0.78h)) * lerp(1.0h, 0.42h, domainDim);

                outCol = lerp(outCol, _HitEffectColor.rgb * 0.65h, saturate(_HitEffectBlend));
                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                outCol = BTB_ApplyAtmosphericPerspective(outCol, IN.positionWS, viewDirWS, 0.55h, 0.0h, domainDim);

                return half4(outCol, 1.0h);
            }
            ENDHLSL
        }

        // ==================== PASS 3: SHADOW CASTER (DIRECTIONAL + PUNCTUAL + CLAMPED) ====================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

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
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                ApplyAnimeHemSpring(posOS);
                float3 posWS = TransformObjectToWorld(posOS);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirectionWS));
                OUT.positionCS = ApplyShadowClamping(posCS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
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
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posOS = IN.positionOS.xyz;
                ApplyAnimeHemSpring(posOS);
                OUT.positionCS = TransformObjectToHClip(posOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                if (_AlphaClip > 0.5h)
                {
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                }
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        // ==================== PASS 5: DEPTH NORMALS (VFACE + OCT ENCODING + RENDERING LAYERS) ====================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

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
                float3 normalWS   : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DNVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posOS = IN.positionOS.xyz;
                ApplyAnimeHemSpring(posOS);
                OUT.positionCS = TransformObjectToHClip(posOS);
                OUT.normalWS   = NormalizeNormalPerVertex(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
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
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                if (_AlphaClip > 0.5h)
                {
                    half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                    clip(a - _Cutoff);
                }

                // Flip backfacing normals cleanly so double-sided hair/cloth never creates dark SSAO smudges!
                float3 normalWS = SafeNormalize(IN.normalWS) * (facing >= 0.0h ? 1.0 : -1.0);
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
    FallBack "Universal Render Pipeline/Lit"
}
