Shader "BeyondTheBlue/UI/HoloSplashCard"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _FoilColorA ("Primary Holo Gold/Accent", Color) = (1.0, 0.86, 0.36, 1)
        _FoilColorB ("Secondary Iridescent Prism", Color) = (0.36, 0.92, 1.0, 1)
        _FoilStrength ("Holo Foil Intensity", Range(0, 1.2)) = 0.52
        _SweepSpeed ("Foil Sweep Speed", Range(0, 3)) = 0.85
        _SparkleDensity ("Starlight Sparkle Intensity", Range(0, 1)) = 0.45

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
            "RenderPipeline"="UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "HoloSplashCardUI"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _Color;
                half4  _FoilColorA;
                half4  _FoilColorB;
                half   _FoilStrength;
                half   _SweepSpeed;
                half   _SparkleDensity;
            CBUFFER_END

            half hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float2 sUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);

                // Diagonal prismatic holographic shimmer sweeping cleanly across 5* & 4* cards!
                float phase = frac(_Time.y * _SweepSpeed * 0.32 + 0.35);
                float diag = sUV.x * 1.15 + sUV.y * 0.72;
                half bandPrimary = exp(-pow((diag - (phase * 2.4 - 0.35)) * 7.2, 2.0));
                half bandSecondary = exp(-pow((diag - (frac(phase + 0.45) * 2.4 - 0.35)) * 11.0, 2.0)) * 0.55h;

                // Subtle iridescent hue wave + golden rim shimmer!
                half prismWave = 0.5h + 0.5h * sin(diag * 14.0 + _Time.y * 2.4);
                half3 prismCol = lerp(_FoilColorA.rgb, _FoilColorB.rgb, prismWave);

                // Fine celestial sparkle dust glinting on foil cards!
                float2 cell = floor(sUV * float2(46.0, 28.0));
                float2 f = frac(sUV * float2(46.0, 28.0)) - 0.5;
                half rnd = hash21(cell);
                half twinkle = saturate(sin(_Time.y * (3.0 + rnd * 4.0) + rnd * 25.0) * 0.5h + 0.5h);
                half starDot = step(0.91h, rnd) * smoothstep(0.28h, 0.04h, length(f)) * twinkle * _SparkleDensity;

                // Edge luminescence glow
                float2 eDist = min(IN.uv, 1.0 - IN.uv);
                half edgeRim = 1.0h - smoothstep(0.0h, 0.09h, min(eDist.x, eDist.y));

                half3 col = tex.rgb * IN.color.rgb;
                col += prismCol * ((bandPrimary + bandSecondary) * _FoilStrength + edgeRim * 0.28h * _FoilStrength);
                col += half3(1.0h, 0.96h, 0.85h) * (starDot + bandPrimary * 0.22h * _FoilStrength);

                half alpha = tex.a * IN.color.a;
                clip(alpha - 0.005h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
