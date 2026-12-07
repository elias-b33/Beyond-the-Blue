Shader "BeyondTheBlue/GroundCrackDecal"
{
    Properties
    {
        _MainTex ("Ground Cracks Mask (R=Cracks, G=Molten, B=Scorch)", 2D) = "black" {}
        _ScorchColor ("Scorched Obsidian Crack Color", Color) = (0.05, 0.04, 0.08, 1)
        [HDR] _CrackGlowColor ("Molten Fracture Lava Glow (HDR)", Color) = (3.8, 1.55, 0.22, 1)
        [HDR] _CoreColor ("Impact Center Flare (HDR)", Color) = (4.2, 3.6, 2.6, 1)
        _ExpandProgress ("Shock Expansion Radius (0..1.2)", Range(0, 1.25)) = 1.05
        _GlowIntensity ("Molten Glow Intensity", Range(0, 2.5)) = 1.35
        _Alpha ("Master Fade", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GroundCrackForward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _ScorchColor;
                half4  _CrackGlowColor;
                half4  _CoreColor;
                half   _ExpandProgress;
                half   _GlowIntensity;
                half   _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 m = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float2 centered = (IN.uv - 0.5) * 2.0;
                half rad = length(centered);

                // Animated outward fracture propagation wave!
                half expandMask = 1.0h - smoothstep(_ExpandProgress - 0.14h, _ExpandProgress, rad);

                half crackMask = smoothstep(0.14h, 0.45h, m.r) * expandMask;
                half scorchMask = m.b * 0.78h * expandMask;
                half moltenMask = smoothstep(0.36h, 0.84h, m.g) * expandMask;

                // Crisp scorched obsidian fissure walls framing blazing molten lava core!
                half pulse = 0.88h + 0.12h * sin(_Time.y * 9.0 - rad * 6.0);
                half3 col = _ScorchColor.rgb;
                col = lerp(col, _CrackGlowColor.rgb * _GlowIntensity * pulse, saturate(moltenMask * 1.15h));
                col = lerp(col, _CoreColor.rgb * _GlowIntensity, smoothstep(0.76h, 0.96h, m.g) * expandMask);
                col *= IN.color.rgb;

                half alpha = saturate(max(crackMask * 0.98h, scorchMask)) * m.a * _Alpha * IN.color.a;
                clip(alpha - 0.01h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
