Shader "BeyondTheBlue/StylizedCloudSea"
{
    Properties
    {
        _CloudHeightMap ("Seamless Worley-FBM Cloud Billow Map", 2D) = "gray" {}
        _CloudLitColor ("Sunlit Cream Cloud Crest", Color) = (1.00, 0.99, 0.96, 1)
        _CloudMidColor ("Cloud Mid Azure", Color) = (0.72, 0.87, 0.99, 1)
        _CloudShadowColor ("Cloud Deep Periwinkle Shadow", Color) = (0.44, 0.64, 0.90, 1)
        _ScrollSpeed ("Drift Speed (XY)", Vector) = (0.012, 0.007, 0, 0)
        _CloudScale ("Cloud Pattern Scale", Float) = 0.016
        _FadeRadius ("Horizon Fade Radius", Float) = 135.0
        _SoftIntersectDepth ("Soft Rock Intersection Fade (m)", Float) = 4.2
        _Opacity ("Layer Opacity", Range(0, 1)) = 0.95
        _DomainDim ("Ultimate Domain Dim", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-120"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_CloudHeightMap); SAMPLER(sampler_CloudHeightMap);
            float _BTB_DomainDim;

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudHeightMap_ST;
                half4 _CloudLitColor;
                half4 _CloudMidColor;
                half4 _CloudShadowColor;
                float4 _ScrollSpeed;
                float _CloudScale;
                float _FadeRadius;
                float _SoftIntersectDepth;
                half _Opacity;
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
                float  eyeDepth   : TEXCOORD1;
            };

            float SampleCloudField(float2 xz)
            {
                float2 uv1 = xz * _CloudScale + _ScrollSpeed.xy * _Time.y;
                float2 uv2 = xz * (_CloudScale * 1.92) - _ScrollSpeed.xy * (_Time.y * 0.62) + float2(0.37, 0.21);
                float h1 = SAMPLE_TEXTURE2D(_CloudHeightMap, sampler_CloudHeightMap, uv1).r;
                float h2 = SAMPLE_TEXTURE2D(_CloudHeightMap, sampler_CloudHeightMap, uv2).g;
                return h1 * 0.68 + h2 * 0.32;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                float wave = sin(ws.x * 0.065 + _Time.y * 0.35) * cos(ws.z * 0.055 + _Time.y * 0.28) * 0.75;
                ws.y += wave;
                OUT.positionWS = ws;
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.eyeDepth = -TransformWorldToView(ws).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 xz = IN.positionWS.xz;
                float h = SampleCloudField(xz);

                // Finite-difference sun-lit billowing cloud normals!
                float eps = 1.6;
                float hx = SampleCloudField(xz + float2(eps, 0.0));
                float hz = SampleCloudField(xz + float2(0.0, eps));
                half3 billowN = normalize(half3((h - hx) * 2.8, 1.0, (h - hz) * 2.8));

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half sunLit = saturate(dot(billowN, L) * 0.65h + h * 0.55h);

                // Crisp 3-step anime cel billowing cloud shading
                half band1 = smoothstep(0.38h, 0.52h, sunLit);
                half band2 = smoothstep(0.62h, 0.76h, sunLit);
                half3 col = lerp(_CloudShadowColor.rgb, _CloudMidColor.rgb, band1);
                col = lerp(col, _CloudLitColor.rgb, band2);

                // Subtle golden Mie sheen on sun-side horizon clouds
                half sunAlign = pow(saturate(dot(-V, L)), 3.0h);
                col += half3(1.0h, 0.92h, 0.76h) * sunAlign * 0.16h * band1;

                // Soft scene-depth intersection fade around floating island cliff roots & waterfall!
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float depthDiff = sceneEyeDepth - IN.eyeDepth;
                half softEdge = saturate(depthDiff / max(0.25, _SoftIntersectDepth));
                // Add bright misty collar right where cliffs pierce the cloud sea!
                col = lerp(_CloudLitColor.rgb, col, smoothstep(0.0h, 0.65h, softEdge));

                // Smoothly dim cloud sea during Ultimate Decree Domain
                half dim = max(_DomainDim, _BTB_DomainDim);
                col = lerp(col, col * half3(0.20h, 0.24h, 0.44h), dim);

                float dist = length(IN.positionWS.xz);
                half edgeFade = 1.0h - smoothstep(_FadeRadius * 0.48, _FadeRadius, dist);
                half cloudAlpha = smoothstep(0.20, 0.46, h) * edgeFade * _Opacity * smoothstep(0.0h, 0.35h, softEdge);
                return half4(col, cloudAlpha);
            }
            ENDHLSL
        }
    }
}
