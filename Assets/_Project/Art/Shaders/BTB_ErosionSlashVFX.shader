Shader "BeyondTheBlue/ErosionSlashVFX"
{
    Properties
    {
        _MainTex ("Shape Mask (R=Body, G=Core, B=Spark)", 2D) = "white" {}
        _NoiseTex ("Voronoi Erosion Noise (R=Cells, G=Streaks, B=Wisps)", 2D) = "white" {}
        _RimDarkColor ("Deep Chromatic Outline Rim (Daylight Contrast)", Color) = (0.35, 0.05, 0.04, 1)
        [HDR] _OuterColor ("Outer Energy Glow (HDR)", Color) = (3.4, 1.15, 0.16, 1)
        [HDR] _CoreColor ("White-Hot Razor Core (HDR)", Color) = (4.2, 3.9, 3.4, 1)
        [HDR] _BurnEdgeColor ("Dissolve Molten Burn Edge (HDR)", Color) = (3.8, 0.72, 0.12, 1)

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
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uvMain     : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  viewDepth  : TEXCOORD2;
                half4  color      : COLOR;
            };

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4  _RimDarkColor;
                half4  _OuterColor;
                half4  _CoreColor;
                half4  _BurnEdgeColor;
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
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uvMain = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.screenPos = ComputeScreenPos(pos.positionCS);
                OUT.viewDepth = -pos.positionVS.z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 noiseUV = IN.uvMain * _NoiseTiling.xy + _ScrollSpeed.xy * t;
                half4 noiseSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV);
                half4 noiseFine = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV * 1.85h + float2(-t * 0.45, t * 0.25));

                // Subtle flame/plasma UV distortion driven by Voronoi wisps
                float2 mainUV = IN.uvMain + _ScrollSpeed.zw * t + (noiseSample.rg - 0.5h) * _DistortStrength;
                half4 maskSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUV);

                // Directional razor slash sweep along UV.x
                half sweepMask = 1.0h;
                half leadingTipBoost = 0.0h;
                if (_UseSweep > 0.5h)
                {
                    half u = IN.uvMain.x;
                    half head = 1.0h - smoothstep(_SweepProgress - 0.14h, _SweepProgress, u);
                    half tail = smoothstep(_SweepTail, _SweepTail + 0.26h, u);
                    sweepMask = saturate(head * tail);
                    // Blazing leading crescent edge right at sweep frontier!
                    leadingTipBoost = saturate(1.0h - abs(u - (_SweepProgress - 0.08h)) * 8.0h) * sweepMask;
                }

                // Combine primary shape silhouette + vertex fade + sweep + Voronoi erosion noise
                half shape = maskSample.r * IN.color.a * sweepMask;
                half erodeField = lerp(noiseSample.r, noiseSample.g, 0.42h) * 0.72h + noiseFine.b * 0.28h;
                half energyVal = shape * (0.48h + 0.76h * erodeField);

                // Ultra-crisp cel-eroded anime silhouette cutout!
                half sharp = max(0.015h, _ErosionSharpness);
                half alpha = smoothstep(_ErosionAmount, _ErosionAmount + sharp, energyVal);

                // Molten glowing burn border right along the Voronoi dissolution frontier!
                half burnBand = smoothstep(_ErosionAmount, _ErosionAmount + sharp, energyVal)
                              * (1.0h - smoothstep(_ErosionAmount + sharp, _ErosionAmount + sharp + _BurnWidth, energyVal));

                // Deep chromatic ink rim around the outer edge so VFX pops razor-sharp against bright sunlit sky!
                half rimBand = smoothstep(_ErosionAmount, _ErosionAmount + sharp * 1.8h, energyVal)
                             * (1.0h - smoothstep(_ErosionAmount + sharp * 1.4h, _ErosionAmount + sharp * 3.8h, energyVal));

                // Multi-band anime energy ramp: Deep Chromatic Rim -> Vibrant HDR Outer -> White-Hot Spine Core!
                half coreMask = saturate(maskSample.g * 1.18h + maskSample.b * 0.85h + leadingTipBoost * 0.75h);
                coreMask = smoothstep(0.28h, 0.76h, coreMask * (0.65h + 0.55h * erodeField));

                half3 col = lerp(_RimDarkColor.rgb, _OuterColor.rgb, smoothstep(0.08h, 0.46h, energyVal - _ErosionAmount));
                col = lerp(col, _BurnEdgeColor.rgb, saturate(burnBand * 0.85h));
                col = lerp(col, _CoreColor.rgb, coreMask);
                // Re-inject subtle deep outline punch right on the outermost rim silhouette for daylight readability!
                col = lerp(col, _RimDarkColor.rgb * 1.15h, rimBand * 0.45h * (1.0h - coreMask));

                // Soft scene-depth fade so ground/pillar intersections never hard-clip!
                half depthFade = 1.0h;
                if (_SoftDepth > 0.01h)
                {
                    float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    depthFade = saturate((sceneEye - IN.viewDepth) / _SoftDepth);
                }

                half finalAlpha = saturate(alpha * _Alpha * depthFade);
                clip(finalAlpha - 0.012h);
                return half4(col * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
