using UnityEngine;

namespace BeyondTheBlue.VFX.Sequencer
{
    /// <summary>
    /// Populates the authoritative 228-frame (3.80s @ 60fps) DECREE: GATEBREAKER VFX Sequence Asset
    /// matching every empirical timing law, dual-layer ACES daylight separation, 15-20fps stepped cel cadence,
    /// 2-beat Sakuga Impact Frame, 10f asymmetric hitstop, Parallax Molten Crater, 3D marble debris,
    /// cool-slate dust collar, and +4f delayed sub-bass audio choreography from real_vfx_gatebreaker_blueprint.md.
    /// </summary>
    public static class GatebreakerSequenceFactory
    {
        public static VfxSequenceAssetSO CreateRuntimeOrPopulate(VfxSequenceAssetSO target = null)
        {
            VfxSequenceAssetSO seq = target != null ? target : ScriptableObject.CreateInstance<VfxSequenceAssetSO>();
            seq.SequenceId = "seq_decree_gatebreaker";
            seq.DisplayTitle = "DECREE: GATEBREAKER";
            seq.HeroSubtitle = "UNBITTEN DECREE  //  SORAIA KAEL";
            seq.DurationSeconds = 3.80f;
            seq.ReferenceFps = 60;

            seq.CutInBannerHideFrame = 46;
            seq.WeaponTrailStartFrame = 51;
            seq.WeaponTrailEndFrame = 102;
            seq.LeapStartFrame = 51;
            seq.LeapApexFrame = 78;
            seq.PlungeStartFrame = 93;
            seq.PlungeContactFrame = 96;
            seq.HitstopStartFrame = 100;
            seq.HitstopEndFrame = 110;
            seq.RecoverStartFrame = 180;
            seq.RecoverEndFrame = 218;
            seq.ApexHeight = 2.75f;

            // ===== ATMOSPHERE & POST CURVES (Rule #5: Dim BEFORE hit, RE-LIGHT ON f100!) =====
            seq.DomainDimCurve = new AnimationCurve(
                new Keyframe(0f / 228f, 0.00f),
                new Keyframe(14f / 228f, 0.72f),
                new Keyframe(51f / 228f, 0.74f),
                new Keyframe(78f / 228f, 0.85f),
                new Keyframe(93f / 228f, 0.94f), // 3f dead-beat pinch right before Impact Frame
                new Keyframe(99.5f / 228f, 0.94f),
                new Keyframe(100.2f / 228f, 0.30f), // Snap arena back LIT on detonation frame f100!
                new Keyframe(155f / 228f, 0.28f),
                new Keyframe(205f / 228f, 0.00f),
                new Keyframe(1.00f, 0.00f));

            // Tight 4-frame exposure pop strictly at f100-f104 (zero prolonged blowout!)
            seq.ExposureFlashCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(99.5f / 228f, 0f),
                new Keyframe(100.2f / 228f, 0.34f),
                new Keyframe(104.5f / 228f, 0f),
                new Keyframe(1f, 0f));

            // Tight <= 0.22 Chromatic Aberration strictly f100-f110 (zero muddy background smear!)
            seq.ChromaticPulseCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(99.5f / 228f, 0f),
                new Keyframe(100.5f / 228f, 0.20f),
                new Keyframe(110f / 228f, 0f),
                new Keyframe(1f, 0f));

            seq.LensDistortionCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(99.5f / 228f, 0f),
                new Keyframe(101f / 228f, -0.14f),
                new Keyframe(114f / 228f, 0f),
                new Keyframe(1f, 0f));

            seq.MeshTracks.Clear();
            seq.DebrisTracks.Clear();
            seq.ParticleTracks.Clear();
            seq.LightTracks.Clear();
            seq.CameraShots.Clear();
            seq.ImpactBeats.Clear();
            seq.AudioCues.Clear();

            // =========================================================================
            // ACT I (f0-f51): DECREE CALLOUT, SELF-DRAWING ASTROLABE SIGIL & LOCK RING
            // =========================================================================

            // 1. Self-Drawing Razor-Fine 2K Meridian Astrolabe Ground Sigil under Kael (f0-f56)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "DecreeGroundAstrolabe_Gold",
                MeshKey = VfxMeshAssetKey.ProceduralGroundDisc,
                MainTextureKey = VfxTextureAssetKey.AstrolabeMeridian2K,
                Anchor = VfxAnchorSpace.CasterHome,
                StartFrame = 0,
                EndFrame = 58,
                Additive = false, // Alpha-blended rich gold so it reads crisply over marble!
                RenderQueue = 3055,
                UseLut = true,
                UseFlowmap = false,
                UsePolarUV = true,
                PolarKeepCartesian = true,
                UseReveal = true,
                RevealUseTexB = true,
                UseUV1 = false,
                UseSoftDepth = false,
                LutRow = 0.9375f, // Row 7: Astrolabe Filigree Gold
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                CoreWeight = 0.55f,
                CoronaAlphaWeight = 0.28f,
                BaseLocalPosition = new Vector3(0f, 0.045f, 0f),
                AngularVelocityDeg = new Vector3(0f, 22f, 0f),
                ScaleX = CurveConst(2.95f),
                ScaleY = CurveConst(1f),
                ScaleZ = CurveConst(2.95f),
                RevealCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.36f, 1.0f), new Keyframe(1f, 1.0f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.80f, 0.02f), new Keyframe(1f, 0.92f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.82f, 0.95f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(1.48f)
            });

            // 2. Camera-Backed Filigree Halo behind Kael (+1.45m along sightline — NEVER slices Kael's face!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "DecreeCameraBackedHalo_Gold",
                MeshKey = VfxMeshAssetKey.ProceduralQuad,
                MainTextureKey = VfxTextureAssetKey.AstrolabeMeridian2K,
                Anchor = VfxAnchorSpace.CameraBacked,
                CameraBackDistance = 1.55f,
                StartFrame = 2,
                EndFrame = 52,
                Additive = true,
                RenderQueue = 3058,
                UseLut = true,
                UseFlowmap = false,
                UsePolarUV = true,
                PolarKeepCartesian = true,
                UseReveal = true,
                RevealUseTexB = true,
                UseUV1 = false,
                UseSoftDepth = true,
                LutRow = 0.9375f,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                CoreWeight = 0.45f,
                CoronaAlphaWeight = 0.20f,
                BaseLocalPosition = new Vector3(0f, 0.14f, 0f),
                AngularVelocityDeg = new Vector3(0f, 0f, 28f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.55f), new Keyframe(0.18f, 2.35f), new Keyframe(0.32f, 2.22f), new Keyframe(1f, 2.45f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 1.55f), new Keyframe(0.18f, 2.35f), new Keyframe(0.32f, 2.22f), new Keyframe(1f, 2.45f)),
                ScaleZ = CurveConst(1f),
                RevealCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.38f, 1f), new Keyframe(1f, 1f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.84f, 0.04f), new Keyframe(1f, 0.95f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.10f, 0.88f), new Keyframe(0.82f, 0.84f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(1.55f)
            });

            // 3. Opposite-Hue Electric-Cyan Inner Counter-Rotating Vernier Ring (15% accent!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "DecreeCameraBackedHalo_CyanVernier",
                MeshKey = VfxMeshAssetKey.ProceduralQuad,
                MainTextureKey = VfxTextureAssetKey.AstrolabeMeridian2K,
                Anchor = VfxAnchorSpace.CameraBacked,
                CameraBackDistance = 1.62f,
                StartFrame = 6,
                EndFrame = 51,
                Additive = true,
                RenderQueue = 3057,
                UseLut = true,
                UseFlowmap = false,
                UsePolarUV = false,
                UseUV1 = false,
                UseSoftDepth = true,
                LutRow = VfxShaderLibrarySO.LutRowElectricCyan,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                CoreWeight = 0.85f,
                CoronaAlphaWeight = 0.12f,
                BaseLocalPosition = new Vector3(0f, 0.14f, 0f),
                BaseLocalEuler = new Vector3(0f, 0f, 22f),
                AngularVelocityDeg = new Vector3(0f, 0f, -44f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.20f, 1.88f), new Keyframe(1f, 2.02f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 1.25f), new Keyframe(0.20f, 1.88f), new Keyframe(1f, 2.02f)),
                ScaleZ = CurveConst(1f),
                ErosionCurve = CurveConst(0.08f),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.14f, 0.58f), new Keyframe(0.82f, 0.52f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(1.45f)
            });

            // 4. Halberd Tip 4-Point Ignition Gleam Starburst (f6-f32)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "HalberdTipIgnitionStar",
                MeshKey = VfxMeshAssetKey.ProceduralQuad,
                MainTextureKey = VfxTextureAssetKey.SparkGlint4x4,
                Anchor = VfxAnchorSpace.WeaponTip,
                BillboardToCamera = true,
                StartFrame = 6,
                EndFrame = 34,
                Additive = true,
                RenderQueue = 3069,
                UseLut = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 4f),
                FlipbookFps = 0f,
                FlipbookFrameCurve = CurveConst(0f), // Cell 0 = Crisp 4-pt Celestial Starburst!
                UseFlowmap = false,
                UseUV1 = false,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronSpine,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                AngularVelocityDeg = new Vector3(0f, 0f, 38f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.10f), new Keyframe(0.28f, 0.62f), new Keyframe(0.65f, 0.44f), new Keyframe(1f, 0.04f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.10f), new Keyframe(0.28f, 0.62f), new Keyframe(0.65f, 0.44f), new Keyframe(1f, 0.04f)),
                ScaleZ = CurveConst(1f),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(0.72f, 0.85f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(2.45f)
            });

            // 5. Target Ground Meridian Lock Telegraph Ring around Boss Veyr (f32-f99, ccby #205 law!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "TargetLockAstrolabe_Telegraph",
                MeshKey = VfxMeshAssetKey.ProceduralGroundDisc,
                MainTextureKey = VfxTextureAssetKey.AstrolabeMeridian2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 32,
                EndFrame = 99,
                Additive = false,
                RenderQueue = 3054,
                UseLut = true,
                UseFlowmap = false,
                UsePolarUV = true,
                PolarKeepCartesian = true,
                UseReveal = true,
                RevealUseTexB = true,
                UseUV1 = false,
                UseSoftDepth = false,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                BaseLocalPosition = new Vector3(0f, 0.05f, 0f),
                AngularVelocityDeg = new Vector3(0f, -34f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 3.25f), new Keyframe(0.25f, 2.25f), new Keyframe(0.85f, 2.15f), new Keyframe(1f, 1.85f)),
                ScaleY = CurveConst(1f),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 3.25f), new Keyframe(0.25f, 2.25f), new Keyframe(0.85f, 2.15f), new Keyframe(1f, 1.85f)),
                RevealCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.28f, 1f), new Keyframe(1f, 1f)),
                ErosionCurve = CurveConst(0.02f),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 0.92f), new Keyframe(0.92f, 0.96f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.35f), new Keyframe(0.85f, 1.55f), new Keyframe(1f, 2.10f))
            });

            // =========================================================================
            // ACT II (f51-f96): VALKYRIE SKY-APEX COIL, SKY TELEGRAPH & 3F PLUNGE SNAP
            // =========================================================================

            // 6. Sculpted Dual Asymmetric Helix Energy Ribbons framing Kael's leap (f51-f95, stepped 15fps!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "LeapSolarHelix_DualRibbon",
                MeshKey = VfxMeshAssetKey.HelixRibbonDual,
                MainTextureKey = VfxTextureAssetKey.CleaveBrush2K,
                Anchor = VfxAnchorSpace.CasterLive,
                StartFrame = 51,
                EndFrame = 95,
                Additive = false, // Alpha-blended crimson->tangerine body!
                RenderQueue = 3061,
                UseLut = true,
                UseFlowmap = true,
                UseVertDisplace = true,
                UseUV1 = true,
                UseSweep = true,
                SteppedFps = 15f,
                FlowTiling = new Vector4(2.4f, 1.2f, 0f, 0f),
                FlowScroll = new Vector4(-2.2f, 0.15f, 0f, 0f),
                FlowStrength = 0.05f,
                DisplaceAmp = 0.12f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                CoreWeight = 0.55f,
                RidgeBoost = 0.40f,
                CoreMaskWeight = 0.25f,
                BaseLocalPosition = new Vector3(0f, -1.55f, 0f),
                AngularVelocityDeg = new Vector3(0f, 145f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.45f, 1.05f), new Keyframe(0.88f, 1.12f), new Keyframe(1f, 0.40f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.50f, 0.85f), new Keyframe(1f, 0.75f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.45f, 1.05f), new Keyframe(0.88f, 1.12f), new Keyframe(1f, 0.40f)),
                SweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.42f, 1.22f), new Keyframe(1f, 1.25f)),
                SweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.20f), new Keyframe(0.75f, -0.10f), new Keyframe(1f, 0.95f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.14f), new Keyframe(0.78f, 0.22f), new Keyframe(1f, 0.96f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 0.94f), new Keyframe(0.85f, 0.92f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(1.52f)
            });

            // 7. Electric-Cyan Jagged Leap Counter-Arc (15% opposite-hue crackle, 20fps stepped!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "LeapCyanLightningArc",
                MeshKey = VfxMeshAssetKey.LightningArcCoil,
                MainTextureKey = VfxTextureAssetKey.LightningArc4x2,
                Anchor = VfxAnchorSpace.CasterLive,
                StartFrame = 56,
                EndFrame = 94,
                Additive = true,
                RenderQueue = 3064,
                UseLut = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 2f),
                FlipbookFps = 20f,
                FlipbookBlend = 0f,
                SteppedFps = 20f,
                UseFlowmap = false,
                UseUV1 = false,
                LutRow = VfxShaderLibrarySO.LutRowElectricCyan,
                ErosionNoiseWeight = 0.25f,
                CoreWeight = 0.85f,
                CoreMaskWeight = 0.55f,
                BaseLocalPosition = new Vector3(0f, -2.2f, 0f),
                AngularVelocityDeg = new Vector3(0f, -85f, 0f),
                ScaleX = CurveConst(0.78f),
                ScaleY = CurveConst(0.52f),
                ScaleZ = CurveConst(0.78f),
                ErosionCurve = CurveConst(0.08f),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 0.86f), new Keyframe(0.86f, 0.80f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(2.15f)
            });

            // 8. Vertical Razor Meridian Hairline Sky-Telegraph Beam (f78-f94, drops into Veyr's lock ring!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "ApexMeridianHairlineTelegraph",
                MeshKey = VfxMeshAssetKey.ProceduralNeedleBeam,
                MainTextureKey = VfxTextureAssetKey.None,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 78,
                EndFrame = 95,
                Additive = true,
                RenderQueue = 3065,
                UseLut = true,
                UseFlowmap = false,
                UseUV1 = false,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronSpine,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                FresnelPower = 1.25f,
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.35f), new Keyframe(0.75f, 0.72f), new Keyframe(1f, 0.22f)), // Pinches razor tight!
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.22f, 1.0f), new Keyframe(1f, 1.05f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 1.35f), new Keyframe(0.75f, 0.72f), new Keyframe(1f, 0.22f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 0.92f), new Keyframe(0.88f, 1f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.9f), new Keyframe(0.85f, 2.8f), new Keyframe(1f, 3.4f))
            });

            // 9. Apex Contracting Sky-Tear Star Glint behind halberd tip (f78-f95)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "ApexContractingStarGlint",
                MeshKey = VfxMeshAssetKey.ProceduralQuad,
                MainTextureKey = VfxTextureAssetKey.SparkGlint4x4,
                Anchor = VfxAnchorSpace.WeaponTip,
                BillboardToCamera = true,
                StartFrame = 78,
                EndFrame = 95,
                Additive = true,
                RenderQueue = 3070,
                UseLut = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 4f),
                FlipbookFps = 0f,
                FlipbookFrameCurve = CurveConst(2f), // Cell 2 = Razor 8-pt Starburst!
                UseFlowmap = false,
                UseUV1 = false,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronSpine,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                AngularVelocityDeg = new Vector3(0f, 0f, -65f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.72f, 0.52f), new Keyframe(0.95f, 0.24f), new Keyframe(1f, 1.10f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.72f, 0.52f), new Keyframe(0.95f, 0.24f), new Keyframe(1f, 1.10f)),
                ScaleZ = CurveConst(1f),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(1f, 1f)),
                HdrCurve = CurveConst(2.65f)
            });

            // 10. Sculpted Aerodynamic Plunge Spear Cone trailing Kael's 3f plunge (f93-f103)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "PlungeSpearCone_Lance",
                MeshKey = VfxMeshAssetKey.PlungeSpearCone,
                MainTextureKey = VfxTextureAssetKey.CleaveBrush2K,
                Anchor = VfxAnchorSpace.CasterLive,
                StartFrame = 93,
                EndFrame = 104,
                Additive = false,
                RenderQueue = 3063,
                UseLut = true,
                UseFlowmap = true,
                UseVertDisplace = true,
                UseUV1 = true,
                SteppedFps = 20f,
                FlowTiling = new Vector4(2.5f, 2.0f, 0f, 0f),
                FlowScroll = new Vector4(0f, -5.5f, 0f, 0f),
                FlowStrength = 0.045f,
                DisplaceAmp = 0.08f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                CoreWeight = 0.72f,
                RidgeBoost = 0.45f,
                BaseLocalPosition = new Vector3(0f, 1.05f, 0.65f),
                BaseLocalEuler = new Vector3(44f, 0f, 0f), // Aimed steeply downward along plunge vector!
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.35f, 1.15f), new Keyframe(1f, 0.25f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.35f, 1.15f), new Keyframe(1f, 0.25f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 0.90f), new Keyframe(0.45f, 1.25f), new Keyframe(1f, 0.55f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.55f, 0.18f), new Keyframe(1f, 0.96f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.75f, 0.95f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(1.62f)
            });

            // =========================================================================
            // ACT III (f96-f168): IMPACT FRAME -> FULL-SIZE SKY-CLEAVE -> PILLAR -> CRATER
            // =========================================================================

            // 2-Beat Sakuga Impact Frame (f96-f97 Beat A Ink/Cream, f98-f99 Beat B Crimson-Obsidian/Gold)
            seq.ImpactBeats.Add(new VfxImpactBeatTrack
            {
                StartFrame = 96,
                EndFrame = 98,
                Mode = 0, // Beat A: Pitch Ink (#07060D) vs Warm Cream (#FFF9E8)
                CleaveAngleRad = -0.72f,
                CleaveFlash = 1.25f,
                SpeedlinePhase = 0.0f
            });
            seq.ImpactBeats.Add(new VfxImpactBeatTrack
            {
                StartFrame = 98,
                EndFrame = 100,
                Mode = 1, // Beat B: Crimson-Obsidian (#160308) vs Molten Gold (#FFC436)
                CleaveAngleRad = -0.68f,
                CleaveFlash = 1.45f,
                SpeedlinePhase = 0.37f
            });

            // 11. SAFE Air-Shock Refraction Dome at Queue 3045 (Transparent+45 — NEVER erases slashes!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "ShockRefractionDome",
                MeshKey = VfxMeshAssetKey.RefractionDome,
                ShaderKind = VfxShaderKind.ShockRefraction,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 100,
                EndFrame = 122,
                RenderQueue = 3045,
                UseUV1 = true,
                FlowTiling = new Vector4(3.0f, 1.5f, 0f, 0f),
                FlowScroll = new Vector4(0.45f, -1.2f, 0f, 0f),
                RefractionStrength = 0.036f,
                RefractionChromatic = 0.0032f,
                FresnelPower = 2.0f,
                SoftDepth = 0.35f,
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.6f), new Keyframe(0.35f, 5.2f), new Keyframe(1f, 7.6f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 1.4f), new Keyframe(0.35f, 4.6f), new Keyframe(1f, 6.4f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 1.6f), new Keyframe(0.35f, 5.2f), new Keyframe(1f, 7.6f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 1.0f), new Keyframe(0.45f, 0.78f), new Keyframe(1f, 0f))
            });

            // 12. HERO LAYER A: Sculpted Double-Dish Vertical Sky-Cleave OUTER BODY (Alpha-Blended Crimson->Tangerine, FULL SIZE ON f100 + 1.18x Overshoot!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "GatebreakerCleaveDish_OuterBody",
                MeshKey = VfxMeshAssetKey.CleaveDishOuter,
                MainTextureKey = VfxTextureAssetKey.CleaveBrush2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 100,
                EndFrame = 152,
                Additive = false, // CRITICAL Rule #11: Alpha-blended jewel ruby->tangerine body survives bright daylight & ACES!
                RenderQueue = 3060,
                UseLut = true,
                UseFlowmap = true,
                UseVertDisplace = true,
                UseUV1 = true,
                UseSweep = true,
                SteppedFps = 18f,
                FlowTiling = new Vector4(2.8f, 1.4f, 0f, 0f),
                FlowScroll = new Vector4(-2.6f, 0.25f, 0f, 0f),
                FlowStrength = 0.055f,
                DisplaceAmp = 0.14f,
                ErosionSharpness = 0.05f,
                ErosionNoiseWeight = 0.78f,
                TipErosionBias = 0.55f,
                BurnWidth = 0.12f,
                BurnBoost = 0.55f,
                CoreWeight = 0.24f,
                RidgeBoost = 0.24f,
                StreakWeight = 0.16f,
                CoronaAlphaWeight = 0.12f,
                CoreThreshold = 0.92f,
                CoreMaskWeight = 0.0f, // Strictly saturated ruby-crimson->tangerine body (CleaveDish_Core owns <=12% white spine!)
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                LutRowEnd = -1f, // NEVER sweep across Row 2 Cyan!
                BaseLocalPosition = new Vector3(0f, 1.65f, 0f),
                BaseLocalEuler = new Vector3(0f, 18f, 78f), // Towering vertical diagonal sky-cleave!
                AngularVelocityDeg = new Vector3(0f, -24f, 0f),
                // Full size on Frame 1 (1.0), 1.18x overshoot by f106, then die-by-erosion + slight pinch!
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.00f), new Keyframe(0.12f, 1.18f), new Keyframe(0.55f, 1.14f), new Keyframe(1f, 0.92f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 1.00f), new Keyframe(0.12f, 1.16f), new Keyframe(0.55f, 1.10f), new Keyframe(1f, 0.65f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 1.00f), new Keyframe(0.12f, 1.18f), new Keyframe(0.55f, 1.14f), new Keyframe(1f, 0.92f)),
                SweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.10f, 1.25f), new Keyframe(1f, 1.25f)),
                SweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.20f), new Keyframe(0.55f, -0.10f), new Keyframe(1f, 0.72f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.04f), new Keyframe(0.45f, 0.16f), new Keyframe(0.75f, 0.58f), new Keyframe(1f, 1.12f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 1.0f), new Keyframe(0.82f, 0.98f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.32f), new Keyframe(0.30f, 1.20f), new Keyframe(0.75f, 0.95f), new Keyframe(1f, 0.70f))
            });

            // 13. HERO LAYER B: Nested Razor Cutting-Spine Dish (Strictly <=12% Additive Incandescent White-Gold!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "GatebreakerCleaveDish_WhiteSpine",
                MeshKey = VfxMeshAssetKey.CleaveDishCore,
                MainTextureKey = VfxTextureAssetKey.CleaveBrush2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 100,
                EndFrame = 132, // Staggered death: white spine dies 20f BEFORE crimson body!
                Additive = true,
                RenderQueue = 3066,
                UseLut = true,
                UseFlowmap = true,
                UseUV1 = true,
                UseSweep = true,
                SteppedFps = 18f,
                FlowTiling = new Vector4(3.2f, 1.2f, 0f, 0f),
                FlowScroll = new Vector4(-3.4f, 0f, 0f, 0f),
                FlowStrength = 0.03f,
                ErosionSharpness = 0.04f,
                ErosionNoiseWeight = 0.55f,
                TipErosionBias = 0.45f,
                CoreWeight = 0.95f,
                RidgeBoost = 0.55f,
                CoreThreshold = 0.72f,
                CoreMaskWeight = 0.85f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronSpine,
                BaseLocalPosition = new Vector3(0f, 1.65f, 0f),
                BaseLocalEuler = new Vector3(0f, 18f, 78f),
                AngularVelocityDeg = new Vector3(0f, -24f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.00f), new Keyframe(0.18f, 1.18f), new Keyframe(0.70f, 1.12f), new Keyframe(1f, 0.82f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 1.00f), new Keyframe(0.18f, 1.16f), new Keyframe(0.70f, 1.05f), new Keyframe(1f, 0.35f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 1.00f), new Keyframe(0.18f, 1.18f), new Keyframe(0.70f, 1.12f), new Keyframe(1f, 0.82f)),
                SweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.12f, 1.25f), new Keyframe(1f, 1.25f)),
                SweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.20f), new Keyframe(0.65f, 0.05f), new Keyframe(1f, 0.95f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.50f, 0.14f), new Keyframe(1f, 1.08f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 1.0f), new Keyframe(0.78f, 0.92f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 2.85f), new Keyframe(0.35f, 2.45f), new Keyframe(1f, 1.20f))
            });

            // 14. HERO LAYER C: Nested 3D Sky Pillar OUTER JACKET (Hollowed Stepped-15fps 4x4 Plasma + 4-Stage Drawn Shatter Exit!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "SkyPillar_SteppedJacket",
                MeshKey = VfxMeshAssetKey.SkyPillarJacket,
                MainTextureKey = VfxTextureAssetKey.PlasmaPillar4x4,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 101,
                EndFrame = 164,
                Additive = false, // Alpha-blended jewel crimson-tangerine sleeve with hollow windows exposing CoreSpine!
                RenderQueue = 3059,
                UseLut = true,
                UseFlowmap = true,
                UseVertDisplace = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 4f),
                FlipbookFps = 0f, // Driven explicitly by FlipbookFrameCurve: 0..11 roar, 12..15 drawn shattering exit!
                FlipbookBlend = 0f, // Crisp stepped sakuga cel switches!
                FlipbookWrapUV = true,
                SteppedFps = 15f,
                UseUV1 = true,
                FlowTiling = new Vector4(3.0f, 4.0f, 0f, 0f),
                FlowScroll = new Vector4(0.35f, -3.2f, 0f, 0f),
                FlowStrength = 0.032f,
                DisplaceAmp = 0.18f,
                ErosionSharpness = 0.055f,
                ErosionNoiseWeight = 0.65f,
                TipErosionBias = 0.50f,
                CoreWeight = 0.24f,
                RidgeBoost = 0.22f,
                CoreMaskWeight = 0.0f,
                FresnelPower = 0.85f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                LutRowEnd = -1f, // NEVER sweep across Row 2 Cyan!
                AngularVelocityDeg = new Vector3(0f, 38f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.10f, 1.12f), new Keyframe(0.68f, 0.98f), new Keyframe(0.90f, 0.52f), new Keyframe(1f, 0.16f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.10f, 1.05f), new Keyframe(1f, 1.08f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 0.92f), new Keyframe(0.10f, 1.12f), new Keyframe(0.68f, 0.98f), new Keyframe(0.90f, 0.52f), new Keyframe(1f, 0.16f)),
                FlipbookFrameCurve = new AnimationCurve(
                    new Keyframe(0.00f, 0f),
                    new Keyframe(0.62f, 11.4f), // Cells 0..11 roaring stepped plasma (f101-f140)
                    new Keyframe(0.72f, 12.0f), // Cell 12: fracture streaks (f146)
                    new Keyframe(0.82f, 13.0f), // Cell 13: detached flame shards (f152)
                    new Keyframe(0.91f, 14.0f), // Cell 14: hairline embers (f158)
                    new Keyframe(1.00f, 15.0f)), // Cell 15: terminal wisps (f164)
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.64f, 0.14f), new Keyframe(0.88f, 0.62f), new Keyframe(1f, 1.10f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0.96f), new Keyframe(0.85f, 0.94f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.28f), new Keyframe(0.60f, 1.16f), new Keyframe(1f, 0.78f))
            });

            // 15. HERO LAYER D: Inner Blazing Incandescent Core Spindle (Strictly Slim Additive Spine, Dies f150!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "SkyPillar_CoreSpine",
                MeshKey = VfxMeshAssetKey.SkyPillarCore,
                MainTextureKey = VfxTextureAssetKey.FiberErosionFlow2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 101,
                EndFrame = 150,
                Additive = true,
                RenderQueue = 3067,
                UseLut = true,
                UseFlowmap = true,
                UseUV1 = true,
                SteppedFps = 20f,
                FlowTiling = new Vector4(2.0f, 5.0f, 0f, 0f),
                FlowScroll = new Vector4(0f, -4.6f, 0f, 0f),
                FlowStrength = 0.025f,
                ErosionNoiseWeight = 0.32f,
                CoreWeight = 0.92f,
                CoreThreshold = 0.58f,
                CoreMaskWeight = 0.90f,
                FresnelPower = 1.95f, // Silky volumetric cylinder falloff — ZERO cardboard edges!
                LutRow = VfxShaderLibrarySO.LutRowSolarIronSpine,
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.58f), new Keyframe(0.10f, 0.70f), new Keyframe(0.72f, 0.45f), new Keyframe(0.92f, 0.14f), new Keyframe(1f, 0.04f)), // Razor <=12% core spine!
                ScaleY = CurveConst(1.02f),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 0.58f), new Keyframe(0.10f, 0.70f), new Keyframe(0.72f, 0.45f), new Keyframe(0.92f, 0.14f), new Keyframe(1f, 0.04f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.75f, 0.10f), new Keyframe(1f, 0.88f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.84f, 0.95f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 2.25f), new Keyframe(0.55f, 1.85f), new Keyframe(1f, 0.95f))
            });

            // 16. HERO LAYER E: Sculpted Parabolic Base Shock-Bell Pressure Crown (Embedded -0.15m into floor, f101-f142!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "ShockBellPressureCrown",
                MeshKey = VfxMeshAssetKey.ShockBellCrown,
                MainTextureKey = VfxTextureAssetKey.PlasmaPillar4x4,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 101,
                EndFrame = 144,
                Additive = false,
                RenderQueue = 3062,
                UseLut = true,
                UseFlowmap = true,
                UseVertDisplace = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 4f),
                FlipbookFps = 15f,
                FlipbookBlend = 0f,
                FlipbookWrapUV = true,
                SteppedFps = 15f,
                UseUV1 = true,
                FlowTiling = new Vector4(4.0f, 1.5f, 0f, 0f),
                FlowScroll = new Vector4(0.6f, -2.6f, 0f, 0f),
                FlowStrength = 0.04f,
                DisplaceAmp = 0.16f,
                TipErosionBias = 0.65f,
                CoreWeight = 0.24f,
                RidgeBoost = 0.30f,
                CoreMaskWeight = 0.0f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                LutRowEnd = -1f, // NEVER sweep across Row 2 Cyan!
                AngularVelocityDeg = new Vector3(0f, -52f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.14f, 1.14f), new Keyframe(0.75f, 1.28f), new Keyframe(1f, 1.38f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.14f, 1.15f), new Keyframe(0.75f, 0.85f), new Keyframe(1f, 0.35f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 0.72f), new Keyframe(0.14f, 1.14f), new Keyframe(0.75f, 1.28f), new Keyframe(1f, 1.38f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.55f, 0.22f), new Keyframe(1f, 1.12f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0.96f), new Keyframe(0.78f, 0.90f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.30f), new Keyframe(0.45f, 1.14f), new Keyframe(1f, 0.78f))
            });

            // 17. OPPOSITE-HUE ACCENT: Jagged 3D Electric-Cyan Counter-Arcs wrapping pillar (Alpha-Blended so vivid Sapphire-Cyan pops even in bright daylight!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "DetonationCyanLightningCoils",
                MeshKey = VfxMeshAssetKey.LightningArcCoil,
                MainTextureKey = VfxTextureAssetKey.LightningArc4x2,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 102,
                EndFrame = 156,
                Additive = false, // CRITICAL Rule #11: keeps rich Electric Sapphire-Cyan in broad daylight instead of washing white!
                RenderQueue = 3068,
                UseLut = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 2f),
                FlipbookFps = 20f,
                FlipbookBlend = 0f,
                SteppedFps = 20f,
                UseFlowmap = false,
                UseUV1 = false,
                ErosionNoiseWeight = 0.15f,
                CoreWeight = 0.55f,
                StreakWeight = 0.45f,
                CoreThreshold = 0.80f,
                CoreMaskWeight = 0.22f,
                LutRow = VfxShaderLibrarySO.LutRowElectricCyan,
                AngularVelocityDeg = new Vector3(0f, 72f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.12f), new Keyframe(0.20f, 1.42f), new Keyframe(0.85f, 1.48f), new Keyframe(1f, 0.92f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.96f), new Keyframe(0.20f, 1.22f), new Keyframe(1f, 1.25f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 1.12f), new Keyframe(0.20f, 1.42f), new Keyframe(0.85f, 1.48f), new Keyframe(1f, 0.92f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.75f, 0.10f), new Keyframe(1f, 0.98f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.82f, 0.95f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.65f), new Keyframe(0.65f, 1.45f), new Keyframe(1f, 0.95f))
            });

            // 18. Crisp 8-Point Celestial Starburst Punctuation (f100-f108 — strictly 8 frames, compact so Kael & Boss read clearly!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "Contact8PtStarburstFlash",
                MeshKey = VfxMeshAssetKey.ProceduralQuad,
                MainTextureKey = VfxTextureAssetKey.SparkGlint4x4,
                Anchor = VfxAnchorSpace.TargetPos,
                BillboardToCamera = true,
                StartFrame = 100,
                EndFrame = 109,
                Additive = true,
                RenderQueue = 3074,
                UseLut = true,
                UseFlipbook = true,
                FlipbookGrid = new Vector2(4f, 4f),
                FlipbookFps = 0f,
                FlipbookFrameCurve = CurveConst(3f), // Cell 3 = Crisp 8-pt Diamond Starburst!
                UseFlowmap = false,
                UseUV1 = false,
                ErosionNoiseWeight = 0f,
                TipErosionBias = 0f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronSpine,
                AngularVelocityDeg = new Vector3(0f, 0f, 45f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 2.2f), new Keyframe(0.25f, 3.0f), new Keyframe(1f, 0.35f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 2.2f), new Keyframe(0.25f, 3.0f), new Keyframe(1f, 0.35f)),
                ScaleZ = CurveConst(1f),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.55f, 0.95f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(2.65f)
            });

            // 19. 1 Razor Ground Shockwave Ring (Alpha-Blended Crimson-Gold + White Rim, expands 1.4m -> 7.6m while thinning!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "GroundShockwaveRing",
                MeshKey = VfxMeshAssetKey.ProceduralGroundDisc,
                MainTextureKey = VfxTextureAssetKey.AstrolabeMeridian2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 102,
                EndFrame = 136,
                Additive = false,
                RenderQueue = 3057,
                UseLut = true,
                UseFlowmap = false,
                UseUV1 = false,
                UseSoftDepth = false,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                ErosionNoiseWeight = 0.25f,
                CoreWeight = 0.80f,
                BaseLocalPosition = new Vector3(0f, 0.06f, 0f),
                AngularVelocityDeg = new Vector3(0f, 42f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 1.55f), new Keyframe(0.22f, 4.65f), new Keyframe(1f, 7.60f)),
                ScaleY = CurveConst(1f),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 1.55f), new Keyframe(0.22f, 4.65f), new Keyframe(1f, 7.60f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.04f), new Keyframe(0.45f, 0.25f), new Keyframe(1f, 1.05f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.65f, 0.72f), new Keyframe(1f, 0f)),
                HdrCurve = new AnimationCurve(new Keyframe(0f, 1.85f), new Keyframe(1f, 1.05f))
            });

            // 20. Secondary Horizontal Cross-Shear Slash (f112-f134 — waist-height kinetic follow-through!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "SecondaryCrossShearSlash",
                MeshKey = VfxMeshAssetKey.CleaveDishOuter,
                MainTextureKey = VfxTextureAssetKey.CleaveBrush2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 112,
                EndFrame = 136,
                Additive = false,
                RenderQueue = 3063,
                UseLut = true,
                UseFlowmap = true,
                UseUV1 = true,
                UseSweep = true,
                SteppedFps = 20f,
                FlowTiling = new Vector4(2.6f, 1.2f, 0f, 0f),
                FlowScroll = new Vector4(3.2f, 0f, 0f, 0f),
                FlowStrength = 0.045f,
                TipErosionBias = 0.60f,
                CoreWeight = 0.28f,
                RidgeBoost = 0.28f,
                CoreMaskWeight = 0.0f,
                LutRow = VfxShaderLibrarySO.LutRowSolarIronBody,
                BaseLocalPosition = new Vector3(0f, 1.15f, 0f),
                BaseLocalEuler = new Vector3(-8f, -35f, 12f),
                AngularVelocityDeg = new Vector3(0f, 195f, 0f),
                ScaleX = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.20f, 1.18f), new Keyframe(1f, 1.28f)),
                ScaleY = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(0.20f, 0.95f), new Keyframe(1f, 0.35f)),
                ScaleZ = new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.20f, 1.18f), new Keyframe(1f, 1.28f)),
                SweepHeadCurve = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.28f, 1.25f), new Keyframe(1f, 1.25f)),
                SweepTailCurve = new AnimationCurve(new Keyframe(0f, -0.20f), new Keyframe(0.50f, 0.05f), new Keyframe(1f, 1.05f)),
                ErosionCurve = new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.55f, 0.32f), new Keyframe(1f, 1.10f)),
                AlphaCurve = new AnimationCurve(new Keyframe(0f, 0.96f), new Keyframe(0.75f, 0.88f), new Keyframe(1f, 0f)),
                HdrCurve = CurveConst(1.30f)
            });

            // 21. 6-STEP PARALLAX MOLTEN ASTRAL CRATER DECAL (f102-f228 — Outward fracture tear + organic thermal cooling!)
            seq.MeshTracks.Add(new VfxMeshTrack
            {
                Name = "ParallaxMoltenAstralCrater",
                MeshKey = VfxMeshAssetKey.CraterDiscHero,
                ShaderKind = VfxShaderKind.ParallaxCraterDecal,
                MainTextureKey = VfxTextureAssetKey.CraterFracture2K,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 102,
                EndFrame = 228,
                RenderQueue = 3052,
                UseLut = true,
                ParallaxDepth = 0.12f,
                LutRow = VfxShaderLibrarySO.LutRowCraterMolten,
                BaseLocalPosition = new Vector3(0f, 0.025f, 0f),
                ScaleX = CurveConst(1.0f),
                ScaleY = CurveConst(1.0f),
                ScaleZ = CurveConst(1.0f),
                CraterExpandCurve = new AnimationCurve(
                    new Keyframe(0f, 0.14f),
                    new Keyframe(16f / 126f, 1.15f), // Rapid fracture propagation f102-f118
                    new Keyframe(1f, 1.18f)),
                CraterCoolCurve = new AnimationCurve(
                    new Keyframe(0f, 0.00f),
                    new Keyframe(0.32f, 0.12f), // Blazing white-gold -> molten orange
                    new Keyframe(0.72f, 0.58f), // Molten orange -> glowing ruby veins
                    new Keyframe(1.00f, 0.88f)), // Cooled ember & charred basalt scar
                HdrCurve = new AnimationCurve(
                    new Keyframe(0f, 2.35f),
                    new Keyframe(0.35f, 1.85f),
                    new Keyframe(0.85f, 1.15f),
                    new Keyframe(1f, 0.72f)),
                AlphaCurve = new AnimationCurve(
                    new Keyframe(0f, 1f),
                    new Keyframe(0.88f, 0.96f),
                    new Keyframe(1f, 0.45f)) // Lingers cleanly as seared crater!
            });

            // =========================================================================
            // 3D FRACTURED MARBLE DEBRIS SLABS (14 Slabs, Skipping Camera Sightline ±55°!)
            // =========================================================================
            seq.DebrisTracks.Add(new VfxDebrisBurstTrack
            {
                Name = "FracturedMarbleRimSlabs",
                StartFrame = 102,
                EndFrame = 228,
                SlabCount = 14,
                Seed = 4201,
                InnerRadius = 1.65f,
                OuterRadius = 3.20f,
                MinSpeed = 5.8f,
                MaxSpeed = 10.4f,
                Gravity = 14.5f,
                CameraClearanceHalfAngleDeg = 55f,
                CoolingDurationSec = 1.55f
            });

            // =========================================================================
            // DETERMINISTIC GPU PARTICLE TRACKS (Converge, Dust Collar, Sparks, Embers, Motes)
            // =========================================================================
            seq.ParticleTracks.Add(new VfxParticleTrack
            {
                Name = "Beat1B_ConvergeThreads",
                Archetype = VfxParticleArchetype.ConvergeThreads,
                Anchor = VfxAnchorSpace.WeaponTip,
                StartFrame = 27,
                EndFrame = 52,
                DeterministicSeed = 1101u,
                Count = 18,
                RingRadius = 2.15f,
                VerticalOffset = 0f,
                RespectHitstopSlowdown = false
            });

            seq.ParticleTracks.Add(new VfxParticleTrack
            {
                Name = "CoolSlate_AnimeDustCollar",
                Archetype = VfxParticleArchetype.SmokeDustCollar,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 103,
                EndFrame = 178,
                DeterministicSeed = 2202u,
                Count = 20,
                RingRadius = 3.05f, // Wide flanking ring — keeps Boss & Crater 100% readable!
                VerticalOffset = 0.38f,
                RespectHitstopSlowdown = true
            });

            seq.ParticleTracks.Add(new VfxParticleTrack
            {
                Name = "VelocitySparks_Gold",
                Archetype = VfxParticleArchetype.TeardropSparksGold,
                Anchor = VfxAnchorSpace.TargetPos,
                StartFrame = 101,
                EndFrame = 175,
                DeterministicSeed = 3303u,
                Count = 75,
                RingRadius = 0.65f,
                VerticalOffset = 0f,
                RespectHitstopSlowdown = true
            });

            seq.ParticleTracks.Add(new VfxParticleTrack
            {
                Name = "VelocitySparks_ElectricCyan",
                Archetype = VfxParticleArchetype.TeardropSparksCyan,
                Anchor = VfxAnchorSpace.TargetPos,
                StartFrame = 102,
                EndFrame = 172,
                DeterministicSeed = 4404u,
                Count = 22,
                RingRadius = 0.65f,
                VerticalOffset = 0.15f,
                RespectHitstopSlowdown = true
            });

            seq.ParticleTracks.Add(new VfxParticleTrack
            {
                Name = "CraterRim_RisingEmbers",
                Archetype = VfxParticleArchetype.RisingEmbers,
                Anchor = VfxAnchorSpace.TargetGround,
                StartFrame = 112,
                EndFrame = 228,
                DeterministicSeed = 5505u,
                Count = 65,
                RingRadius = 2.05f,
                VerticalOffset = 0.25f,
                RespectHitstopSlowdown = false
            });

            seq.ParticleTracks.Add(new VfxParticleTrack
            {
                Name = "Rule10_ExitSparkleMotes",
                Archetype = VfxParticleArchetype.ExitSparkleMotes,
                Anchor = VfxAnchorSpace.TargetPos,
                StartFrame = 140,
                EndFrame = 216,
                DeterministicSeed = 6606u,
                Count = 32,
                RingRadius = 2.25f,
                VerticalOffset = 0.55f,
                RespectHitstopSlowdown = false
            });

            // =========================================================================
            // FORWARD+ DYNAMIC POINT LIGHTS (3/4 Hero Rim Key -> Massive 14m Blast Flash -> Crater Bounce)
            // =========================================================================
            seq.LightTracks.Add(new VfxLightTrack
            {
                Name = "Hero3QuarterRimKey",
                Anchor = VfxAnchorSpace.CasterLive,
                LocalOffset = new Vector3(0.75f, 1.72f, 1.05f),
                StartFrame = 0,
                EndFrame = 99,
                LightColor = new Color(1.00f, 0.608f, 0.239f, 1f), // Warm #FF9B3D
                IntensityCurve = new AnimationCurve(new Keyframe(0f, 4.5f), new Keyframe(0.50f, 6.8f), new Keyframe(0.95f, 7.2f), new Keyframe(1f, 0f)),
                RangeCurve = CurveConst(7.8f)
            });

            seq.LightTracks.Add(new VfxLightTrack
            {
                Name = "GatebreakerBlastAndCraterLight",
                Anchor = VfxAnchorSpace.TargetGround,
                LocalOffset = new Vector3(0.35f, 1.85f, -0.65f),
                StartFrame = 100,
                EndFrame = 215,
                LightColor = new Color(1.00f, 0.533f, 0.149f, 1f), // Blazing #FF8826
                IntensityCurve = new AnimationCurve(
                    new Keyframe(0.00f, 12.0f), // Instant full-power illumination on f100!
                    new Keyframe(0.12f, 7.2f),
                    new Keyframe(0.40f, 3.6f),  // Warm floor bounce from molten crater
                    new Keyframe(0.78f, 1.8f),
                    new Keyframe(1.00f, 0.0f)),
                RangeCurve = new AnimationCurve(new Keyframe(0f, 14.0f), new Keyframe(0.45f, 11.5f), new Keyframe(1f, 8.0f))
            });

            // =========================================================================
            // CAMERA CHOREOGRAPHY + BOKEH DoF (Hard-Cut Shots Matching Every Act!)
            // =========================================================================
            seq.CameraShots.Add(new VfxCameraShotTrack
            {
                Name = "Shot1_DecreePortrait3Quarter",
                StartFrame = 0,
                EndFrame = 50,
                HardCutOnEnter = true,
                PosAnchor = VfxAnchorSpace.CasterHome,
                LookAnchor = VfxAnchorSpace.CasterHome,
                // Frame Kael's 3/4 FRONT face & flame crown cleanly against the glowing filigree Astrolabe halo (front-left -X/+Z side!)
                PosOffsetStart = new Vector3(-1.95f, 1.34f, 1.48f),
                PosOffsetEnd = new Vector3(-1.35f, 1.44f, 1.98f),
                LookOffsetStart = new Vector3(0.02f, 1.24f, 0.05f),
                LookOffsetEnd = new Vector3(0.02f, 1.28f, 0.05f),
                FovStart = 37f,
                FovEnd = 33f,
                DutchStart = -5.5f,
                DutchEnd = -2.5f,
                EnableBokehDof = true,
                DofFocusDistance = 2.52f,
                DofAperture = 2.8f
            });

            seq.CameraShots.Add(new VfxCameraShotTrack
            {
                Name = "Shot2_LowHeroicSkyApex",
                StartFrame = 51,
                EndFrame = 92,
                HardCutOnEnter = true,
                PosAnchor = VfxAnchorSpace.CasterLive,
                LookAnchor = VfxAnchorSpace.CasterLive,
                PosOffsetStart = new Vector3(2.35f, -0.35f, 2.05f),
                PosOffsetEnd = new Vector3(2.05f, -0.45f, 1.88f),
                LookOffsetStart = new Vector3(0f, 1.05f, 0f),
                LookOffsetEnd = new Vector3(0f, 1.15f, 0f),
                FovStart = 42f,
                FovEnd = 39f, // Tightens during 12f apex hold!
                DutchStart = 4.5f,
                DutchEnd = 7.0f,
                EnableBokehDof = true,
                DofFocusDistance = 3.25f,
                DofAperture = 4.0f
            });

            seq.CameraShots.Add(new VfxCameraShotTrack
            {
                Name = "Shot3_WideFlankDetonationOrbit",
                StartFrame = 93,
                EndFrame = 194,
                HardCutOnEnter = true,
                PosAnchor = VfxAnchorSpace.TargetGround,
                LookAnchor = VfxAnchorSpace.TargetGround,
                PosOffsetStart = new Vector3(3.35f, 2.55f, -6.55f),
                PosOffsetEnd = new Vector3(2.85f, 2.30f, -5.85f),
                LookOffsetStart = new Vector3(0f, 1.75f, 0f),
                LookOffsetEnd = new Vector3(0f, 1.45f, 0f),
                FovStart = 55f,
                FovEnd = 47f,
                DutchStart = -2.0f,
                DutchEnd = 0f,
                OrbitAroundLook = true,
                OrbitYawDeg = 12f,
                EnableBokehDof = false, // Keep both Kael & Boss razor-sharp during cleave!
                DofFocusDistance = 6.8f,
                DofAperture = 5.6f
            });

            seq.CameraShots.Add(new VfxCameraShotTrack
            {
                Name = "Shot4_AftermathOverviewGlide",
                StartFrame = 195,
                EndFrame = 228,
                HardCutOnEnter = false,
                PosAnchor = VfxAnchorSpace.TargetGround,
                LookAnchor = VfxAnchorSpace.TargetGround,
                PosOffsetStart = new Vector3(2.10f, 2.45f, -5.85f),
                PosOffsetEnd = new Vector3(0.30f, 3.55f, -9.20f),
                LookOffsetStart = new Vector3(0f, 1.35f, 0f),
                LookOffsetEnd = new Vector3(0f, 1.75f, -1.8f),
                FovStart = 46f,
                FovEnd = 52f,
                DutchStart = 0f,
                DutchEnd = 0f,
                EnableBokehDof = false,
                DofFocusDistance = 10f,
                DofAperture = 8f
            });

            // =========================================================================
            // FRAME-LOCKED AUDIO CUES (Empirical -28dB Vacuum +4f Delayed Sub-Bass Boom!)
            // =========================================================================
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 0, Cue = VfxAudioCueKind.BurstCutIn });
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 10, Cue = VfxAudioCueKind.HalberdIgnitionRing });
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 28, Cue = VfxAudioCueKind.ResonanceHum });
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 52, Cue = VfxAudioCueKind.LeapWhoosh });
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 84, Cue = VfxAudioCueKind.ApexVacuumDrop, Param = 0.20f }); // -28 dB drop-out!
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 96, Cue = VfxAudioCueKind.CleaveContactClick }); // +0ms dry metallic click
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 100, Cue = VfxAudioCueKind.SubBassDetonationBoom }); // +4f (+67ms) sub-bass roar!
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 104, Cue = VfxAudioCueKind.VeilShatterLayer });
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 112, Cue = VfxAudioCueKind.CrossShearWhoosh });
            seq.AudioCues.Add(new VfxAudioCueTrack { TriggerFrame = 116, Cue = VfxAudioCueKind.DebrisMagmaCrackle });

            return seq;
        }

        private static AnimationCurve CurveConst(float v) => AnimationCurve.Constant(0f, 1f, v);
    }
}
