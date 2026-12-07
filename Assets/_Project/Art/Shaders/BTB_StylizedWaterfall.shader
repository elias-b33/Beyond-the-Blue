Shader "BeyondTheBlue/StylizedWaterfall"
{
    Properties
    {
        _FlowMap ("Cloud/Foam Noise Map", 2D) = "gray" {}
        _DeepWaterColor ("Deep Azure Cascade", Color) = (0.14, 0.56, 0.88, 1)
        _MidWaterColor ("Luminous Turquoise Water", Color) = (0.34, 0.82, 0.96, 1)
        [HDR] _FoamColor ("Sunlit Cel Foam Crest", Color) = (1.15, 1.18, 1.22, 1)
        _FlowSpeed ("Cascade Fall Speed", Float) = 1.45
        _SoftDepth ("Bottom Mist Soft Depth (m)", Float) = 3.2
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
            Name "StylizedWaterfall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_FlowMap); SAMPLER(sampler_FlowMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _FlowMap_ST;
                half4 _DeepWaterColor;
                half4 _MidWaterColor;
                half4 _FoamColor;
                float _FlowSpeed;
                float _SoftDepth;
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
                float2 uv         : TEXCOORD1;
                float  eyeDepth   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                // Gentle billow in falling water ribbon
                posWS.x += sin(_Time.y * 3.5 - IN.uv.y * 8.0) * 0.045 * (1.0 - IN.uv.y);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                // UV.y = 1 at top spillway lip, 0 at bottom cloud mist plunge
                float2 uvA = float2(IN.uv.x * 2.2, IN.uv.y * 3.0 + _Time.y * _FlowSpeed);
                float2 uvB = float2(IN.uv.x * 3.8 + 0.35, IN.uv.y * 4.5 + _Time.y * (_FlowSpeed * 1.45));
                half nA = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, uvA).r;
                half nB = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, uvB).g;
                half streak = saturate(nA * 0.62h + nB * 0.38h);

                // Side edge foam + top spillway foam lip + bottom cloud-plunge mist foam!
                half sideEdge = 1.0h - smoothstep(0.06h, 0.24h, min(IN.uv.x, 1.0h - IN.uv.x));
                half topLip = smoothstep(0.84h, 0.98h, IN.uv.y);
                half botMist = 1.0h - smoothstep(0.02h, 0.32h, IN.uv.y);

                // Crisp anime 3-step cel water bands!
                half midBand = smoothstep(0.36h, 0.44h, streak);
                half foamBand = smoothstep(0.64h, 0.72h, streak + sideEdge * 0.32h + topLip * 0.45h + botMist * 0.42h);

                half3 col = lerp(_DeepWaterColor.rgb, _MidWaterColor.rgb, midBand);
                col = lerp(col, _FoamColor.rgb, foamBand);

                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.65h, 0.55h, _BTB_DomainDim);

                // Soft dissolve at bottom plunge and side boundaries
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                half softDepth = saturate((sceneEyeDepth - IN.eyeDepth) / max(0.25, _SoftDepth));
                half bottomFade = smoothstep(0.0h, 0.18h, IN.uv.y);
                half sideAlpha = smoothstep(0.0h, 0.08h, min(IN.uv.x, 1.0h - IN.uv.x));
                half alpha = saturate((0.72h + foamBand * 0.28h) * bottomFade * sideAlpha * smoothstep(0.0h, 0.45h, softDepth));

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
