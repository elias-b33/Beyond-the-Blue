Shader "BeyondTheBlue/SkyStoneArena"
{
    Properties
    {
        _BaseMap ("PolyHaven Marble Tiles Albedo (2K)", 2D) = "white" {}
        _BumpMap ("PolyHaven Marble Tiles Normal (2K)", 2D) = "bump" {}
        _MaskMap ("PolyHaven Marble Tiles ARM (R=AO, G=Rough, B=Metal)", 2D) = "white" {}
        _BumpScale ("Stone Relief Normal Scale", Range(0, 2.0)) = 0.85
        _TileScale ("World Stone Tile Scale", Range(0.05, 1.0)) = 0.24

        _StoneBaseColor ("Cool Weathered Marble Base", Color) = (0.52, 0.57, 0.66, 1)
        _StoneLightColor ("Sunlit Warm Travertine Accent", Color) = (0.76, 0.74, 0.70, 1)
        _StoneShadowColor ("Deep Sapphire Shadow Floor", Color) = (0.20, 0.28, 0.48, 1)
        _CliffRockColor ("Outer Cliff Slate Color", Color) = (0.28, 0.36, 0.50, 1)
        _MossColor ("Outer Rim Moss Tint", Color) = (0.22, 0.48, 0.30, 1)
        _GoldTrimColor ("Antique Brushed Gold Meridian Inlay", Color) = (0.95, 0.74, 0.28, 1)
        [HDR] _RuneGlowColor ("Meridian Conduit Glow (HDR)", Color) = (0.30, 1.95, 3.00, 1)
        _ArenaRadius ("Arena Deck Radius", Float) = 8.05
        _RunePulse ("Meridian Pulse Intensity", Range(0, 2)) = 0.95
        _EnvReflectStrength ("Polished Marble & Gold IBL", Range(0, 2.5)) = 1.05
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
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half   _BumpScale;
                half   _TileScale;
                half4  _StoneBaseColor;
                half4  _StoneLightColor;
                half4  _StoneShadowColor;
                half4  _CliffRockColor;
                half4  _MossColor;
                half4  _GoldTrimColor;
                half4  _RuneGlowColor;
                half   _ArenaRadius;
                half   _RunePulse;
                half   _EnvReflectStrength;
            CBUFFER_END

            half hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half aaLine(float dist, float halfWidth)
            {
                float fw = max(fwidth(dist), 0.004);
                return 1.0h - smoothstep(halfWidth - fw, halfWidth + fw, abs(dist));
            }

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
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float2 p = IN.positionWS.xz - float2(0.0, 0.45);
                float r = length(p);
                float rNorm = r / max(0.1, _ArenaRadius);
                float angle = atan2(p.y, p.x);

                // Sample REAL 2K Poly Haven Marble Tiles seamlessly in World XZ!
                float2 tileUV = p * _TileScale;
                half3 marbleDiff = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, tileUV).rgb;
                half3 marbleArm = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, tileUV).rgb;
                half3 tN = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, tileUV), _BumpScale);

                half3 T = normalize(IN.tangentWS.xyz);
                half3 B = cross(N, T) * IN.tangentWS.w;
                N = normalize(T * tN.x + B * tN.y + N * tN.z);

                half texAO = lerp(0.50h, 1.0h, marbleArm.r);
                half roughness = saturate(marbleArm.g * 0.72h + 0.12h);

                // Subtle radial sanctuary value grading (rich medium slate-marble, slightly warmer toward inner compass!)
                half radialGrad = smoothstep(0.08h, 0.95h, rNorm);
                half3 stoneBase = lerp(_StoneLightColor.rgb, _StoneBaseColor.rgb, radialGrad);
                half3 albedo = stoneBase * lerp(half3(0.70h, 0.72h, 0.78h), marbleDiff * 1.18h, 0.85h) * texAO;

                // Subtle dark carved recessed concentric stone circles
                half groove = max(aaLine(rNorm - 0.34, 0.008), max(aaLine(rNorm - 0.62, 0.008), aaLine(rNorm - 0.88, 0.010)));
                albedo *= (1.0h - groove * 0.35h);

                // Crisp Antique Brushed Gold Astrolabe Meridian Rings & 8 Compass Spokes
                half goldOuter = aaLine(rNorm - 0.915, 0.015);
                half goldMid   = aaLine(rNorm - 0.625, 0.010);
                half goldInner = aaLine(rNorm - 0.345, 0.009);
                half goldHub   = aaLine(rNorm - 0.145, 0.007);
                half goldMask = max(max(goldOuter, goldMid), max(goldInner, goldHub));

                float spokeAngle = abs(frac(angle / (PI * 0.25) + 0.5) - 0.5) * (PI * 0.25) * r;
                half spokes = aaLine(spokeAngle, 0.052) * smoothstep(0.14, 0.17, rNorm) * (1.0 - smoothstep(0.89, 0.92, rNorm));
                goldMask = max(goldMask, spokes * 0.92h);

                // Glowing Cyan Meridian Energy Conduits inlaid inside the gold!
                half runeRing = aaLine(rNorm - 0.765, 0.007) + aaLine(rNorm - 0.480, 0.005) * 0.75h;
                half cardinalRay = (aaLine(p.x, 0.032) + aaLine(p.y, 0.032)) * smoothstep(0.15, 0.20, rNorm) * (1.0 - smoothstep(0.75, 0.78, rNorm));
                half runeMask = saturate(max(runeRing, cardinalRay * 0.78h));

                // Subtle moss near outer stone rim
                half mossEdge = smoothstep(0.86h, 0.99h, rNorm) * hash21(floor(p * 1.6));
                albedo = lerp(albedo, _MossColor.rgb, mossEdge * 0.24h);

                half isGold = saturate(goldMask * (1.0h - runeMask));
                albedo = lerp(albedo, _GoldTrimColor.rgb, isGold);
                half metallic = isGold * 0.92h;
                roughness = lerp(roughness, 0.24h, isGold);
                half smoothness = 1.0h - roughness;

                // Real URP SSAO + Cast Shadows (grounds every hero boot, boss glaive & gate column!)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half ssao = 1.0h;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);
                    ssao = aoFactor.indirectAmbientOcclusion;
                #endif
                half ao = texAO * lerp(0.42h, 1.0h, ssao);

                Light mainLight = GetMainLight(IN.shadowCoord);
                half3 L = normalize(mainLight.direction);
                half ndotl = saturate(dot(N, L));
                half litShadow = smoothstep(0.05h, 0.65h, ndotl) * mainLight.shadowAttenuation;

                // Deep rich sapphire shadows so cast shadows pop like WuWa / Honkai: Star Rail!
                half3 shadowCol = lerp(_StoneShadowColor.rgb, _StoneShadowColor.rgb * 0.45h, saturate(_BTB_DomainDim));
                half3 lightTerm = lerp(shadowCol, mainLight.color * 1.02h, litShadow);
                half3 col = albedo * (1.0h - metallic * 0.70h) * (lightTerm + SampleSH(N) * 0.18h) * ao;

                // Real Skybox IBL Specular Reflections across Polished Marble & Antique Gold (HDR-clamped!)
                half3 R = reflect(-V, N);
                half3 envSpec = GlossyEnvironmentReflection(R, roughness, ao);
                envSpec = min(envSpec / (1.0h + envSpec * 0.65h), half3(1.55h, 1.55h, 1.65h));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 4.0h);
                half3 F0 = lerp(half3(0.05h, 0.06h, 0.08h), _GoldTrimColor.rgb, metallic);
                col += envSpec * lerp(F0, half3(0.95h, 0.98h, 1.0h), fresnel * smoothness) * _EnvReflectStrength * lerp(0.65h, 1.45h, metallic);

                // Direct Sun Specular Sparkle on Gold Inlays & Polished Marble
                half3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), lerp(28.0h, 96.0h, isGold)) * lerp(0.24h, 1.65h, isGold) * litShadow;
                col += mainLight.color * lerp(half3(1.0h, 0.98h, 0.92h), _GoldTrimColor.rgb, isGold) * spec;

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
                        col += albedo * addLight.color * (addLight.distanceAttenuation * addLight.shadowAttenuation * addNdotL * 0.95h);
                    LIGHT_LOOP_END
                    #endif
                #endif

                // Pulsing Meridian Conduit Glow
                half pulse = (0.78h + 0.22h * sin(_Time.y * 2.4 - r * 0.55)) * _RunePulse * (1.0h + _BTB_DomainDim * 0.75h);
                col += _RuneGlowColor.rgb * runeMask * pulse;

                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.45h, 0.40h, _BTB_DomainDim);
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
