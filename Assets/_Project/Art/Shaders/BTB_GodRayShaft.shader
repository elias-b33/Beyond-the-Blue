Shader "BeyondTheBlue/GodRayShaft"
{
    Properties
    {
        [HDR] _RayColor ("Sunbeam Cream-Gold Color", Color) = (1.35, 1.22, 0.92, 1)
        _Intensity ("Beam Opacity", Range(0, 1)) = 0.22
        _FresnelPower ("Soft Edge Fresnel Power", Range(0.8, 5.0)) = 2.0
        _SoftDepth ("Soft Geometry Fade (m)", Float) = 2.8
        _MoteSpeed ("Dust Shimmer Speed", Float) = 0.22
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
        }

        Pass
        {
            Name "GodRayShaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _BTB_DomainDim;

            CBUFFER_START(UnityPerMaterial)
                half4 _RayColor;
                half _Intensity;
                half _FresnelPower;
                float _SoftDepth;
                float _MoteSpeed;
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
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Smooth Fresnel edge falloff — beam silhouettes NEVER look like hard cones!
                half edgeFade = pow(saturate(abs(dot(N, V))), _FresnelPower);

                // Smooth vertical fade at both top and bottom of shaft (UV.y = 0 bottom, 1 top)
                half vFade = smoothstep(0.0h, 0.28h, IN.uv.y) * smoothstep(1.0h, 0.68h, IN.uv.y);

                // Subtle striated light streaks + gentle floating shimmer
                half streak = 0.72h + 0.28h * sin(IN.uv.x * TWO_PI * 4.0 + _Time.y * _MoteSpeed)
                            * cos(IN.uv.y * 5.0 - _Time.y * _MoteSpeed * 1.4);

                // Soft scene-depth intersection fade so beams kiss stone & floor softly
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                half depthFade = saturate((sceneEyeDepth - IN.eyeDepth) / max(0.25, _SoftDepth));

                // Automatically dims cleanly during Ultimate Decree Domain!
                half dayMask = saturate(1.0h - _BTB_DomainDim * 1.15h);

                half alpha = edgeFade * vFade * streak * depthFade * _Intensity * dayMask;
                return half4(_RayColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
