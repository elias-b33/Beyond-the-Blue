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
            // Alpha-blended HDR keeps deep chromatic rims punchy even against bright daylight sky arenas!
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _RimDarkColor;
                half4 _OuterColor;
                half4 _CoreColor;
                half _Alpha;
                half _SweepProgress;
                half _SweepTail;
                half _UseSweep;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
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

                half alpha = saturate(smoothstep(0.05h, 0.55h, body) * sweepMask * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
