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
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _BTB_DomainDim;

            CBUFFER_START(UnityPerMaterial)
                half4 _RayColor;
                half  _Intensity;
                half  _FresnelPower;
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

            float2 BTB_RayHash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Soft floating dust-mote sparkle drifting inside volumetric sunbeams
            half BTB_DustMotes(float2 uv, float t, float scale)
            {
                float2 g = uv * scale;
                float2 cell = floor(g);
                float2 f = frac(g);
                float2 rnd = BTB_RayHash22(cell);
                float2 pos = 0.25 + 0.50 * rnd + 0.12 * sin(t * (1.2 + rnd.x * 1.8) + rnd * 6.2831);
                float d = length(f - pos);
                half mote = (half)smoothstep(0.16, 0.025, d) * step(0.68, rnd.x);
                half pulse = 0.55h + 0.45h * (half)sin(t * (2.4 + rnd.y * 3.0) + rnd.x * 24.0);
                return mote * pulse;
            }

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
                half3 N = SafeNormalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Smooth Fresnel edge falloff — single-sided (Cull Back) eliminates double-wall additive seams!
                half edgeFade = pow(saturate(dot(N, V)), _FresnelPower);

                // Smooth camera-near fade prevents harsh clipping when walking close to or through a sunbeam!
                float viewDist = length(_WorldSpaceCameraPos - IN.positionWS);
                half nearFade = (half)smoothstep(2.0, 9.0, viewDist);

                // Smooth vertical fade at both bottom and top of shaft (UV.y = 0 bottom, 1 top)
                half vFade = smoothstep(0.0h, 0.30h, (half)IN.uv.y) * smoothstep(1.0h, 0.65h, (half)IN.uv.y);

                // Smoother multi-frequency volumetric sun-shaft curtains (3 incommensurate frequencies)
                float t = _Time.y * _MoteSpeed;
                float b1 = sin(IN.uv.x * TWO_PI * 3.0 + t * 0.85) * 0.5 + 0.5;
                float b2 = sin(IN.uv.x * TWO_PI * 5.0 - t * 1.15 + IN.uv.y * 2.2) * 0.5 + 0.5;
                float b3 = sin(IN.uv.x * TWO_PI * 9.0 + t * 1.55 - IN.uv.y * 3.4) * 0.5 + 0.5;
                half beamCurtain = lerp(0.52h, 1.08h, (half)(b1 * 0.48 + b2 * 0.34 + b3 * 0.18));

                // Soft drifting sunlit dust-mote sparkle inside the shaft
                float2 moteUV1 = float2(IN.uv.x * 1.8 + t * 0.08, IN.uv.y * 1.4 - t * 0.22);
                float2 moteUV2 = float2(IN.uv.x * 2.6 - t * 0.06, IN.uv.y * 2.1 - t * 0.34);
                half dustSparkle = BTB_DustMotes(moteUV1, t * 2.0, 12.0) * 0.65h
                                 + BTB_DustMotes(moteUV2, t * 2.5, 18.0) * 0.45h;

                // Guarded soft scene-depth intersection fade (open sky far-plane never clips shafts!)
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    bool hasValidDepth = rawDepth > 0.0001;
                #else
                    bool hasValidDepth = rawDepth < 0.9999;
                #endif
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                half depthFade = hasValidDepth ? saturate((half)((sceneEyeDepth - IN.eyeDepth) / max(0.25, _SoftDepth))) : 1.0h;

                // Automatically dims cleanly during Ultimate Decree Domain
                half dayMask = saturate(1.0h - (half)_BTB_DomainDim * 1.15h);

                half shaftMask = edgeFade * nearFade * vFade * depthFade * dayMask;
                half alpha = saturate(shaftMask * (beamCurtain + dustSparkle * 1.35h) * _Intensity);
                half3 beamCol = _RayColor.rgb * (1.0h + dustSparkle * 0.85h);

                return half4(beamCol, alpha);
            }
            ENDHLSL
        }
    }
}
