using System;
using System.Collections.Generic;
using System.Threading;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.VFX;
using UnityEngine;

namespace BeyondTheBlue.Gacha
{
    public enum PullPeakTier
    {
        ThreeStar = 0,
        FourStar = 1,
        FiveStarFruit = 2,
        FiveStarHero = 3,
        DoubleMiracle = 4
    }

    /// <summary>
    /// Phase 3 3D Meridian Gate Pull Ritual Director (~5.2s, cancellation-safe, instantly skippable).
    /// Orchestrates the live High-Blue Sky Sanctuary Meridian Gate archway, floating Keystone crystal,
    /// starry Decree Domain dim, Fresnel-faded HDR Sky Beam, 2-beat Anime Impact Frame, and 5-Star Prismatic
    /// Iridescent UNBITTEN SLASH fake-out breakthrough!
    /// </summary>
    public class PullRitualDirector : MonoBehaviour
    {
        private CancellationTokenSource _skipCts;
        private bool _skipRequested;
        public bool IsPlaying { get; private set; }

        public static PullPeakTier ClassifyBatch(IReadOnlyList<PullResult> results)
        {
            if (results == null || results.Count == 0) return PullPeakTier.ThreeStar;

            bool has5Hero = false;
            bool has5Fruit = false;
            bool has4 = false;

            for (int i = 0; i < results.Count; i++)
            {
                PullResult r = results[i];
                if (r == null) continue;
                if (r.Rarity == Rarity.FiveStar)
                {
                    if (r.Kind == PullItemKind.Character) has5Hero = true;
                    else if (r.Kind == PullItemKind.Driftfruit) has5Fruit = true;
                    if (r.IsDoubleMiracleBonus) return PullPeakTier.DoubleMiracle;
                }
                else if (r.Rarity == Rarity.FourStar)
                {
                    has4 = true;
                }
            }

            if (has5Hero && has5Fruit) return PullPeakTier.DoubleMiracle;
            if (has5Hero) return PullPeakTier.FiveStarHero;
            if (has5Fruit) return PullPeakTier.FiveStarFruit;
            if (has4) return PullPeakTier.FourStar;
            return PullPeakTier.ThreeStar;
        }

        public static void GetTierColors(PullPeakTier tier, out Color primaryHdr, out Color secondaryHdr, out Color uiAccent)
        {
            switch (tier)
            {
                case PullPeakTier.DoubleMiracle:
                    // Saturated non-banana Sovereign Gold + Electric-Cyan for prismatic 5-star breakthroughs!
                    primaryHdr = new Color(3.80f, 1.48f, 0.14f, 1f);
                    secondaryHdr = new Color(0.22f, 2.55f, 4.10f, 1f);
                    uiAccent = new Color(1.00f, 0.84f, 0.26f, 1f);
                    break;
                case PullPeakTier.FiveStarHero:
                    primaryHdr = new Color(3.80f, 1.42f, 0.12f, 1f);
                    secondaryHdr = new Color(3.65f, 0.24f, 1.95f, 1f);
                    uiAccent = new Color(1.00f, 0.80f, 0.22f, 1f);
                    break;
                case PullPeakTier.FiveStarFruit:
                    primaryHdr = new Color(0.22f, 2.48f, 4.05f, 1f);
                    secondaryHdr = new Color(3.65f, 0.30f, 2.25f, 1f);
                    uiAccent = new Color(0.30f, 0.90f, 1.00f, 1f);
                    break;
                case PullPeakTier.FourStar:
                    primaryHdr = new Color(1.75f, 0.45f, 3.55f, 1f);
                    secondaryHdr = new Color(0.85f, 0.38f, 3.10f, 1f);
                    uiAccent = new Color(0.78f, 0.58f, 1.00f, 1f);
                    break;
                default:
                    primaryHdr = new Color(0.26f, 1.45f, 3.45f, 1f);
                    secondaryHdr = new Color(0.35f, 2.05f, 3.60f, 1f);
                    uiAccent = new Color(0.42f, 0.82f, 1.00f, 1f);
                    break;
            }
        }

        public void RequestSkip()
        {
            _skipRequested = true;
            if (_skipCts != null && !_skipCts.IsCancellationRequested)
                _skipCts.Cancel();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            _skipRequested = false;
            _skipCts?.Cancel();
            _skipCts?.Dispose();
            _skipCts = null;
        }

        public async Awaitable PlayPullRitualAsync(
            IReadOnlyList<PullResult> results,
            BattleCameraController cam,
            SkyArenaAtmosphereController atmo,
            CombatVfxController vfx,
            CombatAudioService audio,
            Action<string, string, Color> onRitualBanner,
            CancellationToken externalCt)
        {
            if (IsPlaying) return;
            IsPlaying = true;
            _skipRequested = false;

            PullPeakTier peak = ClassifyBatch(results);
            GetTierColors(peak, out Color finalPrimary, out Color finalSecondary, out Color finalUiAccent);
            bool isFiveStarFakeOut = peak >= PullPeakTier.FiveStarFruit;

            Vector3 gateCenter = atmo != null ? atmo.GetMeridianGateCenter() : new Vector3(0f, 5.4f, 7.2f);
            Vector3 camStart = new Vector3(0.0f, 2.2f, -6.2f);
            Vector3 camGlide = new Vector3(0.45f, 2.8f, -3.6f);
            Vector3 camClimax = new Vector3(-0.35f, 3.3f, -2.0f);
            Vector3 camShowcase = new Vector3(0.0f, 2.6f, -5.2f);

            Camera worldCam = cam != null ? cam.GetComponent<Camera>() : Camera.main;
            AnimeImpactFrameController impactFrame = AnimeImpactFrameController.EnsureInstance(worldCam);

            _skipCts?.Cancel();
            _skipCts?.Dispose();
            _skipCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken, externalCt);
            CancellationToken ct = _skipCts.Token;

            try
            {
                if (vfx != null) vfx.ClearAllActive();
                onRitualBanner?.Invoke("HORIZON GATE // AWAKENING", "RESONATING WITH THE THREE BLUES...", new Color(0.38f, 0.88f, 1.0f));
                if (audio != null) audio.PlayBurstCutIn();

                // ===== BEAT 1 (0.00s - 1.35s): GATE AWAKENING & DECREE DOMAIN DIM =====
                Color wakeBlue = new Color(0.24f, 1.95f, 3.65f, 1f);
                if (vfx != null) vfx.SpawnPullGateCharge(gateCenter, wakeBlue, duration: 1.45f);

                await AnimateIntervalAsync(1.35f, t =>
                {
                    float e = SmoothStep01(t);
                    if (atmo != null)
                    {
                        atmo.SetDecreeDomainDim(Mathf.Lerp(0.05f, 0.92f, e));
                        atmo.SetKeystoneColor(Color.Lerp(wakeBlue, wakeBlue * 1.35f, e));
                    }
                    if (cam != null)
                        cam.SetCinematicPose(Vector3.Lerp(camStart, camGlide, e), gateCenter, Mathf.Lerp(50f, 44f, e), Mathf.Lerp(0f, -3.5f, e), 10f);
                }, ct);

                // ===== BEAT 2 (1.35s - 2.75s): HORIZON ASCENT BEAM (Violet Fake-Out on 5*!) =====
                Color beamColor = isFiveStarFakeOut
                    ? new Color(1.75f, 0.45f, 3.55f, 1f)
                    : finalPrimary;

                if (audio != null) audio.PlayTemperCharge(isFiveStarFakeOut || peak == PullPeakTier.FourStar ? 2 : 1);
                if (vfx != null) vfx.SpawnPullSkyBeam(gateCenter, beamColor, duration: 1.50f, iridescentStrength: isFiveStarFakeOut ? 0.25f : 0f);
                if (atmo != null) atmo.SetKeystoneColor(beamColor);

                string beat2Sub = isFiveStarFakeOut ? "MERIDIAN CONVERGENCE" : (peak == PullPeakTier.FourStar ? "STARLIGHT RESONANCE" : "HORIZON ECHO");
                onRitualBanner?.Invoke(beat2Sub, "THE MERIDIAN GATE ANSWERS!", isFiveStarFakeOut ? new Color(0.78f, 0.58f, 1.0f) : finalUiAccent);

                await AnimateIntervalAsync(1.35f, t =>
                {
                    float e = SmoothStep01(t);
                    if (cam != null)
                        cam.SetCinematicPose(Vector3.Lerp(camGlide, camClimax, e), gateCenter, Mathf.Lerp(44f, 37f, e), Mathf.Lerp(-3.5f, -5.5f, e), 11f);
                }, ct);

                // ===== BEAT 3 (2.75s - 4.15s): PRISMATIC 5-STAR UNBITTEN SLASH BREAKTHROUGH =====
                if (isFiveStarFakeOut)
                {
                    await WaitRealtimeSafeAsync(0.045f, ct);

                    // Crisp 2-beat Sakuga Impact Frame right at the 5-Star fake-out shatter!
                    if (impactFrame != null)
                        impactFrame.TriggerImpactFrame(gateCenter, duration: 0.052f);

                    if (atmo != null)
                    {
                        atmo.SetKeystoneColor(finalPrimary);
                        atmo.TriggerImpactPulse(chromaticIntensity: 0.68f, lensDistortion: -0.26f, exposureFlash: 0.56f, duration: 0.32f);
                    }
                    if (vfx != null) vfx.SpawnPullBreakthroughVfx(gateCenter, finalPrimary, finalSecondary);
                    if (audio != null)
                    {
                        audio.PlayGuardBreak();
                        audio.PlayPullReveal5Star();
                    }
                    if (cam != null)
                    {
                        cam.SetCinematicPose(camShowcase, gateCenter, 54f, 0f, 18f);
                        cam.TriggerShake(0.46f, 0.34f);
                    }

                    string miracleTag = peak switch
                    {
                        PullPeakTier.DoubleMiracle => "DOUBLE MIRACLE!!  //  5* HERO + 5* DRIFTFRUIT",
                        PullPeakTier.FiveStarFruit => "MYTHIC DRIFTFRUIT  //  NON-DUPE 5* AWAKENING",
                        _ => "UNBITTEN MIRACLE!!  //  5* SOVEREIGN HERO"
                    };
                    string miracleTitle = peak == PullPeakTier.DoubleMiracle
                        ? "TWIN HORIZON BREAKTHROUGH!"
                        : (peak == PullPeakTier.FiveStarFruit ? "PRISM DRIFTFRUIT UNSEALED!" : "SOVEREIGN RESONANCE!");
                    onRitualBanner?.Invoke(miracleTag, miracleTitle, finalUiAccent);

                    await PlayHitstopAsync(0.050f, ct);
                    await WaitRealtimeSafeAsync(1.32f, ct);
                }
                else
                {
                    if (vfx != null) vfx.SpawnVeilShatter(gateCenter - Vector3.up * 1.1f);
                    if (audio != null) audio.PlayVeilShatter();
                    if (cam != null)
                    {
                        cam.SetCinematicPose(camShowcase, gateCenter, 48f, 0f, 12f);
                        cam.TriggerShake(0.22f, 0.18f);
                    }
                    await WaitRealtimeSafeAsync(0.95f, ct);
                }

                // ===== BEAT 4 (4.15s - 4.90s): SETTLE INTO STARRY SHOWCASE BACKDROP =====
                await AnimateIntervalAsync(0.55f, t =>
                {
                    if (atmo != null) atmo.SetDecreeDomainDim(Mathf.Lerp(0.92f, 0.62f, SmoothStep01(t)));
                }, ct);
            }
            catch (OperationCanceledException)
            {
                // ONLY run the user SKIP finale when explicitly requested via RequestSkip() and NOT tearing down!
                if (_skipRequested && !externalCt.IsCancellationRequested && !destroyCancellationToken.IsCancellationRequested)
                {
                    if (atmo != null)
                    {
                        atmo.SetDecreeDomainDim(0.62f);
                        atmo.SetKeystoneColor(finalPrimary);
                    }
                    if (cam != null) cam.SetCinematicPose(camShowcase, gateCenter, 50f, 0f, 16f, snapImmediate: true);
                    if (vfx != null) vfx.ClearAllActive();
                    if (isFiveStarFakeOut)
                    {
                        if (vfx != null) vfx.SpawnPullBreakthroughVfx(gateCenter, finalPrimary, finalSecondary);
                        if (audio != null) audio.PlayPullReveal5Star();
                    }
                    else
                    {
                        if (vfx != null) vfx.SpawnPullGateCharge(gateCenter, finalPrimary, 0.75f);
                        if (audio != null) audio.PlaySupportChime();
                    }
                }
                else
                {
                    if (atmo != null)
                    {
                        atmo.SetDecreeDomainDim(0f);
                        atmo.ResetKeystoneColor();
                        atmo.ResetImpactPostProcess();
                    }
                    throw;
                }
            }
            finally
            {
                Time.timeScale = 1f;
                if (impactFrame != null) impactFrame.ClearImpactFrame();
                IsPlaying = false;
                _skipRequested = false;
                _skipCts?.Dispose();
                _skipCts = null;
            }
        }

        public static void SetupFrozenFiveStarSlashPreview(
            Camera cam,
            SkyArenaAtmosphereController atmo,
            CombatVfxController vfx)
        {
            Vector3 gateCenter = atmo != null ? atmo.GetMeridianGateCenter() : new Vector3(0f, 5.4f, 7.2f);
            GetTierColors(PullPeakTier.DoubleMiracle, out Color goldHdr, out Color cyanHdr, out _);

            if (atmo != null)
            {
                atmo.SetDecreeDomainDim(0.92f);
                atmo.SetKeystoneColor(goldHdr);
                atmo.SetImpactPulseForPreview(0.32f, -0.10f, 0.08f);
            }
            if (vfx != null)
            {
                vfx.ClearAllActive();
                vfx.SpawnPullBreakthroughVfx(gateCenter, goldHdr, cyanHdr);
                vfx.FreezeActiveAtPeakForPreview();
            }

            if (cam != null)
            {
                cam.fieldOfView = 50f;
                cam.transform.position = new Vector3(-0.35f, 2.55f, -5.4f);
                cam.transform.LookAt(gateCenter - Vector3.up * 0.45f);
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
