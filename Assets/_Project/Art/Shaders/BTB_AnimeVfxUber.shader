Shader "BeyondTheBlue/AnimeVfxUber"
{
    Properties
    {
        [Header(Textures)]
        _MainTex ("Main Mask / Flipbook / Astrolabe", 2D) = "white" {}
        _FlowErosionTex ("Flow & Fiber Erosion (R=Fiber, G=Bite, BA=CurlFlow)", 2D) = "gray" {}
        _ColorLutTex ("2D ACES Color Ramp LUT (8 Rows)", 2D) = "white" {}

        [Header(Feature Toggles)]
        [Toggle(_VERT_DISPLACE)] _VertDisplace ("Enable Vertex Displacement", Float) = 0
        [Toggle(_POLAR_UV)] _PolarUV ("Enable Polar UV & Radial Reveal", Float) = 0
        [Toggle(_FLIPBOOK)] _Flipbook ("Enable Flipbook Atlas", Float) = 0
        [Toggle(_USE_FLOWMAP)] _UseFlowmap ("Enable Curl Flow UV Warp", Float) = 0
        [Toggle(_USE_LUT)] _UseLut ("Enable 2D ACES Color LUT", Float) = 1
        [Toggle(_SOFT_DEPTH)] _SoftDepthToggle ("Enable Soft Depth Fade", Float) = 1

        [Header(UV Channels and Particle Streams)]
        _UseUV1 ("Use UV1 For Flow/Erosion (0=UV0, 1=UV1)", Float) = 1
        _UseParticleStreams ("Use Particle Custom1/Custom2 Streams (0/1)", Float) = 0
        _VertexColorMode ("Vertex Color Mode (0=Mesh Weights, 1=RGB Tint)", Float) = 0

        [Header(Deterministic Scrubbable Time)]
        _UseCustomTime ("Use Custom Scrubbable Time (0=_Time.y, 1=_VfxTime)", Float) = 0
        _VfxTime ("Deterministic VFX Time (Seconds)", Float) = 0
        _SteppedFps ("Stepped Cel FPS (0=Smooth, 15/20=Sakuga Stepped)", Float) = 0

        [Header(UV Scrolling and Flow)]
        _MainScroll ("Main UV Scroll (XY) & Polar Spin (X)", Vector) = (0, 0, 0, 0)
        _FlowTiling ("Flow/Erosion UV Tiling (XY)", Vector) = (2.0, 1.5, 0, 0)
        _FlowScroll ("Flow/Erosion UV Scroll (XY)", Vector) = (-1.2, 0.2, 0, 0)
        _FlowStrength ("Curl Flow Warp Strength", Range(0.0, 0.35)) = 0.06

        [Header(Vertex Displacement)]
        _DisplaceAmp ("Normal Displacement Amplitude (Weighted by VCol.G)", Range(0.0, 1.5)) = 0.12

        [Header(Polar Radial Reveal)]
        _PolarKeepCartesian ("Polar Keep Cartesian Disc UV (0=Polar Remap, 1=Spin Disc)", Float) = 0
        _PolarTiling ("Polar UV Tiling (X=Angle, Y=Radius)", Vector) = (1, 1, 0, 0)
        _RevealProgress ("Clockwise Angular Reveal (0..1)", Range(0.0, 1.0)) = 1.0
        _RevealFeather ("Angular Reveal Feather", Range(0.005, 0.25)) = 0.05
        _RevealStartAngle ("Reveal Start Angle Offset (0..1)", Range(0.0, 1.0)) = 0.0
        _RevealUseTexB ("Drive Reveal From Mask.B (0=Angle, 1=Tex.B)", Float) = 0.0

        [Header(Flipbook Atlas and 3 Tone Smoke)]
        _FlipbookGrid ("Flipbook Grid (X=Cols, Y=Rows)", Vector) = (4, 4, 0, 0)
        _FlipbookFrame ("Flipbook Base Frame Index", Float) = 0.0
        _FlipbookFps ("Flipbook Playback FPS", Float) = 15.0
        _FlipbookBlend ("Flipbook Frame Crossfade (0=Stepped, 1=Smooth)", Range(0.0, 1.0)) = 0.0
        _FlipbookLoop ("Flipbook Loop (0=Clamp, 1=Loop)", Float) = 1.0
        _FlipbookWrapUV ("Flipbook Wrap U Inside Cell (0=Clamp Billboard, 1=Wrap Cylinder)", Float) = 0.0
        _SmokeTintMode ("3-Tone Stylized Smoke Mode (0=Off, 1=RGB Smoke)", Float) = 0.0
        _SmokeLitColor ("Smoke Lit Cool-Slate (#EDF2F7)", Color) = (0.9294, 0.9490, 0.9686, 1.0)
        _SmokeMidColor ("Smoke Mid Slate (#98A6B8)", Color) = (0.5961, 0.6510, 0.7216, 1.0)
        _SmokeShadowColor ("Smoke Deep Shadow (#3D4E68)", Color) = (0.2392, 0.3059, 0.4078, 1.0)

        [Header(Erosion Sweep and Burn Frontier)]
        _ErosionAmount ("Fiber Erosion Amount (0=Solid, 1.15=Gone)", Range(0.0, 1.2)) = 0.0
        _ErosionSharpness ("Cel Edge Sharpness", Range(0.015, 0.35)) = 0.055
        _ErosionNoiseWeight ("Fiber Noise Influence (0=Clean Mask, 1=Full Fiber)", Range(0.0, 1.0)) = 1.0
        _TipErosionBias ("Tip/Outer Erosion Bias (VCol.R Weight)", Range(0.0, 1.0)) = 0.30
        _BurnWidth ("Burn Frontier Width", Range(0.0, 0.35)) = 0.10
        _BurnBoost ("Burn Frontier Intensity Boost", Range(0.0, 2.5)) = 0.45
        _UseSweep ("Use Directional UV0.X Sweep (0/1)", Float) = 0.0
        _SweepHead ("Sweep Head Progress", Range(-0.2, 1.8)) = 1.15
        _SweepTail ("Sweep Tail Cut", Range(-0.5, 1.4)) = -0.15

        [Header(Color LUT and HDR Core)]
        _LutRow ("LUT Row V Coordinate (Row k = (k+0.5)/8)", Range(0.0, 1.0)) = 0.0625
        _HdrMultiplier ("HDR Emissive Multiplier (Body 1.15-1.65, Spine 2.4-3.6)", Range(0.1, 6.0)) = 1.45
        _CoreWeight ("Mask.G Energy Weight Into LUT", Range(0.0, 1.5)) = 0.55
        _RidgeBoost ("Cutting-Ridge Highlight Boost (VCol.B Weight)", Range(0.0, 1.5)) = 0.35
        _StreakWeight ("Mask.B Streak / Fork Energy Weight", Range(0.0, 1.0)) = 0.0
        _CoronaAlphaWeight ("Mask.A Outer Corona Shape Weight", Range(0.0, 1.0)) = 0.0
        _CoreThreshold ("White-Hot Core Threshold", Range(0.5, 0.98)) = 0.82
        _CoreMaskWeight ("White-Hot Core Cap Weight (0=LUT Only, 1=Razor Core)", Range(0.0, 1.0)) = 0.35

        [Header(Non LUT Color Fallback)]
        [HDR] _OuterColor ("Outer Jewel Color (HDR)", Color) = (1.65, 0.16, 0.03, 1.0)
        [HDR] _MidColor ("Mid-Body Saturated Color (HDR)", Color) = (1.95, 0.62, 0.08, 1.0)
        [HDR] _CoreColor ("White-Hot Core Color (HDR)", Color) = (1.25, 1.18, 1.02, 1.0)
        [HDR] _BurnColor ("Burn Frontier Color (HDR)", Color) = (2.10, 0.45, 0.05, 1.0)

        [Header(Volume Depth and Blend)]
        _FresnelPower ("Volumetric Fresnel Edge Fade Power (0=Off)", Range(0.0, 5.0)) = 0.0
        _SoftDepth ("Soft Depth Fade Distance", Range(0.0, 3.0)) = 0.45
        _Alpha ("Master Opacity", Range(0.0, 1.0)) = 1.0

        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "AnimeVfxUberForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #pragma shader_feature_local _VERT_DISPLACE
            #pragma shader_feature_local _POLAR_UV
            #pragma shader_feature_local _FLIPBOOK
            #pragma shader_feature_local _USE_FLOWMAP
            #pragma shader_feature_local _USE_LUT
            #pragma shader_feature_local _SOFT_DEPTH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(_SOFT_DEPTH)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float4 custom1    : TEXCOORD2;
                float4 custom2    : TEXCOORD3;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float4 custom1    : TEXCOORD2;
                float4 custom2    : TEXCOORD3;
                float3 positionWS : TEXCOORD4;
                float3 normalWS   : TEXCOORD5;
                float  viewDepth  : TEXCOORD6;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);        SAMPLER(sampler_MainTex);
            TEXTURE2D(_FlowErosionTex); SAMPLER(sampler_FlowErosionTex);
            TEXTURE2D(_ColorLutTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _FlowErosionTex_ST;
                float4 _ColorLutTex_ST;

                half   _VertDisplace;
                half   _PolarUV;
                half   _Flipbook;
                half   _UseFlowmap;
                half   _UseLut;
                half   _SoftDepthToggle;

                half   _UseUV1;
                half   _UseParticleStreams;
                half   _VertexColorMode;

                half   _UseCustomTime;
                float  _VfxTime;
                float  _SteppedFps;

                float4 _MainScroll;
                float4 _FlowTiling;
                float4 _FlowScroll;
                half   _FlowStrength;

                half   _DisplaceAmp;

                half   _PolarKeepCartesian;
                float4 _PolarTiling;
                half   _RevealProgress;
                half   _RevealFeather;
                half   _RevealStartAngle;
                half   _RevealUseTexB;

                float4 _FlipbookGrid;
                float  _FlipbookFrame;
                float  _FlipbookFps;
                half   _FlipbookBlend;
                half   _FlipbookLoop;
                half   _FlipbookWrapUV;
                half   _SmokeTintMode;
                half4  _SmokeLitColor;
                half4  _SmokeMidColor;
                half4  _SmokeShadowColor;

                half   _ErosionAmount;
                half   _ErosionSharpness;
                half   _ErosionNoiseWeight;
                half   _TipErosionBias;
                half   _BurnWidth;
                half   _BurnBoost;
                half   _UseSweep;
                half   _SweepHead;
                half   _SweepTail;

                half   _LutRow;
                half   _HdrMultiplier;
                half   _CoreWeight;
                half   _RidgeBoost;
                half   _StreakWeight;
                half   _CoronaAlphaWeight;
                half   _CoreThreshold;
                half   _CoreMaskWeight;

                half4  _OuterColor;
                half4  _MidColor;
                half4  _CoreColor;
                half4  _BurnColor;

                half   _FresnelPower;
                half   _SoftDepth;
                half   _Alpha;

                half   _SrcBlend;
                half   _DstBlend;
            CBUFFER_END

            float GetDeterministicVfxTime()
            {
                float rawT = (_UseCustomTime > 0.5h) ? _VfxTime : _Time.y;
                return (_SteppedFps > 0.5) ? (floor(rawT * _SteppedFps) / _SteppedFps) : rawT;
            }

            float2 ComputeFlipbookUV(float2 localUV, float frameIndex, float cols, float rows)
            {
                float idx = floor(frameIndex + 0.5);
                float rowFromTop = floor((idx + 0.001) / cols);
                float col = idx - rowFromTop * cols;
                float rowFromBottom = (rows - 1.0) - rowFromTop;
                float2 cellLocal = (_FlipbookWrapUV > 0.5h)
                    ? float2(lerp(0.004, 0.996, frac(localUV.x)), clamp(localUV.y, 0.004, 0.996))
                    : clamp(localUV, float2(0.002, 0.002), float2(0.998, 0.998));
                return (cellLocal + float2(col, rowFromBottom)) * float2(1.0 / cols, 1.0 / rows);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posOS = IN.positionOS.xyz;

            #if defined(_VERT_DISPLACE)
                float stepT = GetDeterministicVfxTime();
                float2 dispBaseUV = (_UseUV1 > 0.5h) ? IN.uv1 : IN.uv0;
                float2 dispUV = dispBaseUV * _FlowTiling.xy + _FlowScroll.xy * stepT;
                if (_UseParticleStreams > 0.5h)
                {
                    dispUV += IN.custom2.xy;
                }
                float disp = SAMPLE_TEXTURE2D_LOD(_FlowErosionTex, sampler_FlowErosionTex, dispUV, 0).r;
                float dispWeight = (_VertexColorMode < 0.5h) ? (float)IN.color.g : 1.0;
                posOS += IN.normalOS * ((disp - 0.5) * (float)_DisplaceAmp * dispWeight);
            #endif

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDepth = -posInputs.positionVS.z;
                OUT.uv0 = TRANSFORM_TEX(IN.uv0, _MainTex);
                OUT.uv1 = IN.uv1;
                OUT.custom1 = IN.custom1;
                OUT.custom2 = IN.custom2;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float stepT = GetDeterministicVfxTime();

                // ParticleSystem Custom Vertex Streams (strictly gated by _UseParticleStreams)
                half erosionAmt = _ErosionAmount;
                half lutRow = _LutRow;
                half hdrMult = _HdrMultiplier;
                half sweepHead = _SweepHead;
                half sweepTail = _SweepTail;
                float2 streamScroll = float2(0.0, 0.0);
                float streamFlipPhase = -1.0;

                if (_UseParticleStreams > 0.5h)
                {
                    erosionAmt = _ErosionAmount + (half)IN.custom1.x;
                    if (IN.custom1.y > 0.001)
                    {
                        lutRow = (half)IN.custom1.y;
                    }
                    hdrMult = _HdrMultiplier * max(0.0h, 1.0h + (half)IN.custom1.z);
                    if (IN.custom1.w > 0.0001)
                    {
                        streamFlipPhase = IN.custom1.w;
                    }
                    streamScroll = IN.custom2.xy;
                    if (abs(IN.custom2.z) > 0.0001)
                    {
                        sweepHead = (half)IN.custom2.z;
                    }
                    if (abs(IN.custom2.w) > 0.0001)
                    {
                        sweepTail = (half)IN.custom2.w;
                    }
                }

                // Vertex color interpretation:
                // Mode 0 (FBX VFX Meshes): R=ErosionBias, G=DisplaceWeight, B=RidgeBoost, A=SeamFade
                // Mode 1 (ParticleSystems): RGB=Tint, A=Opacity
                half vErodeBias = (_VertexColorMode < 0.5h) ? IN.color.r : 0.0h;
                half vRidgeBoost = (_VertexColorMode < 0.5h) ? IN.color.b : 0.0h;
                half vAlpha = IN.color.a;
                // Only ParticleSystem Mode 1 multiplies RGB vertex color as tint; Mesh Mode 0 & Debris Stone Mode 2 use RGB as linear weights!
                half3 vTint = (_VertexColorMode > 0.5h && _VertexColorMode < 1.5h) ? IN.color.rgb : half3(1.0h, 1.0h, 1.0h);

                // Dual UV seamless flow & fiber erosion lookup
                float2 flowBaseUV = (_UseUV1 > 0.5h) ? IN.uv1 : IN.uv0;
                float2 flowUV = flowBaseUV * _FlowTiling.xy + _FlowScroll.xy * stepT + streamScroll;
                half4 fiber = SAMPLE_TEXTURE2D(_FlowErosionTex, sampler_FlowErosionTex, flowUV);

                // Main UV computation with optional Polar UV & clockwise angular reveal
                float2 mainUV = IN.uv0;
                half revealMask = 1.0h;
                half revealTip = 0.0h;
                half polarAngleCW = 0.0h;

            #if defined(_POLAR_UV)
                float2 centered = IN.uv0 - 0.5;
                float polarRadius = length(centered) * 2.0;
                // Clockwise angle 0..1 starting at 12 o'clock (+Y)
                polarAngleCW = (half)frac(atan2(centered.x, centered.y) * 0.15915494 + 1.0);

                if (_PolarKeepCartesian > 0.5h)
                {
                    // Rotate Cartesian disc UV cleanly around center for Meridian Astrolabe sigil
                    float spinRad = _MainScroll.x * stepT * 6.2831853;
                    float sR, cR;
                    sincos(spinRad, sR, cR);
                    float2 rotP = float2(centered.x * cR - centered.y * sR, centered.x * sR + centered.y * cR);
                    mainUV = rotP + 0.5;
                }
                else
                {
                    // Convert centered UV0 into (angle01, radius)
                    mainUV = float2((float)polarAngleCW * _PolarTiling.x + _MainScroll.x * stepT,
                                    polarRadius * _PolarTiling.y + _MainScroll.y * stepT);
                }
            #else
                mainUV = IN.uv0 + _MainScroll.xy * stepT + streamScroll;
            #endif

                // Curl flow UV warp
                float2 flowWarp = float2(0.0, 0.0);
            #if defined(_USE_FLOWMAP)
                flowWarp = (float2)(fiber.ba - 0.5h) * (float)_FlowStrength;
                mainUV += flowWarp;
            #endif

                // Main texture sample (with optional stepped/crossfaded Flipbook Atlas)
                half4 maskSample;
            #if defined(_FLIPBOOK)
                float cols = max(1.0, floor(_FlipbookGrid.x + 0.5));
                float rows = max(1.0, floor(_FlipbookGrid.y + 0.5));
                float totalFrames = cols * rows;
                float rawFrame = (streamFlipPhase >= 0.0)
                    ? (streamFlipPhase * max(1.0, totalFrames - 0.001))
                    : (_FlipbookFrame + stepT * _FlipbookFps);
                float frameF = (_FlipbookLoop > 0.5h)
                    ? fmod(max(0.0, rawFrame), totalFrames)
                    : clamp(rawFrame, 0.0, totalFrames - 0.001);
                float frame0 = floor(frameF);

                float2 cellUV0 = ComputeFlipbookUV(mainUV, frame0, cols, rows);
                maskSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cellUV0);

                if (_FlipbookBlend > 0.01h)
                {
                    float frame1 = (_FlipbookLoop > 0.5h)
                        ? fmod(frame0 + 1.0, totalFrames)
                        : min(frame0 + 1.0, totalFrames - 1.0);
                    float2 cellUV1 = ComputeFlipbookUV(mainUV, frame1, cols, rows);
                    half4 maskNext = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cellUV1);
                    maskSample = lerp(maskSample, maskNext, (half)(frac(frameF) * (float)_FlipbookBlend));
                }
            #else
                maskSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mainUV);
            #endif

                // Clockwise angular reveal (supports both continuous angle and texture B reveal ramp)
            #if defined(_POLAR_UV)
                if (_RevealProgress < 0.999h)
                {
                    half revCoord = (_RevealUseTexB > 0.5h) ? maskSample.b : frac(polarAngleCW + _RevealStartAngle);
                    half feather = max(0.005h, _RevealFeather);
                    half revSpan = _RevealProgress * (1.0h + feather);
                    revealMask = (1.0h - smoothstep(revSpan - feather, revSpan, revCoord)) * step(0.001h, _RevealProgress);
                    revealTip = smoothstep(revSpan - feather * 2.2h, revSpan - feather * 0.45h, revCoord)
                              * revealMask
                              * (1.0h - step(0.995h, _RevealProgress));
                }
            #endif

                // Directional sweep along static UV0.x
                half sweepMask = 1.0h;
                half leadingTipBoost = 0.0h;
                if (_UseSweep > 0.5h)
                {
                    half u = (half)IN.uv0.x;
                    half head = 1.0h - smoothstep(sweepHead - 0.12h, sweepHead, u);
                    half tail = smoothstep(sweepTail, sweepTail + 0.24h, u);
                    sweepMask = saturate(head * tail);
                    leadingTipBoost = saturate(1.0h - abs(u - (sweepHead - 0.06h)) * 10.0h) * sweepMask;
                }

                // Shape silhouette: ALWAYS gate RGB masks by maskSample.a so straight-alpha flipbooks (SparkGlint/Smoke/Plasma/Lightning) never draw solid squares!
                half baseMask = (_SmokeTintMode > 0.5h)
                    ? maskSample.a
                    : saturate(max(maskSample.r, maskSample.g) * maskSample.a + maskSample.a * _CoronaAlphaWeight);
                half shape = baseMask * vAlpha * sweepMask * revealMask;

                // Anisotropic fiber erosion + crisp cel silhouette cutout + tight burn frontier
                half erodeField = lerp(fiber.r, fiber.g, 0.35h) - vErodeBias * _TipErosionBias;
                half fieldFactor = lerp(1.0h, 0.32h + 0.76h * saturate(erodeField), _ErosionNoiseWeight);
                half edgeDelta = shape * fieldFactor - erosionAmt;

                half sharp = max(0.015h, _ErosionSharpness);
                half alpha = smoothstep(0.0h, sharp, edgeDelta);

                half burnW = max(0.015h, _BurnWidth);
                half burnStart = sharp * 0.65h;
                half burnBand = smoothstep(0.0h, burnStart, edgeDelta)
                              * (1.0h - smoothstep(burnStart + burnW * 0.35h, burnStart + burnW, edgeDelta))
                              * step(0.005h, _BurnWidth);

                // Shading: Mode 2 = 3D Cel-Shaded Fractured Marble Debris + Molten Underside | SmokeTintMode = 3-Tone Smoke | LUT | 4-Stop Ramp
                half3 col;
                if (_VertexColorMode > 1.5h)
                {
                    // Mode 2: Real sunlit cel-shaded carved sanctuary marble top/sides + cooling molten magma strictly on jagged underside (IN.color.b)!
                    float3 nDebris = SafeNormalize(IN.normalWS);
                    half ndotl = saturate((half)dot(nDebris, _MainLightPosition.xyz) * 0.5h + 0.5h);
                    half cel = smoothstep(0.36h, 0.54h, ndotl);
                    half3 stoneCol = lerp(_MidColor.rgb, _OuterColor.rgb, cel);
                    half moltenMask = smoothstep(0.35h, 0.85h, IN.color.b) * saturate(_CoreMaskWeight);
                    col = lerp(stoneCol, _CoreColor.rgb * hdrMult, moltenMask);
                    alpha = 1.0h;
                }
                else if (_SmokeTintMode > 0.5h)
                {
                    half wSum = max(0.001h, maskSample.r + maskSample.g + maskSample.b);
                    col = (_SmokeLitColor.rgb * maskSample.r
                         + _SmokeMidColor.rgb * maskSample.g
                         + _SmokeShadowColor.rgb * maskSample.b) / wSum;
                    col *= hdrMult;
                }
                else
                {
                    half bodyGrad = smoothstep(sharp * 0.15h, sharp + 0.38h, edgeDelta);
                    half maskG = maskSample.g;
                    half streakBoost = maskSample.b * _StreakWeight;

                    half coreSignal = saturate(maskG * (0.85h + _CoreWeight * 0.55h)
                                               + vRidgeBoost * _RidgeBoost * 0.45h
                                               + leadingTipBoost * 0.25h
                                               + revealTip * 0.30h)
                                    * smoothstep(0.14h, 0.52h, shape);
                    half coreLo = saturate(_CoreThreshold - 0.07h);
                    half coreHi = saturate(_CoreThreshold + 0.10h);
                    half coreMask = smoothstep(coreLo, coreHi, coreSignal) * saturate(_CoreMaskWeight);

                #if defined(_USE_LUT)
                    half lutU = saturate(bodyGrad * 0.55h
                                         + maskG * _CoreWeight
                                         + vRidgeBoost * _RidgeBoost
                                         + burnBand * 0.35h
                                         + streakBoost
                                         + leadingTipBoost * 0.18h
                                         + revealTip * 0.25h);
                    half3 lutCol = SAMPLE_TEXTURE2D(_ColorLutTex, sampler_LinearClamp, float2(clamp((float)lutU, 0.002, 0.998), (float)lutRow)).rgb;
                    lutCol *= hdrMult * (1.0h + burnBand * _BurnBoost);
                    col = lerp(lutCol, _CoreColor.rgb * hdrMult, coreMask);
                #else
                    half midGrad = smoothstep(0.22h, 0.72h, saturate(bodyGrad * 0.55h + maskG * _CoreWeight + vRidgeBoost * _RidgeBoost + streakBoost));
                    col = lerp(_OuterColor.rgb, _MidColor.rgb, midGrad);
                    col = lerp(col, _BurnColor.rgb * (1.0h + _BurnBoost), saturate(burnBand * 0.85h));
                    col = lerp(col, _CoreColor.rgb, coreMask);
                    col *= hdrMult;
                #endif
                }

                // Volumetric Fresnel fade (kills tubular edges on pillars/rings)
                float3 N = SafeNormalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half ndotv = saturate((half)abs(dot(N, V)));
                half fresnelFade = (_FresnelPower > 0.01h) ? pow(ndotv, _FresnelPower) : 1.0h;

                // Guarded soft scene-depth fade
                half depthFade = 1.0h;
            #if defined(_SOFT_DEPTH)
                if (_SoftDepth > 0.01h)
                {
                    float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    if (sceneEye > 0.05 && sceneEye < (_ProjectionParams.z * 0.999))
                    {
                        depthFade = saturate((half)((sceneEye - IN.viewDepth) / _SoftDepth));
                    }
                }
            #endif

                half finalAlpha = saturate(alpha * _Alpha * depthFade * fresnelFade);
                clip(finalAlpha - 0.005h);
                return half4(col * vTint, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
