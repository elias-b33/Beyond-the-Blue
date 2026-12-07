using System;
using System.Threading;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// 5-Star Gacha Ultimate Cinematic Director (Cancellation-Safe Unity 6 Awaitable Sequencer).
    /// Orchestrates Soraia Kael's 4-beat "Decree: Gatebreaker" (~3.1s):
    ///   Beat 1 (0.00-0.85s): Decree Callout + Dutch-angle telephoto orbit + Decree Domain sky dim + Banner
    ///   Beat 2 (0.85-1.58s): Airborne Valkyrie Sky-Leap Apex against the dimmed starry Meridian Gate
    ///   Beat 3 (1.58-2.30s): 40ms tension silence -> Lightning Plunge Cleave + Sky-Cleaving Crescent Wave + 55ms Hitstop
    ///   Beat 4 (2.30-3.05s): Daylight restoration + Heroine landing settle + Overview glide
    /// Also gracefully drives ally 2-beat Ultimates with guaranteed cleanup on abort/reset.
    /// </summary>
    public class UltimateDirector : MonoBehaviour
    {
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
                if (audio != null) audio.PlayBurstCutIn();

                if (isGatebreaker)
                {
                    // ===== BEAT 1: DECREE CALLOUT (0.00s - 0.85s) =====
                    if (vfx != null)
                    {
                        vfx.SpawnDecreeHalo(homePos, accent, duration: 0.92f);
                        vfx.SpawnUltimateCutIn(homePos, accent);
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
                            atmo.SetKeystoneColor(Color.Lerp(new Color(0.28f, 1.85f, 2.55f), new Color(3.4f, 1.8f, 0.35f), e));
                        }
                        if (cam != null)
                            cam.SetCinematicPose(Vector3.Lerp(beat1CamStart, beat1CamEnd, e), beat1Look, Mathf.Lerp(38f, 34f, e), Mathf.Lerp(-7f, -4f, e), 14f);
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
                    }, ct);

                    await WaitRealtimeSafeAsync(0.040f, ct);

                    // ===== BEAT 3: GATEBREAKER PLUNGE & SKY CLEAVE (1.56s - 2.30s) =====
                    Vector3 plungeStart = casterTr != null ? casterTr.position : apexPos;
                    Vector3 impactCamStart = targetPos - fwd * 5.4f + right * 2.6f + Vector3.up * 2.4f;
                    Vector3 impactCamEnd = targetPos - fwd * 4.5f + right * 2.1f + Vector3.up * 2.0f;

                    await AnimateIntervalAsync(0.11f, t =>
                    {
                        float snap = t * t;
                        if (casterTr != null) casterTr.position = Vector3.Lerp(plungeStart, strikePos, snap);
                        if (cam != null) cam.SetCinematicPose(impactCamStart, targetPos + Vector3.up * 1.25f, 58f, -3f, 22f);
                    }, ct);

                    executedEffects = true;
                    onImpactExecuteEffects?.Invoke();
                    if (vfx != null) vfx.SpawnGatebreakerSkyCleave(targetPos, fwd);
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
                    }, ct);

                    Vector3 widePos = targetPos - fwd * 5.0f + right * 2.4f + Vector3.up * 2.5f;
                    if (cam != null) cam.SetCinematicPose(widePos, targetPos + Vector3.up * 1.2f, 52f, 0f, 10f);
                    await WaitRealtimeSafeAsync(0.24f, ct);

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
                    }, ct);
                }
            }
            finally
            {
                // Always restore timeScale, caster rig state, and cut-in banner!
                Time.timeScale = 1f;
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
