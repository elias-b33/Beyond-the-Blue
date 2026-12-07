Shader "BeyondTheBlue/ErosionSlashVFX"
{
    Properties
    {
        _MainTex ("Shape Mask (R=Body, G=Core, B=Spark)", 2D) = "white" {}
        _NoiseTex ("Voronoi Erosion Noise (R=Cells, G=Streaks, B=Wisps)", 2D) = "white" {}

        [HDR] _RimDarkColor ("Deep Saturated Outer Edge (HDR - No Black Halo)", Color) = (1.65, 0.14, 0.03, 1)
        [HDR] _OuterColor ("Outer Saturated Jewel Color (HDR)", Color) = (3.6, 0.22, 0.02, 1)
        [HDR] _MidColor ("Mid-Body Saturated Hue (HDR)", Color) = (3.8, 0.85, 0.08, 1)
        [HDR] _CoreColor ("White-Hot Razor Core (HDR)", Color) = (4.6, 4.35, 3.85, 1)
        [HDR] _BurnEdgeColor ("Dissolve Molten Burn Edge (HDR)", Color) = (4.0, 0.65, 0.06, 1)

        _CoreThreshold ("White-Hot Core Threshold", Range(0.55, 0.95)) = 0.80
        _CoreScale ("Mask Core Intensity Scale", Range(0.2, 1.5)) = 0.65
        _CylinderFresnel ("Cylinder Volumetric Edge Fade", Range(0, 4)) = 0.0
        _IridescentStrength ("5-Star Prismatic Iridescence", Range(0, 1)) = 0.0

        _ScrollSpeed ("Noise Scroll (XY=Noise, ZW=Main)", Vector) = (-1.6, 0.15, 0.0, 0.0)
        _NoiseTiling ("Noise UV Tiling (XY)", Vector) = (2.4, 1.35, 0, 0)
        _DistortStrength ("UV Flame Distortion", Range(0, 0.25)) = 0.055

        _ErosionAmount ("Voronoi Alpha Erosion (0=Solid, 1=Gone)", Range(0, 1.15)) = 0.18
        _ErosionSharpness ("Cel Edge Sharpness", Range(0.01, 0.35)) = 0.06
        _BurnWidth ("Molten Burn Edge Width", Range(0.0, 0.35)) = 0.14

        _UseSweep ("Use Directional Sweep (0/1)", Float) = 0
        _SweepProgress ("Sweep Head Progress", Range(-0.2, 1.8)) = 1.05
        _SweepTail ("Sweep Tail Cut", Range(-0.5, 1.3)) = -0.10

        _SoftDepth ("Depth Intersection Softness", Range(0.0, 2.5)) = 0.55
        _Alpha ("Master Opacity", Range(0, 1)) = 1.0

        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ErosionSlashForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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
                float2 uvMain     : TEXCOORD0;
                float  viewDepth  : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4  _RimDarkColor;
                half4  _OuterColor;
                half4  _MidColor;
                half4  _CoreColor;
                half4  _BurnEdgeColor;
                half   _CoreThreshold;
                half   _CoreScale;
                half   _CylinderFresnel;
                half   _IridescentStrength;
                float4 _ScrollSpeed;
                float4 _NoiseTiling;
                half   _DistortStrength;
                half   _ErosionAmount;
                half   _ErosionSharpness;
                half   _BurnWidth;
                half   _UseSweep;
                half   _SweepProgress;
                half   _SweepTail;
                half   _SoftDepth;
                half   _Alpha;
                half   _SrcBlend;
                half   _DstBlend;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uvMain = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.viewDepth = -pos.positionVS.z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float t = _Time.y;
                float2 noiseUV = IN.uvMain * _NoiseTiling.xy + _ScrollSpeed.xy * t;
                half4 noiseSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV);
                half4 noiseFine = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV * 1.85 + float2(-t * 0.45, t * 0.25));

                // Flame / plasma UV distortion driven by Voronoi wisps
                float2 mainUV = IN.uvMain + _ScrollSpeed.zw * t + (noiseSample.rg - 0.5h) * _DistortStrength;
                half4 maskSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUV);

                // View/Normal volumetric Fresnel (kills cardboard-tube cylinder edges!)
                float3 N = SafeNormalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half ndotv = saturate((half)abs(dot(N, V)));
                half cylFade = 1.0h;
                if (_CylinderFresnel > 0.01h)
                {
                    cylFade = pow(ndotv, _CylinderFresnel);
                }

                // Directional razor slash sweep along UV.x
                half sweepMask = 1.0h;
                half leadingTipBoost = 0.0h;
                if (_UseSweep > 0.5h)
                {
                    half u = (half)IN.uvMain.x;
                    half head = 1.0h - smoothstep(_SweepProgress - 0.14h, _SweepProgress, u);
                    half tail = smoothstep(_SweepTail, _SweepTail + 0.26h, u);
                    sweepMask = saturate(head * tail);
                    leadingTipBoost = saturate(1.0h - abs(u - (_SweepProgress - 0.07h)) * 9.5h) * sweepMask;
                }

                // Combine primary shape silhouette + vertex fade + sweep + Voronoi erosion noise
                half shape = maskSample.r * IN.color.a * sweepMask;
                half erodeField = lerp(noiseSample.r, noiseSample.g, 0.42h) * 0.72h + noiseFine.b * 0.28h;
                half energyVal = shape * (0.48h + 0.76h * erodeField);

                // Crisp cel-eroded Sakuga silhouette cutout
                half sharp = max(0.015h, _ErosionSharpness);
                half edgeDelta = energyVal - _ErosionAmount;
                half alpha = smoothstep(0.0h, sharp, edgeDelta);

                // Molten burn frontier sitting cleanly inside the outer flame silhouette
                half burnW = max(0.02h, _BurnWidth);
                half burnStart = sharp * 0.85h;
                half burnBand = smoothstep(burnStart * 0.65h, burnStart, edgeDelta)
                              * (1.0h - smoothstep(burnStart + burnW * 0.42h, burnStart + burnW, edgeDelta));

                // Strictly confined incandescent white-hot core (<= 15% area — zero flat white/yellow flooding!)
                half coreTex = max(maskSample.g, maskSample.b * 0.84h);
                half coreSignal = saturate(coreTex * (_CoreScale * 1.44h) + leadingTipBoost * 0.32h)
                                * (0.76h + 0.36h * erodeField)
                                * smoothstep(0.16h, 0.56h, shape);
                half coreLo = saturate(_CoreThreshold - 0.08h);
                half coreHi = saturate(_CoreThreshold + 0.15h);
                half coreMask = smoothstep(coreLo, coreHi, coreSignal);

                half3 outerCol = _OuterColor.rgb;
                half3 midCol = _MidColor.rgb;
                half3 burnCol = _BurnEdgeColor.rgb;
                half3 rimCol = max(_RimDarkColor.rgb, outerCol * 0.38h);

                // Optional HSR-style 5-Star Prismatic Iridescence (distinct jewel Gold -> Hot Rose-Magenta -> Electric-Cyan bands!)
                half preCoreMix = 0.68h;
                if (_IridescentStrength > 0.01h)
                {
                    half fresnel = pow(1.0h - ndotv, 1.45h);
                    half phase = (half)(IN.uvMain.x * 1.65 + IN.uvMain.y * 0.65 - t * 0.35)
                               + fresnel * 0.72h + erodeField * 0.20h;

                    // Winner-take-all sharpened jewel bands tuned for ACES Filmic chroma preservation (zero flat white clipping!)
                    half3 prismGold    = half3(1.85h, 0.88h, 0.03h);
                    half3 prismMagenta = half3(1.82h, 0.07h, 1.15h);
                    half3 prismCyan    = half3(0.04h, 1.18h, 1.92h);

                    half w0 = pow(saturate(0.5h + 0.5h * cos(6.28318h * (phase + 0.00h))), 3.8h);
                    half w1 = pow(saturate(0.5h + 0.5h * cos(6.28318h * (phase - 0.3333h))), 3.8h);
                    half w2 = pow(saturate(0.5h + 0.5h * cos(6.28318h * (phase - 0.6666h))), 3.8h);
                    half3 prismOuter = (prismGold * w0 + prismMagenta * w1 + prismCyan * w2) / max(0.001h, w0 + w1 + w2);

                    half m0 = pow(saturate(0.5h + 0.5h * cos(6.28318h * (phase + 0.16h))), 3.2h);
                    half m1 = pow(saturate(0.5h + 0.5h * cos(6.28318h * (phase - 0.1733h))), 3.2h);
                    half m2 = pow(saturate(0.5h + 0.5h * cos(6.28318h * (phase - 0.5066h))), 3.2h);
                    half3 prismMid = (prismGold * m0 + prismMagenta * m1 + prismCyan * m2) / max(0.001h, m0 + m1 + m2) * 1.12h;

                    outerCol = lerp(outerCol, prismOuter, _IridescentStrength);
                    midCol   = lerp(midCol,   prismMid,   _IridescentStrength);
                    burnCol  = lerp(burnCol,  prismMid * 1.04h, _IridescentStrength * 0.90h);
                    rimCol   = lerp(rimCol,   prismOuter * 0.52h, _IridescentStrength);
                    coreMask = pow(coreMask, lerp(1.0h, 2.2h, _IridescentStrength)) * lerp(1.0h, 0.42h, _IridescentStrength);
                    preCoreMix = lerp(0.68h, 0.18h, _IridescentStrength);
                }

                // 4-Stop Smooth Saturated Sakuga Hue Walk (ZERO muddy black/charcoal outer halos!):
                // Deep Saturated Edge -> Jewel Outer (e.g. Ruby-Crimson) -> Vibrant Mid (Tangerine)
                // -> Lemon-Gold Pre-Core Bridge -> Incandescent White Core (<= 15%)!
                half bodyGrad = smoothstep(sharp * 0.20h, sharp + 0.36h, edgeDelta);
                half midGrad = smoothstep(0.24h, 0.72h, saturate(shape * 0.50h + coreTex * 0.72h + erodeField * 0.22h));
                half preCoreGrad = smoothstep(saturate(coreLo - 0.16h), saturate(coreLo + 0.04h), coreSignal);

                half3 col = lerp(rimCol, outerCol, bodyGrad);
                col = lerp(col, midCol, midGrad);
                col = lerp(col, burnCol, saturate(burnBand * 0.82h));
                half3 preCoreBridge = lerp(midCol, _CoreColor.rgb, 0.46h);
                col = lerp(col, preCoreBridge, preCoreGrad * preCoreMix);
                col = lerp(col, _CoreColor.rgb, coreMask);

                // Soft scene-depth fade guarded cleanly against unbound/invalid depth textures
                half depthFade = 1.0h;
                if (_SoftDepth > 0.01h)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    if (sceneEye > 0.05 && sceneEye < (_ProjectionParams.z * 0.999))
                    {
                        depthFade = saturate((half)((sceneEye - IN.viewDepth) / _SoftDepth));
                    }
                }

                half finalAlpha = saturate(alpha * _Alpha * depthFade * cylFade);
                clip(finalAlpha - 0.008h);
                return half4(col * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
