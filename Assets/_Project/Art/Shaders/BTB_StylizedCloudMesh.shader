Shader "BeyondTheBlue/StylizedCloudMesh"
{
    Properties
    {
        _CloudLitColor ("Sunlit Cream Crest", Color) = (1.00, 0.99, 0.95, 1)
        _CloudMidColor ("Mid Azure-White Belly", Color) = (0.78, 0.88, 0.98, 1)
        _CloudShadowColor ("Periwinkle Cloud Shadow", Color) = (0.48, 0.62, 0.88, 1)
        [HDR] _BacklitColor ("Sunlit Silver-Lining Glow", Color) = (1.55, 1.38, 1.05, 1)
        _HorizonFadeColor ("Horizon Blend Tint", Color) = (0.70, 0.89, 1.00, 1)
        _DomainDim ("Decree Domain Dim", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
        }

        Pass
        {
            Name "StylizedCloudMesh"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "BTB_Atmosphere.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CloudLitColor;
                half4 _CloudMidColor;
                half4 _CloudShadowColor;
                half4 _BacklitColor;
                half4 _HorizonFadeColor;
                half _DomainDim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                // Very slow majestic breathing drift on towering Ghibli cumulus tops
                posWS.y += sin(_Time.y * 0.25 + posWS.x * 0.04 + posWS.z * 0.04) * 0.35 * saturate(IN.color.g);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                // Custom Data-Transferred smooth dome normals from Blender!
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);

                // Smooth painterly 3-band Makoto Shinkai / Ghibli cumulus shading using Data-Transferred normals!
                half NdotL = dot(N, L);
                half heightLift = saturate(IN.color.g); // Vertex G = 0 at base, 1 at soaring top crown
                half shadeVal = saturate(NdotL * 0.55h + 0.42h + heightLift * 0.22h);

                half band1 = smoothstep(0.28h, 0.46h, shadeVal);
                half band2 = smoothstep(0.58h, 0.76h, shadeVal);

                half3 col = lerp(_CloudShadowColor.rgb, _CloudMidColor.rgb, band1);
                col = lerp(col, _CloudLitColor.rgb, band2);

                // Warm backlit golden silver-lining along billowing cloud rims
                half backlit = pow(saturate(dot(V, -L)), 2.5h);
                half rim = pow(1.0h - saturate(dot(N, V)), 2.2h);
                col += _BacklitColor.rgb * (rim * (0.20h + 0.55h * backlit) * smoothstep(0.15h, 0.85h, heightLift));

                // Softly blend flat underside into luminous pastel sky horizon
                half baseSoft = 1.0h - smoothstep(0.0h, 0.28h, heightLift);
                col = lerp(col, _HorizonFadeColor.rgb, baseSoft * 0.55h);

                // Decree Domain dim (deep indigo nocturnal thunderhead silhouettes!)
                half dim = max(_DomainDim, _BTB_DomainDim);
                half3 nightCloud = lerp(half3(0.08h, 0.10h, 0.22h), half3(0.22h, 0.18h, 0.36h), band2);
                col = lerp(col, nightCloud, dim);

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
