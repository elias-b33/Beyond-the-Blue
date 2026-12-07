Shader "BeyondTheBlue/SkyStoneArena"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painterly Stone Trim Map", 2D) = "white" {}
        [NoScaleOffset] _BumpMap ("Stone Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 1.5)) = 0.45
        [NoScaleOffset] _MaskMap ("Stone Mask Map", 2D) = "white" {}

        _StoneBaseColor ("Sunlit Ivory Travertine Base", Color) = (0.76, 0.78, 0.80, 1)
        _StoneLightColor ("Warm Cream Temple Slab", Color) = (0.91, 0.89, 0.83, 1)
        _StoneShadowColor ("Cool Sapphire-Slate Shadow", Color) = (0.40, 0.50, 0.72, 1)
        _CliffRockColor ("Underside Sky-Cliff Slate", Color) = (0.42, 0.52, 0.68, 1)
        _MossColor ("Sanctuary Rim Moss", Color) = (0.34, 0.64, 0.39, 1)
        _GoldTrimColor ("Inlaid Gleaming Brass Gold", Color) = (0.96, 0.79, 0.38, 1)
        [HDR] _RuneGlowColor ("Meridian Conduit Glow", Color) = (0.36, 1.65, 2.45, 1)
        _ArenaCenter ("Arena Center XZ", Vector) = (0, 0, 0.5, 0)
        _ArenaRadius ("Arena Deck Radius", Float) = 7.9
        _RunePulse ("Conduit Pulse Intensity", Range(0, 2)) = 0.78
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
                half _BumpScale;
                half4 _StoneBaseColor;
                half4 _StoneLightColor;
                half4 _StoneShadowColor;
                half4 _CliffRockColor;
                half4 _MossColor;
                half4 _GoldTrimColor;
                half4 _RuneGlowColor;
                float4 _ArenaCenter;
                float _ArenaRadius;
                half _RunePulse;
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

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.12);
                return frac(p.x * p.y);
            }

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

            // Anti-aliased crisp thin band via fwidth() — zero shimmering or chunky flat bands!
            half aaRing(float val, float center, float halfWidth)
            {
                float d = abs(val - center);
                float fw = max(fwidth(val) * 1.15, 0.0012);
                return 1.0h - smoothstep(halfWidth - fw, halfWidth + fw, d);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 nW = normalize(IN.normalWS);
                float3 tW = normalize(IN.tangentWS.xyz);
                float3 bW = normalize(cross(nW, tW) * IN.tangentWS.w);
                half topMask = smoothstep(0.68h, 0.92h, nW.y);

                // Sample painterly stone trim texture on UVs + gentle world-space travertine grain on floor
                float2 deckUV = (IN.positionWS.xz - _ArenaCenter.xz) * 0.145 + float2(0.5, 0.5);
                // Restrict deck tile sampling cleanly inside Band 0 (bottom warm travertine stone band of trim sheet)
                float2 floorBandUV = float2(frac(deckUV.x), 0.02 + frac(deckUV.y) * 0.20);
                float2 sampleUV = lerp(IN.uv, floorBandUV, topMask);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUV);
                half4 maskTex = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, sampleUV);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, sampleUV), _BumpScale);
                half3 N = normalize(half3(tW * normalTS.x + bW * normalTS.y + nW * normalTS.z));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Polar coordinates for ancient carved sanctuary astrolabe floor
                float2 rel = IN.positionWS.xz - _ArenaCenter.xz;
                float r = length(rel);
                float rn = r / max(0.1, _ArenaRadius);
                float ang = atan2(rel.y, rel.x);

                // Carved concentric temple flagstones (10 radial tiers, variable wedge count per ring!)
                float radialTier = floor(rn * 9.0);
                float ringFrac = frac(rn * 9.0);
                float segs = max(8.0, floor(6.0 + radialTier * 4.0));
                float angNorm = (ang + PI) / TWO_PI;
                float segId = floor(angNorm * segs + radialTier * 0.37);
                float segFrac = frac(angNorm * segs + radialTier * 0.37);
                float tileRand = hash21(float2(radialTier, segId));

                // Subtle carved flagstone mortar grooves (fwidth anti-aliased!)
                float fwR = max(fwidth(rn * 9.0) * 1.25, 0.015);
                float fwA = max(fwidth(angNorm * segs) * 1.25, 0.015);
                half mortarR = 1.0h - smoothstep(0.018, 0.018 + fwR, min(ringFrac, 1.0 - ringFrac));
                half mortarA = 1.0h - smoothstep(0.014, 0.014 + fwA, min(segFrac, 1.0 - segFrac));
                half mortar = saturate(max(mortarR, mortarA)) * topMask * step(0.08, rn);

                // Warm sunlit ivory/cream travertine palette (like Relink / TotK / Genshin Celestia!)
                half3 floorStone = lerp(_StoneBaseColor.rgb, _StoneLightColor.rgb, tileRand * 0.65h + 0.25h);
                floorStone *= lerp(half3(0.86h, 0.88h, 0.92h), half3(1.06h, 1.04h, 1.00h), baseTex.rgb);
                // Warm-cool mortar crevices
                floorStone = lerp(floorStone, _StoneShadowColor.rgb * 0.72h, mortar * 0.42h);
                // Subtle center medallion brightness boost
                floorStone *= lerp(1.08h, 0.96h, smoothstep(0.0, 0.85, rn));

                // Cliff/underside rock strata tint + mossy outer deck border
                half3 cliffStone = baseTex.rgb * _CliffRockColor.rgb * 1.18h;
                half3 stoneCol = lerp(cliffStone, floorStone, topMask);

                // Outer edge mossy cracks (blended via vertex color G + outer radius)
                half rimMoss = saturate(IN.color.g * 0.85h + smoothstep(0.84, 0.99, rn) * (0.35h + 0.45h * baseTex.g) * topMask);
                stoneCol = lerp(stoneCol, _MossColor.rgb * (0.82h + 0.32h * baseTex.g), rimMoss * 0.55h * topMask);

                // Delicate, refined gleaming brass meridian astrolabe inlays (thin & classy, NOT bulky!)
                half ring1 = aaRing(rn, 0.33, 0.0065);
                half ring1b = aaRing(rn, 0.355, 0.0028);
                half ring2 = aaRing(rn, 0.67, 0.0075);
                half ring2b = aaRing(rn, 0.698, 0.0030);
                half ring3 = aaRing(rn, 0.915, 0.0090);
                // Crisp compass rose ticks along outer ring + 8 slim radial meridians
                float spokeDist = abs(sin(ang * 4.0)) * rn;
                float fwSpoke = max(fwidth(spokeDist) * 1.2, 0.0014);
                half spokes = (1.0h - smoothstep(0.0045 - fwSpoke, 0.0045 + fwSpoke, spokeDist))
                            * step(0.14, rn) * step(rn, 0.915);
                half centerStar = aaRing(rn, 0.14, 0.0055);
                half goldMask = saturate(max(max(ring1, ring1b), max(max(ring2, ring2b), max(ring3, max(spokes, centerStar))))) * topMask;

                // Fine recessed luminous cyan meridian conduit channel
                half innerRuneRing = aaRing(rn, 0.505, 0.0048);
                float axisDist = abs(rel.x) / max(0.1, _ArenaRadius);
                float fwAxis = max(fwidth(axisDist) * 1.2, 0.0012);
                half northAxis = (1.0h - smoothstep(0.0038 - fwAxis, 0.0038 + fwAxis, axisDist))
                               * step(0.33, rn) * step(rn, 0.95) * step(0.0, rel.y);
                half conduit = saturate(max(innerRuneRing, northAxis)) * topMask;

                // Lighting: Real URP Soft Shadows + URP SSAO + Hemisphere GI + Additional Lights!
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(screenUV);

                half vAO = lerp(0.55h, 1.0h, saturate(IN.color.r));
                half combinedAO = vAO * lerp(0.72h, 1.0h, maskTex.g) * aoFactor.indirectAmbientOcclusion;

                half NdotL = dot(N, mainLight.direction);
                half litBand = smoothstep(0.02h, 0.30h, NdotL);
                // Crisp cast shadows from characters, pillars, and sanctuary trees!
                half shadowTerm = lerp(0.42h, 1.0h, mainLight.shadowAttenuation * aoFactor.directAmbientOcclusion);
                half celLit = saturate(lerp(0.28h, 1.0h, litBand) * shadowTerm);

                half3 shGI = SampleSH(N) * 0.45h;
                half3 shadowLight = lerp(_StoneShadowColor.rgb * 0.72h, shGI + _StoneShadowColor.rgb * 0.45h, 0.55h);
                half3 sunLight = mainLight.color * 0.96h + shGI * 0.30h;

                half3 stoneLit = stoneCol * lerp(shadowLight, sunLight, celLit);
                stoneLit *= lerp(half3(0.58h, 0.68h, 0.88h), half3(1.0h, 1.0h, 1.0h), combinedAO);

                // Gleaming metallic gold reflections + crisp sun specular for inlaid meridian lines!
                float3 R = reflect(-V, N);
                half3 skyRefl = lerp(half3(0.32h, 0.48h, 0.72h), half3(0.95h, 0.97h, 1.00h), smoothstep(-0.1h, 0.55h, R.y));
                half3 H = SafeNormalize(mainLight.direction + V);
                half specGold = pow(saturate(dot(N, H)), 72.0h) * shadowTerm;
                half3 goldLit = _GoldTrimColor.rgb * (skyRefl * lerp(0.62h, 1.18h, celLit)) + mainLight.color * _GoldTrimColor.rgb * specGold * 1.4h;

                half3 litCol = lerp(stoneLit, goldLit, goldMask * 0.94h);

                // Additional Forward+ point lights (4 Sky Braziers + VFX flashes!)
                litCol += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, lerp(stoneCol, _GoldTrimColor.rgb, goldMask), lerp(0.18h, 0.75h, goldMask));

                // Gently pulsing glowing cyan Meridian Conduit
                half pulse = 0.76h + 0.24h * sin(_Time.y * 2.1h + rn * 6.0h);
                litCol += _RuneGlowColor.rgb * conduit * pulse * _RunePulse;

                // Seamless lower cliff height fog into cloud sea below
                litCol = BTB_ApplyAtmosphericPerspective(litCol, IN.positionWS, V, 0.65h, 0.95h, _BTB_DomainDim);

                return half4(litCol, 1.0h);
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

            half4 ShadowPassFragment(Varyings IN) : SV_TARGET { return 0; }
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
