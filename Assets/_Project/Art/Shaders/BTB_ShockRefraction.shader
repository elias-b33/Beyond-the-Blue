Shader "BeyondTheBlue/ShockRefraction"
{
    Properties
    {
        [Header(Distortion and Flow Map)]
        _NormalFlowTex ("Flow / Normal Noise (BA=CurlFlow, RG=Ripple)", 2D) = "gray" {}
        _UseUV1 ("Use UV1 For Flow Map (0=UV0, 1=UV1)", Float) = 1.0
        _FlowTiling ("Flow UV Tiling (XY)", Vector) = (2.5, 1.5, 0, 0)
        _FlowScroll ("Flow UV Scroll (XY)", Vector) = (0.35, -0.85, 0, 0)

        [Header(Refraction and Dispersion)]
        _DistortStrength ("Screen Space Refraction Strength", Range(0.0, 0.08)) = 0.026
        _ChromaticSplit ("Clamped Chromatic Dispersion (<= 0.004)", Range(0.0, 0.004)) = 0.0024

        [Header(Shock Shell and Rim)]
        _FresnelPower ("Fresnel Rim Power", Range(0.25, 6.0)) = 2.2
        _UseRingMask ("Use Radial / V Ring Band Mask (0=Full Dome Fresnel, 1=Ring Band)", Float) = 0.0
        _RingCenter ("Ring Band Center (UV.Y)", Range(0.0, 1.0)) = 0.72
        _RingWidth ("Ring Band Width", Range(0.05, 0.85)) = 0.34
        [HDR] _RimTint ("Warm-Gold Fresnel Glass Rim Tint", Color) = (1.35, 0.96, 0.52, 1.0)
        _RimStrength ("Fresnel Glass Rim Strength", Range(0.0, 1.0)) = 0.26

        [Header(Deterministic Time and Depth)]
        _UseCustomTime ("Use Custom Scrubbable Time (0=_Time.y, 1=_VfxTime)", Float) = 0.0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0.0
        _SoftDepth ("Soft Depth Fade Distance", Range(0.0, 2.5)) = 0.45
        _Alpha ("Master Refraction Intensity", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+45"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ShockRefractionForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                float3 normalVS   : TEXCOORD4;
                float  viewDepth  : TEXCOORD5;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_NormalFlowTex); SAMPLER(sampler_NormalFlowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NormalFlowTex_ST;
                half   _UseUV1;
                float4 _FlowTiling;
                float4 _FlowScroll;
                half   _DistortStrength;
                half   _ChromaticSplit;
                half   _FresnelPower;
                half   _UseRingMask;
                half   _RingCenter;
                half   _RingWidth;
                half4  _RimTint;
                half   _RimStrength;
                half   _UseCustomTime;
                float  _VfxTime;
                half   _SoftDepth;
                half   _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalWS;
                OUT.normalVS = TransformWorldToViewDir(normalWS, true);
                OUT.viewDepth = -posInputs.positionVS.z;
                OUT.uv0 = IN.uv0;
                OUT.uv1 = TRANSFORM_TEX(IN.uv1, _NormalFlowTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float t = (_UseCustomTime > 0.5h) ? _VfxTime : _Time.y;

                // Smooth Fresnel shell + optional radial ring band
                float3 N = SafeNormalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half ndotv = saturate((half)abs(dot(N, V)));
                half fresnel = pow(saturate(1.0h - ndotv), _FresnelPower);

                half ringMask = 1.0h;
                if (_UseRingMask > 0.5h)
                {
                    half ringDist = abs((half)IN.uv0.y - _RingCenter) / max(0.04h, _RingWidth);
                    ringMask = saturate(1.0h - smoothstep(0.0h, 1.0h, ringDist));
                }

                // Soft seam fade from VCol.a
                half shellMask = saturate(lerp(0.35h + 0.65h * fresnel, ringMask * (0.45h + 0.55h * fresnel), _UseRingMask)) * IN.color.a * _Alpha;
                clip(shellMask - 0.004h);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                // Guarded soft depth intersection fade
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

                // Sample curl flow + ripple distortion (explicit dual-UV selector prevents (0,0) seam artifacts)
                float2 flowBaseUV = (_UseUV1 > 0.5h) ? IN.uv1 : IN.uv0;
                float2 flowUV = flowBaseUV * _FlowTiling.xy + _FlowScroll.xy * t;
                half4 flowSample = SAMPLE_TEXTURE2D(_NormalFlowTex, sampler_NormalFlowTex, flowUV);

                float2 curlDir = (float2)(flowSample.ba - 0.5h) * 2.0;
                float2 rippleDir = (float2)(flowSample.rg - 0.5h) * 2.0;
                float2 viewNormDir = IN.normalVS.xy;
                float2 warpDir = viewNormDir * 0.72 + curlDir * 0.45 + rippleDir * 0.22;

                half effectiveMask = saturate(shellMask * depthFade);
                float2 offset = warpDir * ((float)_DistortStrength * (float)effectiveMask);

                // Strictly clamp chromatic dispersion <= 0.004 to avoid smearing arena architecture
                float clampedSplit = min((float)_ChromaticSplit, 0.004);
                float2 splitOffset = normalize(warpDir + float2(1e-4, 1e-4)) * (clampedSplit * (float)effectiveMask);

                float2 uvG = clamp(screenUV + offset, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvR = clamp(uvG + splitOffset, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvB = clamp(uvG - splitOffset, float2(0.002, 0.002), float2(0.998, 0.998));

                half r = (half)SampleSceneColor(uvR).r;
                half g = (half)SampleSceneColor(uvG).g;
                half b = (half)SampleSceneColor(uvB).b;
                half3 warpedScene = half3(r, g, b);

                // Faint warm-gold Fresnel glass rim highlight along the shock dome silhouette
                half rimFactor = saturate(fresnel * _RimStrength * effectiveMask);
                half3 finalCol = warpedScene + _RimTint.rgb * (rimFactor * 0.35h);

                clip(effectiveMask - 0.004h);
                return half4(finalCol, effectiveMask);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
