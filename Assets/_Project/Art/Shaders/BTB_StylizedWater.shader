Shader "BeyondTheBlue/StylizedWater"
{
    Properties
    {
        _BaseMap ("Caustics Texture", 2D) = "white" {}
        _ShallowColor ("Shallow Turquoise Color", Color) = (0.14, 0.82, 0.90, 0.86)
        _DeepColor ("Deep Sapphire Color", Color) = (0.05, 0.36, 0.78, 0.94)
        _CausticColor ("Luminous Aqua-Gold Caustics", Color) = (0.76, 1.00, 1.00, 1.0)
        _FoamColor ("Sunlit Cream-White Foam", Color) = (1.00, 0.99, 0.96, 1.0)
        _FlowSpeed ("Flow Speed", Float) = 0.42
        _CausticScale ("Caustic Scale", Float) = 1.35
        _RippleScale ("Ripple Scale", Float) = 2.8
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 3.5
        _DepthFade ("Depth Absorption Distance (m)", Float) = 1.6
        _RefractionStrength ("Refraction Strength", Range(0, 0.1)) = 0.018
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-40"
        }

        Pass
        {
            Name "StylizedWaterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_instancing

            #define _SURFACE_TYPE_TRANSPARENT 1

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _ShallowColor;
                half4  _DeepColor;
                half4  _CausticColor;
                half4  _FoamColor;
                float  _FlowSpeed;
                float  _CausticScale;
                float  _RippleScale;
                half   _FresnelPower;
                float  _DepthFade;
                float  _RefractionStrength;
            CBUFFER_END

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
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float2 BTB_WaterHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Procedural animated Voronoi light-web caustic helper (adds sharp Genshin-style shimmer!)
            half BTB_VoronoiCaustic(float2 p, float t)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float md1 = 8.0;
                float md2 = 8.0;

                [unroll] for (int j = -1; j <= 1; ++j)
                {
                    [unroll] for (int i = -1; i <= 1; ++i)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = BTB_WaterHash22(n + g);
                        o = 0.5 + 0.42 * sin(t + 6.2831 * o);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1)
                        {
                            md2 = md1;
                            md1 = d;
                        }
                        else if (d < md2)
                        {
                            md2 = d;
                        }
                    }
                }
                float edge = sqrt(md2) - sqrt(md1);
                return (half)smoothstep(0.24, 0.015, edge);
            }

            // Analytical dual-layer ripple height + XY gradient for crisp sky reflection & sun sparkles
            float3 BTB_EvaluateRipples(float2 coord, float t)
            {
                float2 p1 = coord * _RippleScale;
                float2 p2 = mul(float2x2(0.80, -0.60, 0.60, 0.80), coord * (_RippleScale * 1.62));

                float a1 = p1.x * 1.45 + p1.y * 0.95 + t * 2.15;
                float a2 = p1.x * -1.10 + p1.y * 1.65 - t * 1.85;
                float b1 = p2.x * 1.85 - p2.y * 1.25 + t * 2.75;
                float b2 = p2.x * 0.95 + p2.y * 2.10 - t * 2.40;

                float h = (sin(a1) + cos(a2)) * 0.30 + (sin(b1) + cos(b2)) * 0.20;

                float dx = (cos(a1) * 1.45 + sin(a2) * 1.10) * 0.30
                         + ((cos(b1) * 1.85 - sin(b2) * 0.95) * 0.80 + (-cos(b1) * 1.25 - sin(b2) * 2.10) * 0.60) * 0.20;
                float dy = (cos(a1) * 0.95 - sin(a2) * 1.65) * 0.30
                         + ((cos(b1) * 1.85 - sin(b2) * 0.95) * -0.60 + (-cos(b1) * 1.25 - sin(b2) * 2.10) * 0.80) * 0.20;

                return float3(dx, dy, h);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);

                // Subtle gentle surface bob on horizontal basin water
                float horizMask = smoothstep(0.55, 0.90, abs(nrmWS.y));
                float bob = sin(posWS.x * 2.2 + _Time.y * _FlowSpeed * 3.0) * cos(posWS.z * 2.0 - _Time.y * _FlowSpeed * 2.4) * 0.012;
                posWS.y += bob * horizMask;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nrmWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                half3 geoN = normalize(IN.normalWS) * faceSign;
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float t = _Time.y * _FlowSpeed;

                // Blend world-XZ coords for horizontal fountain basin vs UV flow coords for arched water jets
                half basinMask = smoothstep(0.35h, 0.80h, abs(geoN.y));
                float2 flowCoord = lerp(float2(IN.uv.x * 2.4, IN.uv.y * 3.8 - t * 2.2), IN.positionWS.xz * 0.55, basinMask);

                // Safe orthonormal tangent basis around geoN (works on basins AND arched jets without mesh tangents!)
                float3 upRef = abs(geoN.y) < 0.95 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
                half3 T = normalize(cross(upRef, geoN));
                half3 B = normalize(cross(geoN, T));

                // Dual-layer procedural ripple normal perturbation
                float3 ripple = BTB_EvaluateRipples(flowCoord, t);
                half rippleStrength = lerp(0.14h, 0.095h, basinMask);
                half3 N = normalize(geoN - T * (ripple.x * rippleStrength) - B * (ripple.y * rippleStrength));

                // Guarded scene-depth calculation for shallow-to-deep absorption & shimmering rim contact foam
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    bool hasValidDepth = rawDepth > 0.0001;
                #else
                    bool hasValidDepth = rawDepth < 0.9999;
                #endif
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float waterDepth = hasValidDepth ? max(0.0, sceneEyeDepth - IN.eyeDepth) : (_DepthFade * 0.85);
                half depthT = saturate(1.0h - exp(-waterDepth / max(0.15, _DepthFade)));

                // Dual counter-scrolling rotated caustics (_BaseMap + procedural Voronoi sparkle web)
                float2 cUV1 = flowCoord * _CausticScale + float2(t * 0.32, t * 0.21);
                float2 cUV2 = mul(float2x2(0.84, -0.54, 0.54, 0.84), flowCoord * (_CausticScale * 1.18))
                            + float2(-t * 0.27, t * 0.30) + float2(0.37, 0.61);

                half3 cSample1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, cUV1).rgb;
                half3 cSample2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, cUV2).rgb;
                half cLum1 = dot(cSample1, half3(0.30h, 0.55h, 0.15h));
                half cLum2 = dot(cSample2, half3(0.30h, 0.55h, 0.15h));
                half texCaustic = pow(saturate((min(cLum1, cLum2) * 0.55h + cLum1 * cLum2 * 0.85h) * 1.40h), 2.1h);
                half procCaustic = BTB_VoronoiCaustic(flowCoord * (_CausticScale * 1.75), t * 2.4);
                half causticWeb = saturate(texCaustic * 0.68h + procCaustic * 0.62h);

                // Per-pixel main light + shadows
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                half3 L = normalize(mainLight.direction);
                half sunVis = lerp(0.45h, 1.0h, mainLight.shadowAttenuation);

                // Domain-aware water body absorption palette
                half dim = saturate((half)_BTB_DomainDim);
                half4 shallowCol = lerp(_ShallowColor, half4(0.04h, 0.20h, 0.42h, _ShallowColor.a), dim);
                half4 deepCol    = lerp(_DeepColor,    half4(0.015h, 0.06h, 0.20h, _DeepColor.a), dim);
                half3 waterBody  = lerp(shallowCol.rgb, deepCol.rgb, depthT);

                // Subtle depth-guarded _CameraOpaqueTexture refraction (gracefully falls back when OpaqueTexture is off!)
                float2 refrOffset = ripple.xy * _RefractionStrength * saturate((float)waterDepth * 1.5);
                float2 refrUV = saturate(screenUV + refrOffset);
                float refrRawDepth = SampleSceneDepth(refrUV);
                float refrEyeDepth = LinearEyeDepth(refrRawDepth, _ZBufferParams);
                if (hasValidDepth && refrEyeDepth < IN.eyeDepth - 0.05)
                {
                    refrUV = screenUV;
                }
                half3 refractedScene = SampleSceneColor(refrUV);
                half hasOpaqueTex = saturate(dot(refractedScene, half3(1.0h, 1.0h, 1.0h)) * 10.0h);
                half shallowClear = (1.0h - depthT * 0.72h) * basinMask * hasOpaqueTex;
                half3 bodyCol = lerp(waterBody, refractedScene * lerp(half3(0.70h, 0.96h, 1.00h), deepCol.rgb * 1.6h, depthT), shallowClear * 0.52h);

                // Luminous animated caustics stronger in shallow sunlit water & dancing along jets
                half causticFade = lerp(0.85h, 1.0h - depthT * 0.55h, basinMask);
                half3 causticTint = lerp(_CausticColor.rgb, half3(0.30h, 0.72h, 1.00h), dim);
                bodyCol += causticTint * causticWeb * causticFade * (0.48h * sunVis + 0.16h);

                // 5-arg Forward+ Skybox/Probe reflection + Fresnel grazing sheen
                half3 R = reflect(-V, N);
                half3 envRefl = GlossyEnvironmentReflection(R, IN.positionWS, 0.07h, 1.0h, screenUV);
                envRefl = min(envRefl, half3(2.8h, 2.8h, 3.0h));
                half fresnel = pow(1.0h - saturate(dot(N, V)), _FresnelPower);
                half3 reflCol = lerp(envRefl, envRefl * half3(0.45h, 0.58h, 0.95h), dim);
                half3 col = lerp(bodyCol, reflCol * 1.05h + bodyCol * 0.25h, saturate(fresnel * 0.78h + 0.08h));

                // Crisp animated sparkling sun glints + silky directional sun highlight
                half3 H = SafeNormalize(L + V);
                half ndoth = saturate(dot(N, H));
                half silkySpec = pow(ndoth, 56.0h) * 0.55h;
                half sparkleWave = saturate(ripple.z * 1.35h + 0.35h);
                half sunGlint = pow(ndoth, 220.0h) * (1.8h + 2.2h * sparkleWave)
                              + smoothstep(0.88h, 0.98h, causticWeb * saturate(ndoth * 1.35h)) * 0.95h;
                col += mainLight.color * (silkySpec + sunGlint) * sunVis * (1.0h - dim * 0.78h);

                // Shimmering white rim/contact foam around fountain edges & along arched water jets
                half foamRipple = saturate(ripple.z * 0.65h + 0.55h);
                half contactFoam = hasValidDepth ? (1.0h - smoothstep(0.02, 0.34, waterDepth)) : 0.0h;
                contactFoam = smoothstep(0.28h, 0.72h, contactFoam * (0.65h + 0.55h * foamRipple + causticWeb * 0.35h));
                half jetFoam = (1.0h - basinMask) * smoothstep(0.50h, 0.88h, causticWeb * 0.65h + foamRipple * 0.45h) * 0.68h;
                half foamMask = saturate(max(contactFoam, jetFoam));
                half3 foamLit = _FoamColor.rgb * lerp(half3(0.24h, 0.34h, 0.58h), mainLight.color * 0.92h + SampleSH(N) * 0.25h, 1.0h - dim * 0.75h);
                col = lerp(col, foamLit, foamMask * 0.88h);

                // Atmospheric harmony
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.46h, 0.36h, _BTB_DomainDim);

                // Smooth alpha: transparent shallow rim -> richer sapphire depth -> opaque sparkling foam & Fresnel grazing
                half baseAlpha = lerp(shallowCol.a, deepCol.a, depthT);
                half alpha = saturate(max(baseAlpha, max(fresnel * 0.92h, foamMask * 0.95h)));
                // Keep soft feathery edges where water kisses stone
                if (hasValidDepth)
                {
                    alpha *= smoothstep(0.0, 0.045, waterDepth);
                }

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
