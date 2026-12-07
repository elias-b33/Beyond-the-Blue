Shader "BeyondTheBlue/StylizedCloudSea"
{
    Properties
    {
        _CloudHeightMap ("Seamless Worley-FBM Cloud Billow Map", 2D) = "gray" {}
        _CloudLitColor ("Sunlit Cream Cloud Crest", Color) = (1.00, 0.99, 0.96, 1)
        _CloudMidColor ("Cloud Mid Azure", Color) = (0.72, 0.87, 0.99, 1)
        _CloudShadowColor ("Cloud Deep Periwinkle Shadow", Color) = (0.44, 0.64, 0.90, 1)
        _ScrollSpeed ("Drift Speed (XY)", Vector) = (0.012, 0.007, 0, 0)
        _CloudScale ("Cloud Pattern Scale", Float) = 0.016
        _FadeRadius ("Horizon Fade Radius", Float) = 135.0
        _SoftIntersectDepth ("Soft Rock Intersection Fade (m)", Float) = 4.2
        _Opacity ("Layer Opacity", Range(0, 1)) = 0.95
        _MinCoverage ("Minimum Cloud Valley Coverage", Range(0, 0.85)) = 0.0
        _DomainDim ("Ultimate Domain Dim", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-120"
        }

        Pass
        {
            Name "StylizedCloudSea"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "BTB_Atmosphere.hlsl"

            TEXTURE2D(_CloudHeightMap); SAMPLER(sampler_CloudHeightMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudHeightMap_ST;
                half4  _CloudLitColor;
                half4  _CloudMidColor;
                half4  _CloudShadowColor;
                float4 _ScrollSpeed;
                float  _CloudScale;
                float  _FadeRadius;
                float  _SoftIntersectDepth;
                half   _Opacity;
                half   _MinCoverage;
                half   _DomainDim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float  eyeDepth   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float BTB_CloudHash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            // Quintic value noise returning float3(value, dValue/dx, dValue/dz) for smooth analytical cloud normals!
            float3 BTB_CloudNoiseDeriv(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);

                float2 u  = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

                float a = BTB_CloudHash(i);
                float b = BTB_CloudHash(i + float2(1.0, 0.0));
                float c = BTB_CloudHash(i + float2(0.0, 1.0));
                float d = BTB_CloudHash(i + float2(1.0, 1.0));

                float k0 = a;
                float k1 = b - a;
                float k2 = c - a;
                float k3 = a - b - c + d;

                float val = k0 + k1 * u.x + k2 * u.y + k3 * u.x * u.y;
                float2 grad = du * float2(k1 + k3 * u.y, k2 + k3 * u.x);
                return float3(val, grad.x, grad.y);
            }

            // Smooth domain-warped 3-octave macro FBM + soft cumulus pillow height & analytical slope
            float3 BTB_SampleMacroCloudField(float2 xz)
            {
                // Sweeping 65-95m Amphoreus / Makoto Shinkai cumulus banks (big sculptural cotton clouds, zero tiny polka dots!)
                float macroScale = max(0.002, _CloudScale * 1.65);
                float2 drift = _ScrollSpeed.xy * (_Time.y * 1.65);
                float2 p = xz * macroScale + drift;

                // Smooth macro domain warp breaks straight axes into swirling celestial cumulus continents
                float w1 = BTB_CloudNoiseDeriv(p * 0.58 + float2(1.7, 9.2) - drift * 0.35).x;
                float w2 = BTB_CloudNoiseDeriv(p * 0.58 + float2(8.3, 2.8) + drift * 0.25).x;
                float2 pWarped = p + float2(w1 - 0.5, w2 - 0.5) * 1.05;

                // 3-octave rotated analytical FBM with billowed cumulus ridge shaping
                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                const float2x2 rotT = float2x2(0.80, 0.60, -0.60, 0.80);

                float val = 0.0;
                float2 grad = float2(0.0, 0.0);
                float amp = 0.56;
                float freq = 1.0;
                float2x2 accumRot = float2x2(1.0, 0.0, 0.0, 1.0);

                float3 n0 = BTB_CloudNoiseDeriv(pWarped);
                val += n0.x * amp;
                grad += n0.yz * (amp * freq);

                // Octave 2 (puffy cumulus domes)
                pWarped = mul(rot, pWarped * 2.05 + float2(13.4, 7.1));
                accumRot = mul(rotT, accumRot);
                amp *= 0.52;
                freq *= 2.05;
                float3 n1 = BTB_CloudNoiseDeriv(pWarped);
                float puff1 = 1.0 - abs(n1.x * 2.0 - 1.0);
                float puff1Sign = (n1.x < 0.5) ? 2.0 : -2.0;
                val += lerp(n1.x, puff1, 0.38) * amp;
                grad += mul(accumRot, n1.yz) * (amp * freq * lerp(1.0, puff1Sign * 0.72, 0.38));

                // Octave 3 (soft wispy cumulus fringes)
                pWarped = mul(rot, pWarped * 2.15 + float2(5.9, 19.3));
                accumRot = mul(rotT, accumRot);
                amp *= 0.44;
                freq *= 2.15;
                float3 n2 = BTB_CloudNoiseDeriv(pWarped);
                float pillow = 1.0 - abs(n2.x * 2.0 - 1.0);
                float pillowSign = (n2.x < 0.5) ? 2.0 : -2.0;
                val += lerp(n2.x, pillow, 0.52) * amp;
                grad += mul(accumRot, n2.yz) * (amp * freq * lerp(1.0, pillowSign * 0.65, 0.52));

                // Crisp full-range cumulus contrast so sunlit cotton peaks burst bright white-cream over deep azure troughs!
                float h = saturate((val - 0.30) / 0.44);
                h = smoothstep(0.06, 0.94, h);
                return float3(h, grad.x, grad.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                // Fragment-only relief eliminates coarse 10x10 mesh popping completely!
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = ws;
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.eyeDepth = -TransformWorldToView(ws).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float2 xz = IN.positionWS.xz;
                float3 field = BTB_SampleMacroCloudField(xz);
                half h = (half)field.x;

                // Analytical sunlit cumulus hill normal (sculpted puffy Makoto Shinkai bills!)
                half3 billowN = normalize(half3(-field.y * 2.35, 1.0, -field.z * 2.35));

                Light mainLight = GetMainLight();
                float3 L = SafeNormalize(mainLight.direction);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half ndotl = dot(billowN, L);

                // Vivid painterly cumulus pillow shading: bright cream-gold cotton crests over periwinkle-azure undersides!
                half pillowShade = saturate(ndotl * 0.42h + h * 0.78h - 0.04h);
                half bandMid = smoothstep(0.18h, 0.50h, pillowShade);
                half bandLit = smoothstep(0.44h, 0.78h, pillowShade);

                // Warm sunlit cream-gold lift on sun-facing cumulus tops
                half3 warmCrestCol = lerp(_CloudLitColor.rgb, _CloudLitColor.rgb * half3(1.06h, 1.01h, 0.92h), 0.55h);
                half3 col = lerp(_CloudShadowColor.rgb, _CloudMidColor.rgb, bandMid);
                col = lerp(col, warmCrestCol, bandLit);

                // Warm golden Mie silver-lining glow toward the sun!
                half dim = max(_DomainDim, saturate((half)_BTB_DomainDim));
                half sunAlign = saturate((half)dot(-V, L));
                half silverLining = (pow(sunAlign, 3.5h) * 0.24h + pow(sunAlign, 12.0h) * 0.36h) * smoothstep(0.22h, 0.78h, h);
                col += half3(1.00h, 0.82h, 0.52h) * silverLining * (1.0h - dim * 0.85h);

                // Guarded soft scene-depth intersection fade around floating-island cliff roots & waterfalls!
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                    bool hasValidDepth = rawDepth > 0.0001;
                #else
                    bool hasValidDepth = rawDepth < 0.9999;
                #endif
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float depthDiff = hasValidDepth ? (sceneEyeDepth - IN.eyeDepth) : _SoftIntersectDepth;
                half softEdge = saturate((half)(depthDiff / max(0.25, _SoftIntersectDepth)));

                // Luminous misty collar where island rock pierces the cloud sea
                col = lerp(warmCrestCol, col, smoothstep(0.0h, 0.72h, softEdge));

                // Compute billow coverage & lush periwinkle valley trough shading when _MinCoverage > 0
                half billowDensity = smoothstep(0.10h, 0.46h, h);
                half coveredDensity = lerp(_MinCoverage, 1.0h, billowDensity);
                half valleyMask = (1.0h - billowDensity) * saturate(_MinCoverage * 1.6h);
                half3 troughCol = lerp(_CloudShadowColor.rgb, _CloudMidColor.rgb, 0.22h);
                col = lerp(col, troughCol, valleyMask * 0.38h);

                // Smoothly dim cloud sea into nocturnal indigo thunderhead banks during Decree Domain
                half3 nightCloud = lerp(half3(0.025h, 0.042h, 0.115h), half3(0.085h, 0.118h, 0.265h), bandLit);
                col = lerp(col, nightCloud, dim);

                // Seamless radial blend into exact Linear horizon sky color far out so foreground Citadel stays full of billowing clouds!
                float dist = length(xz);
                half3 horizonCol = BTB_GetHorizonFogColor(V, dim);
                half horizonBlend = smoothstep(_FadeRadius * 0.62, _FadeRadius * 0.96, dist);
                col = lerp(col, horizonCol, horizonBlend);

                half edgeFade = 1.0h - smoothstep(_FadeRadius * 0.72, _FadeRadius, dist);
                half alphaDensity = lerp(coveredDensity, max(coveredDensity, 0.65h), horizonBlend * 0.70h);
                half cloudAlpha = alphaDensity * edgeFade * _Opacity * smoothstep(0.0h, 0.35h, softEdge);

                return half4(col, saturate(cloudAlpha));
            }
            ENDHLSL
        }
    }
}
