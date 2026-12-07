Shader "BeyondTheBlue/UI/CelestialGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _TopGlassTint ("Top Sky-Glass Tint", Color) = (0.14, 0.24, 0.44, 1)
        _BottomGlassTint ("Bottom Deep-Sapphire Tint", Color) = (0.04, 0.07, 0.15, 1)
        _RimGoldColor ("Champagne-Gold Rim Glow", Color) = (0.98, 0.84, 0.44, 1)
        _RimIntensity ("Inner Rim Specular", Range(0, 1)) = 0.26
        _SheenSpeed ("Subtle Diagonal Sheen Speed", Range(0, 2)) = 0.35
        _SheenIntensity ("Diagonal Glass Sheen", Range(0, 0.5)) = 0.10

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
            Name "CelestialGlassUI"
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
                half4  _TopGlassTint;
                half4  _BottomGlassTint;
                half4  _RimGoldColor;
                half   _RimIntensity;
                half   _SheenSpeed;
                half   _SheenIntensity;
            CBUFFER_END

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
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);

                // Smooth vertical frosted sky-glass gradient modulated cleanly by Image.color!
                half gradT = saturate(IN.uv.y * 0.72h + screenUV.y * 0.28h);
                half3 glassBase = lerp(_BottomGlassTint.rgb, _TopGlassTint.rgb, gradT);
                half3 baseRgb = lerp(glassBase, IN.color.rgb, 0.58h);

                // Delicate top specular glass bevel + bright champagne border reflection (from 9-slice edge boost)
                half topSpec = smoothstep(0.76h, 1.0h, IN.uv.y) * _RimIntensity;
                half borderHint = saturate((tex.r - 0.88h) * 8.0h);

                // Gentle slow diagonal frosted-glass reflection sweep!
                float sweepPhase = frac(_Time.y * _SheenSpeed * 0.25);
                float diag = screenUV.x * 0.72 + screenUV.y * 0.48;
                half sheen = exp(-pow((diag - (sweepPhase * 2.2 - 0.5)) * 7.5, 2.0)) * _SheenIntensity;

                half3 col = baseRgb + half3(0.45h, 0.72h, 1.0h) * topSpec + _RimGoldColor.rgb * (borderHint * 0.55h + sheen);
                half alpha = tex.a * IN.color.a;
                clip(alpha - 0.005h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
