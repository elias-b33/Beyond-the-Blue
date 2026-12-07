Shader "BeyondTheBlue/AnimeToon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.08
        _ORMMap ("ORM Map (R:AO G:Rough B:Metal)", 2D) = "white" {}

        [Header(Cel Shading)]
        _ShadowColor ("Warm Shadow Tint", Color) = (0.84, 0.72, 0.78, 1)
        _ShadowThreshold ("Shadow Threshold", Range(-0.5, 0.5)) = 0.02
        _ShadowFeather ("Shadow Softness", Range(0.005, 0.25)) = 0.045
        _AmbientLift ("Anime Ambient Lift", Range(0, 0.6)) = 0.34

        [Header(Anime Rim and Specular)]
        _RimColor ("Rim Color", Color) = (0.78, 0.90, 1.0, 1)
        _RimThreshold ("Rim Threshold", Range(0.3, 0.95)) = 0.68
        _RimIntensity ("Rim Intensity", Range(0, 2)) = 0.65
        _SpecColor ("Specular Tint", Color) = (1.0, 0.94, 0.82, 1)
        _SpecThreshold ("Specular Threshold", Range(0.5, 0.99)) = 0.88
        _SpecIntensity ("Specular Intensity", Range(0, 2)) = 0.45

        [Header(Inverted Hull Outline)]
        _OutlineColor ("Outline Ink Color", Color) = (0.16, 0.09, 0.14, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.015)) = 0.0032
        _UseBakedSmoothNormals ("Use Vertex Color Smooth Normals", Range(0, 1)) = 1

        [Header(Beyond The Blue Combat FX)]
        _TemperAmount ("Temper Coating Amount", Range(0, 1)) = 0
        [HDR] _TemperColor ("Temper Molten Tint", Color) = (1.5, 0.75, 0.15, 1)
        [HDR] _EmissionColor ("Hit Flash / Emission", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half4 _ShadowColor;
            half _ShadowThreshold;
            half _ShadowFeather;
            half _AmbientLift;
            half4 _RimColor;
            half _RimThreshold;
            half _RimIntensity;
            half4 _SpecColor;
            half _SpecThreshold;
            half _SpecIntensity;
            half4 _OutlineColor;
            float _OutlineWidth;
            half _UseBakedSmoothNormals;
            half _TemperAmount;
            half4 _TemperColor;
            half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        // ============================================================
        // PASS 1: Honkai-Inspired Stylized Cel Forward Pass
        // ============================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_ORMMap);  SAMPLER(sampler_ORMMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 orm = SAMPLE_TEXTURE2D(_ORMMap, sampler_ORMMap, IN.uv).rgb;
                half ao = lerp(1.0h, orm.r, 0.18h);
                half roughness = orm.g;
                half metallic = orm.b;

                // Subtle normal perturbation (kept soft so anime faces stay clean)
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                float3 worldNormal = normalize(T * normalTS.x + B * normalTS.y + N * normalTS.z);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 H = normalize(L + V);

                // 2-step warm anime cel ramp
                half NdotL = dot(worldNormal, L);
                half litRamp = smoothstep(_ShadowThreshold - _ShadowFeather, _ShadowThreshold + _ShadowFeather, NdotL);
                litRamp *= lerp(0.45h, 1.0h, mainLight.shadowAttenuation);

                half3 celTint = lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), litRamp);
                half3 diffuse = albedo * celTint * (mainLight.color * 0.85h + _AmbientLift) * ao;

                // Stylized anime specular highlight (pop on gold armor & hair)
                half NdotH = saturate(dot(worldNormal, H));
                half specPower = lerp(12.0h, 48.0h, 1.0h - roughness);
                half specStep = smoothstep(_SpecThreshold, _SpecThreshold + 0.04h, pow(NdotH, specPower * 0.25h));
                half3 specular = _SpecColor.rgb * specStep * _SpecIntensity * (0.35h + metallic * 0.85h) * litRamp;

                // Crisp sunlit anime Fresnel rim light
                half fresnel = 1.0h - saturate(dot(worldNormal, V));
                half rimMask = smoothstep(_RimThreshold, _RimThreshold + 0.08h, fresnel);
                half3 rim = _RimColor.rgb * rimMask * _RimIntensity * (0.35h + 0.65h * litRamp);

                half3 finalColor = diffuse + specular + rim;

                // Live Beyond-the-Blue Temper (molten gold & crimson lacquer) overlay
                if (_TemperAmount > 0.001h)
                {
                    half temperFresnel = pow(fresnel, 2.2h);
                    half3 lacquerBase = half3(0.14h, 0.04h, 0.07h) + _TemperColor.rgb * (0.45h + temperFresnel * 1.6h);
                    finalColor = lerp(finalColor, lacquerBase, _TemperAmount * 0.78h);
                }

                finalColor += _EmissionColor.rgb;
                return half4(finalColor, 1.0h);
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 2: Seamless Inverted-Hull Anime Ink Outline
        // ============================================================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline

            struct OutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            OutlineVaryings vertOutline(OutlineAttributes IN)
            {
                OutlineVaryings OUT;
                // Decode averaged smooth normals baked in Blender Vertex Color (falls back to normalOS)
                float3 smoothN = normalize(IN.color.rgb * 2.0 - 1.0);
                float3 extrudeN = lerp(IN.normalOS, smoothN, _UseBakedSmoothNormals);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(extrudeN);
                float dist = length(_WorldSpaceCameraPos - posWS);
                float adaptiveWidth = _OutlineWidth * clamp(dist * 0.35, 0.55, 2.4);

                posWS += normWS * adaptiveWidth;
                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            half4 fragOutline(OutlineVaryings IN) : SV_Target
            {
                half3 col = lerp(_OutlineColor.rgb, _TemperColor.rgb * 0.85h, _TemperAmount);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 3: Self-Contained URP Shadow Caster Pass
        // ============================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings vertShadow(ShadowAttributes IN)
            {
                ShadowVaryings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                return OUT;
            }

            half4 fragShadow(ShadowVaryings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
