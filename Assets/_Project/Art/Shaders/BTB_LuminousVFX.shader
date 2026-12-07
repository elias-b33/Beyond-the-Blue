Shader "BeyondTheBlue/LuminousVFX"
{
    Properties
    {
        _MainTex ("SDF Mask (R:Rim/Body G:Core)", 2D) = "white" {}
        [HDR] _RimDarkColor ("Deep Chromatic Outer Rim", Color) = (0.95, 0.16, 0.04, 1)
        [HDR] _OuterColor ("Luminous Mid-Body Color", Color) = (2.3, 1.05, 0.12, 1)
        [HDR] _CoreColor ("White-Hot Core Color", Color) = (3.4, 3.1, 2.5, 1)
        _Alpha ("Opacity", Range(0, 1)) = 1
        _SweepProgress ("Sweep Head (0..1.5)", Range(0, 2)) = 1.5
        _SweepTail ("Sweep Tail (0..1.5)", Range(-0.5, 1.5)) = -0.5
        _UseSweep ("Enable UV.x Sweep Wipe", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        _SoftDepth ("Soft Depth", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "LuminousAlphaBlended"
            Tags { "LightMode" = "UniversalForward" }
            // Defaults to SrcAlpha OneMinusSrcAlpha (5, 10) for dark-rimmed ribbons; additive sparks/motes can set SrcAlpha One (5, 1)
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _RimDarkColor;
                half4  _OuterColor;
                half4  _CoreColor;
                half   _Alpha;
                half   _SweepProgress;
                half   _SweepTail;
                half   _UseSweep;
                half   _SrcBlend;
                half   _DstBlend;
                half   _SoftDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float  viewDepth  : TEXCOORD1;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.viewDepth = -pos.positionVS.z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half body = tex.r;
                half core = tex.g;

                half sweepMask = 1.0h;
                if (_UseSweep > 0.5h)
                {
                    half head = 1.0h - smoothstep(_SweepProgress - 0.14h, _SweepProgress, IN.uv.x);
                    half tail = smoothstep(_SweepTail, _SweepTail + 0.24h, IN.uv.x);
                    sweepMask = saturate(head * tail);
                }

                // 3-stop Non-Ink Luminous Gacha ramp:
                // Deep saturated chromatic edge (pops on daylight!) -> radiant HDR mid-body -> <=20% white-hot core!
                half midBlend = smoothstep(0.18h, 0.72h, body);
                half3 rgb = lerp(_RimDarkColor.rgb, _OuterColor.rgb, midBlend);
                rgb = lerp(rgb, _CoreColor.rgb, saturate(core * 1.15h));

                half depthFade = 1.0h;
                if (_SoftDepth > 0.01h)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    if (sceneEye > 0.05 && sceneEye < (_ProjectionParams.z * 0.999))
                    {
                        depthFade = saturate((sceneEye - IN.viewDepth) / _SoftDepth);
                    }
                }

                half alpha = saturate(smoothstep(0.05h, 0.55h, body) * sweepMask * _Alpha * IN.color.a * depthFade);
                return half4(rgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
