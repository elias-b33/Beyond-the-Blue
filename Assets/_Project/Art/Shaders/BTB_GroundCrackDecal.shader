Shader "BeyondTheBlue/GroundCrackDecal"
{
    Properties
    {
        _MainTex ("Ground Cracks Mask (R=Cracks, G=Molten, B=Scorch)", 2D) = "black" {}
        _ScorchColor ("Charred Obsidian-Crimson Scorch Color", Color) = (0.04, 0.018, 0.025, 1)
        [HDR] _FissureCrimsonColor ("Charred Ruby-Crimson Fissure Edge (HDR)", Color) = (3.4, 0.22, 0.03, 1)
        [HDR] _CrackGlowColor ("Molten Fracture Lava Glow (HDR)", Color) = (3.85, 0.92, 0.08, 1)
        [HDR] _CoreColor ("Incandescent Impact Crater Core (HDR)", Color) = (4.8, 4.4, 3.6, 1)
        _ExpandProgress ("Shock Expansion Radius (0..1.25)", Range(0, 1.35)) = 1.10
        _GlowIntensity ("Molten Glow Intensity", Range(0, 3.0)) = 1.65
        _Alpha ("Master Fade", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+62"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GroundCrackForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -3, -3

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
                half4  _FissureCrimsonColor;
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
                half rad = (half)length(centered);
                half radialFade = 1.0h - smoothstep(0.84h, 1.0h, rad);

                // Animated outward fracture propagation wave
                half expandMask = (1.0h - smoothstep(_ExpandProgress - 0.15h, _ExpandProgress, rad)) * radialFade;

                half crackMask = smoothstep(0.10h, 0.42h, m.r) * expandMask;
                half scorchMask = saturate(m.b * 0.88h + (1.0h - smoothstep(0.05h, 0.58h, rad)) * 0.46h) * expandMask;
                half crimsonEdgeMask = smoothstep(0.16h, 0.56h, max(m.r * 0.72h, m.g)) * expandMask;
                half moltenMask = smoothstep(0.34h, 0.78h, m.g) * expandMask;
                half hotCenterBoost = (1.0h - smoothstep(0.04h, 0.34h, rad)) * crackMask;
                half whiteCoreMask = saturate(smoothstep(0.70h, 0.94h, m.g) * expandMask + hotCenterBoost * 0.65h);

                // SovereignBeam_v2 seared volcanic cooling scar:
                // Deep charred obsidian-crimson crater walls -> glowing ruby-crimson fissure edges
                // -> molten tangerine lava veins -> blazing white-gold incandescent center!
                half pulse = 0.88h + 0.12h * sin(_Time.y * 8.5 - rad * 7.5);
                half3 col = _ScorchColor.rgb;
                col = lerp(col, _FissureCrimsonColor.rgb * (_GlowIntensity * 0.78h) * pulse, saturate(crimsonEdgeMask * 0.95h));
                col = lerp(col, _CrackGlowColor.rgb * _GlowIntensity * pulse, saturate(moltenMask * 1.15h));
                col = lerp(col, _CoreColor.rgb * (_GlowIntensity * 1.08h), whiteCoreMask);
                col *= IN.color.rgb;

                half alpha = saturate(max(crackMask * 0.99h, scorchMask * 0.90h)) * max(m.a, crackMask) * _Alpha * IN.color.a;
                clip(alpha - 0.01h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
