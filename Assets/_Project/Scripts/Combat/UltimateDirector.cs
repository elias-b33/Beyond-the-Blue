using System;
using System.Threading;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using BeyondTheBlue.VFX.Sequencer;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Flagship 5-Star Gacha Ultimate Cinematic Director (Cancellation-Safe Unity 6 Awaitable Sequencer).
    /// Orchestrates Soraia Kael's 5-act, 228-frame (3.80s @ 60fps) "DECREE: GATEBREAKER" via deterministic
    /// VfxSequencePlayer + VfxShaderLibrarySO (custom Blender 5.3 dual-UV meshes, 2K flipbooks &amp; ACES LUTs,
    /// RenderGraph 2-beat Sakuga Impact Frame, 10f asymmetric hitstop, 6-step Parallax Molten Crater,
    /// 3D marble debris, cool-slate dust collar, Bokeh DoF, live WeaponTrailController &amp; -28dB audio vacuum).
    /// Also gracefully drives ally 2-beat Ultimates with guaranteed cleanup on abort/reset.
    /// </summary>
    public class UltimateDirector : MonoBehaviour
    {
        private static readonly Color ColFieryRimKeyLight = new Color(1.00f, 0.549f, 0.180f, 1f); // #FF8C2E

        [Header("Flagship DECREE: GATEBREAKER Sequencer Assets")]
        [SerializeField] private VfxShaderLibrarySO vfxShaderLibrary;
        [SerializeField] private VfxSequenceAssetSO gatebreakerSequence;

        private VfxSequencePlayer _sequencePlayer;

        public void ConfigureFlagshipVfx(VfxShaderLibrarySO library, VfxSequenceAssetSO sequence)
        {
            if (library != null) vfxShaderLibrary = library;
            if (sequence != null) gatebreakerSequence = sequence;
        }

        private VfxSequencePlayer GetOrCreateSequencePlayer()
        {
            if (_sequencePlayer == null)
            {
                _sequencePlayer = GetComponent<VfxSequencePlayer>();
                if (_sequencePlayer == null)
                    _sequencePlayer = gameObject.AddComponent<VfxSequencePlayer>();
            }
            return _sequencePlayer;
        }

        public async Awaitable PlayUltimateSequenceAsync(
            CombatUnitRuntime caster,
            CombatUnitRuntime focusTarget,
            SkillDefinitionSO skill,
            bool dealsDamage,
            BattleCameraController cam,
            SkyArenaAtmosphereController atmo,
            CombatVfxController vfx,
            CombatAudioService audio,
            Step0BattleHUD hud,
            Action onImpactExecuteEffects,
            CancellationToken ct)
        {
            if (caster == null || caster.InstanceRoot == null || skill == null)
            {
                onImpactExecuteEffects?.Invoke();
                return;
            }

            Transform casterTr = caster.InstanceRoot.transform;
            Vector3 homePos = casterTr.position;
            Vector3 targetPos = focusTarget != null && focusTarget.InstanceRoot != null
                ? focusTarget.InstanceRoot.transform.position
                : homePos + casterTr.forward * 5.0f;
            Vector3 toTarget = targetPos - homePos;
            toTarget.y = 0f;
            Vector3 fwd = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;

            Color accent = caster.CharacterDef != null ? caster.CharacterDef.SignatureAccentColor : new Color(1.0f, 0.78f, 0.22f);
            string heroTag = caster.IsUnbitten
                ? $"UNBITTEN DECREE  //  {(caster.DisplayName ?? "HERO").ToUpperInvariant()}"
                : $"RESONANCE BURST  //  {(caster.DisplayName ?? "HERO").ToUpperInvariant()}";

            bool isGatebreaker = dealsDamage && caster.CharacterDef != null && caster.CharacterDef.CharacterId == "char_soraia_kael";
            bool executedEffects = false;

            Camera worldCam = cam != null ? cam.GetComponent<Camera>() : Camera.main;
            AnimeImpactFrameController impactFrame = AnimeImpactFrameController.EnsureInstance(worldCam);

            try
            {
                // Hide gameplay HUD & selection disc (never float the cyan turn ring into the sky!)
                if (hud != null) hud.SetCinematicCutInOverlay(true, heroTag, (skill.SkillName ?? "ULTIMATE").ToUpperInvariant(), accent);
                if (caster.Visuals != null)
                {
                    caster.Visuals.SetActiveTurnHighlight(false);
                    caster.Visuals.SetTemperCoating(2);
                    caster.Visuals.TriggerCastAnimation(CastArchetype.UltimatePose);
                }
                foreach (Transform tr in casterTr.GetComponentsInChildren<Transform>(true))
                    if (tr.name == "TurnRing" || tr.name == "SelectionRing" || tr.name == "TemperAura") tr.gameObject.SetActive(false);
                if (audio != null) audio.PlayBurstCutIn();

                if (isGatebreaker && vfxShaderLibrary != null)
                {
                    // ===== FLAGSHIP DETERMINISTIC 228-FRAME (3.80s @ 60fps) DECREE: GATEBREAKER SEQUENCER =====
                    VfxSequenceAssetSO seq = gatebreakerSequence != null
                        ? gatebreakerSequence
                        : GatebreakerSequenceFactory.CreateRuntimeOrPopulate();
                    VfxSequencePlayer player = GetOrCreateSequencePlayer();
                    WeaponTrailController weaponTrail = caster.InstanceRoot.GetComponentInChildren<WeaponTrailController>(true);
                    Transform weaponTip = weaponTrail != null ? weaponTrail.WeaponTipSocket : null;
                    Animator kAnim = caster.InstanceRoot.GetComponentInChildren<Animator>();

                    var ctx = new VfxSequenceContext
                    {
                        CasterTransform = casterTr,
                        CasterHomePosition = homePos,
                        TargetTransform = focusTarget != null && focusTarget.InstanceRoot != null ? focusTarget.InstanceRoot.transform : null,
                        TargetPosition = targetPos,
                        WeaponTipTransform = weaponTip,
                        WeaponTrail = weaponTrail,
                        WorldCamera = worldCam,
                        BattleCamera = cam,
                        Atmosphere = atmo,
                        Audio = audio,
                        DriveCamera = true,
                        DriveCharacterMotion = true,
                        DriveAtmosphere = true,
                        ForceDaylightOverride = false,
                        ScrubDeterministicMode = false
                    };

                    player.Bind(seq, vfxShaderLibrary, ctx);
                    bool bannerHidden = false;
                    float elapsed = 0f;
                    float prevAnimSpeed = kAnim != null ? kAnim.speed : 1f;

                    try
                    {
                        while (elapsed < seq.DurationSeconds)
                        {
                            ct.ThrowIfCancellationRequested();
                            float frameF = elapsed * seq.ReferenceFps;

                            if (!bannerHidden && frameF >= seq.CutInBannerHideFrame)
                            {
                                bannerHidden = true;
                                if (hud != null) hud.SetCinematicCutInOverlay(true, "", "", accent);
                            }

                            // Asymmetric Hitstop: freeze Kael's Animator at 0.05x across f100-f110 while VFX & recoil evolve!
                            if (kAnim != null)
                                kAnim.speed = (frameF >= seq.HitstopStartFrame && frameF <= seq.HitstopEndFrame) ? 0.05f : prevAnimSpeed;

                            if (!executedEffects && frameF >= seq.PlungeContactFrame)
                            {
                                executedEffects = true;
                                onImpactExecuteEffects?.Invoke();
                            }

                            player.EvaluateAtTime(elapsed, fireAudio: true, driveWorldState: true);
                            await Awaitable.NextFrameAsync(ct);
                            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        }
                        player.EvaluateAtTime(seq.DurationSeconds, fireAudio: true, driveWorldState: true);
                    }
                    finally
                    {
                        if (kAnim != null) kAnim.speed = prevAnimSpeed;
                        player.Cleanup();
                    }
                }
                else if (isGatebreaker)
                {
                    // ===== BEAT 1: DECREE CALLOUT (0.00s - 0.85s) =====
                    // Camera-backed golden-crimson + electric-cyan halo (never slices Kael's face!) — no obstructing pillar over Kael's close-up!
                    if (vfx != null)
                    {
                        vfx.SpawnDecreeHalo(homePos, accent, duration: 0.92f);
                    }

                    Vector3 beat1CamStart = homePos + fwd * 2.55f + right * 0.95f + Vector3.up * 1.25f;
                    Vector3 beat1CamEnd = homePos + fwd * 2.25f - right * 0.35f + Vector3.up * 1.48f;
                    Vector3 beat1Look = homePos + Vector3.up * 1.28f;

                    await AnimateIntervalAsync(0.84f, t =>
                    {
                        float e = SmoothStep01(t);
                        if (atmo != null)
                        {
                            atmo.SetDecreeDomainDim(Mathf.Lerp(0f, 0.90f, Mathf.Clamp01(t * 2.2f)));
                            atmo.SetKeystoneColor(Color.Lerp(new Color(0.28f, 1.85f, 2.55f), new Color(3.6f, 1.25f, 0.16f), e));
                        }
                        if (cam != null)
                            cam.SetCinematicPose(Vector3.Lerp(beat1CamStart, beat1CamEnd, e), beat1Look, Mathf.Lerp(38f, 34f, e), Mathf.Lerp(-7f, -4f, e), 14f);

                        // Drive Forward+ Dynamic Fiery Rim/Key Point Light (#FF8C2E, intensity 6.5, range 7.5m) on Kael's 3/4 face/armor side!
                        if (vfx != null && casterTr != null)
                        {
                            Vector3 keyPos = casterTr.position + fwd * 1.05f + right * Mathf.Lerp(0.65f, -0.35f, e) + Vector3.up * 1.72f;
                            vfx.SetDynamicVfxLight(keyPos, ColFieryRimKeyLight, intensity: 6.5f, range: 7.5f);
                        }
                    }, ct);

                    // ===== BEAT 2: AIRBORNE VALKYRIE SKY-APEX COIL (0.84s - 1.56s) =====
                    if (hud != null) hud.SetCinematicCutInOverlay(true, "", "", accent); // Clear title banner so sky leap owns 100% of frame!
                    Vector3 strikePos = targetPos - fwd * 1.75f;
                    Vector3 apexPos = Vector3.Lerp(homePos, strikePos, 0.56f) + Vector3.up * 2.55f;

                    if (audio != null) audio.PlaySlashWhoosh(heavy: true);
                    if (vfx != null) vfx.SpawnUltimateCutIn(apexPos - fwd * 1.5f - Vector3.up * 1.4f, accent);

                    await AnimateIntervalAsync(0.72f, t =>
                    {
                        if (casterTr == null) return;
                        float arcT = Mathf.Pow(t, 0.78f);
                        float lift = Mathf.Sin(Mathf.Min(1f, t * 1.15f) * Mathf.PI * 0.5f) * 2.55f;
                        Vector3 pos = Vector3.Lerp(homePos, Vector3.Lerp(homePos, strikePos, 0.62f), arcT);
                        pos.y = homePos.y + lift;
                        casterTr.position = pos;

                        Vector3 camPos = pos + fwd * 2.15f + right * 2.10f - Vector3.up * 0.85f;
                        camPos.y = Mathf.Max(0.85f, camPos.y);
                        if (cam != null) cam.SetCinematicPose(camPos, pos + Vector3.up * 0.95f, Mathf.Lerp(40f, 45f, t), 5f, 12f);

                        // Track Kael across Beat 2 sky-leap with Forward+ fiery key/rim point light!
                        if (vfx != null)
                        {
                            Vector3 apexKeyPos = pos + fwd * 0.95f + right * 0.85f + Vector3.up * 0.95f;
                            vfx.SetDynamicVfxLight(apexKeyPos, ColFieryRimKeyLight, intensity: 6.5f, range: 7.5f);
                        }
                    }, ct);

                    await WaitRealtimeSafeAsync(0.040f, ct);

                    // ===== BEAT 3: GATEBREAKER PLUNGE & SKY CLEAVE (1.56s - 2.30s) =====
                    Vector3 plungeStart = casterTr != null ? casterTr.position : apexPos;
                    Vector3 impactCamStart = targetPos - fwd * 5.4f + right * 2.6f + Vector3.up * 2.4f;
                    Vector3 impactCamEnd = targetPos - fwd * 4.5f + right * 2.1f + Vector3.up * 2.0f;

                    await AnimateIntervalAsync(0.11f, t =>
                    {
                        float snap = t * t;
                        if (casterTr != null)
                        {
                            casterTr.position = Vector3.Lerp(plungeStart, strikePos, snap);
                            if (vfx != null)
                                vfx.SetDynamicVfxLight(casterTr.position + right * 0.75f + Vector3.up * 1.45f, ColFieryRimKeyLight, intensity: 6.5f, range: 7.5f);
                        }
                        if (cam != null) cam.SetCinematicPose(impactCamStart, targetPos + Vector3.up * 1.25f, 58f, -3f, 22f);
                    }, ct);

                    // 2-Beat Sakuga Anime Impact Frame right at plunge contact (52ms, BEFORE UI_OverlayCamera, snaps straight into blazing color!)
                    if (impactFrame != null)
                        impactFrame.TriggerImpactFrame(targetPos + Vector3.up * 1.25f, duration: 0.052f);

                    executedEffects = true;
                    onImpactExecuteEffects?.Invoke();
                    if (vfx != null)
                    {
                        vfx.SpawnGatebreakerSkyCleave(targetPos, fwd);
                        vfx.SetDynamicVfxLight(Vector3.Lerp(strikePos, targetPos, 0.45f) + right * 0.65f + Vector3.up * 1.75f,
                            ColFieryRimKeyLight, intensity: 7.2f, range: 8.5f);
                    }
                    if (atmo != null) atmo.TriggerImpactPulse(chromaticIntensity: 0.62f, lensDistortion: -0.24f, exposureFlash: 0.52f, duration: 0.28f);
                    if (audio != null) audio.PlayGuardBreak();
                    if (cam != null)
                    {
                        cam.SetCinematicPose(impactCamEnd, targetPos + Vector3.up * 1.25f, 47f, 0f, 14f);
                        cam.TriggerShake(0.46f, 0.32f);
                    }

                    await PlayHitstopAsync(0.055f, ct);
                    await WaitRealtimeSafeAsync(0.56f, ct);

                    // ===== BEAT 4: HEROINE RECOVER & DAYLIGHT RESTORE (2.30s - 2.95s) =====
                    await AnimateIntervalAsync(0.55f, t =>
                    {
                        float e = SmoothStep01(t);
                        if (atmo != null)
                        {
                            atmo.SetDecreeDomainDim(Mathf.Lerp(0.90f, 0f, e));
                            if (t > 0.7f) atmo.ResetKeystoneColor();
                        }
                        if (casterTr != null) casterTr.position = Vector3.Lerp(strikePos, homePos, e);
                        if (vfx != null && casterTr != null)
                        {
                            float lightFade = Mathf.Lerp(6.5f, 0f, e);
                            vfx.SetDynamicVfxLight(casterTr.position + fwd * 0.8f + Vector3.up * 1.6f, ColFieryRimKeyLight, intensity: lightFade, range: 7.5f);
                        }
                    }, ct);
                }
                else
                {
                    if (vfx != null) vfx.SpawnDecreeHalo(homePos, accent, duration: 0.75f);
                    Vector3 cPos = homePos + fwd * 2.4f + right * 0.85f + Vector3.up * 1.35f;
                    await AnimateIntervalAsync(0.65f, t =>
                    {
                        if (atmo != null) atmo.SetDecreeDomainDim(Mathf.Lerp(0f, 0.65f, Mathf.Clamp01(t * 2f)));
                        if (cam != null) cam.SetCinematicPose(cPos, homePos + Vector3.up * 1.2f, 40f, -4f, 11f);
                        if (vfx != null)
                            vfx.SetDynamicVfxLight(homePos + fwd * 1.0f + right * 0.55f + Vector3.up * 1.65f, accent, intensity: 5.5f, range: 7.0f);
                    }, ct);

                    Vector3 widePos = targetPos - fwd * 5.0f + right * 2.4f + Vector3.up * 2.5f;
                    if (cam != null) cam.SetCinematicPose(widePos, targetPos + Vector3.up * 1.2f, 52f, 0f, 10f);
                    await WaitRealtimeSafeAsync(0.24f, ct);

                    if (dealsDamage && impactFrame != null)
                        impactFrame.TriggerImpactFrame(targetPos + Vector3.up * 1.25f, duration: 0.048f);

                    executedEffects = true;
                    onImpactExecuteEffects?.Invoke();
                    if (dealsDamage)
                    {
                        if (vfx != null) vfx.SpawnGatebreakerSkyCleave(targetPos, fwd);
                        if (cam != null) cam.TriggerShake(0.30f, 0.22f);
                    }
                    else
                    {
                        if (audio != null) audio.PlaySupportChime();
                        if (vfx != null) vfx.SpawnUltimateCutIn(homePos, accent);
                    }
                    await WaitRealtimeSafeAsync(0.42f, ct);

                    await AnimateIntervalAsync(0.35f, t =>
                    {
                        if (atmo != null) atmo.SetDecreeDomainDim(Mathf.Lerp(0.65f, 0f, t));
                        if (vfx != null)
                            vfx.SetDynamicVfxLight(homePos + fwd * 0.8f + Vector3.up * 1.6f, accent, intensity: Mathf.Lerp(5.5f, 0f, t), range: 7.0f);
                    }, ct);
                }
            }
            finally
            {
                // Always restore timeScale, impact frame, fiery dynamic light, caster rig state, and cut-in banner!
                Time.timeScale = 1f;
                if (_sequencePlayer != null) _sequencePlayer.Cleanup();
                AnimeImpactFrameFeature.ClearImpactState();
                if (impactFrame != null) impactFrame.ClearImpactFrame();
                if (vfx != null) vfx.ClearDynamicVfxLight();

                if (!executedEffects && !ct.IsCancellationRequested)
                    onImpactExecuteEffects?.Invoke();
                if (casterTr != null) casterTr.position = homePos;
                if (caster.Visuals != null) caster.Visuals.SetTemperCoating(0);

                // Only restore gameplay HUD, Battle Overview camera, and daylight when NOT canceled (e.g. Hub/Gate transition owns them!)
                if (!ct.IsCancellationRequested)
                {
                    if (atmo != null)
                    {
                        atmo.SetDecreeDomainDim(0f);
                        atmo.ResetKeystoneColor();
                        atmo.ResetImpactPostProcess();
                    }
                    if (hud != null) hud.SetCinematicCutInOverlay(false);
                    if (cam != null) cam.FocusOverview();
                }
                else
                {
                    if (atmo != null) atmo.ResetImpactPostProcess();
                    if (hud != null) hud.HideCutInBannerOnly();
                }
            }
        }

        private static async Awaitable AnimateIntervalAsync(float durationSec, Action<float> onStep, CancellationToken ct)
        {
            float elapsed = 0f;
            float safeDur = Mathf.Max(0.01f, durationSec);
            while (elapsed < safeDur)
            {
                ct.ThrowIfCancellationRequested();
                onStep?.Invoke(Mathf.Clamp01(elapsed / safeDur));
                await Awaitable.NextFrameAsync(ct);
                elapsed += Time.unscaledDeltaTime;
            }
            onStep?.Invoke(1f);
        }

        private static async Awaitable WaitRealtimeSafeAsync(float seconds, CancellationToken ct)
        {
            float end = Time.realtimeSinceStartup + Mathf.Max(0f, seconds);
            while (Time.realtimeSinceStartup < end)
            {
                ct.ThrowIfCancellationRequested();
                await Awaitable.NextFrameAsync(ct);
            }
        }

        private static async Awaitable PlayHitstopAsync(float seconds, CancellationToken ct)
        {
            float prev = Time.timeScale;
            Time.timeScale = 0.06f;
            try
            {
                await WaitRealtimeSafeAsync(Mathf.Clamp(seconds, 0.02f, 0.08f), ct);
            }
            finally
            {
                Time.timeScale = prev > 0.01f ? prev : 1f;
            }
        }

        private static float SmoothStep01(float x)
        {
            float t = Mathf.Clamp01(x);
            return t * t * (3f - 2f * t);
        }
    }
}
