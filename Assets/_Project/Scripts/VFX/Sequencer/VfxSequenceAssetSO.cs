using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.VFX.Sequencer
{
    public enum VfxAnchorSpace
    {
        CasterHome = 0,
        CasterLive = 1,
        WeaponTip = 2,
        TargetPos = 3,
        TargetGround = 4,
        CameraBacked = 5,
        CasterToTargetMid = 6
    }

    public enum VfxShaderKind
    {
        AnimeVfxUber = 0,
        ParallaxCraterDecal = 1,
        ShockRefraction = 2
    }

    public enum VfxMeshAssetKey
    {
        CleaveDishOuter = 0,
        CleaveDishCore = 1,
        SkyPillarJacket = 2,
        SkyPillarCore = 3,
        ShockBellCrown = 4,
        HelixRibbonDual = 5,
        LightningArcCoil = 6,
        RefractionDome = 7,
        CraterDiscHero = 8,
        PlungeSpearCone = 9,
        ProceduralQuad = 10,
        ProceduralGroundDisc = 11,
        ProceduralNeedleBeam = 12
    }

    public enum VfxTextureAssetKey
    {
        None = 0,
        CleaveBrush2K = 1,
        AstrolabeMeridian2K = 2,
        CraterFracture2K = 3,
        PlasmaPillar4x4 = 4,
        LightningArc4x2 = 5,
        AnimeSmokeDust4x4 = 6,
        SparkGlint4x4 = 7,
        FiberErosionFlow2K = 8
    }

    public enum VfxParticleArchetype
    {
        ConvergeThreads = 0,
        SmokeDustCollar = 1,
        TeardropSparksGold = 2,
        TeardropSparksCyan = 3,
        RisingEmbers = 4,
        ExitSparkleMotes = 5
    }

    public enum VfxAudioCueKind
    {
        BurstCutIn = 0,
        HalberdIgnitionRing = 1,
        ResonanceHum = 2,
        LeapWhoosh = 3,
        ApexVacuumDrop = 4,
        CleaveContactClick = 5,
        SubBassDetonationBoom = 6,
        VeilShatterLayer = 7,
        CrossShearWhoosh = 8,
        DebrisMagmaCrackle = 9
    }

    [Serializable]
    public sealed class VfxMeshTrack
    {
        public string Name;
        public VfxMeshAssetKey MeshKey;
        public VfxShaderKind ShaderKind = VfxShaderKind.AnimeVfxUber;
        public VfxTextureAssetKey MainTextureKey = VfxTextureAssetKey.CleaveBrush2K;
        public VfxAnchorSpace Anchor = VfxAnchorSpace.TargetGround;
        public bool BillboardToCamera;
        public float CameraBackDistance = 1.45f;

        public int StartFrame;
        public int EndFrame = 60;

        // Blend & Render Queue
        public bool Additive;
        public int RenderQueue = 3060;

        // Shader Feature Toggles
        public bool UseLut = true;
        public bool UseFlowmap = true;
        public bool UseVertDisplace;
        public bool UsePolarUV;
        public bool PolarKeepCartesian = true;
        public bool UseFlipbook;
        public bool FlipbookWrapUV;
        public bool UseUV1 = true;
        public bool UseSoftDepth = true;
        public bool UseSweep;
        public bool UseReveal;
        public bool RevealUseTexB;

        // Static / Initial Material Tuning
        public Vector2 FlipbookGrid = new Vector2(4f, 4f);
        public float FlipbookFps = 15f;
        public float FlipbookBlend;
        public bool FlipbookLoop = true;
        public float SteppedFps;
        public Vector4 MainScroll = Vector4.zero;
        public Vector4 FlowTiling = new Vector4(1f, 1f, 0f, 0f);
        public Vector4 FlowScroll = new Vector4(0f, -1.6f, 0f, 0f);
        public float FlowStrength = 0.04f;
        public float DisplaceAmp;
        public float ErosionSharpness = 0.06f;
        public float ErosionNoiseWeight = 0.72f;
        public float TipErosionBias = 0.45f;
        public float BurnWidth = 0.14f;
        public float BurnBoost = 1.15f;
        public float CoreWeight = 0.65f;
        public float RidgeBoost = 0.25f;
        public float StreakWeight = 0.18f;
        public float CoronaAlphaWeight = 0.22f;
        public float CoreThreshold = 0.84f;
        public float CoreMaskWeight = 0.72f;
        public float FresnelPower;
        public float SoftDepth = 0.45f;
        public float LutRow = VfxShaderLibrarySO.LutRowSolarIronBody;
        public float LutRowEnd = -1f; // Optional LUT transition row if >= 0

        // Crater / Refraction extras
        public float ParallaxDepth = 0.11f;
        public float RefractionStrength = 0.032f;
        public float RefractionChromatic = 0.003f;
        public Color FallbackTint = Color.white;
        public Color OuterColor = new Color(2.4f, 0.20f, 0.05f, 1f);
        public Color MidColor = new Color(2.8f, 0.85f, 0.12f, 1f);
        public Color CoreColor = new Color(3.6f, 3.4f, 3.0f, 1f);

        // Local Transform Offsets & Curves (evaluated over normalized local track age 0..1)
        public Vector3 BaseLocalPosition;
        public Vector3 BaseLocalEuler;
        public Vector3 AngularVelocityDeg;
        public AnimationCurve PosOffsetY = AnimationCurve.Constant(0f, 1f, 0f);
        public AnimationCurve ScaleX = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve ScaleY = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve ScaleZ = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve ErosionCurve = AnimationCurve.Constant(0f, 1f, 0.12f);
        public AnimationCurve SweepHeadCurve = AnimationCurve.Constant(0f, 1f, 1.2f);
        public AnimationCurve SweepTailCurve = AnimationCurve.Constant(0f, 1f, -0.2f);
        public AnimationCurve RevealCurve = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve AlphaCurve = AnimationCurve.Constant(0f, 1f, 1f);
        public AnimationCurve HdrCurve = AnimationCurve.Constant(0f, 1f, 1.35f);
        public AnimationCurve FlipbookFrameCurve; // If non-null & length>0, drives explicit frame index!
        public AnimationCurve CraterExpandCurve = AnimationCurve.Constant(0f, 1f, 1.15f);
        public AnimationCurve CraterCoolCurve = AnimationCurve.Constant(0f, 1f, 0f);
    }

    [Serializable]
    public sealed class VfxDebrisBurstTrack
    {
        public string Name = "FracturedMarbleSlabs";
        public int StartFrame = 102;
        public int EndFrame = 228;
        public int SlabCount = 14;
        public int Seed = 4201;
        public float InnerRadius = 1.65f;
        public float OuterRadius = 3.25f;
        public float MinSpeed = 6.0f;
        public float MaxSpeed = 10.8f;
        public float Gravity = 14.5f;
        public float CameraClearanceHalfAngleDeg = 55f;
        public float CoolingDurationSec = 1.55f;
    }

    [Serializable]
    public sealed class VfxParticleTrack
    {
        public string Name;
        public VfxParticleArchetype Archetype;
        public VfxAnchorSpace Anchor = VfxAnchorSpace.TargetGround;
        public int StartFrame;
        public int EndFrame = 180;
        public uint DeterministicSeed = 1337u;
        public int Count = 40;
        public float RingRadius = 2.6f;
        public float VerticalOffset = 0.5f;
        public bool RespectHitstopSlowdown = true;
    }

    [Serializable]
    public sealed class VfxLightTrack
    {
        public string Name = "DynamicBlastLight";
        public VfxAnchorSpace Anchor = VfxAnchorSpace.CasterLive;
        public Vector3 LocalOffset = new Vector3(0.65f, 1.65f, 1.0f);
        public int StartFrame;
        public int EndFrame = 215;
        public Color LightColor = new Color(1.00f, 0.56f, 0.16f, 1f);
        public AnimationCurve IntensityCurve = AnimationCurve.Constant(0f, 1f, 6.0f);
        public AnimationCurve RangeCurve = AnimationCurve.Constant(0f, 1f, 8.5f);
    }

    [Serializable]
    public sealed class VfxCameraShotTrack
    {
        public string Name;
        public int StartFrame;
        public int EndFrame;
        public bool HardCutOnEnter = true;
        public VfxAnchorSpace PosAnchor = VfxAnchorSpace.CasterHome;
        public VfxAnchorSpace LookAnchor = VfxAnchorSpace.CasterHome;
        public Vector3 PosOffsetStart;
        public Vector3 PosOffsetEnd;
        public Vector3 LookOffsetStart;
        public Vector3 LookOffsetEnd;
        public float FovStart = 42f;
        public float FovEnd = 42f;
        public float DutchStart;
        public float DutchEnd;
        public bool OrbitAroundLook;
        public float OrbitYawDeg;
        public bool EnableBokehDof;
        public float DofFocusDistance = 3.0f;
        public float DofAperture = 3.2f;
    }

    [Serializable]
    public sealed class VfxImpactBeatTrack
    {
        public int StartFrame;
        public int EndFrame;
        public int Mode; // 0 = Ink/Cream, 1 = Crimson-Obsidian/Gold
        public float CleaveAngleRad = -0.58f;
        public float CleaveFlash = 1.15f;
        public float SpeedlinePhase;
    }

    [Serializable]
    public sealed class VfxAudioCueTrack
    {
        public int TriggerFrame;
        public VfxAudioCueKind Cue;
        public float Param = 0.18f;
    }

    /// <summary>
    /// Authoritative, scrubbable 60fps VFX Sequence Asset for flagship AAA abilities (e.g. DECREE: GATEBREAKER).
    /// Drives identical frame-exact visuals in live Play Mode, asymmetric hitstop, and Unity 6 GPU capture suites.
    /// </summary>
    [CreateAssetMenu(fileName = "Seq_DecreeGatebreaker", menuName = "Beyond The Blue/VFX/VFX Sequence Asset")]
    public sealed class VfxSequenceAssetSO : ScriptableObject
    {
        public string SequenceId = "seq_decree_gatebreaker";
        public string DisplayTitle = "DECREE: GATEBREAKER";
        public string HeroSubtitle = "UNBITTEN DECREE  //  SORAIA KAEL";
        public float DurationSeconds = 3.80f;
        public int ReferenceFps = 60;

        [Header("Core Timing Beats (60 fps Frames)")]
        public int CutInBannerHideFrame = 46;
        public int WeaponTrailStartFrame = 51;
        public int WeaponTrailEndFrame = 102;
        public int LeapStartFrame = 51;
        public int LeapApexFrame = 78;
        public int PlungeStartFrame = 93;
        public int PlungeContactFrame = 96;
        public int HitstopStartFrame = 100;
        public int HitstopEndFrame = 110;
        public int RecoverStartFrame = 180;
        public int RecoverEndFrame = 218;
        public float ApexHeight = 2.75f;

        [Header("Atmosphere & Post Curves (Normalized 0..1 of Full Sequence)")]
        public AnimationCurve DomainDimCurve = AnimationCurve.Constant(0f, 1f, 0f);
        public AnimationCurve ExposureFlashCurve = AnimationCurve.Constant(0f, 1f, 0f);
        public AnimationCurve ChromaticPulseCurve = AnimationCurve.Constant(0f, 1f, 0f);
        public AnimationCurve LensDistortionCurve = AnimationCurve.Constant(0f, 1f, 0f);

        [Header("Tracks")]
        public List<VfxMeshTrack> MeshTracks = new List<VfxMeshTrack>();
        public List<VfxDebrisBurstTrack> DebrisTracks = new List<VfxDebrisBurstTrack>();
        public List<VfxParticleTrack> ParticleTracks = new List<VfxParticleTrack>();
        public List<VfxLightTrack> LightTracks = new List<VfxLightTrack>();
        public List<VfxCameraShotTrack> CameraShots = new List<VfxCameraShotTrack>();
        public List<VfxImpactBeatTrack> ImpactBeats = new List<VfxImpactBeatTrack>();
        public List<VfxAudioCueTrack> AudioCues = new List<VfxAudioCueTrack>();

        public int TotalFrames => Mathf.RoundToInt(DurationSeconds * ReferenceFps);
    }
}
