Shader "BeyondTheBlue/WindCloth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Sanctuary Banner Heraldry Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Banner Tint", Color) = (1, 1, 1, 1)
        _ShadowTint ("Banner Fold Shadow Tint", Color) = (0.34, 0.44, 0.72, 1)
        _GoldMaskBoost ("Gold Embroidery Specular", Range(0, 2)) = 1.15
        _WindSpeed ("Banner Flutter Speed", Float) = 3.2
        _WindStrength ("Banner Wave Amplitude", Float) = 0.24
        _Cutoff ("Swallowtail Alpha Cutoff", Range(0.1, 0.9)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half _GoldMaskBoost;
                float _WindSpeed;
                float _WindStrength;
                half _Cutoff;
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
                float  waveSlope  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                // Pin top crossbar (UV.y = 1) and billow cleanly down to tail (UV.y = 0)
                float hang = saturate(1.0 - IN.uv.y);
                float hangPow = hang * hang;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float phase = _Time.y * _WindSpeed + IN.uv.y * 5.2 + posWS.x * 0.7;
                float wave = sin(phase) * 0.7 + sin(phase * 1.85 + IN.uv.x * 3.1) * 0.3;
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                posWS += nrmWS * (wave * _WindStrength * hangPow);
                posWS.x += cos(phase * 0.7) * (_WindStrength * 0.35 * hangPow);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nrmWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.waveSlope = cos(phase) * hang;
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                half3 N = normalize(IN.normalWS) * (isFrontFace ? 1.0h : -1.0h);
                // Perturb shading subtly with cloth ripple wave so folds read vividly in cel lighting!
                N = normalize(N + half3(0.0h, IN.waveSlope * 0.35h, IN.waveSlope * 0.25h));
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));

                half NdotL = dot(N, mainLight.direction);
                half cel = smoothstep(-0.08h, 0.34h, NdotL) * lerp(0.55h, 1.0h, mainLight.shadowAttenuation);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                // Detect gold embroidery pixels (warm yellow chroma) for metallic sheen
                half goldDetect = saturate((tex.r + tex.g * 0.8h - tex.b * 1.9h) * 2.2h);
                half3 H = SafeNormalize(mainLight.direction + V);
                half spec = pow(saturate(dot(N, H)), 36.0h) * goldDetect * _GoldMaskBoost;

                half3 col = albedo * lerp(_ShadowTint.rgb, mainLight.color * 1.02h + half3(0.18h, 0.20h, 0.24h), cel);
                col += mainLight.color * albedo * spec;

                // Warm sunlit backlit cloth glow
                half backlit = pow(saturate(dot(V, -mainLight.direction)), 2.5h);
                col += albedo * mainLight.color * (backlit * 0.25h * lerp(1.0h, 0.2h, _BTB_DomainDim));

                col = BTB_ApplyAtmosphericPerspective(col, IN.positionWS, V, 0.70h, 0.50h, _BTB_DomainDim);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowTint;
                half _GoldMaskBoost;
                float _WindSpeed;
                float _WindStrength;
                half _Cutoff;
            CBUFFER_END
            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float hang = saturate(1.0 - IN.uv.y);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float phase = _Time.y * _WindSpeed + IN.uv.y * 5.2 + posWS.x * 0.7;
                posWS += nrmWS * (sin(phase) * _WindStrength * hang * hang * 0.7);
                OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection)));
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
