Shader "BeyondTheBlue/SlashDistortion"
{
    Properties
    {
        _MainTex ("Crescent Shape Mask (R=Body, G=Core)", 2D) = "white" {}
        _NoiseTex ("Voronoi Heat Distortion Noise", 2D) = "gray" {}
        _DistortStrength ("Screen Refraction Strength", Range(0.0, 0.08)) = 0.024
        _ChromaticSplit ("Heat-Haze Chromatic Split", Range(0.0, 0.015)) = 0.003
        _ScrollSpeed ("Noise Scroll (XY=Noise, ZW=Main)", Vector) = (-2.2, 0.35, 0.0, 0.0)
        _NoiseTiling ("Noise UV Tiling (XY)", Vector) = (2.4, 1.4, 0.0, 0.0)
        _ErosionAmount ("Voronoi Dissolve Erosion", Range(0.0, 1.15)) = 0.14
        _UseSweep ("Use Directional Sweep (0/1)", Float) = 1.0
        _SweepProgress ("Sweep Head Progress", Range(-0.2, 1.8)) = 1.10
        _SweepTail ("Sweep Tail Cut", Range(-0.5, 1.3)) = -0.15
        _SoftDepth ("Depth Intersection Softness", Range(0.0, 2.0)) = 0.35
        _EdgeRimTint ("Subtle Heat Highlight Tint", Color) = (1.12, 1.06, 1.00, 1.0)
        _Alpha ("Master Distortion Intensity", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+70"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashDistortionForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float3 normalVS   : TEXCOORD2;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half   _DistortStrength;
                half   _ChromaticSplit;
                float4 _ScrollSpeed;
                float4 _NoiseTiling;
                half   _ErosionAmount;
                half   _UseSweep;
                half   _SweepProgress;
                half   _SweepTail;
                half   _SoftDepth;
                half4  _EdgeRimTint;
                half   _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uvMain = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.viewDepth = -pos.positionVS.z;
                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.normalVS = TransformWorldToViewDir(nWS, true);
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
                half4 maskSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uvMain + _ScrollSpeed.zw * t);

                // Smooth boundary taper prevents any rectangular UV seam
                half edgeFadeU = smoothstep(0.0h, 0.14h, (half)IN.uvMain.x) * (1.0h - smoothstep(0.86h, 1.0h, (half)IN.uvMain.x));
                half edgeFadeV = smoothstep(0.0h, 0.18h, (half)IN.uvMain.y) * (1.0h - smoothstep(0.84h, 1.0h, (half)IN.uvMain.y));

                half sweepMask = 1.0h;
                if (_UseSweep > 0.5h)
                {
                    half u = (half)IN.uvMain.x;
                    half head = 1.0h - smoothstep(_SweepProgress - 0.18h, _SweepProgress, u);
                    half tail = smoothstep(_SweepTail, _SweepTail + 0.30h, u);
                    sweepMask = saturate(head * tail);
                }

                half shape = maskSample.r * edgeFadeU * edgeFadeV * sweepMask * IN.color.a;
                half erode = smoothstep(_ErosionAmount, _ErosionAmount + 0.28h, shape * (0.55h + 0.70h * noiseSample.r));
                half softMask = saturate(erode * _Alpha);
                clip(softMask - 0.008h);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                // Guard depth softness
                half depthFade = 1.0h;
                if (_SoftDepth > 0.01h)
                {
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    if (sceneEye > 0.05 && sceneEye < (_ProjectionParams.z * 0.999))
                    {
                        depthFade = saturate((half)((sceneEye - IN.viewDepth) / _SoftDepth));
                    }
                }

                // Combine crescent directional tangent + view-space normal + Voronoi gradient for clean air-shock refraction
                float2 noiseDir = (noiseSample.rg - 0.5) * 2.0;
                float2 crescentDir = float2(cos(IN.uvMain.x * 3.14159), sin(IN.uvMain.y * 3.14159 - 1.57079));
                float2 warpDir = normalize(noiseDir * 0.65 + crescentDir * 0.45 + IN.normalVS.xy * 0.35 + float2(1e-4, 1e-4));
                float2 offset = warpDir * (_DistortStrength * softMask * depthFade);

                float2 uvG = clamp(screenUV + offset, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 split = warpDir * (_ChromaticSplit * softMask);
                float2 uvR = clamp(uvG + split, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvB = clamp(uvG - split, float2(0.002, 0.002), float2(0.998, 0.998));

                half3 baseScene = SampleSceneColor(screenUV);
                half hasOpaque = saturate(dot(baseScene, half3(1.0h, 1.0h, 1.0h)) * 12.0h);

                half r = SampleSceneColor(uvR).r;
                half g = SampleSceneColor(uvG).g;
                half b = SampleSceneColor(uvB).b;
                half3 warpedScene = half3(r, g, b);

                // Subtle heat shimmer lift along core wave without dark seams
                half coreWave = saturate(maskSample.g * softMask);
                half3 finalCol = warpedScene * lerp(half3(1.0h, 1.0h, 1.0h), _EdgeRimTint.rgb, coreWave * 0.25h);

                half finalAlpha = saturate(softMask * depthFade * hasOpaque);
                clip(finalAlpha - 0.008h);
                return half4(finalCol, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
