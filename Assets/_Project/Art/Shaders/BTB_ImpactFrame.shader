Shader "BeyondTheBlue/ImpactFrame"
{
    Properties
    {
        _Intensity ("Impact Frame Intensity", Range(0.0, 1.0)) = 0.0
        _Mode ("Impact Beat Mode (0=Ink White-Gold, 1=Inverted Crimson-Gold)", Float) = 0.0
        _FocalUV ("Impact Focal Screen UV (XY)", Vector) = (0.5, 0.5, 0.0, 0.0)
        _Threshold ("Silhouette Luminance Cut Threshold", Range(0.05, 0.95)) = 0.36
        _SpeedlineDensity ("Radial Manga Speedline Count", Range(12.0, 120.0)) = 56.0
        _SpeedlineInner ("Speedline Inner Clear Radius", Range(0.05, 0.65)) = 0.19
        _InkBlackColor ("Beat A Pitch Ink Color", Color) = (0.0235, 0.0235, 0.0471, 1.0)
        [HDR] _InkLightColor ("Beat A White-Gold Flash Color", Color) = (1.0, 0.9725, 0.8627, 1.0)
        _InvertDarkColor ("Beat B Crimson-Obsidian Color", Color) = (0.12, 0.012, 0.022, 1.0)
        [HDR] _InvertLightColor ("Beat B Molten Gold Color", Color) = (1.0, 0.7216, 0.1882, 1.0)
        _TimeSeed ("Frame Variation Seed", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Overlay-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeImpactFrameOverlay"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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

            CBUFFER_START(UnityPerMaterial)
                half   _Intensity;
                half   _Mode;
                float4 _FocalUV;
                half   _Threshold;
                half   _SpeedlineDensity;
                half   _SpeedlineInner;
                half4  _InkBlackColor;
                half4  _InkLightColor;
                half4  _InvertDarkColor;
                half4  _InvertLightColor;
                float  _TimeSeed;
            CBUFFER_END

            float BTB_ImpactHash(float n)
            {
                return frac(sin(n * 127.1 + _TimeSeed * 31.7) * 43758.5453);
            }

            half BTB_SampleToneMappedLuma(float2 uv)
            {
                half3 c = SampleSceneColor(clamp(uv, float2(0.001, 0.001), float2(0.999, 0.999)));
                half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                // Reinhard compress HDR luminance cleanly into [0, 1]
                return lum / (1.0h + lum);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                clip(_Intensity - 0.004h);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float2 texel = float2(2.2 / max(1.0, _ScreenParams.x), 2.2 / max(1.0, _ScreenParams.y));

                // Sample scene luminance + 4-tap silhouette contrast for razor Sakuga ink contours
                half lumC = BTB_SampleToneMappedLuma(screenUV);
                half lumL = BTB_SampleToneMappedLuma(screenUV - float2(texel.x, 0.0));
                half lumR = BTB_SampleToneMappedLuma(screenUV + float2(texel.x, 0.0));
                half lumD = BTB_SampleToneMappedLuma(screenUV - float2(0.0, texel.y));
                half lumU = BTB_SampleToneMappedLuma(screenUV + float2(0.0, texel.y));

                half edgeGrad = abs(lumR - lumL) + abs(lumU - lumD);
                half silhouetteInk = smoothstep(0.11h, 0.24h, edgeGrad);

                // Aspect-corrected radial vector from impact focal point
                float2 focal = _FocalUV.xy;
                float2 delta = screenUV - focal;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 deltaCorr = float2(delta.x * aspect, delta.y);
                float dist = length(deltaCorr);
                float angle = atan2(deltaCorr.y, deltaCorr.x);

                // Layered jagged anime radial manga speedlines converging on _FocalUV
                float normAngle = (angle + 3.14159265) / 6.28318530;
                float sectorA = floor(normAngle * _SpeedlineDensity);
                float localA = frac(normAngle * _SpeedlineDensity);
                float rndA = BTB_ImpactHash(sectorA);
                float widthA = lerp(0.08, 0.42, rndA);
                float startDistA = _SpeedlineInner * lerp(0.75, 1.55, BTB_ImpactHash(sectorA + 19.3));
                half rayA = step(abs(localA - 0.5), widthA * 0.5) * smoothstep(startDistA, startDistA + 0.16, dist);

                float sectorB = floor(normAngle * (_SpeedlineDensity * 2.15) + 7.3);
                float localB = frac(normAngle * (_SpeedlineDensity * 2.15) + 7.3);
                float rndB = BTB_ImpactHash(sectorB + 53.1);
                half rayB = step(abs(localB - 0.5), 0.16 * rndB) * smoothstep(_SpeedlineInner * 1.15, _SpeedlineInner + 0.30, dist);

                // Crisp anime impact cross-star right at the contact point
                half impactFlash = (half)(exp(-dist * 9.5)
                                 + exp(-abs(deltaCorr.y) * 58.0) * exp(-abs(deltaCorr.x) * 3.2) * 0.85
                                 + exp(-abs(deltaCorr.x) * 58.0) * exp(-abs(deltaCorr.y) * 3.2) * 0.72);
                impactFlash = saturate(impactFlash);

                // Razor monochrome threshold cut
                half bwCut = smoothstep(_Threshold - 0.035h, _Threshold + 0.035h, lumC);

                // Outer vignette dark framing pushes viewer's eye straight into the impact silhouette
                half edgeVignette = smoothstep(0.45h, 1.18h, (half)dist);

                half3 impactCol;
                if (_Mode < 0.5h)
                {
                    // BEAT A (0..22ms): Pitch ink (#06060C) vs Blazing White-Gold (#FFF8DC) + crisp radial speedlines
                    half maskA = bwCut;
                    maskA = lerp(maskA, 0.0h, silhouetteInk * 0.88h);
                    maskA = lerp(maskA, 0.0h, edgeVignette * 0.55h);
                    // Alternating stark white-gold and pitch-ink speedlines
                    half brightRay = rayA * step(0.42, rndA);
                    half darkRay = rayA * (1.0h - step(0.42, rndA)) + rayB * 0.65h;
                    maskA = saturate(maskA + brightRay * 0.92h + impactFlash * 0.95h - darkRay * 0.78h);
                    impactCol = lerp(_InkBlackColor.rgb, _InkLightColor.rgb, maskA);
                }
                else
                {
                    // BEAT B (22..48ms): INVERTED Crimson-Obsidian vs Incandescent Molten Gold (#FFB830) snap!
                    half maskB = 1.0h - bwCut;
                    maskB = saturate(maskB + silhouetteInk * 0.90h);
                    half moltenRay = rayA * step(0.36, rndA) + rayB * 0.55h;
                    half obsidianRay = rayA * (1.0h - step(0.36, rndA));
                    maskB = saturate(maskB + moltenRay * 0.88h + impactFlash * 0.98h - obsidianRay * 0.75h - edgeVignette * 0.35h);
                    impactCol = lerp(_InvertDarkColor.rgb, _InvertLightColor.rgb, maskB);
                }

                return half4(impactCol, saturate(_Intensity));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
