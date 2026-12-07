Shader "BeyondTheBlue/StylizedFoliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Painterly Leaf Cluster Alpha Map", 2D) = "white" {}
        _TopColor ("Sunlit Canopy / Tip Color", Color) = (0.58, 0.86, 0.44, 1)
        _BottomColor ("Cool Shadow Canopy / Base Color", Color) = (0.20, 0.46, 0.38, 1)
        _HighlightColor ("Sunlit Blossom / Tip Highlight", Color) = (1.00, 0.94, 0.68, 1)
        _BacklitColor ("Translucent Sun Backlight", Color) = (1.00, 0.92, 0.54, 1)
        _Cutoff ("Alpha Clip Threshold", Range(0.1, 0.9)) = 0.42
        _WindSpeed ("Wind Speed", Float) = 1.65
        _WindAmplitude ("Wind Sway Amplitude", Float) = 0.14
        _WindFreq ("Wind Spatial Frequency", Float) = 0.55
        _ColorReplace ("Biome Color Replace (0=Original, 1=Sakura Tint)", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _TopColor;
                half4  _BottomColor;
                half4  _HighlightColor;
                half4  _BacklitColor;
                half   _Cutoff;
                float  _WindSpeed;
                float  _WindAmplitude;
                float  _WindFreq;
                half   _ColorReplace;
            CBUFFER_END

            // Unified foliage wind displacement shared identically across ALL 4 passes!
            float3 ApplyFoliageWind(float3 posWS, half windWeight)
            {
                float phase = posWS.x * _WindFreq + posWS.z * _WindFreq * 0.7 + _Time.y * _WindSpeed;
                float gust = sin(phase) * 0.65 + sin(phase * 2.3 + 1.4) * 0.35;
                float flutter = cos(phase * 3.7 + posWS.y * 2.0) * 0.25;
                posWS.x += (gust + flutter) * _WindAmplitude * windWeight;
                posWS.z += (gust * 0.55 - flutter * 0.4) * _WindAmplitude * windWeight;
                return posWS;
            }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // R=wind weight, G=height gradient, B=variation
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWind(posWS, saturate(IN.color.r));
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                // Preserves Data-Transferred smooth canopy sphere normals from Blender
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                half3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                // Per-pixel 4-cascade shadow sampling with smooth shadow distance fade
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord, IN.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h));
                float3 L = normalize(mainLight.direction);

                // Sculptural Ghibli / WuWa Rinascita spherical canopy cel shading (0.26 shadow floor for rich emerald/sakura depth!)
                half NdotL = dot(N, L);
                half shadowTerm = lerp(0.26h, 1.0h, mainLight.shadowAttenuation);
                half celBand = smoothstep(-0.18h, 0.30h, NdotL) * shadowTerm;
                half tipBand = smoothstep(0.46h, 0.82h, NdotL) * shadowTerm;

                half heightGrad = saturate(IN.color.g);
                // Preserve hand-painted white/gold/sky-blue sanctuary blossoms cleanly (zero 1.45x over-multiplication!)
                half blossomMask = smoothstep(0.72h, 0.90h, min(tex.r, min(tex.g, tex.b)) + max(0.0h, tex.r - tex.g) * 0.5h);
                half3 leafTint = lerp(_BottomColor.rgb * 1.08h, _TopColor.rgb * 1.02h, heightGrad);
                half3 paintedLeaf = tex.rgb * lerp(leafTint, half3(1.0h, 1.0h, 1.0h), 0.44h);

                // Biome recolor (e.g. vivid Honkai Sakura rose-pink canopy) preserving painterly brush luminance
                half leafLuma = saturate(dot(tex.rgb, half3(0.28h, 0.58h, 0.14h)) * 1.32h + 0.12h);
                half3 biomeLeaf = lerp(_BottomColor.rgb, _TopColor.rgb, saturate(heightGrad * 0.72h + leafLuma * 0.35h)) * lerp(0.76h, 1.12h, leafLuma);
                paintedLeaf = lerp(paintedLeaf, biomeLeaf, _ColorReplace);
                half3 blossomCol = lerp(tex.rgb * 1.05h, _HighlightColor.rgb * 1.02h, _ColorReplace * 0.72h);
                half3 baseCol = lerp(paintedLeaf, blossomCol, blossomMask);
                baseCol = lerp(baseCol, _HighlightColor.rgb, saturate(tipBand * 0.24h + IN.color.b * 0.10h) * (1.0h - blossomMask));

                half3 shGI = SampleSH(N) * 0.20h;

                // True Linear-space anime shadow tints:
                // Emerald trees -> cool turquoise-cerulean (0.12, 0.28, 0.44); Sakura trees -> rich rose-plum (0.32, 0.16, 0.36)
                half3 shadowTint = lerp(half3(0.12h, 0.28h, 0.44h), half3(0.32h, 0.16h, 0.36h), _ColorReplace);
                shadowTint = lerp(shadowTint, shadowTint * 0.42h, saturate((half)_BTB_DomainDim));
                half3 litColor = mainLight.color * 0.96h + shGI * 0.30h;
                half3 col = baseCol * lerp(shadowTint + shGI * 0.36h, litColor, celBand);

                // Shadow-gated golden sunlit backlit leaf translucency!
                half backlit = pow(saturate(dot(V, -L)), 2.6h) * (0.45h + 0.55h * heightGrad) * lerp(0.22h, 1.0h, mainLight.shadowAttenuation);
                col += _BacklitColor.rgb * backlit * 0.34h * lerp(1.0h, 0.18h, saturate((half)_BTB_DomainDim));

                // Additional cel lights (Crystal Braziers & Combat VFX softly kissing foliage!)
                col += BTB_ComputeAdditionalCelLights(IN.positionWS, N, V, screenUV, baseCol, 0.12h) * 0.75h;

                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.68h, 0.55h, _BTB_DomainDim);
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
            Cull Off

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
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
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
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWind(posWS, saturate(IN.color.r));
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, lightDirWS)));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(a - _Cutoff);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWind(posWS, saturate(IN.color.r));
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half DepthFrag(Varyings IN) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthNormalsVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyFoliageWind(posWS, saturate(IN.color.r));
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            void DepthNormalsFrag(
                Varyings IN,
                half facing : VFACE,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);

                half faceSign = facing >= 0.0h ? 1.0h : -1.0h;
                float3 normalWS = NormalizeNormalPerPixel(IN.normalWS) * faceSign;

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
}
