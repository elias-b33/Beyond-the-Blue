using System;
using System.Collections.Generic;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BeyondTheBlue.VFX.Sequencer
{
    public struct VfxSequenceContext
    {
        public Transform CasterTransform;
        public Vector3 CasterHomePosition;
        public Transform TargetTransform;
        public Vector3 TargetPosition;
        public Transform WeaponTipTransform;
        public WeaponTrailController WeaponTrail;
        public Camera WorldCamera;
        public BattleCameraController BattleCamera;
        public SkyArenaAtmosphereController Atmosphere;
        public CombatAudioService Audio;
        public bool DriveCamera;
        public bool DriveCharacterMotion;
        public bool DriveAtmosphere;
        public bool ForceDaylightOverride;
        public bool ScrubDeterministicMode;
    }

    /// <summary>
    /// Unified, zero-GC, frame-exact 60fps VFX Sequencer Player for Beyond the Blue flagship abilities.
    /// Executes the exact same deterministic tracks in live Play Mode, asymmetric hitstop, slow-motion,
    /// and automated Unity 6 GPU contact-sheet / 360° orbit / MP4 capture pipelines.
    /// </summary>
    public sealed class VfxSequencePlayer : MonoBehaviour
    {
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropFlowErosionTex = Shader.PropertyToID("_FlowErosionTex");
        private static readonly int PropNormalFlowTex = Shader.PropertyToID("_NormalFlowTex");
        private static readonly int PropColorLutTex = Shader.PropertyToID("_ColorLutTex");
        private static readonly int PropUseCustomTime = Shader.PropertyToID("_UseCustomTime");
        private static readonly int PropVfxTime = Shader.PropertyToID("_VfxTime");
        private static readonly int PropSteppedFps = Shader.PropertyToID("_SteppedFps");
        private static readonly int PropErosionAmount = Shader.PropertyToID("_ErosionAmount");
        private static readonly int PropSweepHead = Shader.PropertyToID("_SweepHead");
        private static readonly int PropSweepTail = Shader.PropertyToID("_SweepTail");
        private static readonly int PropRevealProgress = Shader.PropertyToID("_RevealProgress");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropHdrMultiplier = Shader.PropertyToID("_HdrMultiplier");
        private static readonly int PropLutRow = Shader.PropertyToID("_LutRow");
        private static readonly int PropFlipbookFrame = Shader.PropertyToID("_FlipbookFrame");
        private static readonly int PropExpandProgress = Shader.PropertyToID("_ExpandProgress");
        private static readonly int PropCoolProgress = Shader.PropertyToID("_CoolProgress");
        private static readonly int PropGlowIntensity = Shader.PropertyToID("_GlowIntensity");
        private static readonly int PropDistortStrength = Shader.PropertyToID("_DistortStrength");
        private static readonly int PropChromaticSplit = Shader.PropertyToID("_ChromaticSplit");

        private sealed class MeshTrackRuntime
        {
            public VfxMeshTrack Track;
            public GameObject Go;
            public MeshRenderer Renderer;
            public Material OwnedMaterial;
            public MaterialPropertyBlock Mpb;
        }

        private sealed class DebrisSlabItem
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Mpb;
            public Vector3 StartOffset;
            public Vector3 Velocity;
            public Vector3 InitialEuler;
            public Vector3 SpinDegPerSec;
            public float Scale;
            public float DelaySec;
        }

        private sealed class DebrisTrackRuntime
        {
            public VfxDebrisBurstTrack Track;
            public Material SharedMaterial;
            public readonly List<DebrisSlabItem> Slabs = new List<DebrisSlabItem>();
        }

        private sealed class ParticleTrackRuntime
        {
            public VfxParticleTrack Track;
            public GameObject Go;
            public ParticleSystem System;
            public Material OwnedMaterial;
            public float LastSimTime = -1f;
            public bool StartedInPlayMode;
        }

        private sealed class LightTrackRuntime
        {
            public VfxLightTrack Track;
            public GameObject Go;
            public Light LightComp;
        }

        private VfxSequenceAssetSO _asset;
        private VfxShaderLibrarySO _library;
        private VfxSequenceContext _ctx;

        private GameObject _rootGo;
        private readonly List<MeshTrackRuntime> _meshRuntimes = new List<MeshTrackRuntime>();
        private readonly List<DebrisTrackRuntime> _debrisRuntimes = new List<DebrisTrackRuntime>();
        private readonly List<ParticleTrackRuntime> _particleRuntimes = new List<ParticleTrackRuntime>();
        private readonly List<LightTrackRuntime> _lightRuntimes = new List<LightTrackRuntime>();
        private readonly List<Mesh> _proceduralMeshes = new List<Mesh>();
        private readonly HashSet<int> _firedAudioIndices = new HashSet<int>();

        private Vector3 _forward = Vector3.forward;
        private Vector3 _right = Vector3.right;
        private Vector3 _strikePos;
        private Vector3 _targetOrigPos;
        private int _lastCameraShotIdx = -1;
        private bool _recoilFired;
        private bool _isBound;

        public float CurrentTime { get; private set; }
        public int CurrentFrame => _asset != null ? Mathf.RoundToInt(CurrentTime * _asset.ReferenceFps) : 0;
        public bool IsBound => _isBound;

        private void OnDestroy()
        {
            Cleanup();
        }

        public void Bind(VfxSequenceAssetSO asset, VfxShaderLibrarySO library, VfxSequenceContext ctx)
        {
            Cleanup();
            if (asset == null || library == null) return;

            _asset = asset;
            _library = library;
            _ctx = ctx;

            Vector3 toTarget = ctx.TargetPosition - ctx.CasterHomePosition;
            toTarget.y = 0f;
            _forward = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : Vector3.forward;
            _right = Vector3.Cross(Vector3.up, _forward).normalized;
            if (_right.sqrMagnitude < 1e-4f) _right = Vector3.right;
            _strikePos = ctx.TargetPosition - _forward * 1.75f;
            _strikePos.y = ctx.CasterHomePosition.y;
            _targetOrigPos = ctx.TargetTransform != null ? ctx.TargetTransform.position : ctx.TargetPosition;

            _rootGo = new GameObject($"VfxSeqRoot_{asset.SequenceId}");
            _rootGo.transform.SetParent(transform, false);

            BuildMeshTracks();
            BuildDebrisTracks();
            BuildParticleTracks();
            BuildLightTracks();

            _firedAudioIndices.Clear();
            _lastCameraShotIdx = -1;
            _recoilFired = false;
            CurrentTime = 0f;
            _isBound = true;
        }

        public void EvaluateAtNormalizedTime(float t01, bool fireAudio = false, bool driveWorldState = true)
        {
            if (!_isBound || _asset == null) return;
            EvaluateAtTime(Mathf.Clamp01(t01) * _asset.DurationSeconds, fireAudio, driveWorldState);
        }

        public void EvaluateAtFrame(int frame60fps, bool fireAudio = false, bool driveWorldState = true)
        {
            if (!_isBound || _asset == null) return;
            float fps = Mathf.Max(1, _asset.ReferenceFps);
            EvaluateAtTime(frame60fps / fps, fireAudio, driveWorldState);
        }

        public void EvaluateAtTime(float sequenceSeconds, bool fireAudio = false, bool driveWorldState = true)
        {
            if (!_isBound || _asset == null) return;

            float fps = Mathf.Max(1, _asset.ReferenceFps);
            CurrentTime = Mathf.Clamp(sequenceSeconds, 0f, _asset.DurationSeconds);
            float frameF = CurrentTime * fps;
            float normSeq = Mathf.Clamp01(CurrentTime / Mathf.Max(0.01f, _asset.DurationSeconds));

            // 1. Update Caster Valkyrie Leap / Hold / Plunge / Recover & Boss Asymmetric Hitstop Jitter
            if (driveWorldState && _ctx.DriveCharacterMotion)
            {
                EvaluateCharacterMotion(frameF);
            }

            // 2. Live Weapon Trail gating (f51-f102)
            if (driveWorldState && _ctx.WeaponTrail != null)
            {
                bool trailOn = frameF >= _asset.WeaponTrailStartFrame && frameF <= _asset.WeaponTrailEndFrame;
                _ctx.WeaponTrail.SetElementAndTemper(ElementType.Iron, 2);
                if (_ctx.WeaponTrail.IsEmitting != trailOn)
                    _ctx.WeaponTrail.SetEmitting(trailOn);
            }

            // 3. Evaluate Camera Shots & Bokeh DoF BEFORE Camera-Backed VFX anchoring!
            if (driveWorldState && _ctx.DriveCamera)
            {
                EvaluateCameraShots(frameF);
            }

            // 4. Evaluate Atmosphere Domain Dim & Post Pulses
            if (driveWorldState && _ctx.DriveAtmosphere && _ctx.Atmosphere != null)
            {
                float dim = _ctx.ForceDaylightOverride ? 0f : Mathf.Clamp01(_asset.DomainDimCurve.Evaluate(normSeq));
                _ctx.Atmosphere.SetDecreeDomainDim(dim);

                float ca = _asset.ChromaticPulseCurve.Evaluate(normSeq);
                float lens = _asset.LensDistortionCurve.Evaluate(normSeq);
                float expFlash = _asset.ExposureFlashCurve.Evaluate(normSeq);
                _ctx.Atmosphere.SetImpactPulseForPreview(ca, lens, expFlash);
            }

            // 5. Evaluate 2-Beat Sakuga Impact Frame (URP 17 RenderGraph Feature)
            if (driveWorldState)
            {
                EvaluateImpactBeats(frameF);
            }

            // 6. Evaluate All Sculpted 3D Mesh Tracks (Zero-GC MaterialPropertyBlock)
            EvaluateMeshTracks(frameF, fps);

            // 7. Evaluate 3D Fractured Marble Debris Ballistics
            EvaluateDebrisTracks(frameF, fps);

            // 8. Evaluate GPU Particle Tracks (Deterministic Simulate or Play Mode Step)
            EvaluateParticleTracks(frameF, fps);

            // 9. Evaluate Forward+ Dynamic Key & Blast PointLights
            EvaluateLightTracks(frameF, fps);

            // 10. Trigger Frame-Locked Audio Cues (Play Mode only)
            if (fireAudio && _ctx.Audio != null)
            {
                EvaluateAudioCues(frameF);
            }
        }

        public void Cleanup()
        {
            _isBound = false;
            AnimeImpactFrameFeature.ClearImpactState();

            if (_ctx.WeaponTrail != null)
                _ctx.WeaponTrail.SetEmitting(false);

            if (_ctx.DriveAtmosphere && _ctx.Atmosphere != null)
                _ctx.Atmosphere.SetCinematicBokehDof(false, 10f, 5.6f);

            if (_ctx.TargetTransform != null && _targetOrigPos.sqrMagnitude > 0.001f)
                _ctx.TargetTransform.position = _targetOrigPos;

            for (int i = 0; i < _meshRuntimes.Count; i++)
                DestroySafe(_meshRuntimes[i].OwnedMaterial);
            _meshRuntimes.Clear();

            for (int i = 0; i < _debrisRuntimes.Count; i++)
                DestroySafe(_debrisRuntimes[i].SharedMaterial);
            _debrisRuntimes.Clear();

            for (int i = 0; i < _particleRuntimes.Count; i++)
                DestroySafe(_particleRuntimes[i].OwnedMaterial);
            _particleRuntimes.Clear();

            _lightRuntimes.Clear();

            for (int i = 0; i < _proceduralMeshes.Count; i++)
                DestroySafe(_proceduralMeshes[i]);
            _proceduralMeshes.Clear();

            DestroySafe(_rootGo);
            _rootGo = null;
            _firedAudioIndices.Clear();
            _lastCameraShotIdx = -1;
            _recoilFired = false;
        }

        private void EvaluateCharacterMotion(float frameF)
        {
            if (_ctx.CasterTransform != null)
            {
                Vector3 apexPos = Vector3.Lerp(_ctx.CasterHomePosition, _strikePos, 0.58f) + Vector3.up * _asset.ApexHeight;
                Vector3 pos;

                if (frameF < _asset.LeapStartFrame)
                {
                    pos = _ctx.CasterHomePosition;
                }
                else if (frameF < _asset.LeapApexFrame)
                {
                    float t = Mathf.InverseLerp(_asset.LeapStartFrame, _asset.LeapApexFrame, frameF);
                    float arcT = Mathf.Pow(t, 0.80f);
                    float lift = Mathf.Sin(t * Mathf.PI * 0.5f) * _asset.ApexHeight;
                    pos = Vector3.Lerp(_ctx.CasterHomePosition, new Vector3(apexPos.x, _ctx.CasterHomePosition.y, apexPos.z), arcT);
                    pos.y = _ctx.CasterHomePosition.y + lift;
                }
                else if (frameF < _asset.PlungeStartFrame)
                {
                    // 12f "Held & Creeping" Apex Hold + 3f Dead-Beat Pause
                    float t = Mathf.InverseLerp(_asset.LeapApexFrame, _asset.PlungeStartFrame, frameF);
                    pos = apexPos + Vector3.up * (0.10f * t) - _forward * (0.08f * t);
                }
                else if (frameF < _asset.PlungeContactFrame)
                {
                    // 3-frame violent InExpo plunge snap!
                    float t = Mathf.InverseLerp(_asset.PlungeStartFrame, _asset.PlungeContactFrame, frameF);
                    float snap = Mathf.Pow(t, 3.0f);
                    pos = Vector3.Lerp(apexPos + Vector3.up * 0.10f, _strikePos, snap);
                }
                else if (frameF < _asset.RecoverStartFrame)
                {
                    pos = _strikePos;
                }
                else if (frameF < _asset.RecoverEndFrame)
                {
                    float t = Mathf.InverseLerp(_asset.RecoverStartFrame, _asset.RecoverEndFrame, frameF);
                    float smooth = t * t * (3f - 2f * t);
                    pos = Vector3.Lerp(_strikePos, _ctx.CasterHomePosition, smooth);
                }
                else
                {
                    pos = _ctx.CasterHomePosition;
                }

                _ctx.CasterTransform.position = pos;
                _ctx.CasterTransform.rotation = Quaternion.LookRotation(_forward, Vector3.up);
            }

            // Asymmetric Hitstop Target Micro-Jitter (f100-f110)
            if (_ctx.TargetTransform != null)
            {
                if (frameF >= _asset.HitstopStartFrame && frameF <= _asset.HitstopEndFrame)
                {
                    float jx = Mathf.Sin(frameF * 2.7f) * 0.06f;
                    float jz = Mathf.Cos(frameF * 3.4f) * 0.045f;
                    _ctx.TargetTransform.position = _targetOrigPos + _right * jx + _forward * jz;
                }
                else
                {
                    _ctx.TargetTransform.position = _targetOrigPos;
                }
            }
        }

        private void EvaluateCameraShots(float frameF)
        {
            if (_asset.CameraShots == null || _asset.CameraShots.Count == 0) return;

            int activeIdx = -1;
            for (int i = 0; i < _asset.CameraShots.Count; i++)
            {
                VfxCameraShotTrack s = _asset.CameraShots[i];
                if (frameF >= s.StartFrame && frameF <= s.EndFrame)
                {
                    activeIdx = i;
                    break;
                }
            }
            if (activeIdx < 0) return;

            VfxCameraShotTrack shot = _asset.CameraShots[activeIdx];
            float t = Mathf.Clamp01((frameF - shot.StartFrame) / Mathf.Max(1f, shot.EndFrame - shot.StartFrame));
            float smooth = t * t * (3f - 2f * t);

            Vector3 lookPos = ResolveAnchor(shot.LookAnchor) + TransformLocalOffset(Vector3.Lerp(shot.LookOffsetStart, shot.LookOffsetEnd, smooth));
            Vector3 camPos = ResolveAnchor(shot.PosAnchor) + TransformLocalOffset(Vector3.Lerp(shot.PosOffsetStart, shot.PosOffsetEnd, smooth));

            if (shot.OrbitAroundLook && Mathf.Abs(shot.OrbitYawDeg) > 0.01f)
            {
                Vector3 rel = camPos - lookPos;
                camPos = lookPos + Quaternion.Euler(0f, shot.OrbitYawDeg * smooth, 0f) * rel;
            }
            camPos.y = Mathf.Max(0.75f, camPos.y);

            float fov = Mathf.Lerp(shot.FovStart, shot.FovEnd, smooth);
            float dutch = Mathf.Lerp(shot.DutchStart, shot.DutchEnd, smooth);

            // Deterministic recoil & FOV punch right on detonation f100-f118
            if (frameF >= 100f && frameF <= 122f)
            {
                float rAge = (frameF - 100f) / 60f;
                float damp = Mathf.Exp(-14f * rAge);
                float osc = Mathf.Sin(rAge * 58f);
                camPos += (_right * 0.24f + Vector3.up * 0.16f - _forward * 0.22f) * (damp * osc);
                fov += 7.5f * Mathf.Exp(-18f * rAge);

                if (!_recoilFired && Application.isPlaying && _ctx.BattleCamera != null)
                {
                    _recoilFired = true;
                    _ctx.BattleCamera.TriggerDirectionalRecoil(_forward + Vector3.down * 0.4f, 0.38f, 0.30f);
                }
            }

            bool hardSnap = _ctx.ScrubDeterministicMode || (shot.HardCutOnEnter && activeIdx != _lastCameraShotIdx);
            _lastCameraShotIdx = activeIdx;

            if (_ctx.BattleCamera != null && Application.isPlaying && !_ctx.ScrubDeterministicMode)
            {
                _ctx.BattleCamera.SetCinematicPose(camPos, lookPos, fov, dutch, 14f, snapImmediate: hardSnap);
            }
            else if (_ctx.WorldCamera != null)
            {
                _ctx.WorldCamera.transform.position = camPos;
                Vector3 dir = lookPos - camPos;
                if (dir.sqrMagnitude > 1e-5f)
                    _ctx.WorldCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, dutch);
                _ctx.WorldCamera.fieldOfView = fov;
            }

            if (_ctx.Atmosphere != null)
            {
                _ctx.Atmosphere.SetCinematicBokehDof(shot.EnableBokehDof, shot.DofFocusDistance, shot.DofAperture);
            }
        }

        private void EvaluateImpactBeats(float frameF)
        {
            VfxImpactBeatTrack activeBeat = null;
            if (_asset.ImpactBeats != null)
            {
                for (int i = 0; i < _asset.ImpactBeats.Count; i++)
                {
                    VfxImpactBeatTrack b = _asset.ImpactBeats[i];
                    if (frameF >= b.StartFrame && frameF < b.EndFrame)
                    {
                        activeBeat = b;
                        break;
                    }
                }
            }

            if (activeBeat == null)
            {
                AnimeImpactFrameFeature.ClearImpactState();
                return;
            }

            Vector2 focusUv = new Vector2(0.5f, 0.48f);
            if (_ctx.WorldCamera != null)
            {
                Vector3 vp = _ctx.WorldCamera.WorldToViewportPoint(_ctx.TargetPosition + Vector3.up * 1.15f);
                if (vp.z > 0.1f)
                    focusUv = new Vector2(Mathf.Clamp01(vp.x), Mathf.Clamp01(vp.y));
            }

            AnimeImpactFrameFeature.SetImpactState(
                intensity: 1.0f,
                mode: activeBeat.Mode,
                focusScreenUV: focusUv,
                cleaveAngleRad: activeBeat.CleaveAngleRad,
                cleaveFlash: activeBeat.CleaveFlash,
                speedlinePhase: activeBeat.SpeedlinePhase,
                speedlineTex: _library != null ? _library.SpeedlinesPolar : null);
        }

        private void EvaluateMeshTracks(float frameF, float fps)
        {
            Quaternion baseRot = Quaternion.LookRotation(_forward, Vector3.up);

            for (int i = 0; i < _meshRuntimes.Count; i++)
            {
                MeshTrackRuntime rt = _meshRuntimes[i];
                VfxMeshTrack tr = rt.Track;
                bool active = frameF >= tr.StartFrame && frameF <= tr.EndFrame;
                if (rt.Go.activeSelf != active)
                    rt.Go.SetActive(active);
                if (!active) continue;

                float durFrames = Mathf.Max(1f, tr.EndFrame - tr.StartFrame);
                float localAgeSec = (frameF - tr.StartFrame) / fps;
                float u = Mathf.Clamp01((frameF - tr.StartFrame) / durFrames);

                // World positioning by anchor space
                Vector3 pos;
                Quaternion rot;
                if (tr.Anchor == VfxAnchorSpace.CameraBacked && _ctx.WorldCamera != null)
                {
                    Vector3 heroCenter = ResolveAnchor(VfxAnchorSpace.CasterLive) + Vector3.up * 1.15f;
                    Vector3 camToHero = (heroCenter - _ctx.WorldCamera.transform.position).normalized;
                    pos = heroCenter + camToHero * tr.CameraBackDistance + Vector3.up * (tr.BaseLocalPosition.y + tr.PosOffsetY.Evaluate(u));
                    rot = Quaternion.LookRotation(-camToHero, Vector3.up) * Quaternion.Euler(tr.BaseLocalEuler + tr.AngularVelocityDeg * localAgeSec);
                }
                else
                {
                    Vector3 anchor = ResolveAnchor(tr.Anchor);
                    Vector3 offset = tr.BaseLocalPosition + Vector3.up * tr.PosOffsetY.Evaluate(u);
                    pos = anchor + TransformLocalOffset(offset);
                    if (tr.BillboardToCamera && _ctx.WorldCamera != null)
                    {
                        Vector3 toCam = (_ctx.WorldCamera.transform.position - pos).normalized;
                        rot = Quaternion.LookRotation(toCam, Vector3.up) * Quaternion.Euler(tr.BaseLocalEuler + tr.AngularVelocityDeg * localAgeSec);
                    }
                    else
                    {
                        rot = baseRot * Quaternion.Euler(tr.BaseLocalEuler + tr.AngularVelocityDeg * localAgeSec);
                    }
                }

                rt.Go.transform.SetPositionAndRotation(pos, rot);
                rt.Go.transform.localScale = new Vector3(
                    Mathf.Max(0.001f, tr.ScaleX.Evaluate(u)),
                    Mathf.Max(0.001f, tr.ScaleY.Evaluate(u)),
                    Mathf.Max(0.001f, tr.ScaleZ.Evaluate(u)));

                // Update cached MaterialPropertyBlock (Zero GC, Full SRP Batcher!)
                MaterialPropertyBlock mpb = rt.Mpb;
                mpb.SetFloat(PropUseCustomTime, 1f);
                mpb.SetFloat(PropVfxTime, localAgeSec);

                if (tr.ShaderKind == VfxShaderKind.AnimeVfxUber)
                {
                    mpb.SetFloat(PropErosionAmount, tr.ErosionCurve.Evaluate(u));
                    mpb.SetFloat(PropAlpha, tr.AlphaCurve.Evaluate(u));
                    mpb.SetFloat(PropHdrMultiplier, tr.HdrCurve.Evaluate(u));

                    if (tr.UseSweep)
                    {
                        mpb.SetFloat(PropSweepHead, tr.SweepHeadCurve.Evaluate(u));
                        mpb.SetFloat(PropSweepTail, tr.SweepTailCurve.Evaluate(u));
                    }
                    if (tr.UseReveal)
                        mpb.SetFloat(PropRevealProgress, tr.RevealCurve.Evaluate(u));
                    if (tr.LutRowEnd >= 0f)
                        mpb.SetFloat(PropLutRow, Mathf.Lerp(tr.LutRow, tr.LutRowEnd, u));
                    else
                        mpb.SetFloat(PropLutRow, tr.LutRow);

                    if (tr.UseFlipbook && tr.FlipbookFrameCurve != null && tr.FlipbookFrameCurve.length > 0)
                        mpb.SetFloat(PropFlipbookFrame, tr.FlipbookFrameCurve.Evaluate(u));
                }
                else if (tr.ShaderKind == VfxShaderKind.ParallaxCraterDecal)
                {
                    mpb.SetFloat(PropExpandProgress, tr.CraterExpandCurve.Evaluate(u));
                    mpb.SetFloat(PropCoolProgress, tr.CraterCoolCurve.Evaluate(u));
                    mpb.SetFloat(PropGlowIntensity, tr.HdrCurve.Evaluate(u));
                    mpb.SetFloat(PropAlpha, tr.AlphaCurve.Evaluate(u));
                }
                else if (tr.ShaderKind == VfxShaderKind.ShockRefraction)
                {
                    float a = tr.AlphaCurve.Evaluate(u);
                    mpb.SetFloat(PropDistortStrength, tr.RefractionStrength * a);
                    mpb.SetFloat(PropChromaticSplit, Mathf.Min(0.004f, tr.RefractionChromatic * a));
                    mpb.SetFloat(PropAlpha, a);
                }

                rt.Renderer.SetPropertyBlock(mpb);
            }
        }

        private void EvaluateDebrisTracks(float frameF, float fps)
        {
            Vector3 groundOrigin = ResolveAnchor(VfxAnchorSpace.TargetGround);

            for (int tIdx = 0; tIdx < _debrisRuntimes.Count; tIdx++)
            {
                DebrisTrackRuntime rt = _debrisRuntimes[tIdx];
                VfxDebrisBurstTrack tr = rt.Track;
                bool active = frameF >= tr.StartFrame && frameF <= tr.EndFrame;
                float elapsed = (frameF - tr.StartFrame) / fps;
                float dur = Mathf.Max(0.1f, (tr.EndFrame - tr.StartFrame) / fps);

                for (int s = 0; s < rt.Slabs.Count; s++)
                {
                    DebrisSlabItem slab = rt.Slabs[s];
                    float localT = elapsed - slab.DelaySec;
                    bool vis = active && localT >= 0f;
                    if (slab.Go.activeSelf != vis)
                        slab.Go.SetActive(vis);
                    if (!vis) continue;

                    // Deterministic analytical ballistic trajectory with crisp ground bounce!
                    float g = tr.Gravity;
                    float tFlight = Mathf.Max(0.05f, (2f * slab.Velocity.y) / g);
                    Vector3 offset;
                    Vector3 euler;

                    if (localT <= tFlight)
                    {
                        offset = slab.StartOffset + slab.Velocity * localT + 0.5f * Vector3.down * (g * localT * localT);
                        euler = slab.InitialEuler + slab.SpinDegPerSec * localT;
                    }
                    else
                    {
                        // Single damped bounce then settle onto marble deck
                        float bT = localT - tFlight;
                        float vy2 = slab.Velocity.y * 0.34f;
                        float tBounce = Mathf.Max(0.02f, (2f * vy2) / g);
                        Vector3 landPos = slab.StartOffset + new Vector3(slab.Velocity.x * tFlight, 0.08f, slab.Velocity.z * tFlight);

                        if (bT <= tBounce)
                        {
                            Vector3 horiz2 = new Vector3(slab.Velocity.x, 0f, slab.Velocity.z) * (0.38f * bT);
                            float y2 = vy2 * bT - 0.5f * g * bT * bT;
                            offset = landPos + horiz2 + Vector3.up * Mathf.Max(0f, y2);
                            euler = slab.InitialEuler + slab.SpinDegPerSec * (tFlight + bT * 0.45f);
                        }
                        else
                        {
                            Vector3 horizSettle = new Vector3(slab.Velocity.x, 0f, slab.Velocity.z) * (0.38f * tBounce);
                            offset = landPos + horizSettle;
                            euler = slab.InitialEuler + slab.SpinDegPerSec * (tFlight + tBounce * 0.45f);
                        }
                    }

                    // Clean shrink-out only in final 12% of life
                    float lifeU = Mathf.Clamp01(elapsed / dur);
                    float sinkScale = lifeU > 0.88f ? Mathf.Lerp(1f, 0f, (lifeU - 0.88f) / 0.12f) : 1f;
                    slab.Go.transform.SetPositionAndRotation(groundOrigin + offset, Quaternion.Euler(euler));
                    slab.Go.transform.localScale = Vector3.one * (slab.Scale * Mathf.Max(0.001f, sinkScale));

                    // Molten fractured underside cools smoothly from blazing orange -> ruby -> carved stone (never blows marble top white!)
                    float coolU = Mathf.Clamp01(localT / Mathf.Max(0.2f, tr.CoolingDurationSec));
                    slab.Mpb.SetFloat(PropUseCustomTime, 1f);
                    slab.Mpb.SetFloat(PropVfxTime, localT);
                    slab.Mpb.SetFloat("_CoreMaskWeight", Mathf.Lerp(0.95f, 0.05f, coolU));
                    slab.Mpb.SetFloat(PropHdrMultiplier, Mathf.Lerp(1.15f, 0.88f, coolU));
                    slab.Mpb.SetFloat(PropAlpha, sinkScale);
                    slab.Renderer.SetPropertyBlock(slab.Mpb);
                }
            }
        }

        private void EvaluateParticleTracks(float frameF, float fps)
        {
            for (int i = 0; i < _particleRuntimes.Count; i++)
            {
                ParticleTrackRuntime rt = _particleRuntimes[i];
                VfxParticleTrack tr = rt.Track;
                bool active = frameF >= tr.StartFrame && frameF <= tr.EndFrame;
                if (rt.Go.activeSelf != active)
                    rt.Go.SetActive(active);
                if (!active)
                {
                    rt.LastSimTime = -1f;
                    rt.StartedInPlayMode = false;
                    continue;
                }

                Vector3 anchor = ResolveAnchor(tr.Anchor);
                rt.Go.transform.position = anchor + Vector3.up * tr.VerticalOffset;
                rt.Go.transform.rotation = Quaternion.LookRotation(_forward, Vector3.up);

                float localSec = (frameF - tr.StartFrame) / fps;
                if (tr.RespectHitstopSlowdown && frameF >= _asset.HitstopStartFrame)
                {
                    // Asymmetric hitstop: particles drift at 0.35x during f100-f110 instead of freezing dead!
                    float hitStartSec = (_asset.HitstopStartFrame - tr.StartFrame) / fps;
                    float hitEndSec = (_asset.HitstopEndFrame - tr.StartFrame) / fps;
                    if (localSec > hitStartSec)
                    {
                        float inHit = Mathf.Min(localSec, hitEndSec) - hitStartSec;
                        float postHit = Mathf.Max(0f, localSec - hitEndSec);
                        localSec = hitStartSec + inHit * 0.35f + postHit;
                    }
                }

                // Deterministic frame-exact particle simulation (identical in EditMode scrubbing & Play Mode!)
                if (_ctx.ScrubDeterministicMode || !Application.isPlaying)
                {
                    rt.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    rt.System.useAutoRandomSeed = false;
                    rt.System.randomSeed = tr.DeterministicSeed;
                    rt.System.Simulate(Mathf.Max(0.001f, localSec), withChildren: true, restart: true, fixedTimeStep: false);
                }
                else
                {
                    if (!rt.StartedInPlayMode || localSec < rt.LastSimTime)
                    {
                        rt.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        rt.System.useAutoRandomSeed = false;
                        rt.System.randomSeed = tr.DeterministicSeed;
                        rt.System.Simulate(Mathf.Max(0.001f, localSec), withChildren: true, restart: true, fixedTimeStep: false);
                        rt.StartedInPlayMode = true;
                        rt.LastSimTime = localSec;
                    }
                    else
                    {
                        float dt = Mathf.Max(0f, localSec - rt.LastSimTime);
                        if (dt > 0.0001f)
                        {
                            rt.System.Simulate(dt, withChildren: true, restart: false, fixedTimeStep: false);
                            rt.LastSimTime = localSec;
                        }
                    }
                }
            }
        }

        private void EvaluateLightTracks(float frameF, float fps)
        {
            for (int i = 0; i < _lightRuntimes.Count; i++)
            {
                LightTrackRuntime rt = _lightRuntimes[i];
                VfxLightTrack tr = rt.Track;
                bool active = frameF >= tr.StartFrame && frameF <= tr.EndFrame;
                if (rt.Go.activeSelf != active)
                    rt.Go.SetActive(active);
                if (!active) continue;

                float u = Mathf.Clamp01((frameF - tr.StartFrame) / Mathf.Max(1f, tr.EndFrame - tr.StartFrame));
                rt.Go.transform.position = ResolveAnchor(tr.Anchor) + TransformLocalOffset(tr.LocalOffset);
                rt.LightComp.color = tr.LightColor;
                rt.LightComp.intensity = Mathf.Max(0f, tr.IntensityCurve.Evaluate(u));
                rt.LightComp.range = Mathf.Max(0.5f, tr.RangeCurve.Evaluate(u));
            }
        }

        private void EvaluateAudioCues(float frameF)
        {
            if (_asset.AudioCues == null) return;
            for (int i = 0; i < _asset.AudioCues.Count; i++)
            {
                if (_firedAudioIndices.Contains(i)) continue;
                VfxAudioCueTrack cue = _asset.AudioCues[i];
                if (frameF < cue.TriggerFrame) continue;

                _firedAudioIndices.Add(i);
                switch (cue.Cue)
                {
                    case VfxAudioCueKind.BurstCutIn: _ctx.Audio.PlayBurstCutIn(); break;
                    case VfxAudioCueKind.HalberdIgnitionRing: _ctx.Audio.PlayWeaponFoley("char_soraia_kael", heavy: false); break;
                    case VfxAudioCueKind.ResonanceHum: _ctx.Audio.PlayTemperCharge(2); break;
                    case VfxAudioCueKind.LeapWhoosh: _ctx.Audio.PlaySlashWhoosh(heavy: true); break;
                    case VfxAudioCueKind.ApexVacuumDrop: _ctx.Audio.TriggerAudioVacuum(cue.Param); break;
                    case VfxAudioCueKind.CleaveContactClick: _ctx.Audio.PlayGatebreakerCleaveClick(); break;
                    case VfxAudioCueKind.SubBassDetonationBoom: _ctx.Audio.PlayGatebreakerSubBoom(); break;
                    case VfxAudioCueKind.VeilShatterLayer: _ctx.Audio.PlayVeilShatter(); break;
                    case VfxAudioCueKind.CrossShearWhoosh: _ctx.Audio.PlaySlashWhoosh(heavy: false); break;
                    case VfxAudioCueKind.DebrisMagmaCrackle: _ctx.Audio.PlayGatebreakerDebrisCrackle(); break;
                }
            }
        }

        private void BuildMeshTracks()
        {
            if (_asset.MeshTracks == null) return;
            for (int i = 0; i < _asset.MeshTracks.Count; i++)
            {
                VfxMeshTrack tr = _asset.MeshTracks[i];
                Mesh mesh = ResolveMesh(tr.MeshKey);
                Material mat = CreateMaterialForTrack(tr);
                if (mesh == null || mat == null) continue;

                var go = new GameObject($"Track_{i:D2}_{tr.Name}", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(_rootGo.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);

                _meshRuntimes.Add(new MeshTrackRuntime
                {
                    Track = tr,
                    Go = go,
                    Renderer = mr,
                    OwnedMaterial = mat,
                    Mpb = new MaterialPropertyBlock()
                });
            }
        }

        private void BuildDebrisTracks()
        {
            if (_asset.DebrisTracks == null || _library.AnimeVfxUberShader == null) return;

            for (int tIdx = 0; tIdx < _asset.DebrisTracks.Count; tIdx++)
            {
                VfxDebrisBurstTrack tr = _asset.DebrisTracks[tIdx];
                // 3D Fractured Marble Debris: Mode 2 = Real sunlit cel-shaded carved travertine marble + cooling molten magma strictly on jagged fractured underside (VCol.B = 1)!
                var mat = new Material(_library.AnimeVfxUberShader);
                mat.renderQueue = 3054;
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_UseLut", 0f);
                mat.DisableKeyword("_USE_LUT");
                mat.SetFloat("_SoftDepthToggle", 0f);
                mat.SetFloat("_VertexColorMode", 2f); // Mode 2: 3D Cel-Shaded Stone + Molten Underside!
                mat.SetFloat("_UseUV1", 0f);
                mat.SetTexture(PropMainTex, Texture2D.whiteTexture);
                mat.SetColor("_OuterColor", new Color(0.84f, 0.80f, 0.72f, 1f)); // Sunlit warm sanctuary travertine marble
                mat.SetColor("_MidColor", new Color(0.34f, 0.40f, 0.54f, 1f));   // Cool sky-shadowed fractured stone side
                mat.SetColor("_CoreColor", new Color(2.45f, 0.52f, 0.06f, 1f));  // Molten seared underside magma keel!

                var runtime = new DebrisTrackRuntime { Track = tr, SharedMaterial = mat };
                var rng = new System.Random(tr.Seed);

                // Compute camera back-vector so debris skips camera sightline (±55° per M-074)
                Vector3 toCamFlat = -_forward + _right * 0.45f;
                toCamFlat.y = 0f;
                float camAngleDeg = Mathf.Atan2(toCamFlat.z, toCamFlat.x) * Mathf.Rad2Deg;

                int spawned = 0;
                int guard = 0;
                while (spawned < tr.SlabCount && guard < 120)
                {
                    guard++;
                    float angDeg = (float)(rng.NextDouble() * 360.0);
                    float deltaCam = Mathf.Abs(Mathf.DeltaAngle(angDeg, camAngleDeg));
                    if (deltaCam < tr.CameraClearanceHalfAngleDeg) continue;

                    float rad = angDeg * Mathf.Deg2Rad;
                    float dist = Mathf.Lerp(tr.InnerRadius, tr.OuterRadius, (float)rng.NextDouble());
                    Vector3 radialDir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));

                    float speed = Mathf.Lerp(tr.MinSpeed, tr.MaxSpeed, (float)rng.NextDouble());
                    float elevRad = Mathf.Lerp(46f, 68f, (float)rng.NextDouble()) * Mathf.Deg2Rad;
                    Vector3 vel = radialDir * (speed * Mathf.Cos(elevRad)) + Vector3.up * (speed * Mathf.Sin(elevRad));

                    Mesh slabMesh = _library.GetMarbleDebris(spawned);
                    if (slabMesh == null) break;

                    var go = new GameObject($"MarbleSlab_{spawned:D2}", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(_rootGo.transform, false);
                    go.GetComponent<MeshFilter>().sharedMesh = slabMesh;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    go.SetActive(false);

                    runtime.Slabs.Add(new DebrisSlabItem
                    {
                        Go = go,
                        Renderer = mr,
                        Mpb = new MaterialPropertyBlock(),
                        StartOffset = radialDir * dist + Vector3.up * 0.06f,
                        Velocity = vel,
                        InitialEuler = new Vector3((float)rng.NextDouble() * 40f - 20f, angDeg, (float)rng.NextDouble() * 40f - 20f),
                        SpinDegPerSec = new Vector3(
                            Mathf.Lerp(-360f, 360f, (float)rng.NextDouble()),
                            Mathf.Lerp(-280f, 280f, (float)rng.NextDouble()),
                            Mathf.Lerp(-360f, 360f, (float)rng.NextDouble())),
                        Scale = Mathf.Lerp(0.62f, 1.18f, (float)rng.NextDouble()),
                        DelaySec = (float)rng.NextDouble() * 0.045f
                    });
                    spawned++;
                }

                _debrisRuntimes.Add(runtime);
            }
        }

        private void BuildParticleTracks()
        {
            if (_asset.ParticleTracks == null || _library.AnimeVfxUberShader == null) return;

            for (int i = 0; i < _asset.ParticleTracks.Count; i++)
            {
                VfxParticleTrack tr = _asset.ParticleTracks[i];
                var go = new GameObject($"Particle_{i:D2}_{tr.Name}");
                go.transform.SetParent(_rootGo.transform, false);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.useAutoRandomSeed = false;
                ps.randomSeed = tr.DeterministicSeed;

                Material mat = ConfigureParticleSystemAndMaterial(ps, tr);
                go.SetActive(false);

                _particleRuntimes.Add(new ParticleTrackRuntime
                {
                    Track = tr,
                    Go = go,
                    System = ps,
                    OwnedMaterial = mat
                });
            }
        }

        private Material ConfigureParticleSystemAndMaterial(ParticleSystem ps, VfxParticleTrack tr)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = Mathf.Max(64, tr.Count * 2);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var mat = new Material(_library.AnimeVfxUberShader);
            mat.SetFloat("_VertexColorMode", 1f); // Use ParticleSystem Vertex Color RGB tint & alpha!
            mat.SetFloat("_UseUV1", 0f);
            mat.SetFloat("_ErosionAmount", 0f);
            mat.SetFloat("_ErosionNoiseWeight", 0f);
            mat.SetFloat("_TipErosionBias", 0f);
            mat.SetFloat("_SoftDepthToggle", 1f);
            mat.EnableKeyword("_SOFT_DEPTH");
            mat.SetFloat("_SoftDepth", 0.35f);

            var tsa = ps.textureSheetAnimation;

            switch (tr.Archetype)
            {
                case VfxParticleArchetype.SmokeDustCollar:
                {
                    // Stylized Cool-Slate 4x4 Anime Dust/Smoke Collar flanking target (never covers Boss silhouette!)
                    main.duration = 1.40f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.68f, 1.12f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 4.8f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
                    main.startRotation = 0f; // Upright anchored anime smoke puffs!
                    main.gravityModifier = -0.05f;
                    main.startColor = new Color(1f, 1f, 1f, 0.72f);

                    emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)tr.Count) });
                    shape.shapeType = ParticleSystemShapeType.Donut;
                    shape.radius = tr.RingRadius;
                    shape.donutRadius = 0.65f;
                    shape.rotation = new Vector3(90f, 0f, 0f);

                    var limitVel = ps.limitVelocityOverLifetime;
                    limitVel.enabled = true;
                    limitVel.dampen = 0.24f;
                    limitVel.limit = 1.2f;

                    var sizeOL = ps.sizeOverLifetime;
                    sizeOL.enabled = true;
                    sizeOL.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                        new Keyframe(0f, 0.65f),
                        new Keyframe(0.22f, 1.15f),
                        new Keyframe(1f, 1.48f)));

                    tsa.enabled = true;
                    tsa.mode = ParticleSystemAnimationMode.Grid;
                    tsa.numTilesX = 4;
                    tsa.numTilesY = 4;
                    tsa.animation = ParticleSystemAnimationType.WholeSheet;
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, new AnimationCurve(
                        new Keyframe(0f, 0f),
                        new Keyframe(1f, 15f / 16f)));

                    mat.renderQueue = 3056;
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_UseLut", 0f);
                    mat.SetFloat("_SmokeTintMode", 1f);
                    mat.SetTexture(PropMainTex, _library.AnimeSmokeDust4x4);
                    mat.SetFloat("_HdrMultiplier", 1.0f);
                    mat.SetFloat("_Alpha", 0.72f);
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                }

                case VfxParticleArchetype.TeardropSparksGold:
                case VfxParticleArchetype.TeardropSparksCyan:
                {
                    bool isCyan = tr.Archetype == VfxParticleArchetype.TeardropSparksCyan;
                    main.duration = 1.05f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.88f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(6.8f, 16.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
                    main.gravityModifier = 0.65f;
                    main.startColor = isCyan
                        ? new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.90f, 1.0f, 1f), Color.white)
                        : new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.72f, 0.16f, 1f), new Color(1.0f, 0.32f, 0.08f, 1f));

                    emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)tr.Count) });
                    shape.shapeType = ParticleSystemShapeType.Hemisphere;
                    shape.radius = 0.65f;

                    var colOL = ps.colorOverLifetime;
                    colOL.enabled = true;
                    var grad = new Gradient();
                    grad.SetKeys(
                        new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(isCyan ? new Color(0.15f, 0.65f, 1f) : new Color(1f, 0.25f, 0.05f), 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.72f), new GradientAlphaKey(0f, 1f) });
                    colOL.color = grad;

                    var sizeOL = ps.sizeOverLifetime;
                    sizeOL.enabled = true;
                    sizeOL.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                        new Keyframe(0f, 1.15f),
                        new Keyframe(0.75f, 0.85f),
                        new Keyframe(1f, 0.08f))); // Die-by-size collapse!

                    tsa.enabled = true;
                    tsa.mode = ParticleSystemAnimationMode.Grid;
                    tsa.numTilesX = 4;
                    tsa.numTilesY = 4;
                    tsa.animation = ParticleSystemAnimationType.SingleRow;
                    tsa.rowMode = ParticleSystemAnimationRowMode.Custom;
                    tsa.rowIndex = 1; // Row 1 = Tapered teardrop/comma sparks!
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
                    tsa.frameOverTime = 0f;

                    mat.renderQueue = 3072;
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.One);
                    mat.SetFloat("_UseLut", 0f);
                    mat.SetTexture(PropMainTex, _library.SparkGlint4x4);
                    mat.SetColor("_OuterColor", isCyan ? new Color(0.18f, 1.65f, 2.55f, 1f) : new Color(2.45f, 0.85f, 0.14f, 1f));
                    mat.SetColor("_MidColor", isCyan ? new Color(0.55f, 2.15f, 2.95f, 1f) : new Color(2.85f, 1.55f, 0.35f, 1f));
                    mat.SetColor("_CoreColor", new Color(3.2f, 3.05f, 2.8f, 1f));
                    mat.SetFloat("_HdrMultiplier", 1.25f);
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.lengthScale = 2.2f;
                    renderer.velocityScale = 0.06f;
                    break;
                }

                case VfxParticleArchetype.RisingEmbers:
                {
                    main.duration = 1.95f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.1f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                    main.gravityModifier = -0.18f;
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.32f, 1f), new Color(1f, 0.22f, 0.06f, 1f));

                    emission.rateOverTime = tr.Count / 1.4f;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)(tr.Count / 3)) });
                    shape.shapeType = ParticleSystemShapeType.Donut;
                    shape.radius = tr.RingRadius;
                    shape.donutRadius = 0.65f;
                    shape.rotation = new Vector3(90f, 0f, 0f);

                    var noise = ps.noise;
                    noise.enabled = true;
                    noise.strength = 0.95f;
                    noise.frequency = 0.65f;
                    noise.scrollSpeed = 0.55f;

                    var sizeOL = ps.sizeOverLifetime;
                    sizeOL.enabled = true;
                    sizeOL.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                        new Keyframe(0f, 0.4f),
                        new Keyframe(0.15f, 1.0f),
                        new Keyframe(0.80f, 0.72f),
                        new Keyframe(1f, 0.0f)));

                    tsa.enabled = true;
                    tsa.mode = ParticleSystemAnimationMode.Grid;
                    tsa.numTilesX = 4;
                    tsa.numTilesY = 4;
                    tsa.animation = ParticleSystemAnimationType.SingleRow;
                    tsa.rowMode = ParticleSystemAnimationRowMode.Custom;
                    tsa.rowIndex = 2; // Row 2 = Faceted crystal/ember diamond shards!
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
                    tsa.frameOverTime = 0f;

                    mat.renderQueue = 3071;
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.One);
                    mat.SetFloat("_UseLut", 0f);
                    mat.SetTexture(PropMainTex, _library.SparkGlint4x4);
                    mat.SetColor("_OuterColor", new Color(2.35f, 0.55f, 0.08f, 1f));
                    mat.SetColor("_MidColor", new Color(2.65f, 1.35f, 0.25f, 1f));
                    mat.SetColor("_CoreColor", new Color(3.1f, 2.85f, 2.2f, 1f));
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                }

                case VfxParticleArchetype.ConvergeThreads:
                {
                    // Inward accelerating resonance threads during Beat 1B (f27-f50)
                    main.duration = 0.42f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.36f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(-5.5f, -3.2f); // Pull inward toward weapon tip!
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.28f, 1f), new Color(0.32f, 0.92f, 1f, 1f));

                    emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)tr.Count) });
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = tr.RingRadius;
                    shape.radiusThickness = 0.15f;

                    tsa.enabled = true;
                    tsa.mode = ParticleSystemAnimationMode.Grid;
                    tsa.numTilesX = 4;
                    tsa.numTilesY = 4;
                    tsa.animation = ParticleSystemAnimationType.SingleRow;
                    tsa.rowMode = ParticleSystemAnimationRowMode.Custom;
                    tsa.rowIndex = 1;
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
                    tsa.frameOverTime = 0f;

                    mat.renderQueue = 3070;
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.One);
                    mat.SetFloat("_UseLut", 0f);
                    mat.SetTexture(PropMainTex, _library.SparkGlint4x4);
                    mat.SetColor("_OuterColor", new Color(2.2f, 1.25f, 0.35f, 1f));
                    mat.SetColor("_MidColor", new Color(2.8f, 2.1f, 0.85f, 1f));
                    mat.SetColor("_CoreColor", new Color(3.2f, 3.1f, 2.8f, 1f));
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.lengthScale = 2.6f;
                    break;
                }

                default: // ExitSparkleMotes (Rule #10 crisp lingering diamond sparkle motes)
                {
                    main.duration = 1.20f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.10f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.15f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
                    main.gravityModifier = -0.05f;
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.55f, 1f), new Color(0.45f, 0.94f, 1f, 1f));

                    emission.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)tr.Count) });
                    shape.shapeType = ParticleSystemShapeType.Donut;
                    shape.radius = tr.RingRadius;
                    shape.donutRadius = 1.25f;
                    shape.rotation = new Vector3(90f, 0f, 0f);

                    var sizeOL = ps.sizeOverLifetime;
                    sizeOL.enabled = true;
                    sizeOL.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                        new Keyframe(0f, 0.2f),
                        new Keyframe(0.25f, 1.0f),
                        new Keyframe(0.75f, 0.85f),
                        new Keyframe(1f, 0.0f)));

                    tsa.enabled = true;
                    tsa.mode = ParticleSystemAnimationMode.Grid;
                    tsa.numTilesX = 4;
                    tsa.numTilesY = 4;
                    tsa.animation = ParticleSystemAnimationType.SingleRow;
                    tsa.rowMode = ParticleSystemAnimationRowMode.Custom;
                    tsa.rowIndex = 3; // Row 3 = Crisp 4-pt sparkle exit motes!
                    tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
                    tsa.frameOverTime = 0f;

                    mat.renderQueue = 3073;
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.One);
                    mat.SetFloat("_UseLut", 0f);
                    mat.SetTexture(PropMainTex, _library.SparkGlint4x4);
                    mat.SetColor("_OuterColor", new Color(2.4f, 1.75f, 0.55f, 1f));
                    mat.SetColor("_MidColor", new Color(2.8f, 2.4f, 1.4f, 1f));
                    mat.SetColor("_CoreColor", new Color(3.4f, 3.3f, 3.1f, 1f));
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    break;
                }
            }

            renderer.sharedMaterial = mat;
            return mat;
        }

        private void BuildLightTracks()
        {
            if (_asset.LightTracks == null) return;
            for (int i = 0; i < _asset.LightTracks.Count; i++)
            {
                VfxLightTrack tr = _asset.LightTracks[i];
                var go = new GameObject($"VfxLight_{i:D2}_{tr.Name}");
                go.transform.SetParent(_rootGo.transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                l.color = tr.LightColor;
                l.intensity = 0f;
                l.range = 8f;
                go.AddComponent<UniversalAdditionalLightData>();
                go.SetActive(false);

                _lightRuntimes.Add(new LightTrackRuntime { Track = tr, Go = go, LightComp = l });
            }
        }

        private Material CreateMaterialForTrack(VfxMeshTrack tr)
        {
            if (tr.ShaderKind == VfxShaderKind.ParallaxCraterDecal)
            {
                if (_library.ParallaxCraterShader == null) return null;
                var mat = new Material(_library.ParallaxCraterShader);
                mat.renderQueue = tr.RenderQueue;
                mat.SetTexture(PropMainTex, ResolveTexture(tr.MainTextureKey));
                mat.SetTexture(PropColorLutTex, _library.ColorRampLut);
                mat.SetFloat("_ParallaxDepth", tr.ParallaxDepth);
                mat.SetFloat("_UseLut", tr.UseLut ? 1f : 0f);
                mat.SetFloat("_LutRow", tr.LutRow);
                mat.SetFloat("_UseCustomTime", 1f);
                return mat;
            }

            if (tr.ShaderKind == VfxShaderKind.ShockRefraction)
            {
                if (_library.ShockRefractionShader == null) return null;
                var mat = new Material(_library.ShockRefractionShader);
                mat.renderQueue = tr.RenderQueue; // Strictly 3045 (Transparent+45) BEFORE luminous VFX!
                mat.SetTexture(PropNormalFlowTex, _library.FiberErosionFlow2K);
                mat.SetFloat("_UseUV1", tr.UseUV1 ? 1f : 0f);
                mat.SetVector("_FlowTiling", tr.FlowTiling);
                mat.SetVector("_FlowScroll", tr.FlowScroll);
                mat.SetFloat("_DistortStrength", tr.RefractionStrength);
                mat.SetFloat("_ChromaticSplit", Mathf.Min(0.004f, tr.RefractionChromatic));
                mat.SetFloat("_FresnelPower", tr.FresnelPower > 0.05f ? tr.FresnelPower : 2.1f);
                mat.SetFloat("_RimStrength", 0.24f);
                mat.SetFloat("_SoftDepth", tr.SoftDepth);
                mat.SetFloat("_UseCustomTime", 1f);
                return mat;
            }

            if (_library.AnimeVfxUberShader == null) return null;
            var uMat = new Material(_library.AnimeVfxUberShader);
            uMat.renderQueue = tr.RenderQueue;
            uMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            uMat.SetFloat("_DstBlend", (float)(tr.Additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            uMat.SetTexture(PropMainTex, ResolveTexture(tr.MainTextureKey));
            uMat.SetTexture(PropFlowErosionTex, _library.FiberErosionFlow2K);
            uMat.SetTexture(PropColorLutTex, _library.ColorRampLut);

            SetKeyword(uMat, "_VERT_DISPLACE", "_VertDisplace", tr.UseVertDisplace);
            SetKeyword(uMat, "_POLAR_UV", "_PolarUV", tr.UsePolarUV || tr.UseReveal);
            SetKeyword(uMat, "_FLIPBOOK", "_Flipbook", tr.UseFlipbook);
            SetKeyword(uMat, "_USE_FLOWMAP", "_UseFlowmap", tr.UseFlowmap);
            SetKeyword(uMat, "_USE_LUT", "_UseLut", tr.UseLut);
            SetKeyword(uMat, "_SOFT_DEPTH", "_SoftDepthToggle", tr.UseSoftDepth);

            uMat.SetFloat("_UseUV1", tr.UseUV1 ? 1f : 0f);
            uMat.SetFloat("_UseParticleStreams", 0f);
            uMat.SetFloat("_VertexColorMode", 0f);
            uMat.SetFloat("_UseCustomTime", 1f);
            uMat.SetFloat("_SteppedFps", tr.SteppedFps);
            uMat.SetVector("_MainScroll", tr.MainScroll);
            uMat.SetVector("_FlowTiling", tr.FlowTiling);
            uMat.SetVector("_FlowScroll", tr.FlowScroll);
            uMat.SetFloat("_FlowStrength", tr.FlowStrength);
            uMat.SetFloat("_DisplaceAmp", tr.DisplaceAmp);
            uMat.SetFloat("_PolarKeepCartesian", tr.PolarKeepCartesian ? 1f : 0f);
            uMat.SetFloat("_RevealUseTexB", tr.RevealUseTexB ? 1f : 0f);
            uMat.SetVector("_FlipbookGrid", new Vector4(tr.FlipbookGrid.x, tr.FlipbookGrid.y, 0f, 0f));
            uMat.SetFloat("_FlipbookFps", tr.FlipbookFps);
            uMat.SetFloat("_FlipbookBlend", tr.FlipbookBlend);
            uMat.SetFloat("_FlipbookLoop", tr.FlipbookLoop ? 1f : 0f);
            uMat.SetFloat("_FlipbookWrapUV", tr.FlipbookWrapUV ? 1f : 0f);
            uMat.SetFloat("_ErosionSharpness", tr.ErosionSharpness);
            uMat.SetFloat("_ErosionNoiseWeight", tr.ErosionNoiseWeight);
            uMat.SetFloat("_TipErosionBias", tr.TipErosionBias);
            uMat.SetFloat("_BurnWidth", tr.BurnWidth);
            uMat.SetFloat("_BurnBoost", tr.BurnBoost);
            uMat.SetFloat("_UseSweep", tr.UseSweep ? 1f : 0f);
            uMat.SetFloat("_CoreWeight", tr.CoreWeight);
            uMat.SetFloat("_RidgeBoost", tr.RidgeBoost);
            uMat.SetFloat("_StreakWeight", tr.StreakWeight);
            uMat.SetFloat("_CoronaAlphaWeight", tr.CoronaAlphaWeight);
            uMat.SetFloat("_CoreThreshold", tr.CoreThreshold);
            uMat.SetFloat("_CoreMaskWeight", tr.CoreMaskWeight);
            uMat.SetFloat("_FresnelPower", tr.FresnelPower);
            uMat.SetFloat("_SoftDepth", tr.SoftDepth);
            uMat.SetFloat("_LutRow", tr.LutRow);
            uMat.SetColor("_OuterColor", tr.OuterColor);
            uMat.SetColor("_MidColor", tr.MidColor);
            uMat.SetColor("_CoreColor", tr.CoreColor);
            return uMat;
        }

        private static void SetKeyword(Material mat, string keyword, string toggleProp, bool enabled)
        {
            mat.SetFloat(toggleProp, enabled ? 1f : 0f);
            if (enabled) mat.EnableKeyword(keyword);
            else mat.DisableKeyword(keyword);
        }

        private Mesh ResolveMesh(VfxMeshAssetKey key)
        {
            switch (key)
            {
                case VfxMeshAssetKey.CleaveDishOuter: return _library.CleaveDishOuter;
                case VfxMeshAssetKey.CleaveDishCore: return _library.CleaveDishCore;
                case VfxMeshAssetKey.SkyPillarJacket: return _library.SkyPillarJacket;
                case VfxMeshAssetKey.SkyPillarCore: return _library.SkyPillarCore;
                case VfxMeshAssetKey.ShockBellCrown: return _library.ShockBellCrown;
                case VfxMeshAssetKey.HelixRibbonDual: return _library.HelixRibbonDual;
                case VfxMeshAssetKey.LightningArcCoil: return _library.LightningArcCoil;
                case VfxMeshAssetKey.RefractionDome: return _library.RefractionDome;
                case VfxMeshAssetKey.CraterDiscHero: return _library.CraterDiscHero;
                case VfxMeshAssetKey.PlungeSpearCone: return _library.PlungeSpearCone;
                case VfxMeshAssetKey.ProceduralGroundDisc: return CreateProceduralDiscMesh(1.0f);
                case VfxMeshAssetKey.ProceduralNeedleBeam: return CreateProceduralNeedleMesh();
                default: return CreateProceduralQuadMesh();
            }
        }

        private Texture2D ResolveTexture(VfxTextureAssetKey key)
        {
            switch (key)
            {
                case VfxTextureAssetKey.CleaveBrush2K: return _library.CleaveBrush2K;
                case VfxTextureAssetKey.AstrolabeMeridian2K: return _library.AstrolabeMeridian2K;
                case VfxTextureAssetKey.CraterFracture2K: return _library.CraterFracture2K;
                case VfxTextureAssetKey.PlasmaPillar4x4: return _library.PlasmaPillar4x4;
                case VfxTextureAssetKey.LightningArc4x2: return _library.LightningArc4x2;
                case VfxTextureAssetKey.AnimeSmokeDust4x4: return _library.AnimeSmokeDust4x4;
                case VfxTextureAssetKey.SparkGlint4x4: return _library.SparkGlint4x4;
                case VfxTextureAssetKey.FiberErosionFlow2K: return _library.FiberErosionFlow2K;
                default: return Texture2D.whiteTexture;
            }
        }

        private Vector3 ResolveAnchor(VfxAnchorSpace space)
        {
            switch (space)
            {
                case VfxAnchorSpace.CasterHome: return _ctx.CasterHomePosition;
                case VfxAnchorSpace.CasterLive: return _ctx.CasterTransform != null ? _ctx.CasterTransform.position : _ctx.CasterHomePosition;
                case VfxAnchorSpace.WeaponTip:
                    if (_ctx.WeaponTipTransform != null) return _ctx.WeaponTipTransform.position;
                    return (_ctx.CasterTransform != null ? _ctx.CasterTransform.position : _ctx.CasterHomePosition) + Vector3.up * 1.95f + _forward * 0.45f;
                case VfxAnchorSpace.TargetPos: return _ctx.TargetPosition + Vector3.up * 1.15f;
                case VfxAnchorSpace.TargetGround: return new Vector3(_ctx.TargetPosition.x, _ctx.CasterHomePosition.y + 0.02f, _ctx.TargetPosition.z);
                case VfxAnchorSpace.CasterToTargetMid: return Vector3.Lerp(_ctx.CasterHomePosition, _ctx.TargetPosition, 0.55f);
                default: return _ctx.CasterHomePosition;
            }
        }

        private Vector3 TransformLocalOffset(Vector3 local)
        {
            return _right * local.x + Vector3.up * local.y + _forward * local.z;
        }

        private Mesh CreateProceduralQuadMesh()
        {
            var m = new Mesh { name = "ProcVfxQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.uv2 = m.uv;
            m.colors = new[]
            {
                new Color(0f, 0f, 0.5f, 1f),
                new Color(0f, 0f, 0.5f, 1f),
                new Color(0f, 0f, 0.5f, 1f),
                new Color(0f, 0f, 0.5f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            _proceduralMeshes.Add(m);
            return m;
        }

        private Mesh CreateProceduralDiscMesh(float radius)
        {
            var m = new Mesh { name = "ProcVfxGroundDisc" };
            m.vertices = new[]
            {
                new Vector3(-radius, 0f, -radius),
                new Vector3(radius, 0f, -radius),
                new Vector3(radius, 0f, radius),
                new Vector3(-radius, 0f, radius)
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.uv2 = m.uv;
            m.colors = new[]
            {
                new Color(0f, 0f, 0.5f, 1f),
                new Color(0f, 0f, 0.5f, 1f),
                new Color(0f, 0f, 0.5f, 1f),
                new Color(0f, 0f, 0.5f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            _proceduralMeshes.Add(m);
            return m;
        }

        private Mesh CreateProceduralNeedleMesh()
        {
            // Slim 12-segment vertical meridian hairline telegraph beam (R=0.14m, H=16m)
            const int segs = 12;
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float sz = Mathf.Sin(ang);
                Vector3 n = new Vector3(cx, 0f, sz);

                int b = i * 2;
                verts[b] = new Vector3(cx * 0.14f, 0f, sz * 0.14f);
                verts[b + 1] = new Vector3(cx * 0.08f, 16.0f, sz * 0.08f);
                norms[b] = n;
                norms[b + 1] = n;
                uvs[b] = new Vector2(u, 0f);
                uvs[b + 1] = new Vector2(u, 1f);
                cols[b] = new Color(0f, 0f, 1f, 0.85f);
                cols[b + 1] = new Color(0.5f, 0f, 1f, 0f);

                if (i < segs)
                {
                    int t = i * 6;
                    tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }

            var m = new Mesh { name = "ProcMeridianNeedle" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.uv2 = uvs;
            m.colors = cols;
            m.triangles = tris;
            m.RecalculateBounds();
            _proceduralMeshes.Add(m);
            return m;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
