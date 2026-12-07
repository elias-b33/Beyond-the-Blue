Shader "BeyondTheBlue/PhaseVeilMist"
{
    Properties
    {
        [HDR] _MistCoreColor ("Mist Inner Tint", Color) = (0.08, 0.36, 0.82, 1)
        [HDR] _MistRimColor ("Mist Fresnel Rim Glow", Color) = (0.35, 1.95, 2.85, 1)
        _SwirlSpeed ("Swirl Speed", Float) = 1.15
        _RimPower ("Fresnel Rim Power", Range(0.5, 5)) = 2.1
        _Opacity ("Overall Opacity", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PhaseVeilFresnel"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _MistCoreColor;
                half4 _MistRimColor;
                float _SwirlSpeed;
                half _RimPower;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                // Gentle swirling elemental mist displacement
                float wave = sin(posOS.y * 5.5 + _Time.y * 2.4 + posOS.x * 4.0) * 0.035;
                posOS += IN.normalOS * wave;
                OUT.positionWS = TransformObjectToWorld(posOS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);

                // Dual counter-rotating anime vortex mist bands
                float t = _Time.y * _SwirlSpeed;
                float angle = atan2(IN.normalWS.z, IN.normalWS.x);
                float swirl1 = sin(angle * 3.0 + IN.positionWS.y * 4.2 - t * 2.2) * 0.5 + 0.5;
                float swirl2 = sin(angle * 5.0 - IN.positionWS.y * 3.1 + t * 1.6) * 0.5 + 0.5;
                half mistBand = smoothstep(0.32, 0.82, swirl1 * 0.62 + swirl2 * 0.38);

                half3 rgb = lerp(_MistCoreColor.rgb, _MistRimColor.rgb, saturate(fresnel * 1.35h + mistBand * 0.35h));
                // Keep center crystal-clear so Warden Veyr's 4 feathered wings & golden runes shine unmistakably!
                half alpha = saturate((fresnel * fresnel * 0.85h + fresnel * mistBand * 0.38h) * _Opacity);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
