Shader "BeyondTheBlue/StylizedCloudSea"
{
    Properties
    {
        _CloudLitColor ("Sunlit Cloud Crest", Color) = (0.97, 0.99, 1.0, 1)
        _CloudMidColor ("Cloud Mid Azure", Color) = (0.70, 0.87, 0.99, 1)
        _CloudShadowColor ("Cloud Deep Shadow", Color) = (0.44, 0.68, 0.92, 1)
        _ScrollSpeed ("Drift Speed (XY)", Vector) = (0.035, 0.018, 0, 0)
        _CloudScale ("Cloud Pattern Scale", Float) = 0.055
        _FadeRadius ("Horizon Fade Radius", Float) = 95.0
        _DomainDim ("Ultimate Domain Dim", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
        }

        Pass
        {
            Name "StylizedCloudSea"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CloudLitColor;
                half4 _CloudMidColor;
                half4 _CloudShadowColor;
                float4 _ScrollSpeed;
                float _CloudScale;
                float _FadeRadius;
                half _DomainDim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.12);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.54;
                for (int k = 0; k < 4; k++)
                {
                    v += a * vnoise(p);
                    p = p * 2.04 + float2(5.7, 9.2);
                    a *= 0.48;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                // Gentle undulating sky-sea swell
                float wave = sin(ws.x * 0.09 + _Time.y * 0.45) * cos(ws.z * 0.08 + _Time.y * 0.35) * 0.55;
                ws.y += wave;
                OUT.positionWS = ws;
                OUT.positionCS = TransformWorldToHClip(ws);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv1 = IN.positionWS.xz * _CloudScale + _ScrollSpeed.xy * _Time.y;
                float2 uv2 = IN.positionWS.xz * (_CloudScale * 1.85) - _ScrollSpeed.xy * (_Time.y * 0.65);

                float n1 = fbm(uv1);
                float n2 = fbm(uv2);
                float h = n1 * 0.68 + n2 * 0.32;

                // Stylized anime 3-step cel cloud shading
                half band1 = smoothstep(0.36, 0.48, h);
                half band2 = smoothstep(0.56, 0.67, h);
                half3 col = lerp(_CloudShadowColor.rgb, _CloudMidColor.rgb, band1);
                col = lerp(col, _CloudLitColor.rgb, band2);

                // Smoothly dim cloud sea during Ultimate Decree Domain
                col = lerp(col, col * half3(0.24h, 0.28h, 0.46h), _DomainDim);

                float dist = length(IN.positionWS.xz);
                half edgeFade = 1.0h - smoothstep(_FadeRadius * 0.52, _FadeRadius, dist);
                half cloudAlpha = smoothstep(0.24, 0.46, h) * edgeFade * 0.94h;
                return half4(col, cloudAlpha);
            }
            ENDHLSL
        }
    }
}
