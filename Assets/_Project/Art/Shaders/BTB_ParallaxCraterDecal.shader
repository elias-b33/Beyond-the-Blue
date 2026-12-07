Shader "BeyondTheBlue/ParallaxCraterDecal"
{
    Properties
    {
        [Header(Textures)]
        _MainTex ("Crater Fracture 2K (R=Cracks, G=Height, B=LipBevel, A=Scorch)", 2D) = "black" {}
        _ColorLutTex ("2D ACES Color Ramp LUT (Row 3 = Molten Cooling)", 2D) = "white" {}

        [Header(Parallax Occlusion Mapping)]
        _ParallaxDepth ("Tangent-Space POM Chasm Depth", Range(0.0, 0.25)) = 0.10

        [Header(Fracture Expansion and Thermal Cooling)]
        _ExpandProgress ("Outward Fracture Expansion (0..1.25)", Range(0.0, 1.35)) = 1.15
        _CoolProgress ("Thermal Cooling Walk (0=White-Gold, 1=Charred Basalt)", Range(0.0, 1.0)) = 0.0
        _UseLut ("Use 2D Color LUT (0=Fallback Colors, 1=LUT)", Float) = 1.0
        _LutRow ("LUT Row V Coordinate (Row 3 of 8 = 0.4375)", Range(0.0, 1.0)) = 0.4375
        _GlowIntensity ("Molten Chasm HDR Intensity", Range(0.0, 4.0)) = 1.85

        [Header(Cracked Marble Lip and Scorch)]
        [HDR] _LipRimColor ("Warm Chasm-Lit Marble Lip Color (HDR)", Color) = (1.85, 0.72, 0.24, 1.0)
        _LipRimIntensity ("Marble Lip Bevel Rim Intensity", Range(0.0, 2.5)) = 1.05
        _ScorchColor ("Charred Volcanic Basalt Scorch Color", Color) = (0.045, 0.028, 0.032, 1.0)
        _ScorchStrength ("Scorch & Pebble Opacity", Range(0.0, 1.5)) = 0.92

        [Header(Non LUT Cooling Fallback Colors)]
        [HDR] _FissureCrimsonColor ("Glowing Ruby Fissure Edge (HDR)", Color) = (2.10, 0.18, 0.04, 1.0)
        [HDR] _CrackGlowColor ("Molten Tangerine Magma (HDR)", Color) = (2.65, 0.72, 0.09, 1.0)
        [HDR] _CoreColor ("Incandescent White-Gold Chasm Core (HDR)", Color) = (3.10, 2.75, 2.05, 1.0)

        [Header(Deterministic Time and Fade)]
        _UseCustomTime ("Use Custom Scrubbable Time (0=_Time.y, 1=_VfxTime)", Float) = 0.0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0.0
        _PulseSpeed ("Magma Thermal Pulse Speed", Range(0.0, 16.0)) = 7.2
        _PulseAmp ("Magma Thermal Pulse Amplitude", Range(0.0, 0.35)) = 0.10
        _Alpha ("Master Opacity", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+52"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ParallaxCraterForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                half4  color       : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
            TEXTURE2D(_ColorLutTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _ColorLutTex_ST;
                half   _ParallaxDepth;
                half   _ExpandProgress;
                half   _CoolProgress;
                half   _UseLut;
                half   _LutRow;
                half   _GlowIntensity;
                half4  _LipRimColor;
                half   _LipRimIntensity;
                half4  _ScorchColor;
                half   _ScorchStrength;
                half4  _FissureCrimsonColor;
                half4  _CrackGlowColor;
                half4  _CoreColor;
                half   _UseCustomTime;
                float  _VfxTime;
                half   _PulseSpeed;
                half   _PulseAmp;
                half   _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);

                // Guard against procedural meshes without explicit tangent streams
                float3 tangentOS = IN.tangentOS.xyz;
                float tangentSign = (abs(IN.tangentOS.w) > 0.01) ? IN.tangentOS.w : 1.0;
                if (dot(tangentOS, tangentOS) < 1e-4)
                {
                    float3 upRef = (abs(IN.normalOS.y) < 0.99) ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                    tangentOS = normalize(cross(upRef, IN.normalOS));
                    tangentSign = 1.0;
                }
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, float4(tangentOS, tangentSign));

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = normInputs.tangentWS;
                OUT.bitangentWS = normInputs.bitangentWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                // Precompute screen-space UV derivatives before any clip() (zero D3D11 gradient warnings in POM loop)
                float2 uvDx = ddx(IN.uv);
                float2 uvDy = ddy(IN.uv);

                float2 centered = (IN.uv - 0.5) * 2.0;
                half rad = (half)length(centered);

                // Scorch and crater fade cleanly to 0 at r = 0.88 (zero hard disc boundary)
                half outerFade = 1.0h - smoothstep(0.66h, 0.88h, rad);
                clip(outerFade - 0.002h);

                // Outward fracture propagation wave + hot leading crack tip
                half expandMask = (1.0h - smoothstep(_ExpandProgress - 0.14h, _ExpandProgress, rad)) * outerFade;
                clip(expandMask - 0.002h);

                half expandFront = smoothstep(_ExpandProgress - 0.22h, _ExpandProgress - 0.06h, rad)
                                 * (1.0h - smoothstep(_ExpandProgress - 0.04h, _ExpandProgress + 0.02h, rad))
                                 * step(0.02h, _ExpandProgress)
                                 * (1.0h - smoothstep(1.05h, 1.24h, _ExpandProgress));

                // Surface-level sample for marble lip bevel (B) and charred scorch (A)
                half4 mSurf = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, IN.uv, uvDx, uvDy);

                // 6-Step Tangent-Space Parallax Occlusion Mapping (POM) into sunken chasm
                float3 T = SafeNormalize(IN.tangentWS);
                float3 B = SafeNormalize(IN.bitangentWS);
                float3 N = SafeNormalize(IN.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 viewDirTS = float3(dot(viewDirWS, T), dot(viewDirWS, B), dot(viewDirWS, N));

                // Clamp grazing denominator so deep oblique views remain artifact-free
                float vz = max(abs(viewDirTS.z), 0.35);
                float2 parallaxDir = (-viewDirTS.xy / vz) * (float)_ParallaxDepth;

                const int POM_STEPS = 6;
                const float layerStep = 1.0 / (float)POM_STEPS;
                float2 uvStep = parallaxDir * layerStep;

                float curLayerDepth = 0.0;
                float2 curUV = IN.uv;
                // Heightmap G: 1.0 = intact marble floor, 0.0 = deep molten chasm
                float curTexDepth = 1.0 - (float)mSurf.g;

                float prevLayerDepth = 0.0;
                float prevTexDepth = curTexDepth;
                float2 prevUV = curUV;

                [unroll]
                for (int i = 0; i < POM_STEPS; i++)
                {
                    if (curLayerDepth < curTexDepth)
                    {
                        prevLayerDepth = curLayerDepth;
                        prevTexDepth = curTexDepth;
                        prevUV = curUV;

                        curLayerDepth += layerStep;
                        curUV += uvStep;
                        curTexDepth = 1.0 - (float)SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, clamp(curUV, float2(0.002, 0.002), float2(0.998, 0.998)), uvDx, uvDy).g;
                    }
                }

                // Linear refinement between the final two POM intersection steps
                float afterDepth = curTexDepth - curLayerDepth;
                float beforeDepth = prevTexDepth - prevLayerDepth;
                float2 pomUV = curUV;
                if (afterDepth < 0.0 && beforeDepth > 0.0)
                {
                    float interpT = saturate(beforeDepth / max(1e-4, beforeDepth - afterDepth));
                    pomUV = lerp(prevUV, curUV, interpT);
                }
                pomUV = clamp(pomUV, float2(0.002, 0.002), float2(0.998, 0.998));

                half4 mPom = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, pomUV, uvDx, uvDy);
                half chasmDepth = saturate(1.0h - mPom.g);

                // Deterministic time for organic molten pulse
                float t = (_UseCustomTime > 0.5h) ? _VfxTime : _Time.y;
                half pulse = (1.0h - _PulseAmp) + _PulseAmp * (half)sin(t * (float)_PulseSpeed - (float)rad * 6.5);

                // Thermal heat field: center & deepest chasm stay incandescent longest; outer fissures cool first
                half radialHeat = 1.0h - smoothstep(0.06h, 0.80h, rad);
                half rawHeat = saturate(chasmDepth * 0.68h + mPom.r * 0.36h + radialHeat * 0.26h + expandFront * 0.55h);
                half cooledHeat = saturate(rawHeat * (1.0h - _CoolProgress * 0.85h) - _CoolProgress * 0.16h + expandFront * 0.38h);

                // Sample 2D ACES Color LUT Row 3 (White-Gold -> Molten Tangerine -> Ruby -> Dark Ember -> Basalt)
                half3 magmaCol;
                if (_UseLut > 0.5h)
                {
                    half3 lutRgb = SAMPLE_TEXTURE2D(_ColorLutTex, sampler_LinearClamp, float2(clamp((float)cooledHeat, 0.004, 0.996), (float)_LutRow)).rgb;
                    // Scale down HDR boost gracefully as chasm cools to charred basalt
                    half coolHdrScale = lerp(_GlowIntensity, max(0.35h, _GlowIntensity * 0.25h), _CoolProgress);
                    magmaCol = lutRgb * coolHdrScale * pulse;
                }
                else
                {
                    half3 c = lerp(_ScorchColor.rgb, _FissureCrimsonColor.rgb, smoothstep(0.10h, 0.42h, cooledHeat));
                    c = lerp(c, _CrackGlowColor.rgb, smoothstep(0.38h, 0.72h, cooledHeat));
                    c = lerp(c, _CoreColor.rgb, smoothstep(0.72h, 0.96h, cooledHeat));
                    magmaCol = c * lerp(_GlowIntensity, 0.40h, _CoolProgress) * pulse;
                }

                // Fissure mask (deep POM chasm + tectonic crack mask) & surface charred scorch
                half crackMask = smoothstep(0.08h, 0.34h, max(mPom.r, chasmDepth * 0.88h)) * expandMask;
                half scorchMask = saturate(mSurf.a * _ScorchStrength) * outerFade * expandMask;

                // Cracked marble lip bevel rim highlight (mSurf.b) warmly illuminated from chasm below
                half lipMask = saturate(mSurf.b) * expandMask * (1.0h - crackMask * 0.55h);
                half3 lipGlow = _LipRimColor.rgb * _LipRimIntensity * lerp(1.0h, 0.18h, _CoolProgress) * pulse;

                // Final composition: charred basalt scorch -> warm marble lip bevel -> deep parallax magma chasm
                half3 col = _ScorchColor.rgb;
                col += lipGlow * lipMask;
                col = lerp(col, magmaCol, crackMask);

                // Hot leading fracture tear rim during outward propagation
                half tipCrack = expandFront * max(mSurf.r, mPom.r) * expandMask;
                col += _CoreColor.rgb * (tipCrack * 0.65h);

                half alpha = saturate(max(crackMask * 0.99h, max(scorchMask * 0.90h, lipMask * 0.72h))) * _Alpha * IN.color.a;
                clip(alpha - 0.006h);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
