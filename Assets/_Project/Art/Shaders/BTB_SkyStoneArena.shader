Shader "BeyondTheBlue/SkyStoneArena"
{
    Properties
    {
        _StoneBaseColor ("Temple Slate Base", Color) = (0.34, 0.42, 0.54, 1)
        _StoneLightColor ("Sunlit Stone Tile", Color) = (0.48, 0.56, 0.68, 1)
        _StoneShadowColor ("Cool Shadow Tint", Color) = (0.24, 0.31, 0.44, 1)
        _GoldTrimColor ("Inlaid Brass Meridian Color", Color) = (0.90, 0.72, 0.34, 1)
        [HDR] _RuneGlowColor ("Meridian Conduit Glow", Color) = (0.32, 1.45, 2.25, 1)
        _ArenaCenter ("Arena Center XZ", Vector) = (0, 0, 0.5, 0)
        _ArenaRadius ("Arena Deck Radius", Float) = 7.8
        _RunePulse ("Conduit Pulse Intensity", Range(0, 2)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _StoneBaseColor;
                half4 _StoneLightColor;
                half4 _StoneShadowColor;
                half4 _GoldTrimColor;
                half4 _RuneGlowColor;
                float4 _ArenaCenter;
                float _ArenaRadius;
                half _RunePulse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = saturate(dot(N, normalize(mainLight.direction)));
                half celLit = smoothstep(0.18h, 0.34h, NdotL) * lerp(0.58h, 1.0h, mainLight.shadowAttenuation);

                // Top deck astrolabe compass engravings (only on upward-facing floor surfaces!)
                half topMask = smoothstep(0.65h, 0.92h, N.y);
                float2 rel = IN.positionWS.xz - _ArenaCenter.xz;
                float r = length(rel);
                float rn = r / max(0.1, _ArenaRadius);
                float ang = atan2(rel.y, rel.x);

                // Concentric inlaid brass meridian rings + 8-spoke radial compass seams
                float ring1 = 1.0 - smoothstep(0.008, 0.019, abs(rn - 0.34));
                float ring2 = 1.0 - smoothstep(0.009, 0.022, abs(rn - 0.68));
                float ring3 = 1.0 - smoothstep(0.012, 0.026, abs(rn - 0.91));
                float spokes = 1.0 - smoothstep(0.010, 0.024, abs(sin(ang * 4.0)) * rn);
                float innerRuneRing = 1.0 - smoothstep(0.004, 0.012, abs(rn - 0.51));

                // Subtle alternating stone block shading
                float tileCheck = step(0.0, sin(rn * 18.0)) * 0.5 + step(0.0, sin(ang * 8.0)) * 0.5;
                half3 stoneCol = lerp(_StoneBaseColor.rgb, _StoneLightColor.rgb, tileCheck * 0.45h * topMask);
                // Side cliff/rim rocks slightly darker & cooler
                stoneCol = lerp(_StoneShadowColor.rgb * 1.15h, stoneCol, topMask);

                // Apply inlaid gold meridian rings & subtle dark masonry grooves
                half goldMask = saturate(max(max(ring1, ring2), max(ring3, spokes * step(0.16, rn) * step(rn, 0.91)))) * topMask;
                stoneCol = lerp(stoneCol, _GoldTrimColor.rgb, goldMask * 0.88h);

                // Soft cel lighting
                half3 litCol = stoneCol * lerp(_StoneShadowColor.rgb + half3(0.45h, 0.48h, 0.55h), mainLight.color * 0.92h + half3(0.32h, 0.35h, 0.42h), celLit);

                // Subtle glowing cyan meridian energy conduit ring (pulses gently!)
                half pulse = 0.72h + 0.28h * sin(_Time.y * 2.1h + rn * 6.0h);
                half conduit = saturate(innerRuneRing + (1.0 - smoothstep(0.004, 0.011, abs(rel.x))) * step(0.34, rn) * step(rn, 0.95) * step(0.0, rel.y)) * topMask;
                litCol += _RuneGlowColor.rgb * conduit * pulse * _RunePulse;

                return half4(litCol, 1.0h);
            }
            ENDHLSL
        }
    }
}
