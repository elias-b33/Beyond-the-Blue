#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Character;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.Story;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace BeyondTheBlue.Editor
{
    /// <summary>
    /// One-click & batchmode project generator for Beyond the Blue (Step 0 Prototype).
    /// Creates all starter ScriptableObjects, builds Step0_SkyArena.unity, and runs math/gacha self-tests.
    /// </summary>
    public static partial class BeyondTheBlueSetupTool
    {
        private const string DataRoot = "Assets/_Project/Data";
        private const string ScenePath = "Assets/_Project/Scenes/Step0_SkyArena.unity";

        [MenuItem("Beyond The Blue/0. Open Step 0 Sky Arena Scene")]
        public static void OpenStep0SceneMenu()
        {
            if (!File.Exists(ScenePath))
            {
                BuildStarterDataAndScene();
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log("[BeyondTheBlue] Opened Step0_SkyArena.unity — press Play!");
        }

        [MenuItem("Beyond The Blue/1. Setup Everything (Data + Step 0 Sky Arena)")]
        public static void SetupEverythingMenu()
        {
            BuildStarterDataAndScene();
            VerifyCoreMathAndGacha();
            Debug.Log("[BeyondTheBlue] Setup complete! Press Play in Step0_SkyArena.unity to test combat, Fruit swapping [F], and Model-C Gacha [G].");
        }

        [MenuItem("Beyond The Blue/2. Run Combat & Gacha Verification Tests")]
        public static void RunVerificationMenu()
        {
            VerifyCoreMathAndGacha();
        }

        /// <summary>
        /// Called via Unity -batchmode -executeMethod BeyondTheBlue.Editor.BeyondTheBlueSetupTool.RunBatchSetup -quit
        /// </summary>
        public static void RunBatchSetup()
        {
            try
            {
                BuildStarterDataAndScene();
                VerifyCoreMathAndGacha();
                Debug.Log("[BeyondTheBlue] BATCH SETUP & VERIFICATION PASSED WITH 0 ERRORS.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BeyondTheBlue] BATCH SETUP FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Called via Unity -batchmode -quit (WITH graphics) to capture live HUD preview PNGs at exact Game View sizes.
        /// </summary>
        public static void RenderHudPreviewScreenshots()
        {
            try
            {
                BuildStarterDataAndScene();
                VerifyCoreMathAndGacha();

                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var battle = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>();
                var hud = UnityEngine.Object.FindAnyObjectByType<Step0BattleHUD>();
                Camera cam = Camera.main;
                if (battle == null || hud == null || cam == null)
                    throw new InvalidOperationException("Missing CombatStateMachine, Step0BattleHUD, or Main Camera.");

                string outDir = Environment.GetEnvironmentVariable("BTB_PREVIEW_OUT_DIR");
                if (string.IsNullOrEmpty(outDir))
                    outDir = Path.Combine(Path.GetFullPath("Temp"), "HudPreviews");
                Directory.CreateDirectory(outDir);

                cam.nearClipPlane = 0.05f;
                GameObject owActorsLegacyHide = GameObject.Find("Overworld_CitadelActors");
                if (owActorsLegacyHide != null) owActorsLegacyHide.SetActive(false);
                battle.SetupEditorPreviewSnapshot(temperTier: 0, addEchoMark: true);
                foreach (var pu in battle.PlayerUnits)
                {
                    if (pu?.InstanceRoot == null) continue;
                    var pAn = pu.InstanceRoot.GetComponentInChildren<Animator>();
                    if (pAn != null) { pAn.Rebind(); pAn.Play("Idle", 0, 0.25f); pAn.Update(0f); pAn.Update(0.016f); }
                    pu.InstanceRoot.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(pAn);
                }
                hud.InitializeForPreviewCapture();

                CaptureCanvasView(cam, hud.HudCanvas, 1024, 458, Path.Combine(outDir, "hud_preview_1024x458.png"));
                CaptureCanvasView(cam, hud.HudCanvas, 1280, 720, Path.Combine(outDir, "hud_preview_1280x720.png"));

                battle.SetupEditorPreviewSnapshot(temperTier: 2, addEchoMark: true);
                foreach (var pu in battle.PlayerUnits)
                {
                    if (pu?.InstanceRoot == null) continue;
                    var pAn = pu.InstanceRoot.GetComponentInChildren<Animator>();
                    if (pAn != null) { pAn.Rebind(); pAn.Play("Idle", 0, 0.25f); pAn.Update(0f); pAn.Update(0.016f); }
                    pu.InstanceRoot.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(pAn);
                }
                hud.InitializeForPreviewCapture();
                CaptureCanvasView(cam, hud.HudCanvas, 1024, 458, Path.Combine(outDir, "hud_preview_1024x458_t2.png"));

                // Milestone 1B Verification:
                // 1) Render Kael's RightHand + Null-Brine Halberd close-ups in REAL Unity Humanoid animated poses!
                // 2) Render full Sky Arena VFX showcase (Kael wielding Halberd + Temper T2 Slash Arc + Veil Shatter!)
                CombatUnitRuntime kael = battle.PlayerUnits.Count > 1 ? battle.PlayerUnits[1] : null;
                CombatUnitRuntime boss = battle.EnemyUnits.Count > 0 ? battle.EnemyUnits[0] : null;
                if (kael != null && kael.InstanceRoot != null)
                {
                    Animator kAnim = kael.InstanceRoot.GetComponentInChildren<Animator>();
                    Transform rh = kAnim != null && kAnim.isHuman ? kAnim.GetBoneTransform(HumanBodyBones.RightHand) : null;

                    // Hide HUD canvas for crisp 3D hand/weapon close-ups
                    hud.HudCanvas.gameObject.SetActive(false);

                    Vector3 origCamPos = cam.transform.position;
                    Quaternion origCamRot = cam.transform.rotation;

                    // Drive the real Humanoid Animator directly (exact same path as Play Mode!) so SkinnedMeshRenderer updates GPU bones!
                    kAnim.enabled = true;
                    kAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    kAnim.Rebind();

                    void PoseAndRender(string stateName, float normTime, Action renderFn)
                    {
                        kAnim.Play(stateName, 0, normTime);
                        kAnim.Update(0.0f);
                        kAnim.Update(0.016f);

                        // In -batchmode outside PlayerLoop, SkinnedMeshRenderer doesn't dispatch GPU skinning;
                        // BakeMesh computes the exact Play-Mode skinned mesh synchronously across ALL SkinnedMeshRenderers (Body + Face + Hair)!
                        var smrs = kael.InstanceRoot.GetComponentsInChildren<SkinnedMeshRenderer>();
                        var tempBaked = new List<(SkinnedMeshRenderer smr, bool prevEnabled, GameObject go, Mesh mesh)>();
                        try
                        {
                            foreach (var smr in smrs)
                            {
                                if (smr == null) continue;
                                var bm = new Mesh();
                                smr.BakeMesh(bm, true);
                                var bg = new GameObject("TempBakedKael_" + smr.name, typeof(MeshFilter), typeof(MeshRenderer));
                                bg.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                                bg.GetComponent<MeshFilter>().sharedMesh = bm;
                                bg.GetComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                                tempBaked.Add((smr, smr.enabled, bg, bm));
                                smr.enabled = false;
                            }
                            renderFn();
                        }
                        finally
                        {
                            foreach (var tb in tempBaked)
                            {
                                if (tb.smr != null) tb.smr.enabled = tb.prevEnabled;
                                if (tb.go != null) UnityEngine.Object.DestroyImmediate(tb.go);
                                if (tb.mesh != null) UnityEngine.Object.DestroyImmediate(tb.mesh);
                            }
                        }
                    }

                    if (rh != null)
                    {
                        Transform midProx = kAnim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                        Transform midInter = kAnim.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate);

                        PoseAndRender("Idle", 0.20f, () =>
                        {
                            Debug.Log($"[BeyondTheBlue] ANIM IDLE CHECK: rhPos={rh.position}, rhRot={rh.eulerAngles}, midProxLocal={midProx?.localEulerAngles}, midInterLocal={midInter?.localEulerAngles}");
                            Vector3 handPos = rh.position;
                            Vector3 fwd = kael.InstanceRoot.transform.forward;
                            Vector3 right = kael.InstanceRoot.transform.right;
                            cam.transform.position = handPos + fwd * 0.52f + right * 0.26f + Vector3.up * 0.08f;
                            cam.transform.LookAt(handPos);
                            CaptureWorldOnly(cam, 720, 720, Path.Combine(outDir, "kael_hand_closeup_idle.png"));

                            Vector3 kPos = kael.InstanceRoot.transform.position;
                            cam.transform.position = kPos + fwd * 3.1f + right * 0.9f + Vector3.up * 1.35f;
                            cam.transform.LookAt(kPos + Vector3.up * 1.15f);
                            CaptureWorldOnly(cam, 720, 720, Path.Combine(outDir, "kael_full_idle_unity.png"));
                        });

                        PoseAndRender("Cast_WeaponSweep", 0.48f, () =>
                        {
                            Vector3 kPos = kael.InstanceRoot.transform.position;
                            Vector3 fwd = kael.InstanceRoot.transform.forward;
                            Vector3 right = kael.InstanceRoot.transform.right;
                            cam.transform.position = kPos + fwd * 2.8f + right * 1.4f + Vector3.up * 1.35f;
                            cam.transform.LookAt(kPos + Vector3.up * 1.0f);
                            CaptureWorldOnly(cam, 720, 720, Path.Combine(outDir, "kael_sweep_unity.png"));
                        });

                        PoseAndRender("Cast_UltimatePose", 0.28f, () =>
                        {
                            Vector3 kPos = kael.InstanceRoot.transform.position;
                            Vector3 fwd = kael.InstanceRoot.transform.forward;
                            Vector3 right = kael.InstanceRoot.transform.right;
                            cam.transform.position = kPos + fwd * 3.0f + right * 0.45f + Vector3.up * 1.35f;
                            cam.transform.LookAt(kPos + Vector3.up * 1.2f);
                            CaptureWorldOnly(cam, 720, 720, Path.Combine(outDir, "kael_ult_unity.png"));
                        });

                        // Pose ALL 4 Humanoids cleanly in Idle (Ren, Caelum, Boss Veyr!) so full-squad & Ult renders show zero T-poses!
                        var allBakedTemp = new List<(SkinnedMeshRenderer smr, GameObject bakedGo, Mesh bakedMesh)>();
                        void BakeOtherUnitInIdle(CombatUnitRuntime u)
                        {
                            if (u == null || u.InstanceRoot == null || u == kael) return;
                            var an = u.InstanceRoot.GetComponentInChildren<Animator>();
                            if (an != null && an.runtimeAnimatorController != null)
                            {
                                an.enabled = true;
                                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                                an.Rebind();
                                an.Play("Idle", 0, 0.22f);
                                an.Update(0f);
                                an.Update(0.016f);
                            }
                            foreach (var s in u.InstanceRoot.GetComponentsInChildren<SkinnedMeshRenderer>())
                            {
                                if (s == null) continue;
                                var bm = new Mesh();
                                s.BakeMesh(bm, true);
                                var bg = new GameObject("TempBakedUnit_" + u.DisplayName + "_" + s.name, typeof(MeshFilter), typeof(MeshRenderer));
                                bg.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                                bg.GetComponent<MeshFilter>().sharedMesh = bm;
                                bg.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                                s.enabled = false;
                                allBakedTemp.Add((s, bg, bm));
                            }
                        }
                        foreach (CombatUnitRuntime pu in battle.PlayerUnits) BakeOtherUnitInIdle(pu);
                        foreach (CombatUnitRuntime eu in battle.EnemyUnits) BakeOtherUnitInIdle(eu);

                        // ===== 4-BEAT GACHA ULTIMATE STORYBOARD CAPTURE (Decree: Gatebreaker in Unity 6!) =====
                        var atmoUlt = UnityEngine.Object.FindAnyObjectByType<SkyArenaAtmosphereController>();
                        var vfxUlt = battle.GetComponent<CombatVfxController>() ?? battle.gameObject.AddComponent<CombatVfxController>();
                        Vector3 kHome = kael.InstanceRoot.transform.position;
                        Vector3 bPos = boss != null && boss.InstanceRoot != null ? boss.InstanceRoot.transform.position : kHome + Vector3.forward * 6f;
                        Vector3 uFwd = (bPos - kHome); uFwd.y = 0f; uFwd = uFwd.sqrMagnitude > 0.001f ? uFwd.normalized : Vector3.forward;
                        Vector3 uRight = Vector3.Cross(Vector3.up, uFwd).normalized;
                        float origFov = cam.fieldOfView;

                        // Beat 1: Decree Callout + Cut-In Banner + Camera-Relative Back Halo + Dynamic Forward+ Fiery Rim Light!
                        kael.Visuals?.SetActiveTurnHighlight(false);
                        atmoUlt?.SetDecreeDomainDim(0.88f);
                        atmoUlt?.SetKeystoneColor(new Color(3.4f, 1.85f, 0.35f, 1f));
                        var previewUltLightGo = new GameObject("TempPreview_HeroDecreeRimLight");
                        Light previewUltLight = previewUltLightGo.AddComponent<Light>();
                        previewUltLight.type = LightType.Point;
                        previewUltLight.color = new Color(1.0f, 0.55f, 0.18f);
                        previewUltLight.intensity = 6.5f;
                        previewUltLight.range = 7.5f;
                        previewUltLight.shadows = LightShadows.None;
                        previewUltLightGo.AddComponent<UniversalAdditionalLightData>();

                        hud.HudCanvas.gameObject.SetActive(true);
                        hud.SetCinematicCutInOverlay(true, "UNBITTEN DECREE  //  SORAIA KAEL", "DECREE: GATEBREAKER", new Color(1.0f, 0.80f, 0.22f));
                        vfxUlt.ClearAllActive();
                        vfxUlt.SpawnDecreeHalo(kHome, new Color(1.0f, 0.80f, 0.22f));
                        vfxUlt.FreezeActiveAtPeakForPreview();
                        PoseAndRender("Cast_UltimatePose", 35f / 186f, () =>
                        {
                            cam.fieldOfView = 36f;
                            cam.transform.position = kHome + uFwd * 2.45f + uRight * 0.85f + Vector3.up * 1.35f;
                            cam.transform.LookAt(kHome + Vector3.up * 1.25f);
                            cam.transform.Rotate(0f, 0f, -6f, Space.Self);
                            previewUltLightGo.transform.position = kHome + uFwd * 1.35f + uRight * 0.85f + Vector3.up * 1.65f;
                            CaptureCanvasView(cam, hud.HudCanvas, 1280, 720, Path.Combine(outDir, "ult_beat1_decree.png"));
                        });

                        // Beat 2: Airborne Valkyrie Sky-Apex Coil against Starry Meridian Gate!
                        hud.SetCinematicCutInOverlay(true, "", "", Color.yellow);
                        Vector3 uStrike = bPos - uFwd * 1.75f;
                        Vector3 uApex = Vector3.Lerp(kHome, uStrike, 0.55f) + Vector3.up * 2.35f;
                        kael.InstanceRoot.transform.position = uApex;
                        vfxUlt.ClearAllActive();
                        vfxUlt.SpawnUltimateCutIn(uApex - uFwd * 1.5f - Vector3.up * 1.3f, new Color(1.0f, 0.78f, 0.22f));
                        vfxUlt.FreezeActiveAtPeakForPreview();
                        PoseAndRender("Cast_UltimatePose", 85f / 186f, () =>
                        {
                            cam.fieldOfView = 44f;
                            cam.transform.position = uApex + uFwd * 2.15f + uRight * 2.10f - Vector3.up * 0.85f;
                            cam.transform.LookAt(uApex + Vector3.up * 0.85f);
                            cam.transform.Rotate(0f, 0f, 5f, Space.Self);
                            previewUltLightGo.transform.position = uApex + uFwd * 1.15f + uRight * 1.10f + Vector3.up * 0.85f;
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "ult_beat2_apex.png"));
                        });

                        // Beat 3: Gatebreaker Plunge Impact + Giant Vertical 3D Sky-Cleaving Crimson-Gold Crescent + Molten Ground Cracks + Embers!
                        kael.InstanceRoot.transform.position = uStrike;
                        previewUltLightGo.transform.position = uStrike + uRight * 1.0f + Vector3.up * 1.8f;
                        atmoUlt?.SetImpactPulseForPreview(0.36f, -0.14f, 0.12f);
                        vfxUlt.ClearAllActive();
                        vfxUlt.SpawnGatebreakerSkyCleave(bPos, uFwd);
                        vfxUlt.SpawnLingeringEmbers(bPos);
                        vfxUlt.FreezeActiveAtPeakForPreview();
                        PoseAndRender("Cast_UltimatePose", 112f / 186f, () =>
                        {
                            cam.fieldOfView = 50f;
                            cam.transform.position = bPos - uFwd * 5.2f + uRight * 2.4f + Vector3.up * 2.25f;
                            cam.transform.LookAt(bPos + Vector3.up * 1.25f);
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "ult_beat3_impact.png"));
                        });
                        UnityEngine.Object.DestroyImmediate(previewUltLightGo);

                        // Restore everything cleanly!
                        kael.InstanceRoot.transform.position = kHome;
                        kael.Visuals?.SetActiveTurnHighlight(true);
                        vfxUlt.ClearAllActive();
                        atmoUlt?.ResetImpactPostProcess();
                        atmoUlt?.SetDecreeDomainDim(0f);
                        atmoUlt?.ResetKeystoneColor();
                        hud.SetCinematicCutInOverlay(false);
                        cam.fieldOfView = origFov;

                        PoseAndRender("Idle", 0.20f, () =>
                        {
                            cam.transform.position = origCamPos;
                            cam.transform.rotation = origCamRot;
                            hud.HudCanvas.gameObject.SetActive(true);
                            if (boss != null && boss.InstanceRoot != null)
                            {
                                var vfx = battle.GetComponent<CombatVfxController>() ?? battle.gameObject.AddComponent<CombatVfxController>();
                                vfx.SpawnFrozenPreviewShowcase(kael.InstanceRoot.transform.position, boss.InstanceRoot.transform.position);
                                CaptureCanvasView(cam, hud.HudCanvas, 1280, 720, Path.Combine(outDir, "arena_m1b_vfx_showcase.png"));
                                vfx.ClearAllActive();
                            }

                            // Milestone 3A / Track 1 verification: clean sunlit sanctuary, Decree Domain dimmed sky, & sweeping scenic vista!
                            hud.HudCanvas.gameObject.SetActive(false);
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "arena_m3a_daylight.png"));
                            var atmo = UnityEngine.Object.FindAnyObjectByType<SkyArenaAtmosphereController>();
                            if (atmo != null)
                            {
                                atmo.SetDecreeDomainDim(0.88f);
                                CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "arena_m3a_domain.png"));
                                atmo.SetDecreeDomainDim(0f);
                            }
                            // Track 1 Scenic Vista shot showing cliff underside, waterfall, trees, banners, god rays & 3D cumulus horizon!
                            cam.fieldOfView = 50f;
                            cam.transform.position = new Vector3(-11.8f, 3.8f, -10.5f);
                            cam.transform.LookAt(new Vector3(0.4f, 1.8f, 3.8f));
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "track1_sanctuary_vista.png"));
                            cam.fieldOfView = origFov;
                            cam.transform.position = origCamPos;
                            cam.transform.rotation = origCamRot;
                            hud.HudCanvas.gameObject.SetActive(true);
                            // Milestone 3B Full-Squad showcase with HUD + All 4 Real Humanoid Rigs!
                            CaptureCanvasView(cam, hud.HudCanvas, 1280, 720, Path.Combine(outDir, "arena_m3b_full_squad.png"));
                        });

                        foreach (var bt in allBakedTemp)
                        {
                            if (bt.smr != null) bt.smr.enabled = true;
                            if (bt.bakedGo != null) UnityEngine.Object.DestroyImmediate(bt.bakedGo);
                            if (bt.bakedMesh != null) UnityEngine.Object.DestroyImmediate(bt.bakedMesh);
                        }
                    }
                }

                // ===== MILESTONE 4 GPU VERIFICATION: SKY SANCTUARY HUB + SQUAD LOADOUT + 3D MERIDIAN GATE PULL RITUAL =====
                var hubCtrl = UnityEngine.Object.FindAnyObjectByType<SkyHubController>();
                var atmoHub = UnityEngine.Object.FindAnyObjectByType<SkyArenaAtmosphereController>();
                var vfxHub = battle.GetComponent<CombatVfxController>() ?? battle.gameObject.AddComponent<CombatVfxController>();
                if (hubCtrl != null)
                {
                    hud.HudCanvas.gameObject.SetActive(false);
                    hubCtrl.InitializeForPreviewCapture();

                    // 1. Sky Sanctuary Home (Live 3D Posed Squad standing in front of sunlit Meridian Gate!)
                    battle.EnterHubMode(hubCtrl.ResolveActiveSquadDefs(), showSquadRigs: true);
                    var hubBaked = new List<(SkinnedMeshRenderer smr, GameObject bakedGo, Mesh bakedMesh)>();
                    foreach (GameObject rig in battle.HubPreviewRigs)
                    {
                        if (rig == null) continue;
                        var an = rig.GetComponentInChildren<Animator>();
                        if (an != null && an.runtimeAnimatorController != null)
                        {
                            an.enabled = true;
                            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                            an.Rebind();
                            an.Play("Idle", 0, 0.22f);
                            an.Update(0f);
                            an.Update(0.016f);
                            rig.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(an);
                        }
                        foreach (var s in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            if (s == null) continue;
                            var bm = new Mesh();
                            s.BakeMesh(bm, true);
                            var bg = new GameObject("TempBakedHub_" + rig.name + "_" + s.name, typeof(MeshFilter), typeof(MeshRenderer));
                            bg.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                            bg.GetComponent<MeshFilter>().sharedMesh = bm;
                            bg.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                            s.enabled = false;
                            hubBaked.Add((s, bg, bm));
                        }
                    }

                    atmoHub?.SetDecreeDomainDim(0f);
                    atmoHub?.ResetKeystoneColor();
                    cam.fieldOfView = 49f;
                    cam.transform.position = new Vector3(0.80f, 2.05f, -6.10f);
                    cam.transform.LookAt(new Vector3(0.55f, 2.35f, 2.50f));

                    hubCtrl.ShowPreviewView(SkyHubView.SanctuaryHome);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "hub_m4_sanctuary.png"));
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1024, 458, Path.Combine(outDir, "hub_m4_sanctuary_1024x458.png"));

                    // 2. Squad & Driftfruit Loadout Screen (HSR open-left 3D squad showcase + right-48% obsidian loadout panel!)
                    atmoHub?.SetDecreeDomainDim(0.14f);
                    cam.fieldOfView = 46f;
                    cam.transform.position = new Vector3(1.55f, 1.92f, -5.25f);
                    cam.transform.LookAt(new Vector3(1.15f, 1.48f, 1.40f));
                    hubCtrl.ShowPreviewView(SkyHubView.SquadLoadout, previewSlot: 0);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "hub_m4_squad_loadout.png"));

                    foreach (var hb in hubBaked)
                    {
                        if (hb.smr != null) hb.smr.enabled = true;
                        if (hb.bakedGo != null) UnityEngine.Object.DestroyImmediate(hb.bakedGo);
                        if (hb.bakedMesh != null) UnityEngine.Object.DestroyImmediate(hb.bakedMesh);
                    }

                    // 3. Full-Bleed Live-3D Horizon Gate Banner (Soraia Kael heroic 38 deg cinema framing on Meridian Gate dais!)
                    CharacterDefinitionSO featuredBannerHero = hubCtrl.ResolveStoryCharacterById("char_soraia_kael");
                    GameObject bannerHeroRig = featuredBannerHero != null ? battle.SpawnBannerShowcaseHero(featuredBannerHero) : null;
                    var bannerBaked = new List<(SkinnedMeshRenderer smr, GameObject bakedGo, Mesh bakedMesh)>();
                    if (bannerHeroRig != null)
                    {
                        var ban = bannerHeroRig.GetComponentInChildren<Animator>();
                        if (ban != null && ban.runtimeAnimatorController != null)
                        {
                            ban.enabled = true;
                            ban.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                            ban.Rebind();
                            ban.Play("Idle", 0, 0.18f);
                            ban.Update(0f);
                            ban.Update(0.016f);
                            bannerHeroRig.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(ban);
                        }
                        foreach (var s in bannerHeroRig.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            if (s == null) continue;
                            var bm = new Mesh();
                            s.BakeMesh(bm, true);
                            var bg = new GameObject("TempBakedBannerHero_" + s.name, typeof(MeshFilter), typeof(MeshRenderer));
                            bg.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                            bg.GetComponent<MeshFilter>().sharedMesh = bm;
                            bg.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                            s.enabled = false;
                            bannerBaked.Add((s, bg, bm));
                        }
                    }
                    atmoHub?.SetDecreeDomainDim(0.18f);
                    atmoHub?.ResetKeystoneColor();
                    cam.fieldOfView = 38f;
                    cam.transform.position = new Vector3(-0.55f, 1.55f, -2.55f);
                    cam.transform.LookAt(new Vector3(0.25f, 1.48f, 1.85f));
                    hubCtrl.ShowPreviewView(SkyHubView.HorizonGate);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "hub_m4_horizon_gate.png"));
                    foreach (var bb in bannerBaked)
                    {
                        if (bb.smr != null) bb.smr.enabled = true;
                        if (bb.bakedGo != null) UnityEngine.Object.DestroyImmediate(bb.bakedGo);
                        if (bb.bakedMesh != null) UnityEngine.Object.DestroyImmediate(bb.bakedMesh);
                    }
                    battle.SetHubSquadVisible(false);

                    // 4. 3D Meridian Gate Pull Ritual Beat 3 — 5-Star DOUBLE MIRACLE UNBITTEN SLASH!
                    PullRitualDirector.SetupFrozenFiveStarSlashPreview(cam, atmoHub, vfxHub);
                    hubCtrl.ShowPreviewView(SkyHubView.PullRitual);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "ritual_m4_5star_slash.png"));

                    // 5. Shared Sample 10-Pull Batch (5* Nyx Valen + Double Miracle 5* Rift-Mist Fruit!)
                    vfxHub.ClearAllActive();
                    atmoHub?.ResetImpactPostProcess();
                    var sample10Pull = new List<PullResult>
                    {
                        new PullResult { Kind = PullItemKind.Character, Rarity = Rarity.FiveStar, ItemId = "char_nyx_valen", DisplayName = "Nyx Valen", IsNew = true },
                        new PullResult { Kind = PullItemKind.Driftfruit, Rarity = Rarity.FiveStar, ItemId = "fruit_rift_mist", DisplayName = "Rift-Mist Fruit", IsNew = true, IsDoubleMiracleBonus = true },
                        new PullResult { Kind = PullItemKind.Driftfruit, Rarity = Rarity.FourStar, ItemId = "fruit_obsidian_raptor", DisplayName = "Obsidian-Raptor Fruit", IsNew = true },
                        new PullResult { Kind = PullItemKind.Character, Rarity = Rarity.FourStar, ItemId = "char_ren_vance", DisplayName = "Ren Vance", IsNew = false, BonusTokensGranted = 2 },
                        new PullResult { Kind = PullItemKind.WillpowerScroll, Rarity = Rarity.ThreeStar, ItemId = "scroll_mettle_3", DisplayName = "Horizon Mettle Scroll" },
                        new PullResult { Kind = PullItemKind.WillpowerScroll, Rarity = Rarity.ThreeStar, ItemId = "scroll_mettle_3", DisplayName = "Horizon Mettle Scroll" },
                        new PullResult { Kind = PullItemKind.WillpowerScroll, Rarity = Rarity.ThreeStar, ItemId = "scroll_mettle_3", DisplayName = "Horizon Mettle Scroll" },
                        new PullResult { Kind = PullItemKind.WillpowerScroll, Rarity = Rarity.ThreeStar, ItemId = "scroll_mettle_3", DisplayName = "Horizon Mettle Scroll" },
                        new PullResult { Kind = PullItemKind.WillpowerScroll, Rarity = Rarity.ThreeStar, ItemId = "scroll_mettle_3", DisplayName = "Horizon Mettle Scroll" },
                        new PullResult { Kind = PullItemKind.WillpowerScroll, Rarity = Rarity.ThreeStar, ItemId = "scroll_mettle_3", DisplayName = "Horizon Mettle Scroll" }
                    };

                    // 5a. NEW Dedicated Full-Screen 5-Star Splash Reveal Theater Beat (Capture #33!)
                    atmoHub?.SetDecreeDomainDim(0.74f);
                    hubCtrl.ShowPreviewView(SkyHubView.PullFiveStarReveal, sample10Pull);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "ritual_m4_5star_reveal.png"));

                    // 5b. Frameless 10 Tall Slanted Light-Pillar Pull Results over starry Meridian Gate!
                    atmoHub?.SetDecreeDomainDim(0.62f);
                    hubCtrl.ShowPreviewView(SkyHubView.PullResults, sample10Pull);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "ritual_m4_results.png"));

                    // ===== MILESTONE 5 GPU VERIFICATION: CHRONICLE & DREAMS + PORTRAIT DIALOGUE + NYX VALEN 3D RIG =====
                    // 6. Chronicle & Hero Dream Vignettes (showing all 4 RGBA32 Cutout Portraits!)
                    Vector3 gateC = atmoHub != null ? atmoHub.GetMeridianGateCenter() : new Vector3(0f, 5.4f, 7.2f);
                    atmoHub?.SetDecreeDomainDim(0.32f);
                    atmoHub?.ResetKeystoneColor();
                    cam.fieldOfView = 50f;
                    cam.transform.position = new Vector3(0.0f, 2.45f, -5.8f);
                    cam.transform.LookAt(gateC - Vector3.up * 0.65f);
                    hubCtrl.ShowPreviewView(SkyHubView.ChronicleDreams);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "hub_m5_chronicle_dreams.png"));

                    // 7. Act 0 Visual Novel Dialogue Overlays (Kael on Left, Warden Veyr on Right!)
                    var storyOverlay = UnityEngine.Object.FindAnyObjectByType<StoryDialogueOverlay>();
                    if (storyOverlay != null)
                    {
                        hubCtrl.HubCanvas.gameObject.SetActive(false);
                        atmoHub?.SetDecreeDomainDim(0.14f);
                        storyOverlay.ShowPreviewLine(StoryCatalog.Act0Opening, 1, hubCtrl.ResolveStoryCharacterById);
                        CaptureCanvasView(cam, storyOverlay.StoryCanvas, 1280, 720, Path.Combine(outDir, "story_m5_dialogue_kael.png"));

                        atmoHub?.SetDecreeDomainDim(0.55f);
                        storyOverlay.ShowPreviewLine(StoryCatalog.Act0Opening, 2, hubCtrl.ResolveStoryCharacterById);
                        CaptureCanvasView(cam, storyOverlay.StoryCanvas, 1280, 720, Path.Combine(outDir, "story_m5_dialogue_veyr.png"));
                        storyOverlay.HidePreview();
                    }

                    // 8. Nyx Valen 5-Star Blender Rig LIVE in 3D High-Blue Sky Sanctuary alongside Kael & Caelum!
                    var nyxDef = hubCtrl.ResolveStoryCharacterById("char_nyx_valen");
                    var kaelDef = hubCtrl.ResolveStoryCharacterById("char_soraia_kael");
                    var caelDef = hubCtrl.ResolveStoryCharacterById("char_caelum_orin");
                    if (nyxDef != null && kaelDef != null && caelDef != null)
                    {
                        battle.EnterHubMode(new List<CharacterDefinitionSO> { nyxDef, kaelDef, caelDef }, showSquadRigs: true);
                        var nyxBaked = new List<(SkinnedMeshRenderer smr, GameObject bakedGo, Mesh bakedMesh)>();
                        foreach (GameObject rig in battle.HubPreviewRigs)
                        {
                            if (rig == null) continue;
                            var an = rig.GetComponentInChildren<Animator>();
                            if (an != null && an.runtimeAnimatorController != null)
                            {
                                an.enabled = true;
                                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                                an.Rebind();
                                an.Play("Idle", 0, 0.22f);
                                an.Update(0f);
                                an.Update(0.016f);
                                rig.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(an);
                            }
                            foreach (var s in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                            {
                                if (s == null) continue;
                                var bm = new Mesh();
                                s.BakeMesh(bm, true);
                                var bg = new GameObject("TempBakedNyx_" + rig.name + "_" + s.name, typeof(MeshFilter), typeof(MeshRenderer));
                                bg.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                                bg.GetComponent<MeshFilter>().sharedMesh = bm;
                                bg.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                                s.enabled = false;
                                nyxBaked.Add((s, bg, bm));
                            }
                        }

                        atmoHub?.SetDecreeDomainDim(0f);
                        atmoHub?.ResetKeystoneColor();
                        cam.fieldOfView = 46f;
                        cam.transform.position = new Vector3(-0.35f, 1.80f, -4.60f);
                        cam.transform.LookAt(new Vector3(-0.55f, 1.35f, 1.15f));
                        CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "hub_m5_nyx_in_squad.png"));

                        foreach (var nb in nyxBaked)
                        {
                            if (nb.smr != null) nb.smr.enabled = true;
                            if (nb.bakedGo != null) UnityEngine.Object.DestroyImmediate(nb.bakedGo);
                            if (nb.bakedMesh != null) UnityEngine.Object.DestroyImmediate(nb.bakedMesh);
                        }
                    }

                    // Clean restore & capture 7 Semi-Open-World Citadel Verification Vistas + Live HSR Overworld HUD & Map!
                    atmoHub?.SetDecreeDomainDim(0f);
                    atmoHub?.ResetKeystoneColor();
                    CaptureOverworldVerificationScreenshots(cam, hubCtrl, outDir);
                }

                Debug.Log("[BeyondTheBlue] HUD PREVIEW SCREENSHOTS CAPTURED SUCCESSFULLY.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BeyondTheBlue] HUD PREVIEW CAPTURE FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        private static void CaptureWorldOnly(Camera cam, int width, int height, string filePath)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        private static void CaptureCanvasView(Camera cam, Canvas canvas, int width, int height, string filePath)
        {
            var worldRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            worldRt.Create();
            var finalRt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            finalRt.Create();

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            int prevCamMask = cam.cullingMask;
            RenderMode prevMode = canvas.renderMode;
            Camera prevCam = canvas.worldCamera;
            float prevPlane = canvas.planeDistance;
            int prevSortOrder = canvas.sortingOrder;
            bool prevOverrideSorting = canvas.overrideSorting;

            GameObject tempUiCamGo = null;
            GameObject tempBgCanvasGo = null;
            try
            {
                // Pass 1: Render 3D World + Post-FX (ACES, Bloom, Chromatic Aberration, Lens Distortion) into worldRt (excluding Layer 5 UI)
                SetLayerRecursively(canvas.gameObject, 5);
                cam.cullingMask = prevCamMask & ~(1 << 5);
                cam.targetTexture = worldRt;
                cam.Render();

                // Pass 2: Composite worldRt cleanly behind the UI Canvas on a dedicated no-PostFX orthographic Base camera!
                // Guarantees exact width x height CanvasScaler layout AND 0.0px Chromatic Aberration / Bloom bleed on HUD text!
                tempUiCamGo = new GameObject("Temp_ZeroPP_UiCaptureCam");
                Camera uiCam = tempUiCamGo.AddComponent<Camera>();
                uiCam.orthographic = true;
                uiCam.orthographicSize = 5f;
                uiCam.nearClipPlane = 0.1f;
                uiCam.farClipPlane = 50f;
                uiCam.cullingMask = 1 << 5;
                uiCam.clearFlags = CameraClearFlags.SolidColor;
                uiCam.backgroundColor = Color.black;
                uiCam.targetTexture = finalRt;
                var uiCamData = tempUiCamGo.AddComponent<UniversalAdditionalCameraData>();
                uiCamData.renderType = CameraRenderType.Base;
                uiCamData.renderPostProcessing = false;
                uiCamData.antialiasing = AntialiasingMode.None;

                tempBgCanvasGo = new GameObject("Temp_WorldBgCanvas");
                tempBgCanvasGo.layer = 5;
                Canvas bgCanvas = tempBgCanvasGo.AddComponent<Canvas>();
                bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                bgCanvas.worldCamera = uiCam;
                bgCanvas.planeDistance = 20f;
                bgCanvas.sortingOrder = -32000;
                var bgImgGo = new GameObject("WorldBgRawImage");
                bgImgGo.layer = 5;
                bgImgGo.transform.SetParent(tempBgCanvasGo.transform, false);
                var bgRect = bgImgGo.AddComponent<RectTransform>();
                bgRect.anchorMin = Vector2.zero;
                bgRect.anchorMax = Vector2.one;
                bgRect.offsetMin = Vector2.zero;
                bgRect.offsetMax = Vector2.zero;
                var rawImg = bgImgGo.AddComponent<UnityEngine.UI.RawImage>();
                rawImg.texture = worldRt;
                rawImg.color = Color.white;

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCam;
                canvas.planeDistance = 10f;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 100;

                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.enabled = false;
                    scaler.enabled = true;
                }
                Canvas.ForceUpdateCanvases();
                uiCam.Render();

                RenderTexture.active = finalRt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevPlane;
                canvas.overrideSorting = prevOverrideSorting;
                canvas.sortingOrder = prevSortOrder;
                cam.cullingMask = prevCamMask;
                cam.targetTexture = prevTarget;
                if (tempBgCanvasGo != null) UnityEngine.Object.DestroyImmediate(tempBgCanvasGo);
                if (tempUiCamGo != null) UnityEngine.Object.DestroyImmediate(tempUiCamGo);
                RenderTexture.active = prevActive;
                worldRt.Release();
                finalRt.Release();
                UnityEngine.Object.DestroyImmediate(worldRt);
                UnityEngine.Object.DestroyImmediate(finalRt);
            }
        }

        private static void BuildStarterDataAndScene()
        {
            EnsureFolders();

            // 1. Build Composable Skill Effects & Skills (with plain-English tooltips for zero-tutorial clarity)
            SkillDefinitionSO skillBasicBlade = CreateSkill("Skill_Basic_SkyBlade", "Sky-Edge Slash",
                SkillTargetType.SingleEnemy, ElementType.Gale, isBasic: true, isBurst: false, isFruit: false, isNonContact: false,
                spCost: 0, energyGain: 25, poise: 12,
                new SkillEffectSO[] { CreateDamageEffect("Eff_BasicBlade_Dmg", 1.0f, 1) },
                CastArchetype.MeleeStrike,
                "Quick Gale slash. Generates +1 Squad SP and builds personal Mettle.");

            SkillDefinitionSO skillRenStyle = CreateSkill("Skill_Style_WindStep", "Tailwind Rend",
                SkillTargetType.SingleEnemy, ElementType.Gale, isBasic: false, isBurst: false, isFruit: false, isNonContact: false,
                spCost: 1, energyGain: 30, poise: 22,
                new SkillEffectSO[]
                {
                    CreateDamageEffect("Eff_WindStep_Dmg", 1.55f, 2),
                    CreateStatusEffect("Eff_WindStep_Echo", StatusType.EchoMark, 2)
                },
                CastArchetype.WeaponSweep,
                "2-hit Gale combo that plants an [Echo Mark] (+45% bonus burst damage on the next hit).");

            SkillDefinitionSO skillRenBurst = CreateSkill("Skill_Burst_HorizonCleaver", "Horizon Cleaver",
                SkillTargetType.SingleEnemy, ElementType.Gale, isBasic: false, isBurst: true, isFruit: false, isNonContact: false,
                spCost: 0, energyGain: 0, poise: 34,
                new SkillEffectSO[] { CreateDamageEffect("Eff_HorizonCleaver_Dmg", 2.85f, 3) },
                CastArchetype.UltimatePose,
                "Out-of-turn 3-hit sky-splitting finisher! Massive damage against Solidified or Guard-Broken foes.");

            // Unbitten Soraia Kael (Pure Unbitten Halberd Breaker)
            SkillDefinitionSO skillBasicHalberd = CreateSkill("Skill_Basic_BrineHalberd", "Iron-Keel Thrust",
                SkillTargetType.SingleEnemy, ElementType.Iron, isBasic: true, isBurst: false, isFruit: false, isNonContact: false,
                spCost: 0, energyGain: 25, poise: 15,
                new SkillEffectSO[] { CreateDamageEffect("Eff_BasicHalberd_Dmg", 1.05f, 1) },
                CastArchetype.MeleeStrike,
                "Heavy Iron thrust. Unbitten passive grants +1 Squad SP and +2 Mettle pips!");

            SkillDefinitionSO skillSoraiaStyle = CreateSkill("Skill_Style_TideSplitter", "Meridian Cleaver",
                SkillTargetType.SingleEnemy, ElementType.Iron, isBasic: false, isBurst: false, isFruit: false, isNonContact: false,
                spCost: 1, energyGain: 35, poise: 28,
                new SkillEffectSO[] { CreateDamageEffect("Eff_TideSplitter_Dmg", 1.80f, 2) },
                CastArchetype.WeaponSweep,
                "Heavy 2-hit breaker (+1 Mettle). Coat with [Shift] Temper T2 to shred Phase Veil & Guard!");

            SkillDefinitionSO skillSoraiaOath = CreateSkill("Skill_Oath_NullBrinePin", "Null-Brine Seal",
                SkillTargetType.SingleEnemy, ElementType.Iron, isBasic: false, isBurst: false, isFruit: false, isNonContact: false,
                spCost: 1, energyGain: 30, poise: 24,
                new SkillEffectSO[]
                {
                    CreateDamageEffect("Eff_NullBrine_Dmg", 1.35f, 1),
                    CreateStatusEffect("Eff_NullBrine_Silence", StatusType.SilencedFruit, 2)
                },
                CastArchetype.ChannelCast,
                "Unbitten Oath: Inflicts [Fruit Silenced] (2T), locking the Boss's Phase Veil & Fruit AoE!");

            SkillDefinitionSO skillSoraiaBurst = CreateSkill("Skill_Burst_ShatterTheGate", "Decree: Gatebreaker",
                SkillTargetType.SingleEnemy, ElementType.Iron, isBasic: false, isBurst: true, isFruit: false, isNonContact: false,
                spCost: 0, energyGain: 0, poise: 40,
                new SkillEffectSO[] { CreateDamageEffect("Eff_Gatebreaker_Dmg", 3.10f, 1) },
                CastArchetype.UltimatePose,
                "Out-of-turn Unbitten Ultimate! Massive Iron nuke & 40 Guard shatter (coat with Temper to pierce Veil).");

            // Unbitten Support Caelum Orin
            SkillDefinitionSO skillCaelumStyle = CreateSkill("Skill_Style_AbyssalMending", "Pressure-Dome Mend",
                SkillTargetType.AllAllies, ElementType.Abyss, isBasic: false, isBurst: false, isFruit: false, isNonContact: true,
                spCost: 1, energyGain: 30, poise: 0,
                new SkillEffectSO[]
                {
                    CreateHealEffect("Eff_DomeMend_Heal", 0.25f, 180),
                    CreateStatusEffect("Eff_DomeMend_AtkUp", StatusType.AtkUp, 2)
                },
                CastArchetype.ChannelCast,
                "Heals the entire squad and boosts ATK +25% for 2 turns (+1 Unbitten Mettle).");

            SkillDefinitionSO skillCaelumOath = CreateSkill("Skill_Oath_GlimpseAdvance", "Glimpse Rally",
                SkillTargetType.AllAllies, ElementType.Abyss, isBasic: false, isBurst: false, isFruit: false, isNonContact: true,
                spCost: 1, energyGain: 30, poise: 0,
                new SkillEffectSO[] { CreateModifyAVEffect("Eff_GlimpseRally_AV", 0.30f) },
                CastArchetype.ChannelCast,
                "Unbitten Oath: Pulls the whole squad +30% forward on the Turn Order bar!");

            SkillDefinitionSO skillCaelumBurst = CreateSkill("Skill_Burst_DeepHorizon", "Sanctuary Pulse",
                SkillTargetType.AllAllies, ElementType.Abyss, isBasic: false, isBurst: true, isFruit: false, isNonContact: true,
                spCost: 0, energyGain: 0, poise: 0,
                new SkillEffectSO[]
                {
                    CreateHealEffect("Eff_Sanctuary_Heal", 0.35f, 220),
                    CreateModifyAVEffect("Eff_Sanctuary_AV", 0.25f)
                },
                CastArchetype.UltimatePose,
                "Out-of-turn emergency squad heal (+35% HP) and +25% Turn Order advance!");

            // 3 Driftfruit Active Skills (Paradox, Shift, Phase)
            SkillDefinitionSO skillFruitPrism = CreateSkill("Skill_Fruit_PrismShatter", "Prism Unravel",
                SkillTargetType.SingleEnemy, ElementType.Solar, isBasic: false, isBurst: false, isFruit: true, isNonContact: true,
                spCost: 1, energyGain: 30, poise: 15,
                new SkillEffectSO[]
                {
                    CreateStatusEffect("Eff_Prism_DefShred", StatusType.DefShred, 2),
                    CreateModifyAVEffect("Eff_Prism_Delay", -0.20f),
                    CreateStatusEffect("Eff_Prism_Echo", StatusType.EchoMark, 2)
                },
                CastArchetype.ChannelCast,
                "Paradox Fruit (No Backlash): Shreds DEF -30%, delays Boss 20%, and applies [Echo Mark]!");

            SkillDefinitionSO skillFruitRaptor = CreateSkill("Skill_Fruit_ObsidianRaptor", "Raptor Shift",
                SkillTargetType.Self, ElementType.Gale, isBasic: false, isBurst: false, isFruit: true, isNonContact: true,
                spCost: 0, energyGain: 25, poise: 0,
                new SkillEffectSO[]
                {
                    CreateStatusEffect("Eff_Raptor_Stance", StatusType.ShiftStance, 2),
                    CreateModifyAVEffect("Eff_Raptor_Advance", 0.25f)
                },
                CastArchetype.SelfBuffStance,
                "Shift Fruit (0 SP): Sprouts obsidian wing-blades (+30% ATK, +20% SPD for 2T) & advances own turn +25%!");

            SkillDefinitionSO skillFruitMist = CreateSkill("Skill_Fruit_RiftMist", "Abyss-Mist Shroud",
                SkillTargetType.Self, ElementType.Abyss, isBasic: false, isBurst: false, isFruit: true, isNonContact: true,
                spCost: 1, energyGain: 25, poise: 0,
                new SkillEffectSO[] { CreateRestorePhaseEffect("Eff_Mist_Restore", 2, 3) },
                CastArchetype.SelfBuffStance,
                "Phase Fruit: Grants +2 Phase Veil stacks (cuts uncoated incoming damage by 80%!).");

            // Boss Skills (Warden Veyr — Rift-Mist Tyrant)
            SkillDefinitionSO skillBossBasic = CreateSkill("Skill_Boss_MistLash", "Rift-Mist Lash",
                SkillTargetType.SingleEnemy, ElementType.Abyss, isBasic: true, isBurst: false, isFruit: false, isNonContact: false,
                spCost: 0, energyGain: 20, poise: 0,
                new SkillEffectSO[] { CreateDamageEffect("Eff_BossLash_Dmg", 1.05f, 1) },
                CastArchetype.MeleeStrike,
                "Whips compressed Abyssal mist at a single hero.");

            SkillDefinitionSO skillBossHeavy = CreateSkill("Skill_Boss_AbyssalTide", "Meridian Flood (AoE)",
                SkillTargetType.AllEnemies, ElementType.Abyss, isBasic: false, isBurst: false, isFruit: true, isNonContact: false,
                spCost: 0, energyGain: 25, poise: 0,
                new SkillEffectSO[]
                {
                    CreateDamageEffect("Eff_BossFlood_Dmg", 0.92f, 2),
                    CreateStatusEffect("Eff_BossFlood_Silence", StatusType.SilencedFruit, 1)
                },
                CastArchetype.ChannelCast,
                "Floods the arena in Null-Brine mist, hitting all heroes and silencing Driftfruit powers for 1 turn (Unbitten heroes are immune!).");

            // 2. Build 3 Starter Driftfruits
            DriftfruitSO fruitPrism = CreateFruit("Fruit_PrismShatter", "fruit_prism_shatter", "Prism-Shatter Fruit",
                "Paradox-Class: Refracts light to shred defense, delay enemy turns, and plant Echo Marks.",
                Rarity.FiveStar, DriftfruitClass.ParadoxUtility, ElementType.Solar, ElementType.Abyss, 0,
                skillFruitPrism, new Color(1.0f, 0.85f, 0.30f));

            DriftfruitSO fruitRaptor = CreateFruit("Fruit_ObsidianRaptor", "fruit_obsidian_raptor", "Obsidian-Raptor Fruit",
                "Shift-Class: Manifests obsidian wing-blades for a 2-turn high-speed predator stance.",
                Rarity.FourStar, DriftfruitClass.ShiftTransform, ElementType.Gale, ElementType.Iron, 0,
                skillFruitRaptor, new Color(0.68f, 0.25f, 1.0f));

            DriftfruitSO fruitMist = CreateFruit("Fruit_RiftMist", "fruit_rift_mist", "Rift-Mist Fruit",
                "Phase-Class: Dissolves the body into deep-cobalt mist (2 Phase Stacks, -80% uncoated DMG).",
                Rarity.FiveStar, DriftfruitClass.PhaseElemental, ElementType.Abyss, ElementType.Solar, 2,
                skillFruitMist, new Color(0.18f, 0.65f, 1.0f));

            // 3. Build Playable Heroes & Phase Boss (All 5 unique Unity Humanoid 3D rigs — ZERO capsules!)
            GameObject kaelPrefab = BuildOrUpdateKaelPrefab();
            AnimatorOverrideController sharedCombatCtrl = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>("Assets/_Project/Art/Animations/AOC_SoraiaKael.overrideController");
            GameObject renPrefab = BuildStylizedHumanoidPrefab("RenVance", "Prefab_RenVance", new Color(0.32f, 1.85f, 2.55f, 1f), addPhaseShell: false, addShiftWings: true, sharedCombatCtrl);
            GameObject caelumPrefab = BuildStylizedHumanoidPrefab("CaelumOrin", "Prefab_CaelumOrin", new Color(0.28f, 2.05f, 1.45f, 1f), addPhaseShell: false, addShiftWings: false, sharedCombatCtrl);
            GameObject nyxPrefab = BuildStylizedHumanoidPrefab("NyxValen", "Prefab_NyxValen", new Color(3.20f, 2.05f, 0.30f, 1f), addPhaseShell: false, addShiftWings: true, sharedCombatCtrl);
            GameObject veyrPrefab = BuildStylizedHumanoidPrefab("WardenVeyr", "Prefab_WardenVeyr", new Color(0.24f, 1.90f, 2.75f, 1f), addPhaseShell: true, addShiftWings: false, sharedCombatCtrl);

            CharacterDefinitionSO charRen = CreateCharacter("Char_RenVance", "char_ren_vance", "Ren Vance", "Sky-Runner",
                Rarity.FourStar, ElementType.Gale, new Color(0.22f, 0.78f, 0.96f),
                maxHp: 2200, atk: 700, def: 380, spd: 132, maxGuard: 0, isBoss: false,
                canEquipFruit: true, defaultFruit: fruitPrism,
                basic: skillBasicBlade, style: skillRenStyle, oath: skillSoraiaOath, burst: skillRenBurst);
            if (renPrefab != null) { charRen.CharacterPrefab = renPrefab; EditorUtility.SetDirty(charRen); }

            CharacterDefinitionSO charSoraia = CreateCharacter("Char_SoraiaKael", "char_soraia_kael", "Soraia Kael", "Unbitten Breaker",
                Rarity.FiveStar, ElementType.Iron, new Color(0.95f, 0.36f, 0.24f),
                maxHp: 2800, atk: 790, def: 460, spd: 124, maxGuard: 0, isBoss: false,
                canEquipFruit: false, defaultFruit: null,
                basic: skillBasicHalberd, style: skillSoraiaStyle, oath: skillSoraiaOath, burst: skillSoraiaBurst);
            if (kaelPrefab != null)
            {
                charSoraia.CharacterPrefab = kaelPrefab;
                EditorUtility.SetDirty(charSoraia);
            }

            CharacterDefinitionSO charCaelum = CreateCharacter("Char_CaelumOrin", "char_caelum_orin", "Caelum Orin", "Deep-Blue Diver",
                Rarity.FourStar, ElementType.Abyss, new Color(0.22f, 0.85f, 0.65f),
                maxHp: 2500, atk: 560, def: 440, spd: 118, maxGuard: 0, isBoss: false,
                canEquipFruit: false, defaultFruit: null,
                basic: skillBasicBlade, style: skillCaelumStyle, oath: skillCaelumOath, burst: skillCaelumBurst);
            if (caelumPrefab != null) { charCaelum.CharacterPrefab = caelumPrefab; EditorUtility.SetDirty(charCaelum); }

            CharacterDefinitionSO charNyx = CreateCharacter("Char_NyxValen", "char_nyx_valen", "Nyx Valen", "Gate Cartographer",
                Rarity.FiveStar, ElementType.Solar, new Color(0.75f, 0.45f, 1.0f),
                maxHp: 2300, atk: 760, def: 390, spd: 138, maxGuard: 0, isBoss: false,
                canEquipFruit: true, defaultFruit: fruitRaptor,
                basic: skillBasicBlade, style: skillRenStyle, oath: skillCaelumOath, burst: skillRenBurst);
            if (nyxPrefab != null) { charNyx.CharacterPrefab = nyxPrefab; EditorUtility.SetDirty(charNyx); }
            else if (renPrefab != null) { charNyx.CharacterPrefab = renPrefab; EditorUtility.SetDirty(charNyx); }

            CharacterDefinitionSO bossVeyr = CreateCharacter("Boss_WardenVeyr", "boss_warden_veyr", "Warden Veyr", "Rift-Mist Tyrant",
                Rarity.FiveStar, ElementType.Abyss, new Color(0.14f, 0.25f, 0.52f),
                maxHp: 11500, atk: 440, def: 520, spd: 114, maxGuard: 80, isBoss: true,
                canEquipFruit: true, defaultFruit: fruitMist,
                basic: skillBossBasic, style: skillBossHeavy, oath: null, burst: skillBossHeavy);
            bossVeyr.Weaknesses = new[] { ElementType.Iron, ElementType.Solar, ElementType.Gale };
            if (veyrPrefab != null) bossVeyr.CharacterPrefab = veyrPrefab;
            EditorUtility.SetDirty(bossVeyr);

            // 4. Build Model-C Unified Launch Banner
            BannerDefinitionSO banner = LoadOrCreateAsset<BannerDefinitionSO>($"{DataRoot}/Banners/Banner_HorizonGate.asset");
            banner.BannerId = "banner_horizon_gate_01";
            banner.BannerName = "Echoes of the Meridian Gate";
            banner.FeaturedFiveStarCharacter = charSoraia;
            banner.FeaturedFiveStarFruit = fruitMist;
            banner.StandardFiveStarCharacters = new List<CharacterDefinitionSO> { charNyx };
            banner.FourStarCharacters = new List<CharacterDefinitionSO> { charRen, charCaelum };
            banner.FiveStarFruits = new List<DriftfruitSO> { fruitMist, fruitPrism };
            banner.FourStarFruits = new List<DriftfruitSO> { fruitRaptor };
            EditorUtility.SetDirty(banner);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5. Build Playable Step 0 Sky Island Combat & Sky Hub Scene
            var allStoryChars = new List<CharacterDefinitionSO> { charRen, charSoraia, charCaelum, charNyx, bossVeyr };
            BuildSkyArenaScene(
                new List<CharacterDefinitionSO> { charRen, charSoraia, charCaelum },
                new List<DriftfruitSO> { fruitPrism, null, null },
                new List<CharacterDefinitionSO> { bossVeyr },
                new List<DriftfruitSO> { fruitPrism, fruitRaptor, fruitMist },
                new List<CharacterDefinitionSO> { charRen, charSoraia, charCaelum, charNyx },
                allStoryChars,
                banner);
        }

        private static void BuildSkyArenaScene(
            List<CharacterDefinitionSO> players,
            List<DriftfruitSO> startingFruits,
            List<CharacterDefinitionSO> enemies,
            List<DriftfruitSO> testFruits,
            List<CharacterDefinitionSO> allPlayableHeroes,
            List<CharacterDefinitionSO> allStoryChars,
            BannerDefinitionSO banner)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

            // Honkai Amphoreus / WuWa Rinascita Golden Late-Afternoon Key Light (calibrated to empirical medY 0.56-0.62, p10 0.25!)
            var sunGo = new GameObject("SunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.38f;
            sun.color = new Color(1.00f, 0.91f, 0.78f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.90f;
            sunGo.AddComponent<UniversalAdditionalLightData>();
            sunGo.transform.rotation = Quaternion.Euler(26f, -60f, 0f);
            Vector3 sunDir = -sunGo.transform.forward;
            RenderSettings.sun = sun;

            // Cool Sky Back-Rim Bounce Light (opposite -60 deg sun -> keeps shaded colonnades luminous sapphire p10 ~0.25!)
            var fillGo = new GameObject("SkyFillLight");
            Light skyFill = fillGo.AddComponent<Light>();
            skyFill.type = LightType.Directional;
            skyFill.intensity = 0.16f;
            skyFill.color = new Color(0.50f, 0.76f, 1.00f);
            skyFill.shadows = LightShadows.None;
            fillGo.AddComponent<UniversalAdditionalLightData>();
            fillGo.transform.rotation = Quaternion.Euler(18f, 120f, 0f);

            // Luminous Amphoreus/Rinascita Shinkai Cerulean Hemisphere Ambient (p10 ~0.24-0.28, zero crushed black colonnades!)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.54f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.50f, 0.72f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.26f, 0.46f);
            RenderSettings.fog = false;
            Shader.SetGlobalFloat("_BTB_DomainDim", 0f);

            // 100% Hand-Crafted Blender 5.3 Anime Gacha Textures, 3D Shinkai Cumulus Sky & Stylized Sanctuary Assets!
            const string envDir = "Assets/_Project/Art/Environment";
            const string texDir = envDir + "/Textures";
            const string gachaTexDir = envDir + "/GachaTextures";
            EnsureFolderPath(envDir);
            EnsureFolderPath(texDir);
            EnsureFolderPath(gachaTexDir);

            Texture2D cloudSeaTex = ConfigureEnvTexture($"{texDir}/CloudSea_BillowHeight.png", isNormal: false, srgb: false, clampV: false, maxSize: 512);
            Texture2D bannerTex   = ConfigureEnvTexture($"{texDir}/Banner_Sanctuary.png",      isNormal: false, srgb: true,  clampV: true,  maxSize: 1024, alphaTransparency: true);

            // Custom Blender 5.3 Baked & Hand-Painted Anime Gacha Environment Maps!
            Texture2D gachaDeckDiff   = ConfigureEnvTexture($"{gachaTexDir}/Arena_GachaDeck_Albedo.png",  isNormal: false, srgb: true,  clampV: true,  maxSize: 2048, alphaTransparency: false, clampU: true);
            Texture2D gachaDeckNorm   = ConfigureEnvTexture($"{gachaTexDir}/Arena_GachaDeck_Normal.png",  isNormal: true,  srgb: false, clampV: true,  maxSize: 2048, alphaTransparency: false, clampU: true);
            Texture2D gachaDeckMask   = ConfigureEnvTexture($"{gachaTexDir}/Arena_GachaDeck_Mask.png",    isNormal: false, srgb: false, clampV: true,  maxSize: 2048, alphaTransparency: false, clampU: true);

            Texture2D gachaMarbleDiff = ConfigureEnvTexture($"{gachaTexDir}/Arch_GachaMarble_Albedo.png", isNormal: false, srgb: true,  clampV: false, maxSize: 1024);
            Texture2D gachaMarbleNorm = ConfigureEnvTexture($"{gachaTexDir}/Arch_GachaMarble_Normal.png", isNormal: true,  srgb: false, clampV: false, maxSize: 1024);
            Texture2D gachaMarbleArm  = ConfigureEnvTexture($"{gachaTexDir}/Arch_GachaMarble_ARM.png",    isNormal: false, srgb: false, clampV: false, maxSize: 1024);

            Texture2D goldBrushedNorm = ConfigureEnvTexture($"{gachaTexDir}/Gold_Brushed_Normal.png",     isNormal: true,  srgb: false, clampV: false, maxSize: 512);
            Texture2D goldBrushedArm  = ConfigureEnvTexture($"{gachaTexDir}/Gold_Brushed_ARM.png",        isNormal: false, srgb: false, clampV: false, maxSize: 512);

            Texture2D gachaCliffDiff  = ConfigureEnvTexture($"{gachaTexDir}/Cliff_GachaRock_Albedo.png",  isNormal: false, srgb: true,  clampV: false, maxSize: 1024);
            Texture2D gachaCliffNorm  = ConfigureEnvTexture($"{gachaTexDir}/Cliff_GachaRock_Normal.png",  isNormal: true,  srgb: false, clampV: false, maxSize: 1024);
            Texture2D gachaCliffArm   = ConfigureEnvTexture($"{gachaTexDir}/Cliff_GachaRock_ARM.png",     isNormal: false, srgb: false, clampV: false, maxSize: 1024);

            Texture2D gachaBarkDiff   = ConfigureEnvTexture($"{gachaTexDir}/Bark_GachaTree_Albedo.png",   isNormal: false, srgb: true,  clampV: false, maxSize: 512);
            Texture2D gachaBarkNorm   = ConfigureEnvTexture($"{gachaTexDir}/Bark_GachaTree_Normal.png",   isNormal: true,  srgb: false, clampV: false, maxSize: 512);
            Texture2D gachaBarkArm    = ConfigureEnvTexture($"{gachaTexDir}/Bark_GachaTree_ARM.png",      isNormal: false, srgb: false, clampV: false, maxSize: 512);

            Texture2D leafTex  = ConfigureEnvTexture($"{gachaTexDir}/Foliage_GachaLeaves.png", isNormal: false, srgb: true, clampV: true, maxSize: 1024, alphaTransparency: true, clampU: true);
            Texture2D grassTex = ConfigureEnvTexture($"{gachaTexDir}/Grass_GachaTuft.png",     isNormal: false, srgb: true, clampV: true, maxSize: 512,  alphaTransparency: true, clampU: true);

            // Blender 5.3 Cycles 3D-Sculpted Makoto Shinkai Anime Cumulus Sky Panorama + Specular-Convolved Aligned IBL Cubemap!
            Texture2D animeSkyPano = ConfigureHdriPanorama($"{gachaTexDir}/Sky_HighBlue_Painted2K.png", maxSize: 2048, isSrgb: true);
            Cubemap   animeIblCube = ConfigureHdriCubemap($"{gachaTexDir}/Sky_HighBlue_IBL.png",        maxSize: 512,  isSrgb: true);
            if (animeIblCube != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = animeIblCube;
                RenderSettings.reflectionIntensity = 0.74f;
            }
            else
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity = 0.82f;
            }

            Shader skyShader = Shader.Find("BeyondTheBlue/AnimeSkyDome");
            Material skyMat = LoadOrCreateMaterial($"{envDir}/Mat_AnimeSkyDome.mat", skyShader ?? unlit);
            if (skyShader != null)
            {
                skyMat.SetVector("_SunDirection", sunDir);
                skyMat.SetFloat("_DomainDim", 0f);
                if (animeSkyPano != null)
                {
                    skyMat.SetTexture("_HdriTex", animeSkyPano);
                    skyMat.SetFloat("_UseHdriTex", 1f);
                    skyMat.SetFloat("_HdriExposure", 0.84f);
                    // Aligned 1:1 with golden-hour SunLight (26 deg, -60 deg) -> deep Shinkai cerulean sky framing sunlit arches!
                    skyMat.SetFloat("_HdriRotation", 116f);
                    skyMat.SetColor("_SkyTint", new Color(0.88f, 0.93f, 1.03f, 1f));
                }
                else
                {
                    skyMat.SetFloat("_UseHdriTex", 0f);
                }
                skyMat.SetColor("_ZenithColor", new Color(0.05f, 0.24f, 0.72f, 1f));
                skyMat.SetColor("_MidSkyColor", new Color(0.18f, 0.54f, 0.96f, 1f));
                skyMat.SetColor("_HorizonColor", new Color(0.66f, 0.88f, 1.00f, 1f));
                skyMat.SetColor("_SunHorizonGlow", new Color(1.22f, 0.84f, 0.44f, 1f));
                skyMat.SetColor("_BelowHorizonColor", new Color(0.28f, 0.56f, 0.88f, 1f));
                skyMat.SetColor("_CloudColor", new Color(0.96f, 0.91f, 0.82f, 1f));
                skyMat.SetColor("_CloudShadowColor", new Color(0.28f, 0.46f, 0.78f, 1f));
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }
            DynamicGI.UpdateEnvironment();

            Shader cloudShader = Shader.Find("BeyondTheBlue/StylizedCloudSea");
            Material cloudMatUpper = LoadOrCreateMaterial($"{envDir}/Mat_StylizedCloudSea.mat", cloudShader ?? lit);
            if (cloudShader != null)
            {
                if (cloudSeaTex != null) cloudMatUpper.SetTexture("_CloudHeightMap", cloudSeaTex);
                cloudMatUpper.SetFloat("_DomainDim", 0f);
                cloudMatUpper.SetColor("_CloudLitColor", new Color(0.94f, 0.88f, 0.78f, 1f));
                cloudMatUpper.SetColor("_CloudMidColor", new Color(0.50f, 0.68f, 0.88f, 1f));
                cloudMatUpper.SetColor("_CloudShadowColor", new Color(0.22f, 0.38f, 0.70f, 1f));
                cloudMatUpper.SetFloat("_CloudScale", 0.0085f);
                cloudMatUpper.SetVector("_ScrollSpeed", new Vector4(0.007f, 0.004f, 0f, 0f));
                cloudMatUpper.SetFloat("_FadeRadius", 260f);
                cloudMatUpper.SetFloat("_SoftIntersectDepth", 4.5f);
                cloudMatUpper.SetFloat("_Opacity", 0.94f);
                if (cloudMatUpper.HasProperty("_MinCoverage")) cloudMatUpper.SetFloat("_MinCoverage", 0.0f);
                cloudMatUpper.renderQueue = 2880;
                EditorUtility.SetDirty(cloudMatUpper);
            }

            Material cloudMatLower = LoadOrCreateMaterial($"{envDir}/Mat_StylizedCloudSea_Lower.mat", cloudShader ?? lit);
            if (cloudShader != null)
            {
                if (cloudSeaTex != null) cloudMatLower.SetTexture("_CloudHeightMap", cloudSeaTex);
                cloudMatLower.SetFloat("_DomainDim", 0f);
                cloudMatLower.SetColor("_CloudLitColor", new Color(0.92f, 0.95f, 1.00f, 1f));
                cloudMatLower.SetColor("_CloudMidColor", new Color(0.48f, 0.70f, 0.94f, 1f));
                cloudMatLower.SetColor("_CloudShadowColor", new Color(0.22f, 0.42f, 0.78f, 1f));
                cloudMatLower.SetFloat("_CloudScale", 0.0055f);
                cloudMatLower.SetVector("_ScrollSpeed", new Vector4(-0.005f, 0.003f, 0f, 0f));
                cloudMatLower.SetFloat("_FadeRadius", 340f);
                cloudMatLower.SetFloat("_SoftIntersectDepth", 5.5f);
                cloudMatLower.SetFloat("_Opacity", 1.00f);
                if (cloudMatLower.HasProperty("_MinCoverage")) cloudMatLower.SetFloat("_MinCoverage", 0.42f);
                cloudMatLower.renderQueue = 2860;
                EditorUtility.SetDirty(cloudMatLower);
            }

            Shader cloudMeshShader = Shader.Find("BeyondTheBlue/StylizedCloudMesh");
            Material horizonCloudMat = LoadOrCreateMaterial($"{envDir}/Mat_HorizonCloudBank.mat", cloudMeshShader ?? lit);
            if (cloudMeshShader != null)
            {
                horizonCloudMat.SetColor("_CloudLitColor", new Color(1.00f, 0.99f, 0.95f, 1f));
                horizonCloudMat.SetColor("_CloudMidColor", new Color(0.76f, 0.87f, 0.98f, 1f));
                horizonCloudMat.SetColor("_CloudShadowColor", new Color(0.46f, 0.60f, 0.86f, 1f));
                horizonCloudMat.SetColor("_BacklitColor", new Color(1.55f, 1.38f, 1.04f, 1f));
                horizonCloudMat.SetColor("_HorizonFadeColor", new Color(0.72f, 0.90f, 1.00f, 1f));
                horizonCloudMat.SetFloat("_DomainDim", 0f);
                EditorUtility.SetDirty(horizonCloudMat);
            }

            Shader arenaShader = Shader.Find("BeyondTheBlue/SkyStoneArena");
            Material arenaDeckMat = LoadOrCreateMaterial($"{envDir}/Mat_SkyStoneArena.mat", arenaShader ?? lit);
            if (arenaShader != null)
            {
                if (gachaDeckDiff != null) arenaDeckMat.SetTexture("_BaseMap", gachaDeckDiff);
                if (gachaDeckNorm != null) arenaDeckMat.SetTexture("_BumpMap", gachaDeckNorm);
                if (gachaDeckMask != null) arenaDeckMat.SetTexture("_MaskMap", gachaDeckMask);
                arenaDeckMat.SetFloat("_BumpScale", 0.78f);
                arenaDeckMat.SetColor("_BaseTint", new Color(0.82f, 0.80f, 0.77f, 1f));
                arenaDeckMat.SetColor("_StoneShadowColor", new Color(0.28f, 0.42f, 0.76f, 1f));
                arenaDeckMat.SetColor("_GoldTrimColor", new Color(0.96f, 0.76f, 0.30f, 1f));
                arenaDeckMat.SetColor("_RuneGlowColor", new Color(0.30f, 1.80f, 2.80f, 1f));
                arenaDeckMat.SetFloat("_ArenaRadius", 8.05f);
                arenaDeckMat.SetFloat("_RunePulse", 0.85f);
                arenaDeckMat.SetFloat("_EnvReflectStrength", 0.46f);
            }
            EditorUtility.SetDirty(arenaDeckMat);

            Shader archShader = Shader.Find("BeyondTheBlue/StylizedArchitecture") ?? lit;

            Material marbleMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Marble.mat", archShader);
            ConfigureArchMaterial(marbleMat,
                gachaMarbleDiff, gachaMarbleNorm, gachaMarbleArm,
                baseColor: new Color(0.86f, 0.82f, 0.76f, 1f), bumpScale: 0.82f,
                metallicScale: 0.02f, smoothnessScale: 0.30f,
                shadowTint: new Color(0.38f, 0.52f, 0.84f, 1f), shadowFloor: 0.34f,
                mossStrength: 0.06f, edgeWear: 0.06f, rimStrength: 0.20f, aerial: 0.65f, heightFog: 0.62f,
                useArmPacking: true, envReflect: 0.38f);
            if (marbleMat.HasProperty("_MacroVarStrength")) marbleMat.SetFloat("_MacroVarStrength", 0.15f);
            EditorUtility.SetDirty(marbleMat);

            Material goldMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Gold.mat", archShader);
            ConfigureArchMaterial(goldMat,
                null, goldBrushedNorm != null ? goldBrushedNorm : gachaMarbleNorm, goldBrushedArm != null ? goldBrushedArm : gachaMarbleArm,
                baseColor: new Color(0.96f, 0.74f, 0.26f, 1f), bumpScale: 0.38f,
                metallicScale: 0.94f, smoothnessScale: 0.84f,
                shadowTint: new Color(0.42f, 0.28f, 0.18f, 1f), shadowFloor: 0.26f,
                mossStrength: 0.0f, edgeWear: 0.14f, rimStrength: 0.44f, aerial: 0.48f, heightFog: 0.45f,
                useArmPacking: true, envReflect: 1.32f);

            Material cliffMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Cliff.mat", archShader);
            ConfigureArchMaterial(cliffMat,
                gachaCliffDiff, gachaCliffNorm, gachaCliffArm,
                baseColor: new Color(0.64f, 0.72f, 0.84f, 1f), bumpScale: 0.92f,
                metallicScale: 0.0f, smoothnessScale: 0.20f,
                shadowTint: new Color(0.28f, 0.40f, 0.70f, 1f), shadowFloor: 0.26f,
                mossStrength: 0.22f, edgeWear: 0.12f, rimStrength: 0.22f, aerial: 0.85f, heightFog: 0.95f,
                useArmPacking: true, envReflect: 0.32f);

            Material distantIsleMat = LoadOrCreateMaterial($"{envDir}/Mat_DistantSkyIslet.mat", archShader);
            ConfigureArchMaterial(distantIsleMat,
                gachaCliffDiff, gachaCliffNorm, gachaCliffArm,
                baseColor: new Color(0.76f, 0.85f, 0.96f, 1f), bumpScale: 0.65f,
                metallicScale: 0.0f, smoothnessScale: 0.18f,
                shadowTint: new Color(0.38f, 0.56f, 0.86f, 1f), shadowFloor: 0.38f,
                mossStrength: 0.28f, edgeWear: 0.18f, rimStrength: 0.36f, aerial: 1.45f, heightFog: 1.05f,
                useArmPacking: true, envReflect: 0.32f);

            Material barkMat = LoadOrCreateMaterial($"{envDir}/Mat_TreeBark.mat", archShader);
            ConfigureArchMaterial(barkMat, gachaBarkDiff, gachaBarkNorm, gachaBarkArm,
                baseColor: new Color(0.88f, 0.80f, 0.72f, 1f), bumpScale: 0.72f,
                metallicScale: 0.0f, smoothnessScale: 0.16f,
                shadowTint: new Color(0.32f, 0.34f, 0.54f, 1f), shadowFloor: 0.36f,
                mossStrength: 0.18f, edgeWear: 0.14f, rimStrength: 0.22f, aerial: 0.62f, heightFog: 0.50f,
                useArmPacking: true, envReflect: 0.28f);

            Material crystalMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Crystal.mat", unlit);
            if (crystalMat.HasProperty("_BaseColor")) crystalMat.SetColor("_BaseColor", new Color(0.32f, 1.95f, 2.75f, 1f));
            EditorUtility.SetDirty(crystalMat);

            Shader foliageShader = Shader.Find("BeyondTheBlue/StylizedFoliage") ?? lit;
            Material treeLeafMat = LoadOrCreateMaterial($"{envDir}/Mat_SanctuaryFoliage.mat", foliageShader);
            if (leafTex != null && treeLeafMat.HasProperty("_BaseMap")) treeLeafMat.SetTexture("_BaseMap", leafTex);
            treeLeafMat.SetColor("_TopColor", new Color(0.44f, 0.78f, 0.36f, 1f));
            treeLeafMat.SetColor("_BottomColor", new Color(0.14f, 0.42f, 0.38f, 1f));
            treeLeafMat.SetColor("_HighlightColor", new Color(0.86f, 0.86f, 0.48f, 1f));
            treeLeafMat.SetColor("_BacklitColor", new Color(1.00f, 0.86f, 0.42f, 1f));
            treeLeafMat.SetFloat("_Cutoff", 0.42f);
            treeLeafMat.SetFloat("_WindSpeed", 1.55f);
            treeLeafMat.SetFloat("_WindAmplitude", 0.11f);
            EditorUtility.SetDirty(treeLeafMat);

            Material grassMat = LoadOrCreateMaterial($"{envDir}/Mat_SanctuaryGrass.mat", foliageShader);
            if (grassTex != null && grassMat.HasProperty("_BaseMap")) grassMat.SetTexture("_BaseMap", grassTex);
            grassMat.SetColor("_TopColor", new Color(0.48f, 0.78f, 0.38f, 1f));
            grassMat.SetColor("_BottomColor", new Color(0.16f, 0.44f, 0.36f, 1f));
            grassMat.SetColor("_HighlightColor", new Color(0.88f, 0.88f, 0.52f, 1f));
            grassMat.SetColor("_BacklitColor", new Color(1.00f, 0.86f, 0.46f, 1f));
            grassMat.SetFloat("_Cutoff", 0.36f);
            grassMat.SetFloat("_WindSpeed", 2.05f);
            grassMat.SetFloat("_WindAmplitude", 0.09f);
            EditorUtility.SetDirty(grassMat);

            Shader clothShader = Shader.Find("BeyondTheBlue/WindCloth") ?? lit;
            Material bannerMat = LoadOrCreateMaterial($"{envDir}/Mat_SanctuaryBanner.mat", clothShader);
            if (bannerTex != null && bannerMat.HasProperty("_BaseMap")) bannerMat.SetTexture("_BaseMap", bannerTex);
            bannerMat.SetColor("_BaseColor", Color.white);
            bannerMat.SetColor("_ShadowTint", new Color(0.26f, 0.38f, 0.68f, 1f));
            bannerMat.SetFloat("_GoldMaskBoost", 1.35f);
            bannerMat.SetFloat("_WindSpeed", 2.8f);
            bannerMat.SetFloat("_WindStrength", 0.22f);
            EditorUtility.SetDirty(bannerMat);

            Shader waterfallShader = Shader.Find("BeyondTheBlue/StylizedWaterfall") ?? unlit;
            Material waterfallMat = LoadOrCreateMaterial($"{envDir}/Mat_SkyWaterfall.mat", waterfallShader);
            if (cloudSeaTex != null && waterfallMat.HasProperty("_FlowMap")) waterfallMat.SetTexture("_FlowMap", cloudSeaTex);
            waterfallMat.SetColor("_DeepWaterColor", new Color(0.08f, 0.52f, 0.88f, 1f));
            waterfallMat.SetColor("_MidWaterColor", new Color(0.26f, 0.82f, 0.98f, 1f));
            waterfallMat.SetColor("_FoamColor", new Color(1.20f, 1.22f, 1.28f, 1f));
            waterfallMat.SetFloat("_FlowSpeed", 1.35f);
            waterfallMat.SetFloat("_SoftDepth", 3.4f);
            EditorUtility.SetDirty(waterfallMat);

            Shader godRayShader = Shader.Find("BeyondTheBlue/GodRayShaft") ?? unlit;
            Material godRayMat = LoadOrCreateMaterial($"{envDir}/Mat_GodRayShaft.mat", godRayShader);
            godRayMat.SetColor("_RayColor", new Color(1.38f, 1.06f, 0.62f, 1f));
            godRayMat.SetFloat("_Intensity", 0.11f);
            godRayMat.SetFloat("_FresnelPower", 2.45f);
            godRayMat.SetFloat("_SoftDepth", 2.8f);
            EditorUtility.SetDirty(godRayMat);

            // Phase 2 Hand-Painted Architectural Dressing Materials (Royal Silk Canopies, Ceremonial Carpets & Bougainvillea Vines!)
            Texture2D silkCanopyDiff = ConfigureEnvTexture($"{gachaTexDir}/Silk_CanopyRoyal_Albedo.png", isNormal: false, srgb: true, clampV: true, maxSize: 1024, alphaTransparency: true);
            Texture2D carpetDiff     = ConfigureEnvTexture($"{gachaTexDir}/Carpet_RoyalMeridian_Albedo.png", isNormal: false, srgb: true, clampV: false, maxSize: 1024);
            Texture2D carpetNorm     = ConfigureEnvTexture($"{gachaTexDir}/Carpet_RoyalMeridian_Normal.png", isNormal: true,  srgb: false, clampV: false, maxSize: 1024);
            Texture2D carpetArm      = ConfigureEnvTexture($"{gachaTexDir}/Carpet_RoyalMeridian_ARM.png",    isNormal: false, srgb: false, clampV: false, maxSize: 1024);
            Texture2D vineDiff       = ConfigureEnvTexture($"{gachaTexDir}/Foliage_VineBougainvillea.png",   isNormal: false, srgb: true,  clampV: true,  maxSize: 1024, alphaTransparency: true, clampU: true);

            Material silkCanopyMat = LoadOrCreateMaterial($"{envDir}/Mat_Silk_Canopy.mat", clothShader);
            if (silkCanopyDiff != null && silkCanopyMat.HasProperty("_BaseMap")) silkCanopyMat.SetTexture("_BaseMap", silkCanopyDiff);
            silkCanopyMat.SetColor("_BaseColor", Color.white);
            silkCanopyMat.SetColor("_ShadowTint", new Color(0.24f, 0.36f, 0.68f, 1f));
            silkCanopyMat.SetFloat("_GoldMaskBoost", 1.38f);
            silkCanopyMat.SetFloat("_WindSpeed", 2.2f);
            silkCanopyMat.SetFloat("_WindStrength", 0.08f);
            silkCanopyMat.SetFloat("_Cutoff", 0.38f);
            EditorUtility.SetDirty(silkCanopyMat);

            Material carpetRoyalMat = LoadOrCreateMaterial($"{envDir}/Mat_Carpet_Royal.mat", archShader);
            ConfigureArchMaterial(carpetRoyalMat, carpetDiff, carpetNorm, carpetArm,
                baseColor: Color.white, bumpScale: 0.72f,
                metallicScale: 0.0f, smoothnessScale: 0.28f,
                shadowTint: new Color(0.24f, 0.34f, 0.66f, 1f), shadowFloor: 0.30f,
                mossStrength: 0.0f, edgeWear: 0.04f, rimStrength: 0.20f, aerial: 0.50f, heightFog: 0.44f,
                useArmPacking: true, envReflect: 0.42f);

            Material vineBougainvilleaMat = LoadOrCreateMaterial($"{envDir}/Mat_Vine_Bougainvillea.mat", foliageShader);
            if (vineDiff != null && vineBougainvilleaMat.HasProperty("_BaseMap")) vineBougainvilleaMat.SetTexture("_BaseMap", vineDiff);
            vineBougainvilleaMat.SetColor("_TopColor", new Color(0.98f, 0.96f, 0.98f, 1f));
            vineBougainvilleaMat.SetColor("_BottomColor", new Color(0.56f, 0.66f, 0.68f, 1f));
            vineBougainvilleaMat.SetColor("_HighlightColor", new Color(1.00f, 0.92f, 0.96f, 1f));
            vineBougainvilleaMat.SetColor("_BacklitColor", new Color(1.00f, 0.74f, 0.84f, 1f));
            vineBougainvilleaMat.SetFloat("_Cutoff", 0.38f);
            vineBougainvilleaMat.SetFloat("_WindSpeed", 1.85f);
            vineBougainvilleaMat.SetFloat("_WindAmplitude", 0.06f);
            if (vineBougainvilleaMat.HasProperty("_ColorReplace")) vineBougainvilleaMat.SetFloat("_ColorReplace", 0.0f);
            EditorUtility.SetDirty(vineBougainvilleaMat);

            // Phase 2 Distant Horizon Aerial-Haze Parity Materials (cohesive cerulean atmospheric perspective!)
            Material distantMarbleMat = LoadOrCreateMaterial($"{envDir}/Mat_Distant_Marble.mat", archShader);
            ConfigureArchMaterial(distantMarbleMat, gachaMarbleDiff, gachaMarbleNorm, gachaMarbleArm,
                baseColor: new Color(0.86f, 0.90f, 0.96f, 1f), bumpScale: 0.55f,
                metallicScale: 0.0f, smoothnessScale: 0.24f,
                shadowTint: new Color(0.42f, 0.58f, 0.88f, 1f), shadowFloor: 0.40f,
                mossStrength: 0.08f, edgeWear: 0.10f, rimStrength: 0.28f, aerial: 1.45f, heightFog: 1.05f,
                useArmPacking: true, envReflect: 0.30f);

            Material distantGoldMat = LoadOrCreateMaterial($"{envDir}/Mat_Distant_Gold.mat", archShader);
            ConfigureArchMaterial(distantGoldMat, null, goldBrushedNorm != null ? goldBrushedNorm : gachaMarbleNorm, goldBrushedArm != null ? goldBrushedArm : gachaMarbleArm,
                baseColor: new Color(0.95f, 0.78f, 0.36f, 1f), bumpScale: 0.30f,
                metallicScale: 0.88f, smoothnessScale: 0.76f,
                shadowTint: new Color(0.46f, 0.42f, 0.58f, 1f), shadowFloor: 0.38f,
                mossStrength: 0.0f, edgeWear: 0.10f, rimStrength: 0.38f, aerial: 1.35f, heightFog: 0.95f,
                useArmPacking: true, envReflect: 1.15f);

            Material distantFoliageMat = LoadOrCreateMaterial($"{envDir}/Mat_Distant_Foliage.mat", archShader);
            ConfigureArchMaterial(distantFoliageMat, null, null, null,
                baseColor: new Color(0.28f, 0.56f, 0.54f, 1f), bumpScale: 0.0f,
                metallicScale: 0.0f, smoothnessScale: 0.15f,
                shadowTint: new Color(0.22f, 0.44f, 0.74f, 1f), shadowFloor: 0.40f,
                mossStrength: 0.0f, edgeWear: 0.06f, rimStrength: 0.26f, aerial: 1.40f, heightFog: 1.00f,
                useArmPacking: true, envReflect: 0.18f);

            Material distantSakuraMat = LoadOrCreateMaterial($"{envDir}/Mat_Distant_Sakura.mat", archShader);
            ConfigureArchMaterial(distantSakuraMat, null, null, null,
                baseColor: new Color(0.92f, 0.64f, 0.78f, 1f), bumpScale: 0.0f,
                metallicScale: 0.0f, smoothnessScale: 0.18f,
                shadowTint: new Color(0.54f, 0.46f, 0.78f, 1f), shadowFloor: 0.42f,
                mossStrength: 0.0f, edgeWear: 0.06f, rimStrength: 0.30f, aerial: 1.40f, heightFog: 1.00f,
                useArmPacking: true, envReflect: 0.18f);

            // Unified Named-Material Remap Dictionary (100% immune to FBX submesh index reordering!)
            var envMatMap = new Dictionary<string, Material>
            {
                { "Mat_SkyStoneArena", arenaDeckMat },
                { "Mat_Sanctuary_Marble", marbleMat },
                { "Mat_Sanctuary_Gold", goldMat },
                { "Mat_Sanctuary_Cliff", cliffMat },
                { "Mat_Sanctuary_Crystal", crystalMat },
                { "Mat_HorizonCloud", horizonCloudMat },
                { "Mat_TreeBark", barkMat },
                { "Mat_SanctuaryFoliage", treeLeafMat },
                { "Mat_SanctuaryGrass", grassMat },
                { "Mat_SanctuaryBanner", bannerMat },
                { "Mat_SkyWaterfall", waterfallMat },
                { "Mat_GodRayShaft", godRayMat },
                { "Mat_Silk_Canopy", silkCanopyMat },
                { "Mat_Carpet_Royal", carpetRoyalMat },
                { "Mat_Vine_Bougainvillea", vineBougainvilleaMat },
            };
            var distantMatMap = new Dictionary<string, Material>(envMatMap)
            {
                ["Mat_Sanctuary_Cliff"] = distantIsleMat,
                ["Mat_Distant_Cliff"]   = distantIsleMat,
                ["Mat_Distant_Marble"]  = distantMarbleMat,
                ["Mat_Distant_Gold"]    = distantGoldMat,
                ["Mat_Distant_Foliage"] = distantFoliageMat,
                ["Mat_Distant_Sakura"]  = distantSakuraMat,
            };

            // Sky Camera + URP Camera Data (Crisp SMAA + Dithering + Post-Processing! Excludes Layer 5 UI for clean Overlay stack!)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = skyShader != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.26f, 0.62f, 0.95f);
            cam.cullingMask = ~(1 << 5);
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.22f;
            cam.farClipPlane = 480f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.dithering = true;

            // Dedicated URP 17 Overlay UI Camera (renderPostProcessing = false -> ZERO Chromatic Aberration / Bloom bleed on HUD text!)
            var uiCamGo = new GameObject("UI_OverlayCamera");
            uiCamGo.transform.SetParent(camGo.transform, false);
            Camera uiOverlayCam = uiCamGo.AddComponent<Camera>();
            uiOverlayCam.orthographic = true;
            uiOverlayCam.orthographicSize = 5f;
            uiOverlayCam.nearClipPlane = 0.1f;
            uiOverlayCam.farClipPlane = 50f;
            uiOverlayCam.cullingMask = 1 << 5;
            uiOverlayCam.clearFlags = CameraClearFlags.Depth;
            uiOverlayCam.depth = 10f;
            var uiCamData = uiCamGo.AddComponent<UniversalAdditionalCameraData>();
            uiCamData.renderType = CameraRenderType.Overlay;
            uiCamData.renderPostProcessing = false;
            uiCamData.antialiasing = AntialiasingMode.None;
            camData.cameraStack.Add(uiOverlayCam);

            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0.3f, 3.6f, -9.2f);
            camGo.transform.LookAt(new Vector3(0f, 1.9f, 2.2f));
            BattleCameraController camCtrl = camGo.AddComponent<BattleCameraController>();
            camGo.AddComponent<AnimeImpactFrameController>();

            // Persistent HSR / Genshin Anime Post-Processing Volume (Neutral Tonemapping + SplitToning + LiftGammaGain + HQ Bloom!)
            // CRITICAL: Every sub-component MUST be persisted via AssetDatabase.AddObjectToAsset(comp, profile)!
            var volGo = new GameObject("GlobalPostProcessVolume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            VolumeProfile profile = LoadOrCreateAsset<VolumeProfile>($"{DataRoot}/SkyArena_VolumeProfile.asset");
            if (profile.components != null) profile.components.RemoveAll(c => c == null);

            T EnsurePersistentOverride<T>() where T : VolumeComponent
            {
                if (!profile.TryGet(out T comp) || comp == null)
                {
                    comp = profile.Add<T>(true);
                }
                comp.hideFlags = HideFlags.HideInHierarchy;
                if (!AssetDatabase.Contains(comp))
                    AssetDatabase.AddObjectToAsset(comp, profile);
                return comp;
            }

            Bloom bloom = EnsurePersistentOverride<Bloom>();
            bloom.active = true;
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.28f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.28f;
            bloom.scatter.overrideState = true; bloom.scatter.value = 0.58f;
            bloom.clamp.overrideState = true; bloom.clamp.value = 8.0f;
            bloom.highQualityFiltering.overrideState = true; bloom.highQualityFiltering.value = true;
            bloom.tint.overrideState = true; bloom.tint.value = new Color(1.00f, 0.95f, 0.88f);

            Tonemapping tone = EnsurePersistentOverride<Tonemapping>();
            tone.active = true;
            tone.mode.overrideState = true; tone.mode.value = TonemappingMode.ACES;

            SplitToning split = EnsurePersistentOverride<SplitToning>();
            split.active = true;
            split.shadows.overrideState = true; split.shadows.value = new Color(0.38f, 0.52f, 0.84f);
            split.highlights.overrideState = true; split.highlights.value = new Color(1.00f, 0.92f, 0.78f);
            split.balance.overrideState = true; split.balance.value = -10f;

            ColorAdjustments colorAdj = EnsurePersistentOverride<ColorAdjustments>();
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true; colorAdj.postExposure.value = -0.05f;
            colorAdj.contrast.overrideState = true; colorAdj.contrast.value = 10f;
            colorAdj.saturation.overrideState = true; colorAdj.saturation.value = 6f;

            LiftGammaGain lgg = EnsurePersistentOverride<LiftGammaGain>();
            lgg.active = true;
            lgg.lift.overrideState = true; lgg.lift.value = new Vector4(0.98f, 0.99f, 1.03f, 0.00f);
            lgg.gamma.overrideState = true; lgg.gamma.value = new Vector4(1.00f, 0.99f, 0.98f, -0.005f);
            lgg.gain.overrideState = true; lgg.gain.value = new Vector4(1.01f, 0.99f, 0.96f, 0.00f);

            Vignette vig = EnsurePersistentOverride<Vignette>();
            vig.active = true;
            vig.color.overrideState = true; vig.color.value = new Color(0.05f, 0.12f, 0.30f);
            vig.intensity.overrideState = true; vig.intensity.value = 0.15f;
            vig.smoothness.overrideState = true; vig.smoothness.value = 0.62f;

            // Pre-persist impact pulse overrides cleanly so SkyArenaAtmosphereController never creates orphaned sub-assets!
            ChromaticAberration chrom = EnsurePersistentOverride<ChromaticAberration>();
            chrom.active = false;
            chrom.intensity.overrideState = true; chrom.intensity.value = 0f;

            LensDistortion lensDist = EnsurePersistentOverride<LensDistortion>();
            lensDist.active = false;
            lensDist.intensity.overrideState = true; lensDist.intensity.value = 0f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            vol.sharedProfile = profile;

            // Floating High-Blue Sky Sanctuary Environment Root
            var envRoot = new GameObject("Environment_HighBlueSkyIsland");
            var floaters = new List<Transform>();

            // 1. Sculpted Mid-Poly Beveled Sky Sanctuary Plinth + Carved Balustrade + Stratified Cliff Underside
            GameObject plinth = InstantiateEnvMesh($"{envDir}/SkySanctuary_Plinth.fbx", "SkySanctuary_Plinth", envRoot.transform,
                Vector3.zero, Vector3.one, envMatMap);
            if (plinth == null)
            {
                GameObject island = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                island.name = "SkyIsland_Deck";
                island.transform.SetParent(envRoot.transform);
                island.transform.position = new Vector3(0f, -0.5f, 0.5f);
                island.transform.localScale = new Vector3(16.1f, 0.5f, 16.1f);
                island.GetComponent<Renderer>().sharedMaterial = arenaDeckMat;
            }

            // 2. Monumental Curved Celestial Meridian Gate Archway (1:1 World Scale, full crown halo framed inside Battle Camera!)
            InstantiateEnvMesh($"{envDir}/MeridianGate_Arch.fbx", "MeridianGate_Arch", envRoot.transform,
                Vector3.zero, Vector3.one, envMatMap);
            // Pivoted at origin -> sits squarely inside the curved arch opening at (0, 4.95, 7.6) & spins smoothly in place!
            GameObject keystone = InstantiateEnvMesh($"{envDir}/MeridianGate_Keystone.fbx", "MeridianGate_Keystone", envRoot.transform,
                new Vector3(0f, 4.95f, 7.6f), Vector3.one, envMatMap);
            Renderer keystoneRenderer = keystone != null ? keystone.GetComponentInChildren<Renderer>() : null;
            if (keystone != null) floaters.Add(keystone.transform);

            // 2b. Fluttering Royal Cerulean & Gold Sanctuary Banners hanging cleanly from Outer Colonnade Columns (zero statue overlap!)
            InstantiateEnvMesh($"{envDir}/SanctuaryBanner.fbx", "SanctuaryBanner_Left", envRoot.transform,
                new Vector3(-7.32f, 3.35f, 7.12f), new Vector3(0.88f, 0.88f, 0.88f), envMatMap);
            InstantiateEnvMesh($"{envDir}/SanctuaryBanner.fbx", "SanctuaryBanner_Right", envRoot.transform,
                new Vector3( 7.32f, 3.35f, 7.12f), new Vector3(0.88f, 0.88f, 0.88f), envMatMap);

            // 2c. Blender-Sculpted Marble & Gold Celestial Winged Guardian Statues + Floral Amphorae & Balustrade Vines!
            InstantiateEnvMesh($"{envDir}/SanctuaryStatue_Valkyrie.fbx", "SanctuaryGuardian_West", envRoot.transform,
                new Vector3(-4.55f, 0.0f, 5.85f), new Vector3(1.12f, 1.12f, 1.12f), envMatMap, Quaternion.Euler(0f, 22f, 0f));
            InstantiateEnvMesh($"{envDir}/SanctuaryStatue_Valkyrie.fbx", "SanctuaryGuardian_East", envRoot.transform,
                new Vector3( 4.55f, 0.0f, 5.85f), new Vector3(1.12f, 1.12f, 1.12f), envMatMap, Quaternion.Euler(0f, -22f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_AmphoraAlcoveUrn.fbx", "SanctumAmphora_West", envRoot.transform,
                new Vector3(-3.55f, 0.0f, 5.75f), Vector3.one, envMatMap, Quaternion.Euler(0f, 18f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_AmphoraAlcoveUrn.fbx", "SanctumAmphora_East", envRoot.transform,
                new Vector3( 3.55f, 0.0f, 5.75f), Vector3.one, envMatMap, Quaternion.Euler(0f, -18f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_BalustradeVineDrape_A.fbx", "SanctumVine_WestN", envRoot.transform,
                new Vector3(-7.75f, 0.0f, 1.20f), Vector3.one, envMatMap, Quaternion.Euler(0f, 92f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_BalustradeVineDrape_B.fbx", "SanctumVine_WestS", envRoot.transform,
                new Vector3(-7.58f, 0.0f, -0.80f), Vector3.one, envMatMap, Quaternion.Euler(0f, 78f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_BalustradeVineDrape_A.fbx", "SanctumVine_EastN", envRoot.transform,
                new Vector3( 7.75f, 0.0f, 1.20f), Vector3.one, envMatMap, Quaternion.Euler(0f, -92f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_BalustradeVineDrape_B.fbx", "SanctumVine_EastS", envRoot.transform,
                new Vector3( 7.58f, 0.0f, -0.80f), Vector3.one, envMatMap, Quaternion.Euler(0f, -78f, 0f));

            // 3. Four Sculpted Perimeter Floating Sky-Crystal Braziers (gleaming IBL gold + glowing cyan crystals + Forward+ Point Lights!)
            Vector3[] brazierPositions =
            {
                new Vector3(-6.45f, 1.80f, -1.65f),
                new Vector3( 6.45f, 1.80f, -1.65f),
                new Vector3(-6.60f, 2.35f,  4.25f),
                new Vector3( 6.60f, 2.35f,  4.25f)
            };
            for (int b = 0; b < brazierPositions.Length; b++)
            {
                GameObject br = InstantiateEnvMesh($"{envDir}/SkyBrazier_Crystal.fbx", $"SkyBrazier_{b}", envRoot.transform,
                    brazierPositions[b], Vector3.one, envMatMap);
                if (br != null)
                {
                    floaters.Add(br.transform);
                    var lightGo = new GameObject($"BrazierLight_{b}");
                    lightGo.transform.SetParent(br.transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                    Light pt = lightGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(0.42f, 0.88f, 1.00f);
                    pt.intensity = 2.4f;
                    pt.range = 7.5f;
                    pt.shadows = LightShadows.None;
                    lightGo.AddComponent<UniversalAdditionalLightData>();
                }
            }

            // 3b. Warm Golden Meridian Gate Pillar Uplights (heroic Honkai Okhema warm-gold rim framing Guardian Statues & Gate!)
            Vector3[] gateWarmLightPos = { new Vector3(-4.5f, 1.8f, 6.2f), new Vector3(4.5f, 1.8f, 6.2f) };
            for (int gl = 0; gl < gateWarmLightPos.Length; gl++)
            {
                var gGo = new GameObject($"MeridianGate_WarmUplight_{gl}");
                gGo.transform.SetParent(envRoot.transform, false);
                gGo.transform.position = gateWarmLightPos[gl];
                Light glt = gGo.AddComponent<Light>();
                glt.type = LightType.Point;
                glt.color = new Color(1.00f, 0.70f, 0.30f);
                glt.intensity = 3.4f;
                glt.range = 9.5f;
                glt.shadows = LightShadows.None;
                gGo.AddComponent<UniversalAdditionalLightData>();
            }

            // 4. Two Lush Painterly Ghibli / Genshin Blossoming Sanctuary Trees (with baked custom spherical canopy normals!)
            InstantiateEnvMesh($"{envDir}/SanctuaryTree_Anime.fbx", "SanctuaryTree_West", envRoot.transform,
                new Vector3(-8.45f, -0.06f, 4.55f), new Vector3(1.14f, 1.14f, 1.14f), envMatMap, Quaternion.Euler(0f, 38f, 0f));
            InstantiateEnvMesh($"{envDir}/SanctuaryTree_Anime.fbx", "SanctuaryTree_East", envRoot.transform,
                new Vector3( 8.45f, -0.06f, 4.55f), new Vector3(1.06f, 1.06f, 1.06f), envMatMap, Quaternion.Euler(0f, -135f, 0f));

            // 5. Hand-Painted Stylized Sanctuary Wildflower & Grass Tufts nestled along the Rim, Tree Ledges & Guardian Plinths!
            var grassParent = new GameObject("Sanctuary_AnimeGrassTufts").transform;
            grassParent.SetParent(envRoot.transform, false);
            (Vector3 pos, float yaw, float sc)[] grassPlacements =
            {
                (new Vector3(-7.35f, -0.02f, 3.80f),  18f, 1.15f),
                (new Vector3(-7.85f, -0.02f, 4.85f),  85f, 1.25f),
                (new Vector3(-5.65f, -0.02f, 6.20f), 145f, 1.05f),
                (new Vector3(-7.55f, -0.02f, 1.65f),  44f, 0.96f),
                (new Vector3(-7.45f, -0.02f, -1.45f),190f, 0.92f),
                (new Vector3( 7.35f, -0.02f, 3.95f),  28f, 1.18f),
                (new Vector3( 7.85f, -0.02f, 4.95f), 102f, 1.22f),
                (new Vector3( 5.65f, -0.02f, 6.20f), 165f, 1.05f),
                (new Vector3( 7.55f, -0.02f, 1.95f),  58f, 0.96f),
                (new Vector3( 7.45f, -0.02f, -1.35f),215f, 0.92f),
                (new Vector3(-3.85f, -0.02f, 6.65f), 122f, 0.92f),
                (new Vector3( 3.85f, -0.02f, 6.65f), 240f, 0.92f),
            };
            for (int f = 0; f < grassPlacements.Length; f++)
            {
                var fp = grassPlacements[f];
                InstantiateEnvMesh($"{envDir}/SanctuaryGrassTuft_Anime.fbx", $"SanctuaryGrass_{f}", grassParent,
                    fp.pos, new Vector3(fp.sc, fp.sc, fp.sc), envMatMap, Quaternion.Euler(0f, fp.yaw, 0f));
            }

            // 6. Cascading Cel-Shaded Sky Waterfall pouring cleanly from Rear-Left Mossy Spillway into the lowered Cloud Sea!
            InstantiateEnvMesh($"{envDir}/SkyWaterfall.fbx", "HighBlue_SkyWaterfall", envRoot.transform,
                new Vector3(-6.28f, -0.02f, 5.95f), new Vector3(1.0f, 1.45f, 1.0f), envMatMap,
                Quaternion.Euler(0f, -42f, 0f));

            // 7. Volumetric Sun-Beam God Ray Shafts aligned 1:1 to golden-hour SunLight across Meridian Gate, Triumphal Arch & Fountain!
            var raysRoot = new GameObject("Volumetric_GodRays").transform;
            raysRoot.SetParent(envRoot.transform, false);
            Quaternion sunRayRot = Quaternion.Euler(26f, -60f, 0f);
            InstantiateEnvMesh($"{envDir}/GodRayCone.fbx", "GodRay_GateCenter", raysRoot,
                new Vector3(0.8f, -0.8f, 4.6f), new Vector3(1.25f, 1.10f, 1.25f), envMatMap, sunRayRot);
            InstantiateEnvMesh($"{envDir}/GodRayCone.fbx", "GodRay_GateWest", raysRoot,
                new Vector3(-2.5f, -0.5f, 5.4f), new Vector3(0.92f, 1.02f, 0.92f), envMatMap, sunRayRot);
            InstantiateEnvMesh($"{envDir}/GodRayCone.fbx", "GodRay_TriumphalArch", raysRoot,
                new Vector3(0.5f, -2.6f, -20.2f), new Vector3(1.35f, 1.15f, 1.35f), envMatMap, sunRayRot);
            InstantiateEnvMesh($"{envDir}/GodRayCone.fbx", "GodRay_PlazaFountain", raysRoot,
                new Vector3(0.2f, -2.6f, -33.6f), new Vector3(1.45f, 1.15f, 1.45f), envMatMap, sunRayRot);

            // 8. Phase 2 Sculpted AAA Horizon Sky-Landmarks + 3D Cumulus Cloud Collars (Rule-of-Thirds safe — zero Hub/Battle head photobombing!)
            (string fbx, Vector3 pos, Vector3 scale, float yaw, string collarFbx, float collarYOffset, Vector3 collarScale)[] distantLandmarks =
            {
                ("DistantLandmark_TempleAcropolis.fbx",   new Vector3(-112f, -2.0f, 182f), new Vector3(2.2f, 2.0f, 2.2f),   28f, "CloudCollar_BillowRing_A.fbx", -24f, new Vector3(1.9f, 1.0f, 1.9f)),
                ("DistantLandmark_AstralMonolith.fbx",    new Vector3( 120f,  4.0f, 194f), new Vector3(2.1f, 2.2f, 2.1f),  -38f, "CloudCollar_BillowRing_B.fbx", -24f, new Vector3(1.9f, 1.0f, 1.9f)),
                ("DistantLandmark_TempleAcropolis.fbx",   new Vector3( -18f, 16.0f, 282f), new Vector3(2.8f, 2.5f, 2.8f),  145f, null, 0f, Vector3.one),
                ("DistantLandmark_BlossomBelvedere.fbx",  new Vector3(  68f, -9.0f, 252f), new Vector3(2.4f, 2.1f, 2.4f), -108f, "CloudCollar_BillowRing_B.fbx", -22f, new Vector3(1.8f, 0.95f, 1.8f)),
            };
            for (int k = 0; k < distantLandmarks.Length; k++)
            {
                var dl = distantLandmarks[k];
                GameObject isl = InstantiateEnvMesh($"{envDir}/{dl.fbx}", $"DistantHorizonLandmark_{k}", envRoot.transform,
                    dl.pos, dl.scale, distantMatMap, Quaternion.Euler(0f, dl.yaw, 0f), applyImporterRemap: false);
                if (isl != null) floaters.Add(isl.transform);
                if (!string.IsNullOrEmpty(dl.collarFbx))
                {
                    InstantiateEnvMesh($"{envDir}/{dl.collarFbx}", $"DistantHorizonCloudCollar_{k}", envRoot.transform,
                        dl.pos + Vector3.up * dl.collarYOffset, dl.collarScale, distantMatMap, Quaternion.Euler(0f, dl.yaw + 25f, 0f), applyImporterRemap: false);
                }
            }

            // 9. Real 2K Poly Haven Pure-Sky HDRI provides natural 360° volumetric cumulus clouds (no chunky low-poly cloud blobs!)

            // 10. Dual-Layer Parallax Stylized Cloud Sea Below the 4-Island Citadel (lowered cleanly below Wharf Y=-4.80!)
            GameObject cloudsUpper = GameObject.CreatePrimitive(PrimitiveType.Plane);
            UnityEngine.Object.DestroyImmediate(cloudsUpper.GetComponent<Collider>());
            cloudsUpper.name = "HighBlue_CloudSea_Upper";
            cloudsUpper.transform.SetParent(envRoot.transform);
            cloudsUpper.transform.position = new Vector3(0f, -12.8f, -12f);
            cloudsUpper.transform.localScale = new Vector3(52f, 1f, 52f);
            cloudsUpper.GetComponent<Renderer>().sharedMaterial = cloudMatUpper;

            GameObject cloudsLower = GameObject.CreatePrimitive(PrimitiveType.Plane);
            UnityEngine.Object.DestroyImmediate(cloudsLower.GetComponent<Collider>());
            cloudsLower.name = "HighBlue_CloudSea_Lower";
            cloudsLower.transform.SetParent(envRoot.transform);
            cloudsLower.transform.position = new Vector3(0f, -19.5f, -10f);
            cloudsLower.transform.localScale = new Vector3(68f, 1f, 68f);
            cloudsLower.GetComponent<Renderer>().sharedMaterial = cloudMatLower;

            // 11. Ambient Drifting Golden Sun-Motes & Sanctuary Breeze Petals
            CreateAmbientSunMotes(envRoot.transform, Shader.Find("BeyondTheBlue/LuminousVFX") ?? unlit);

            // Wire Atmosphere Controller (drives global _BTB_DomainDim across sky, fill light, IBL, dual sea, god rays & Impact Post-Processing!)
            var atmoCtrl = envRoot.AddComponent<SkyArenaAtmosphereController>();
            atmoCtrl.Configure(sun, skyMat, cloudMatUpper, keystoneRenderer, floaters,
                new List<Material> { cloudMatLower, horizonCloudMat }, vol, skyFill);
            EditorUtility.SetDirty(atmoCtrl);
            envRoot.AddComponent<OverworldSpatialAudioController>();

            // Spawn Markers
            var spawnsRoot = new GameObject("BattleSpawnPoints");
            Transform[] pSpawns =
            {
                CreateSpawnMarker(spawnsRoot.transform, "PlayerSpawn_0", new Vector3(-2.6f, 0f, -3.2f)),
                CreateSpawnMarker(spawnsRoot.transform, "PlayerSpawn_1", new Vector3(0.0f, 0f, -3.6f)),
                CreateSpawnMarker(spawnsRoot.transform, "PlayerSpawn_2", new Vector3(2.6f, 0f, -3.2f))
            };
            Transform[] eSpawns =
            {
                CreateSpawnMarker(spawnsRoot.transform, "EnemySpawn_Boss", new Vector3(0.0f, 0f, 2.55f)),
                CreateSpawnMarker(spawnsRoot.transform, "EnemySpawn_FlankL", new Vector3(-2.7f, 0f, 3.05f)),
                CreateSpawnMarker(spawnsRoot.transform, "EnemySpawn_FlankR", new Vector3( 2.7f, 0f, 3.05f))
            };

            // Battle Manager + Step 0 HUD + Milestone 4 Sky Sanctuary Hub + Milestone 5 Act 0 Story Overlay!
            var battleGo = new GameObject("BattleSystem");
            CombatStateMachine sm = battleGo.AddComponent<CombatStateMachine>();
            sm.ConfigureEncounter(players, startingFruits, enemies, testFruits, pSpawns, eSpawns, camCtrl, autoStartOnPlay: false);

            // Serialize direct Shader + Track 3 3D VFX Mesh Kit + Voronoi/Crack/Astrolabe Texture refs onto CombatVfxController!
            CombatVfxController vfxCtrl = battleGo.AddComponent<CombatVfxController>();
            vfxCtrl.ConfigureShader(Shader.Find("BeyondTheBlue/LuminousVFX"));
            const string vfxMeshDir = "Assets/_Project/Art/VFX/Meshes";
            const string vfxTexDir = "Assets/_Project/Art/VFX/Textures";
            Texture2D vfxVoronoi   = ConfigureEnvTexture($"{vfxTexDir}/VFX_VoronoiErosion.png",      isNormal: false, srgb: false, clampV: false, maxSize: 512, alphaTransparency: false, clampU: false);
            Texture2D vfxSlash     = ConfigureEnvTexture($"{vfxTexDir}/VFX_SlashBrushMask.png",      isNormal: false, srgb: false, clampV: true,  maxSize: 512, alphaTransparency: false, clampU: true);
            Texture2D vfxCracks    = ConfigureEnvTexture($"{vfxTexDir}/VFX_GroundCracks_Mask.png",   isNormal: false, srgb: false, clampV: true,  maxSize: 512, alphaTransparency: false, clampU: true);
            Texture2D vfxAstrolabe = ConfigureEnvTexture($"{vfxTexDir}/VFX_AstrolabeRing_Mask.png",  isNormal: false, srgb: false, clampV: true,  maxSize: 512, alphaTransparency: false, clampU: true);
            Texture2D vfxStreaks   = ConfigureEnvTexture($"{vfxTexDir}/VFX_EnergyStreaks_Seamless.png", isNormal: false, srgb: false, clampV: false, maxSize: 512, alphaTransparency: false, clampU: false);
            vfxCtrl.ConfigureTrack3Assets(
                Shader.Find("BeyondTheBlue/ErosionSlashVFX"),
                Shader.Find("BeyondTheBlue/GroundCrackDecal"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_SlashCrescent_180.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_SlashCrescent_270.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_HelixRibbon_Vortex.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_ShockwaveCylinder.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_SkyBeamCylinder.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_ImpactStarburst3D.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_PullVortexTunnel.fbx"),
                LoadVfxMeshAsset($"{vfxMeshDir}/VFX_GroundCrackDisc.fbx"),
                vfxVoronoi, vfxSlash, vfxCracks, vfxAstrolabe, vfxStreaks);

            // Track 4 AAA UI Theme Assets (OFL GPU SDF Fonts + Celestial Glass / 2.5D Holo Materials + Painted Relic Icons!)
            UiThemeAssets uiTheme = BuildOrUpdateUiThemeAssets();

            Step0BattleHUD hud = battleGo.AddComponent<Step0BattleHUD>();
            hud.Configure(sm, banner, uiTheme);

            battleGo.AddComponent<PullRitualDirector>();
            StoryDialogueOverlay storyDlg = battleGo.AddComponent<StoryDialogueOverlay>();
            storyDlg.ConfigureTheme(uiTheme);
            SkyHubController hub = battleGo.AddComponent<SkyHubController>();
            hub.Configure(sm, hud, camCtrl, atmoCtrl, banner, allPlayableHeroes, testFruits, allStoryChars, uiTheme);

            // Auto-capture crisp 512x512 URP Toon Bust Portraits when GPU is available (or bind existing committed Sprites)!
            GenerateAndBindCharacterBustPortraits(allStoryChars);

            // 12. Build Full 114m x 94m Honkai: Star Rail Semi-Open-World ("High-Blue Citadel: Meridian Promenade")!
            BuildHighBlueCitadelOverworld(
                envRoot.transform, cam, sm, vfxCtrl, hub, uiTheme,
                envMatMap, distantMatMap, allPlayableHeroes,
                enemies != null && enemies.Count > 0 ? enemies[0] : null,
                archShader, foliageShader, unlit, Shader.Find("BeyondTheBlue/LuminousVFX") ?? unlit,
                gachaMarbleNorm, gachaMarbleArm, gachaBarkDiff, gachaBarkNorm, gachaBarkArm, leafTex);

            // Save Scene & Register as Scene 0 while preserving any other scenes
            EnsureFolderPath("Assets/_Project/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Automated verification of CombatMath & Model-C GachaEngine invariants.
        /// </summary>
        private static void VerifyCoreMathAndGacha()
        {
            // 1. Verify CombatMath: Phase DR vs Temper T2 Piercing + Solidified + Unbitten Break Bonus
            var testFruit = ScriptableObject.CreateInstance<DriftfruitSO>();
            testFruit.FruitClass = DriftfruitClass.PhaseElemental;
            testFruit.StartingPhaseStacks = 2;
            testFruit.CounterElement = ElementType.Solar;

            var bossDef = ScriptableObject.CreateInstance<CharacterDefinitionSO>();
            bossDef.DisplayName = "TestBoss";
            bossDef.Level = 80;
            bossDef.MaxHP = 10000;
            bossDef.BaseDefense = 1000;
            bossDef.MaxGuard = 80;
            bossDef.Weaknesses = new[] { ElementType.Iron };
            bossDef.CanEquipFruit = true;
            bossDef.DefaultEquippedFruit = testFruit;

            var heroDef = ScriptableObject.CreateInstance<CharacterDefinitionSO>();
            heroDef.DisplayName = "TestUnbitten";
            heroDef.Level = 80;
            heroDef.BaseAttack = 1000;
            heroDef.CanEquipFruit = false;
            heroDef.UnbittenBreakBonus = 0.20f;
            heroDef.BaseCritRate = 0f;

            var boss = new CombatUnitRuntime("b1", UnitFaction.Enemy, bossDef, testFruit);
            var hero = new CombatUnitRuntime("p1", UnitFaction.Player, heroDef, null);

            // Uncoated hit against Phased boss: 0.20x DMG and 0 Guard DMG!
            DamageResolution uncoated = CombatMath.ResolveAttack(hero, boss, 1.0f, 20f, ElementType.Iron, temperTier: 0, random01Provider: () => 0.99f);
            AssertTrue(uncoated.WasUncoatedPhased, "Uncoated hit must be flagged as Phase-mitigated.");
            AssertTrue(uncoated.GuardDamage == 0, $"Uncoated hit vs Phased boss must deal 0 Guard DMG, got {uncoated.GuardDamage}.");

            // Temper T2 hit: pierces Phase, strips 2 stacks, deals boosted Guard DMG!
            DamageResolution tempered = CombatMath.ResolveAttack(hero, boss, 1.0f, 20f, ElementType.Iron, temperTier: 2, random01Provider: () => 0.99f);
            AssertTrue(!tempered.WasUncoatedPhased, "Temper T2 must pierce Phase mitigation.");
            AssertTrue(tempered.PhaseStacksStripped == 2, $"Temper T2 must strip 2 Phase stacks, got {tempered.PhaseStacksStripped}.");
            AssertTrue(tempered.GuardDamage == 44, $"Expected Unbitten Temper T2 Guard DMG = 44, got {tempered.GuardDamage}.");
            AssertTrue(tempered.FinalDamage > uncoated.FinalDamage * 5, "Temper T2 piercing damage must vastly exceed phased uncoated damage.");

            bool solidified = boss.StripPhaseStacks(tempered.PhaseStacksStripped);
            AssertTrue(solidified && boss.HasStatus(StatusType.Solidified), "Stripping final Phase stack must trigger [Solidified].");

            // Verify players with MaxGuard == 0 do NOT take reduced 0.90x Guard-Intact damage
            DamageResolution bossHit = CombatMath.ResolveAttack(boss, hero, 1.0f, 0f, ElementType.Abyss, temperTier: 0, random01Provider: () => 0.99f);
            AssertTrue(bossHit.GuardDamage == 0, "Player units have no Guard Bar.");

            // 1b. Verify Milestone 1A CombatMath.PreviewSkillImpact (uncoated Phase warning + T2 Veil shatter preview)
            boss.RemoveStatus(StatusType.Solidified);
            boss.AddPhaseStacks(2, 2);
            hero.GainMettle(2);
            var previewSkill = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            previewSkill.SkillName = "Test Strike";
            previewSkill.BasePoiseDamage = 20;
            previewSkill.SkillElement = ElementType.Iron;
            var previewDmg = ScriptableObject.CreateInstance<DamageEffectSO>();
            previewDmg.AttackMultiplier = 1.2f;
            previewDmg.HitCount = 2;
            previewSkill.Effects = new List<SkillEffectSO> { previewDmg };

            SkillImpactPreview pvUncoated = CombatMath.PreviewSkillImpact(hero, previewSkill, boss, temperTier: 0);
            AssertTrue(pvUncoated.DealsDamage && pvUncoated.IsPhasedWarning && pvUncoated.PhaseStacksStripped == 0 && !pvUncoated.WillSolidify,
                "PreviewSkillImpact must warn when attacking a Phased boss without Temper.");

            SkillImpactPreview pvT2 = CombatMath.PreviewSkillImpact(hero, previewSkill, boss, temperTier: 2);
            AssertTrue(pvT2.DealsDamage && !pvT2.IsPhasedWarning && pvT2.PhaseStacksStripped == 2 && pvT2.WillSolidify,
                $"PreviewSkillImpact T2 must predict stripping 2 stacks & Solidify, got stripped={pvT2.PhaseStacksStripped}, solidify={pvT2.WillSolidify}.");
            AssertTrue(pvT2.EstimatedDamage > pvUncoated.EstimatedDamage * 4,
                "PreviewSkillImpact T2 damage must vastly exceed phased uncoated preview.");

            UnityEngine.Object.DestroyImmediate(previewDmg);
            UnityEngine.Object.DestroyImmediate(previewSkill);

            // 2. Verify Model-C GachaEngine: Dual-Track Independent Pity + Zero Duplicate Fruits!
            var engine = new GachaEngine(seed: 42);
            var save = new PlayerSaveData { Gems = 160 * 500 };
            var pool = new BannerPoolSnapshot
            {
                FeaturedFiveStarCharId = "c_feat",
                FeaturedFiveStarCharName = "Featured 5* Hero",
                FeaturedFiveStarFruitId = "f_feat",
                FeaturedFiveStarFruitName = "Featured 5* Fruit",
                StandardFiveStarChars = new List<(string, string)> { ("c_std", "Std 5* Hero") },
                FourStarChars = new List<(string, string)> { ("c_4a", "4* Hero A") },
                FiveStarFruits = new List<(string, string)> { ("f_feat", "Featured 5* Fruit"), ("f_b", "5* Fruit B") },
                FourStarFruits = new List<(string, string)> { ("f_4a", "4* Fruit A") }
            };

            var seenFruitIds = new HashSet<string>();
            int maxObservedCharPity = 0;
            int maxObservedFruitPity = 0;
            for (int i = 0; i < 500; i++)
            {
                bool fiveStarFruitsRemaining = !(save.OwnedFruitIds.Contains("f_feat") && save.OwnedFruitIds.Contains("f_b"));
                var pulls = engine.ExecutePulls(save, pool, 1, spendGems: true);
                maxObservedCharPity = Math.Max(maxObservedCharPity, save.Pity.FiveStarCharPity);
                if (fiveStarFruitsRemaining)
                    maxObservedFruitPity = Math.Max(maxObservedFruitPity, save.Pity.FiveStarFruitPity);

                foreach (PullResult r in pulls)
                {
                    if (r.Kind == PullItemKind.Driftfruit)
                        AssertTrue(seenFruitIds.Add(r.ItemId), $"DUPLICATE FRUIT DETECTED: {r.ItemId}!");
                }
            }

            AssertTrue(maxObservedCharPity < BattleConstants.FiveStarCharHardPity, $"5* Char pity exceeded hard cap: {maxObservedCharPity}");
            AssertTrue(maxObservedFruitPity < BattleConstants.FiveStarFruitHardPity, $"5* Fruit pity exceeded hard cap: {maxObservedFruitPity}");
            AssertTrue(seenFruitIds.Count == 3, $"Expected all 3 finite Fruits owned over 500 pulls, got {seenFruitIds.Count}.");

            // 3. Verify all Skill assets have non-null serialized Effect ScriptableObjects!
            string[] skillGuids = AssetDatabase.FindAssets("t:SkillDefinitionSO", new[] { $"{DataRoot}/Skills" });
            AssertTrue(skillGuids.Length >= 10, $"Expected >=10 Skill assets, found {skillGuids.Length}");
            foreach (string guid in skillGuids)
            {
                var sk = AssetDatabase.LoadAssetAtPath<SkillDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
                AssertTrue(sk != null && sk.Effects != null && sk.Effects.Count > 0, $"Skill {guid} missing Effects!");
                AssertTrue(!string.IsNullOrEmpty(sk.Description), $"Skill {sk.SkillName} missing plain-English Description tooltip!");
                foreach (var eff in sk.Effects)
                    AssertTrue(eff != null, $"Skill {sk.SkillName} has a NULL Effect reference (broken MonoScript)!");
            }

            UnityEngine.Object.DestroyImmediate(testFruit);
            UnityEngine.Object.DestroyImmediate(bossDef);
            UnityEngine.Object.DestroyImmediate(heroDef);

            Debug.Log("[BeyondTheBlue] All CombatMath & Model-C GachaEngine verification assertions PASSED.");
        }

        private static void AssertTrue(bool condition, string errorMessage)
        {
            if (!condition) throw new InvalidOperationException($"VERIFICATION FAILED: {errorMessage}");
        }

        private static GameObject BuildOrUpdateKaelPrefab()
        {
            const string fbxPath = "Assets/_Project/Art/Characters/Kael/Kael_Clean.fbx";
            const string baseTexPath = "Assets/_Project/Art/Characters/Kael/Kael_BaseMap.png";
            const string normTexPath = "Assets/_Project/Art/Characters/Kael/Kael_NormalMap.png";
            const string ormTexPath = "Assets/_Project/Art/Characters/Kael/Kael_ORM.png";
            const string matPath = "Assets/_Project/Art/Characters/Kael/Mat_Kael_AnimeToon.mat";
            const string prefabDir = "Assets/_Project/Prefabs";
            const string prefabPath = prefabDir + "/Prefab_SoraiaKael.prefab";

            if (!File.Exists(fbxPath)) return null;

            // Configure FBX as Unity Humanoid Avatar
            var modelImp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (modelImp != null && modelImp.animationType != ModelImporterAnimationType.Human)
            {
                modelImp.animationType = ModelImporterAnimationType.Human;
                modelImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImp.materialImportMode = ModelImporterMaterialImportMode.None;
                modelImp.SaveAndReimport();
            }

            // Configure Normal & Linear ORM texture import settings
            var normImp = AssetImporter.GetAtPath(normTexPath) as TextureImporter;
            if (normImp != null && normImp.textureType != TextureImporterType.NormalMap)
            {
                normImp.textureType = TextureImporterType.NormalMap;
                normImp.SaveAndReimport();
            }

            var ormImp = AssetImporter.GetAtPath(ormTexPath) as TextureImporter;
            if (ormImp != null && ormImp.sRGBTexture)
            {
                ormImp.sRGBTexture = false;
                ormImp.SaveAndReimport();
            }

            // Create Honkai-style AnimeToon material
            Shader toon = Shader.Find("BeyondTheBlue/AnimeToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material toonMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (toonMat == null)
            {
                toonMat = new Material(toon);
                AssetDatabase.CreateAsset(toonMat, matPath);
            }
            else
            {
                toonMat.shader = toon;
            }

            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
            Texture2D normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normTexPath);
            Texture2D ormTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ormTexPath);
            Texture2D rampLut = ConfigureSharedToonMap("Assets/_Project/Art/Characters/Shared/ToonRamp_MultiRow_LUT.png", isRamp: true);
            Texture2D metalMatCap = ConfigureSharedToonMap("Assets/_Project/Art/Characters/Shared/AnimeMetal_MatCap.png", isRamp: false);

            if (baseTex != null) toonMat.SetTexture("_BaseMap", baseTex);
            if (normTex != null) toonMat.SetTexture("_BumpMap", normTex);
            if (ormTex != null) toonMat.SetTexture("_ORMMap", ormTex);
            if (rampLut != null) toonMat.SetTexture("_RampTex", rampLut);
            if (metalMatCap != null) toonMat.SetTexture("_MetalMatCapTex", metalMatCap);
            toonMat.SetFloat("_UseORMMap", ormTex != null ? 1f : 0f);
            toonMat.SetFloat("_UseILMMap", 0f);
            toonMat.SetFloat("_UseRampTex", rampLut != null ? 1f : 0f);
            toonMat.SetFloat("_RampRow", 0.30f); // Crisp Hero Cloth/Armor row (with ORM metallic driving gold sheen!)
            toonMat.SetFloat("_FaceMode", 0f);
            toonMat.SetFloat("_HairMode", 0f);
            toonMat.SetFloat("_Cull", 2f);
            toonMat.SetFloat("_UseBakedSmoothNormals", 0f); // Clear stale un-skinned object-space flag!
            toonMat.SetFloat("_MatCapIntensity", 0.72f);
            toonMat.SetFloat("_EnvReflectStrength", 1.05f);
            toonMat.SetFloat("_DepthRimWidth", 1.55f);
            toonMat.SetFloat("_DepthRimIntensity", 0.42f);
            toonMat.SetFloat("_TerminatorBlush", 0.42f);
            toonMat.SetFloat("_SkyFillIntensity", 0.24f);
            toonMat.SetFloat("_OutlineAlbedoTint", 0.76f);
            toonMat.SetFloat("_OutlineWidth", 0.0017f);
            toonMat.SetFloat("_OutlineZOffset", 0.0018f);
            toonMat.SetFloat("_BumpScale", 0.22f);
            toonMat.SetFloat("_AmbientLift", 0.12f);
            toonMat.SetFloat("_ShadowFloor", 0.24f);
            toonMat.SetFloat("_SpecIntensity", 0.65f);
            toonMat.SetColor("_ShadowColor", new Color(0.50f, 0.52f, 0.74f, 1f));
            if (toonMat.HasProperty("_EnableHemSpring")) toonMat.SetFloat("_EnableHemSpring", 1f);
            EditorUtility.SetDirty(toonMat);

            // Build AC_CombatMaster + AOC_SoraiaKael from zero-credit Kael_StarterAnims.fbx
            AnimatorOverrideController kaelOverride = BuildCombatMasterAndKaelAnimator(fbxPath);

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) return null;

            EnsureFolderPath(prefabDir);

            GameObject tempRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            tempRoot.name = "Prefab_SoraiaKael";

            Animator rootAnim = tempRoot.GetComponentInChildren<Animator>();
            if (rootAnim != null && kaelOverride != null)
            {
                rootAnim.runtimeAnimatorController = kaelOverride;
                rootAnim.applyRootMotion = false;
            }

            SkinnedMeshRenderer smr = tempRoot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                smr.sharedMaterial = toonMat;
                smr.updateWhenOffscreen = true;
            }

            // Clean hollow luminous TurnRing & TemperAura reticles for Kael (kills the solid plastic cylinder coaster!)
            Shader vfxRingShader = Shader.Find("BeyondTheBlue/LuminousVFX") ?? Shader.Find("Universal Render Pipeline/Lit");
            GameObject temperAura = CreateFloorReticleRing(tempRoot.transform, "TemperAura", "Unit",
                innerRadius: 0.64f, outerRadius: 0.75f, yOffset: 0.035f, vfxRingShader,
                rimCol: new Color(0.95f, 0.38f, 0.04f, 1f),
                outerCol: new Color(1.65f, 0.92f, 0.16f, 1f),
                coreCol: new Color(2.40f, 1.95f, 0.85f, 1f), alpha: 0.85f);
            temperAura.SetActive(false);

            GameObject turnRing = CreateFloorReticleRing(tempRoot.transform, "TurnRing", "Unit",
                innerRadius: 0.56f, outerRadius: 0.65f, yOffset: 0.025f, vfxRingShader,
                rimCol: new Color(0.08f, 0.52f, 0.95f, 1f),
                outerCol: new Color(0.28f, 1.35f, 1.85f, 1f),
                coreCol: new Color(0.85f, 1.85f, 2.20f, 1f), alpha: 0.82f);
            turnRing.SetActive(false);

            UnitVisualController visuals = tempRoot.AddComponent<UnitVisualController>();
            Animator anim = tempRoot.GetComponentInChildren<Animator>();
            Transform headBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : tempRoot.transform;
            Transform chestBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.UpperChest) : tempRoot.transform;
            Transform handBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : tempRoot.transform;

            // Attach Kael's 3D Null-Brine Halberd cleanly in Unity T-pose world space (eliminates Blender->Unity axis flips!)
            MeshRenderer halberdRenderer = AttachNullBrineHalberd(tempRoot, anim, toon);

            // Phase 3 Living Character Components: Hybrid Hem Spring + Eye Saccades/Expressions + Distinct Hero Stance + Blade Trail!
            tempRoot.AddComponent<AnimeSpringBone>();
            var kaelExpr = tempRoot.AddComponent<AnimeFacialExpressionController>();
            kaelExpr.BakeBlendShapeIndicesInEditor();
            var kaelId = tempRoot.AddComponent<HeroIdentityController>();
            kaelId.Configure("char_soraia_kael");
            tempRoot.AddComponent<WeaponTrailController>();

            visuals.ConfigurePrototypeParts(smr, halberdRenderer, null, null, temperAura, turnRing, headBone, chestBone, handBone);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            Debug.Log("[BeyondTheBlue] Built Humanoid Prefab_SoraiaKael with Null-Brine Halberd, BTB_AnimeToon shader & AC_CombatMaster!");
            return savedPrefab;
        }

        [Serializable]
        private class VrmMatEntry
        {
            public string name;
            public string orig;
            public string baseMap;
            public bool alphaClip;
            public float cutoff;
            public bool doubleSided;
            public bool faceMode;
            public bool noOutline;
            public bool isHair;
            public bool isSkin;
            public bool isBossSeraph;
            public float outlineWidth;
            public float baseColorR = 1f;
            public float baseColorG = 1f;
            public float baseColorB = 1f;
            public float baseColorA = 1f;
        }

        [Serializable]
        private class VrmCharManifest
        {
            public string assetName;
            public string fbxPath;
            public float targetHeight;
            public float hoverZ;
            public List<VrmMatEntry> materials;
        }

        private static GameObject BuildStylizedHumanoidPrefab(
            string assetName,
            string prefabName,
            Color hdrGlowColor,
            bool addPhaseShell,
            bool addShiftWings,
            AnimatorOverrideController sharedAnimCtrl)
        {
            string charDir = $"Assets/_Project/Art/Characters/{assetName}";
            string fbxPath = $"{charDir}/{assetName}.fbx";
            string manifestPath = $"{charDir}/char_manifest.json";
            string prefabPath = $"Assets/_Project/Prefabs/{prefabName}.prefab";

            if (!File.Exists(fbxPath)) return null;

            Shader toon = Shader.Find("BeyondTheBlue/AnimeToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Texture2D rampLut = ConfigureSharedToonMap("Assets/_Project/Art/Characters/Shared/ToonRamp_MultiRow_LUT.png", isRamp: true);
            Texture2D metalMatCap = ConfigureSharedToonMap("Assets/_Project/Art/Characters/Shared/AnimeMetal_MatCap.png", isRamp: false);

            var remapsToApply = new Dictionary<string, Material>();

            // Studio CC0 VRM multi-material pipeline (RenVance, CaelumOrin/Vita, NyxValen/Darkness_Shibu, WardenVeyr/MegaAngel!)
            if (File.Exists(manifestPath))
            {
                string matDir = $"{charDir}/Materials";
                EnsureFolderPath(matDir);
                VrmCharManifest manifest = JsonUtility.FromJson<VrmCharManifest>(File.ReadAllText(manifestPath));
                if (manifest != null && manifest.materials != null)
                {
                    foreach (VrmMatEntry entry in manifest.materials)
                    {
                        if (entry == null || string.IsNullOrEmpty(entry.name)) continue;
                        Texture2D baseTex = !string.IsNullOrEmpty(entry.baseMap)
                            ? ConfigureEnvTexture(entry.baseMap, isNormal: false, srgb: true, clampV: true, maxSize: 2048, alphaTransparency: entry.alphaClip, clampU: true)
                            : null;

                        Material m = LoadOrCreateMaterial($"{matDir}/Mat_{entry.name}.mat", toon);
                        if (baseTex != null) m.SetTexture("_BaseMap", baseTex);
                        if (rampLut != null) m.SetTexture("_RampTex", rampLut);
                        if (metalMatCap != null) m.SetTexture("_MetalMatCapTex", metalMatCap);

                        Color tintCol = new Color(
                            entry.baseColorR > 0.0001f || entry.baseColorG > 0.0001f || entry.baseColorB > 0.0001f ? entry.baseColorR : 1f,
                            entry.baseColorR > 0.0001f || entry.baseColorG > 0.0001f || entry.baseColorB > 0.0001f ? entry.baseColorG : 1f,
                            entry.baseColorR > 0.0001f || entry.baseColorG > 0.0001f || entry.baseColorB > 0.0001f ? entry.baseColorB : 1f,
                            entry.baseColorA > 0.0001f ? entry.baseColorA : 1f);
                        // Lift Caelum Orin's deep-ocean diver suit slightly so rich sapphire stays vivid under ACES Filmic!
                        if (assetName == "CaelumOrin" && !entry.isSkin && !entry.isHair && !entry.faceMode)
                        {
                            tintCol = new Color(tintCol.r * 1.18f, tintCol.g * 1.32f, tintCol.b * 1.52f, tintCol.a);
                        }
                        m.SetColor("_BaseColor", tintCol);
                        m.SetFloat("_AlphaClip", entry.alphaClip ? 1f : 0f);
                        m.SetFloat("_Cutoff", entry.cutoff > 0.01f ? entry.cutoff : 0.42f);
                        m.SetFloat("_Cull", entry.doubleSided ? 0f : 2f);
                        m.SetFloat("_UseORMMap", 0f);
                        m.SetFloat("_UseILMMap", 0f);
                        m.SetFloat("_UseRampTex", rampLut != null ? 1f : 0f);
                        // Luminous Anime Gacha shading + bespoke brushed gold, eye catchlight & anisotropic hair angel-ring!
                        bool isCustomGold    = entry.name.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isCustomCrystal = entry.name.IndexOf("Crystal", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isEyeHighlight  = entry.name.IndexOf("EyeHighlight", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isEyeIris       = entry.name.IndexOf("EyeIris", StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isEyeWhite      = entry.name.IndexOf("EyeWhite", StringComparison.OrdinalIgnoreCase) >= 0;

                        // Exact 5-Row ToonRamp_MultiRow_LUT indexing: Skin=0.10, Cloth=0.30, Hair=0.50, Gold=0.70, Seraph/Armor=0.90!
                        float rampRow = entry.isSkin ? 0.10f
                            : (isCustomGold ? 0.70f
                            : (entry.isHair ? 0.50f
                            : (entry.isBossSeraph ? 0.90f : 0.30f)));
                        m.SetFloat("_RampRow", rampRow);
                        m.SetFloat("_FaceMode", entry.faceMode ? 1f : 0f);
                        m.SetFloat("_HairMode", entry.isHair ? 1f : 0f);
                        m.SetFloat("_HairShift", -0.14f);
                        m.SetFloat("_HairSpecPower", 88f);
                        m.SetFloat("_HairSpecIntensity", entry.isHair ? 0.48f : 0f);
                        m.SetFloat("_BumpScale", 0f);

                        m.SetColor("_ShadowColor", entry.isSkin ? new Color(0.78f, 0.62f, 0.70f, 1f)
                            : (isCustomGold ? new Color(0.52f, 0.36f, 0.24f, 1f)
                            : (entry.isHair ? new Color(0.52f, 0.48f, 0.74f, 1f) : new Color(0.46f, 0.54f, 0.78f, 1f))));
                        m.SetFloat("_ShadowThreshold", entry.faceMode ? -0.05f : 0.04f);
                        m.SetFloat("_ShadowSmooth", entry.faceMode ? 0.14f : 0.07f);
                        m.SetFloat("_AmbientLift", isEyeWhite ? 0.36f : (entry.faceMode ? 0.16f : 0.12f));
                        m.SetFloat("_ShadowFloor", isEyeWhite ? 0.64f : (entry.faceMode ? 0.38f : 0.24f));
                        m.SetFloat("_TerminatorBlush", entry.isSkin ? 0.62f : (entry.isHair ? 0.34f : (isCustomGold ? 0.15f : 0.24f)));
                        m.SetFloat("_SkyFillIntensity", entry.faceMode ? 0.14f : 0.26f);

                        // Crisp material separation: gleaming metal vs silky hair vs clean matte cloth (kills vinyl latex blobs!)
                        m.SetFloat("_EnvReflectStrength", isCustomGold ? 1.48f : (entry.isBossSeraph ? 0.92f : (entry.isHair ? 0.38f : (entry.isSkin ? 0.10f : 0.20f))));
                        m.SetFloat("_MetallicOverride", isCustomGold ? 0.90f : (entry.isBossSeraph ? 0.28f : 0.0f));
                        m.SetFloat("_SmoothnessOverride", isCustomGold ? 0.85f : (entry.isBossSeraph ? 0.68f : (entry.isHair ? 0.56f : (entry.isSkin ? 0.12f : 0.14f))));
                        m.SetFloat("_MatCapIntensity", isCustomGold ? 0.92f : (entry.isBossSeraph ? 0.62f : 0.12f));
                        m.SetFloat("_SpecIntensity", isCustomGold ? 1.25f : (entry.isBossSeraph ? 0.80f : (entry.isHair ? 0.66f : (entry.isSkin ? 0.06f : 0.08f))));
                        m.SetFloat("_SpecPower", isCustomGold ? 68f : (entry.isHair ? 42f : 36f));

                        m.SetFloat("_RimIntensity", entry.faceMode ? 0.18f : (entry.isBossSeraph || isCustomGold ? 0.82f : 0.48f));
                        m.SetFloat("_DepthRimWidth", entry.faceMode ? 0f : 1.55f);
                        m.SetFloat("_DepthRimIntensity", entry.faceMode ? 0f : (entry.isBossSeraph ? 0.76f : 0.52f));
                        m.SetFloat("_OutlineWidth", entry.noOutline ? 0f : Mathf.Max(0.0011f, entry.outlineWidth));
                        m.SetFloat("_OutlineZOffset", entry.isHair ? 0.0045f : 0.0018f);
                        m.SetFloat("_OutlineAlbedoTint", 0.78f);
                        m.SetFloat("_UseBakedSmoothNormals", 0f);
                        if (isCustomCrystal)
                        {
                            if (baseTex != null) m.SetTexture("_EmissionMap", baseTex);
                            m.SetColor("_EmissionMapColor", new Color(0.32f, 1.45f, 1.95f, 1f));
                        }
                        else if (isEyeHighlight)
                        {
                            if (baseTex != null) m.SetTexture("_EmissionMap", baseTex);
                            m.SetColor("_EmissionMapColor", new Color(0.85f, 0.90f, 1.00f, 1f));
                        }
                        else if (isEyeIris)
                        {
                            if (baseTex != null) m.SetTexture("_EmissionMap", baseTex);
                            m.SetColor("_EmissionMapColor", new Color(0.18f, 0.20f, 0.24f, 1f));
                        }
                        else
                        {
                            m.SetColor("_EmissionMapColor", Color.black);
                        }
                        EditorUtility.SetDirty(m);
                        remapsToApply[entry.name] = m;
                    }
                }
            }
            else
            {
                string texPath = $"{charDir}/{assetName}_BaseMap.png";
                string ilmPath = $"{charDir}/{assetName}_ILM.png";
                string normPath = $"{charDir}/{assetName}_Normal.png";
                string emisPath = $"{charDir}/{assetName}_Emission.png";
                Texture2D baseTex = ConfigureEnvTexture(texPath, isNormal: false, srgb: true, clampV: true, maxSize: 2048);
                Texture2D ilmTex  = ConfigureEnvTexture(ilmPath, isNormal: false, srgb: false, clampV: true, maxSize: 2048);
                Texture2D normTex = ConfigureEnvTexture(normPath, isNormal: true, srgb: false, clampV: true, maxSize: 2048);
                Texture2D emisTex = ConfigureEnvTexture(emisPath, isNormal: false, srgb: true, clampV: true, maxSize: 2048);

                Material toonMat = LoadOrCreateMaterial($"{charDir}/Mat_{assetName}_Toon.mat", toon);
                if (baseTex != null) toonMat.SetTexture("_BaseMap", baseTex);
                if (ilmTex != null) toonMat.SetTexture("_ILMMap", ilmTex);
                if (normTex != null) toonMat.SetTexture("_BumpMap", normTex);
                if (emisTex != null) toonMat.SetTexture("_EmissionMap", emisTex);
                if (rampLut != null) toonMat.SetTexture("_RampTex", rampLut);
                if (metalMatCap != null) toonMat.SetTexture("_MetalMatCapTex", metalMatCap);
                toonMat.SetFloat("_UseILMMap", ilmTex != null ? 1f : 0f);
                toonMat.SetFloat("_UseRampTex", rampLut != null ? 1f : 0f);
                toonMat.SetFloat("_AmbientLift", 0.14f);
                toonMat.SetFloat("_ShadowFloor", 0.22f);
                toonMat.SetColor("_ShadowColor", new Color(0.44f, 0.48f, 0.68f, 1f));
                EditorUtility.SetDirty(toonMat);

                Material glowMat = LoadOrCreateMaterial($"{charDir}/Mat_{assetName}_Glow.mat", unlit);
                if (glowMat.HasProperty("_BaseColor")) glowMat.SetColor("_BaseColor", hdrGlowColor);
                EditorUtility.SetDirty(glowMat);

                remapsToApply[$"Mat_{assetName}_Toon"] = toonMat;
                remapsToApply[$"Mat_{assetName}_Glow"] = glowMat;
            }

            // Configure Humanoid FBX with ImportStandard + exact named material remaps & custom normals!
            var modelImp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (modelImp != null)
            {
                bool dirty = false;
                if (modelImp.animationType != ModelImporterAnimationType.Human)
                {
                    modelImp.animationType = ModelImporterAnimationType.Human;
                    modelImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    dirty = true;
                }
                if (modelImp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    modelImp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    dirty = true;
                }
                if (modelImp.importNormals != ModelImporterNormals.Import)
                {
                    modelImp.importNormals = ModelImporterNormals.Import;
                    dirty = true;
                }
                if (modelImp.importTangents != ModelImporterTangents.CalculateMikk)
                {
                    modelImp.importTangents = ModelImporterTangents.CalculateMikk;
                    dirty = true;
                }
                if (dirty) modelImp.SaveAndReimport();

                var extMap = modelImp.GetExternalObjectMap();
                bool remapDirty = false;
                foreach (var kv in remapsToApply)
                {
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                    if (!extMap.TryGetValue(id, out UnityEngine.Object cur) || cur != kv.Value)
                    {
                        modelImp.AddRemap(id, kv.Value);
                        remapDirty = true;
                    }
                }
                if (remapDirty) modelImp.SaveAndReimport();
            }

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) return null;

            EnsureFolderPath("Assets/_Project/Prefabs");
            GameObject tempRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            tempRoot.name = prefabName;

            Animator anim = tempRoot.GetComponentInChildren<Animator>();
            if (anim != null && sharedAnimCtrl != null)
            {
                anim.runtimeAnimatorController = sharedAnimCtrl;
                anim.applyRootMotion = false;
            }

            SkinnedMeshRenderer[] allSmrs = tempRoot.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer s in allSmrs)
            {
                if (s != null) s.updateWhenOffscreen = true;
            }
            SkinnedMeshRenderer smr = allSmrs.Length > 0 ? allSmrs[0] : null;

            // Attach signature weapons: Ren's sculpted Katana, Caelum's Floating Abyssal Astrolabe, and Nyx's Floating Meridian Star-Compass!
            MeshRenderer weaponMr = null;
            Transform floatingFocusPivot = null;
            if (assetName == "RenVance")
            {
                weaponMr = AttachKatanaToRightHand(tempRoot, anim, toon);
            }
            else if (assetName == "CaelumOrin" || assetName == "NyxValen")
            {
                string focusFbx = assetName == "CaelumOrin"
                    ? "Assets/_Project/Art/Characters/Shared/Weapon_Caelum_AbyssAstrolabe.fbx"
                    : "Assets/_Project/Art/Characters/Shared/Weapon_Nyx_MeridianCompass.fbx";
                Material goldShared = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Environment/Mat_Sanctuary_Gold.mat");
                Material focusCrystal = LoadOrCreateMaterial(
                    $"Assets/_Project/Art/Characters/Shared/Mat_{assetName}_FocusCrystal.mat", unlit);
                if (focusCrystal.HasProperty("_BaseColor"))
                {
                    focusCrystal.SetColor("_BaseColor", assetName == "CaelumOrin"
                        ? new Color(0.24f, 1.85f, 2.55f, 1f)
                        : new Color(2.45f, 1.55f, 0.42f, 1f));
                }
                EditorUtility.SetDirty(focusCrystal);

                var pivotGo = new GameObject("FloatingFocusOrbitPivot");
                pivotGo.transform.SetParent(tempRoot.transform, false);
                pivotGo.transform.localPosition = assetName == "CaelumOrin"
                    ? new Vector3(-0.46f, 1.26f, 0.24f)
                    : new Vector3( 0.46f, 1.28f, 0.24f);
                floatingFocusPivot = pivotGo.transform;

                var focusMap = new Dictionary<string, Material>
                {
                    { "Mat_Sanctuary_Gold", goldShared },
                    { "Mat_Sanctuary_Crystal", focusCrystal }
                };
                GameObject focusInst = InstantiateEnvMesh(focusFbx, $"{assetName}_SignatureFocus", floatingFocusPivot,
                    Vector3.zero, new Vector3(0.88f, 0.88f, 0.88f), focusMap, applyImporterRemap: false);
                if (focusInst != null)
                {
                    weaponMr = focusInst.GetComponentInChildren<MeshRenderer>();
                }
            }

            // Add Swirling URP Rift-Mist Phase Veil Shell & Towering Sovereign Scale for Boss Warden Veyr!
            GameObject phaseShell = null;
            if (addPhaseShell)
            {
                tempRoot.transform.localScale = new Vector3(1.92f, 1.92f, 1.92f);
                phaseShell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(phaseShell.GetComponent<Collider>());
                phaseShell.name = "PhaseVeil_RiftMistShell";
                phaseShell.transform.SetParent(tempRoot.transform, false);
                phaseShell.transform.localPosition = new Vector3(0f, 1.08f, 0f);
                phaseShell.transform.localScale = new Vector3(2.10f, 2.25f, 2.10f);

                Shader veilShader = Shader.Find("BeyondTheBlue/PhaseVeilMist") ?? unlit;
                Material veilMat = LoadOrCreateMaterial($"{charDir}/Mat_{assetName}_PhaseVeil.mat", veilShader);
                veilMat.SetFloat("_Opacity", 0.56f);
                EditorUtility.SetDirty(veilMat);
                phaseShell.GetComponent<Renderer>().sharedMaterial = veilMat;
                phaseShell.SetActive(true);
            }

            // Add Glowing Obsidian Shift Wings for Shift-Fruit heroes (e.g. Ren Vance)
            GameObject shiftWings = null;
            if (addShiftWings)
            {
                shiftWings = new GameObject("ShiftWings");
                Transform chestBoneW = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.UpperChest) : tempRoot.transform;
                shiftWings.transform.SetParent(chestBoneW != null ? chestBoneW : tempRoot.transform, false);
                shiftWings.transform.localPosition = new Vector3(0f, 0f, -0.18f);
                Material wingMat = LoadOrCreateMaterial($"{charDir}/Mat_{assetName}_ShiftWings.mat", unlit);
                if (wingMat.HasProperty("_BaseColor")) wingMat.SetColor("_BaseColor", new Color(1.65f, 0.55f, 2.50f, 1f));
                EditorUtility.SetDirty(wingMat);

                for (int w = -1; w <= 1; w += 2)
                {
                    GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    UnityEngine.Object.DestroyImmediate(wing.GetComponent<Collider>());
                    wing.transform.SetParent(shiftWings.transform, false);
                    wing.transform.localPosition = new Vector3(w * 0.52f, 0.14f, -0.10f);
                    wing.transform.localRotation = Quaternion.Euler(0f, w * -24f, w * 22f);
                    wing.transform.localScale = new Vector3(0.88f, 0.34f, 0.05f);
                    wing.GetComponent<Renderer>().sharedMaterial = wingMat;
                }
                shiftWings.SetActive(false);
            }

            // Clean hollow luminous TurnRing & TemperAura reticles
            Shader vfxRingShader = Shader.Find("BeyondTheBlue/LuminousVFX") ?? lit;
            string sizeSuffix = addPhaseShell ? "Boss" : "Unit";
            GameObject temperAura = CreateFloorReticleRing(tempRoot.transform, "TemperAura", sizeSuffix,
                innerRadius: addPhaseShell ? 0.94f : 0.64f, outerRadius: addPhaseShell ? 1.10f : 0.75f,
                yOffset: 0.035f, vfxRingShader,
                rimCol: new Color(0.95f, 0.38f, 0.04f, 1f),
                outerCol: new Color(1.65f, 0.92f, 0.16f, 1f),
                coreCol: new Color(2.40f, 1.95f, 0.85f, 1f), alpha: 0.85f);
            temperAura.SetActive(false);

            GameObject turnRing = CreateFloorReticleRing(tempRoot.transform, "TurnRing", sizeSuffix,
                innerRadius: addPhaseShell ? 0.78f : 0.56f, outerRadius: addPhaseShell ? 0.90f : 0.65f,
                yOffset: 0.025f, vfxRingShader,
                rimCol: new Color(0.08f, 0.52f, 0.95f, 1f),
                outerCol: new Color(0.28f, 1.35f, 1.85f, 1f),
                coreCol: new Color(0.85f, 1.85f, 2.20f, 1f), alpha: 0.80f);
            turnRing.SetActive(false);

            // Phase 3 Living Character Components: 211+ Verlet Spring-Bones + Auto BlendShape/Eye Expressions + Hero Stance & Floating Focus + Blade Trails!
            tempRoot.AddComponent<AnimeSpringBone>();
            var exprCtrl = tempRoot.AddComponent<AnimeFacialExpressionController>();
            exprCtrl.BakeBlendShapeIndicesInEditor();
            if (!addPhaseShell)
            {
                string mappedHeroId = assetName == "RenVance" ? "char_ren_vance"
                    : (assetName == "CaelumOrin" ? "char_caelum_orin"
                    : (assetName == "NyxValen" ? "char_nyx_valen" : assetName));
                var heroIdCtrl = tempRoot.AddComponent<HeroIdentityController>();
                heroIdCtrl.Configure(mappedHeroId, floatingFocusPivot);
                tempRoot.AddComponent<WeaponTrailController>();
            }

            UnitVisualController visuals = tempRoot.AddComponent<UnitVisualController>();
            bool hasHumanAvatar = anim != null && anim.avatar != null && anim.avatar.isHuman;
            Transform headBone = hasHumanAvatar ? anim.GetBoneTransform(HumanBodyBones.Head) : tempRoot.transform;
            Transform chestBone = hasHumanAvatar ? anim.GetBoneTransform(HumanBodyBones.UpperChest) : tempRoot.transform;
            Transform handBone = hasHumanAvatar ? anim.GetBoneTransform(HumanBodyBones.RightHand) : tempRoot.transform;
            visuals.ConfigurePrototypeParts(smr, weaponMr, phaseShell, shiftWings, temperAura, turnRing, headBone, chestBone, handBone);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            Debug.Log($"[BeyondTheBlue] Built Humanoid {prefabName} (avatarHuman={hasHumanAvatar}) with BTB_AnimeToon & AC_CombatMaster!");
            return savedPrefab;
        }

        private static MeshRenderer AttachNullBrineHalberd(GameObject kaelRoot, Animator anim, Shader toonShader)
        {
            const string weaponDir = "Assets/_Project/Art/Weapons";
            const string halberdFbxPath = weaponDir + "/Halberd_NullBrine.fbx";
            const string halberdTexPath = weaponDir + "/Halberd_BaseMap.png";
            const string metalMatPath = weaponDir + "/Mat_Halberd_Metal.mat";
            const string coreMatPath = weaponDir + "/Mat_Halberd_Core.mat";

            if (!File.Exists(halberdFbxPath) || anim == null || !anim.isHuman) return null;

            var imp = AssetImporter.GetAtPath(halberdFbxPath) as ModelImporter;
            if (imp != null && imp.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
            }

            // Build Toon Metal material + HDR Glowing Null-Brine Core material
            Material metalMat = AssetDatabase.LoadAssetAtPath<Material>(metalMatPath);
            if (metalMat == null)
            {
                metalMat = new Material(toonShader);
                AssetDatabase.CreateAsset(metalMat, metalMatPath);
            }
            else metalMat.shader = toonShader;

            Texture2D hTex = AssetDatabase.LoadAssetAtPath<Texture2D>(halberdTexPath);
            Texture2D hRamp = ConfigureSharedToonMap("Assets/_Project/Art/Characters/Shared/ToonRamp_MultiRow_LUT.png", isRamp: true);
            Texture2D hMatCap = ConfigureSharedToonMap("Assets/_Project/Art/Characters/Shared/AnimeMetal_MatCap.png", isRamp: false);
            if (hTex != null) metalMat.SetTexture("_BaseMap", hTex);
            if (hRamp != null) metalMat.SetTexture("_RampTex", hRamp);
            if (hMatCap != null) metalMat.SetTexture("_MetalMatCapTex", hMatCap);
            metalMat.SetFloat("_UseRampTex", hRamp != null ? 1f : 0f);
            metalMat.SetFloat("_RampRow", 0.70f);
            metalMat.SetFloat("_UseORMMap", 0f);
            metalMat.SetFloat("_UseILMMap", 0f);
            metalMat.SetFloat("_MetallicOverride", 0.88f);
            metalMat.SetFloat("_SmoothnessOverride", 0.84f);
            metalMat.SetFloat("_MatCapIntensity", 0.92f);
            metalMat.SetFloat("_EnvReflectStrength", 1.38f);
            metalMat.SetFloat("_BumpScale", 0.0f);
            metalMat.SetFloat("_AmbientLift", 0.14f);
            metalMat.SetFloat("_ShadowFloor", 0.24f);
            metalMat.SetFloat("_SpecIntensity", 1.15f);
            metalMat.SetFloat("_SpecPower", 68f);
            metalMat.SetFloat("_OutlineWidth", 0.0018f);
            metalMat.SetFloat("_OutlineZOffset", 0.0018f);
            metalMat.SetFloat("_UseBakedSmoothNormals", 0f);
            metalMat.SetColor("_ShadowColor", new Color(0.38f, 0.44f, 0.64f, 1f));
            EditorUtility.SetDirty(metalMat);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material coreMat = AssetDatabase.LoadAssetAtPath<Material>(coreMatPath);
            if (coreMat == null)
            {
                coreMat = new Material(unlit);
                AssetDatabase.CreateAsset(coreMat, coreMatPath);
            }
            else coreMat.shader = unlit;
            if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", new Color(0.32f, 1.90f, 2.50f, 1f));
            if (coreMat.HasProperty("_Color")) coreMat.SetColor("_Color", new Color(0.32f, 1.90f, 2.50f, 1f));
            EditorUtility.SetDirty(coreMat);

            Transform rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (rh == null) return null;
            Transform mp = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);

            // Compute exact palm center in Unity T-pose world space (+Z forward, +Y up, right hand at +X)
            // Nestled deep inside the curled fingers so fingers wrap visibly around the crimson grip!
            Vector3 palmWorld = mp != null
                ? Vector3.Lerp(rh.position, mp.position, 0.78f) + Vector3.down * 0.022f - Vector3.forward * 0.004f
                : rh.position + rh.right * 0.06f;

            // Create WeaponSocket_RightHand tilted +26 deg inward in T-pose so Idle holds the halberd
            // steeply upright-diagonal clear of the HUD while Sweep & Ultimate stay wide and dramatic!
            var socketGo = new GameObject("WeaponSocket_RightHand");
            socketGo.transform.position = palmWorld;
            socketGo.transform.rotation = Quaternion.Euler(0f, 0f, 26f);
            socketGo.transform.SetParent(rh, worldPositionStays: true);

            GameObject halberdAsset = AssetDatabase.LoadAssetAtPath<GameObject>(halberdFbxPath);
            if (halberdAsset == null) return null;

            GameObject halberdInst = (GameObject)PrefabUtility.InstantiatePrefab(halberdAsset);
            halberdInst.name = "Halberd_NullBrine";
            // CRITICAL: Preserve the FBX prefab's imported localRotation (-90 X from Blender Z-up -> Unity Y-up)!
            Quaternion fbxRestRot = halberdAsset.transform.localRotation;
            halberdInst.transform.SetParent(socketGo.transform, false);
            halberdInst.transform.localPosition = Vector3.zero;
            halberdInst.transform.localRotation = fbxRestRot;
            halberdInst.transform.localScale = Vector3.one;

            MeshRenderer mr = halberdInst.GetComponentInChildren<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterials = new[] { metalMat, coreMat };
                Bounds wb = mr.bounds;
                Debug.Log($"[BeyondTheBlue] Halberd T-pose world bounds: min={wb.min}, max={wb.max}, size={wb.size}");
            }

            return mr;
        }

        private static AnimatorOverrideController BuildCombatMasterAndKaelAnimator(string kaelFbxPath)
        {
            const string animFbxPath = "Assets/_Project/Art/Characters/Kael/Kael_StarterAnims.fbx";
            const string animDir = "Assets/_Project/Art/Animations";
            const string masterPath = animDir + "/AC_CombatMaster.controller";
            const string overridePath = animDir + "/AOC_SoraiaKael.overrideController";

            if (!File.Exists(animFbxPath)) return null;
            EnsureFolderPath(animDir);

            var animImp = AssetImporter.GetAtPath(animFbxPath) as ModelImporter;
            if (animImp != null)
            {
                bool changed = false;
                if (animImp.animationType != ModelImporterAnimationType.Human)
                {
                    animImp.animationType = ModelImporterAnimationType.Human;
                    changed = true;
                }
                if (animImp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || animImp.sourceAvatar != null)
                {
                    animImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    animImp.sourceAvatar = null;
                    changed = true;
                }

                // Ensure BTB_Idle & BTB_DashForward loop cleanly!
                var clips = animImp.defaultClipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    foreach (ModelImporterClipAnimation c in clips)
                    {
                        if (c.name.Contains("BTB_Idle") || c.name.Contains("BTB_DashForward"))
                        {
                            c.loopTime = true;
                            changed = true;
                        }
                    }
                    animImp.clipAnimations = clips;
                }

                if (changed) animImp.SaveAndReimport();
            }

            var loadedClips = AssetDatabase.LoadAllAssetsAtPath(animFbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();

            AnimationClip FindClip(string token) =>
                loadedClips.FirstOrDefault(c => c.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);

            AnimationClip idleClip = FindClip("BTB_Idle");
            AnimationClip dashClip = FindClip("BTB_DashForward");
            AnimationClip meleeClip = FindClip("BTB_Cast_MeleeStrike");
            AnimationClip sweepClip = FindClip("BTB_Cast_WeaponSweep");
            AnimationClip channelClip = FindClip("BTB_Cast_ChannelCast");
            AnimationClip ultClip = FindClip("BTB_Cast_UltimatePose");
            AnimationClip hitClip = FindClip("BTB_HitReact");
            AnimationClip downedClip = FindClip("BTB_Downed");

            if (idleClip == null)
            {
                Debug.LogWarning("[BeyondTheBlue] BTB_Idle clip not found in Kael_StarterAnims.fbx.");
                return null;
            }

            // Build fresh clean AC_CombatMaster.controller (O(N+M) shared contract!)
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(masterPath) != null)
                AssetDatabase.DeleteAsset(masterPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(masterPath);
            controller.AddParameter("IsDashing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Cast_MeleeStrike", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cast_WeaponSweep", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cast_ChannelCast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cast_UltimatePose", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("HitReact", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState stIdle = sm.AddState("Idle");
            stIdle.motion = idleClip;
            sm.defaultState = stIdle;

            AnimatorState stDash = sm.AddState("DashForward");
            stDash.motion = dashClip != null ? dashClip : idleClip;

            var toDash = stIdle.AddTransition(stDash);
            toDash.hasExitTime = false;
            toDash.duration = 0.08f;
            toDash.AddCondition(AnimatorConditionMode.If, 0f, "IsDashing");

            var fromDash = stDash.AddTransition(stIdle);
            fromDash.hasExitTime = false;
            fromDash.duration = 0.10f;
            fromDash.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDashing");

            void AddOneShotTriggerState(string stateName, string triggerParam, AnimationClip clip)
            {
                AnimatorState st = sm.AddState(stateName);
                st.motion = clip != null ? clip : idleClip;

                var anyT = sm.AddAnyStateTransition(st);
                anyT.hasExitTime = false;
                anyT.duration = 0.06f;
                anyT.canTransitionToSelf = false;
                anyT.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);

                var back = st.AddTransition(stIdle);
                back.hasExitTime = true;
                back.exitTime = 0.90f;
                back.duration = 0.12f;
            }

            AddOneShotTriggerState("Cast_MeleeStrike", "Cast_MeleeStrike", meleeClip);
            AddOneShotTriggerState("Cast_WeaponSweep", "Cast_WeaponSweep", sweepClip);
            AddOneShotTriggerState("Cast_ChannelCast", "Cast_ChannelCast", channelClip);
            AddOneShotTriggerState("Cast_UltimatePose", "Cast_UltimatePose", ultClip);
            AddOneShotTriggerState("HitReact", "HitReact", hitClip);

            AnimatorState stDowned = sm.AddState("Downed");
            stDowned.motion = downedClip != null ? downedClip : idleClip;
            var toDead = sm.AddAnyStateTransition(stDowned);
            toDead.hasExitTime = false;
            toDead.duration = 0.12f;
            toDead.canTransitionToSelf = false;
            toDead.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");

            var fromDead = stDowned.AddTransition(stIdle);
            fromDead.hasExitTime = false;
            fromDead.duration = 0.15f;
            fromDead.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

            EditorUtility.SetDirty(controller);

            // Create character-specific AnimatorOverrideController (ready for 1-drag Mixamo replacements!)
            AnimatorOverrideController aoc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (aoc == null)
            {
                aoc = new AnimatorOverrideController(controller);
                AssetDatabase.CreateAsset(aoc, overridePath);
            }
            else
            {
                aoc.runtimeAnimatorController = controller;
            }
            EditorUtility.SetDirty(aoc);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BeyondTheBlue] Wired AC_CombatMaster + AOC_SoraiaKael with {loadedClips.Count} zero-credit Humanoid clips!");
            return aoc;
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/_Project/Data/Effects",
                "Assets/_Project/Data/Skills",
                "Assets/_Project/Data/Fruits",
                "Assets/_Project/Data/Characters",
                "Assets/_Project/Data/Banners",
                "Assets/_Project/Prefabs",
                "Assets/_Project/Scenes"
            };
            foreach (string d in dirs) EnsureFolderPath(d);
        }

        private static void EnsureFolderPath(string unityPath)
        {
            string[] parts = unityPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static DamageEffectSO CreateDamageEffect(string assetName, float mult, int hits)
        {
            var e = LoadOrCreateAsset<DamageEffectSO>($"{DataRoot}/Effects/{assetName}.asset");
            e.AttackMultiplier = mult;
            e.HitCount = hits;
            EditorUtility.SetDirty(e);
            return e;
        }

        private static ApplyStatusEffectSO CreateStatusEffect(string assetName, StatusType status, int turns)
        {
            var e = LoadOrCreateAsset<ApplyStatusEffectSO>($"{DataRoot}/Effects/{assetName}.asset");
            e.Status = status;
            e.DurationTurns = turns;
            EditorUtility.SetDirty(e);
            return e;
        }

        private static ModifyActionValueEffectSO CreateModifyAVEffect(string assetName, float pct)
        {
            var e = LoadOrCreateAsset<ModifyActionValueEffectSO>($"{DataRoot}/Effects/{assetName}.asset");
            e.ActionAdvancePercent = pct;
            EditorUtility.SetDirty(e);
            return e;
        }

        private static HealEffectSO CreateHealEffect(string assetName, float pct, int flat)
        {
            var e = LoadOrCreateAsset<HealEffectSO>($"{DataRoot}/Effects/{assetName}.asset");
            e.MaxHpPercent = pct;
            e.FlatHeal = flat;
            EditorUtility.SetDirty(e);
            return e;
        }

        private static RestorePhaseEffectSO CreateRestorePhaseEffect(string assetName, int stacks, int cap)
        {
            var e = LoadOrCreateAsset<RestorePhaseEffectSO>($"{DataRoot}/Effects/{assetName}.asset");
            e.StacksToAdd = stacks;
            e.MaxStacksCap = cap;
            EditorUtility.SetDirty(e);
            return e;
        }

        private static SkillDefinitionSO CreateSkill(
            string assetName, string displayName, SkillTargetType target, ElementType elem,
            bool isBasic, bool isBurst, bool isFruit, bool isNonContact,
            int spCost, int energyGain, int poise, SkillEffectSO[] effects,
            CastArchetype archetype = CastArchetype.MeleeStrike,
            string description = "")
        {
            var s = LoadOrCreateAsset<SkillDefinitionSO>($"{DataRoot}/Skills/{assetName}.asset");
            s.SkillId = assetName.ToLowerInvariant();
            s.SkillName = displayName;
            s.Description = description;
            s.TargetType = target;
            s.SkillElement = elem;
            s.IsBasicAttack = isBasic;
            s.IsBurst = isBurst;
            s.IsFruitPower = isFruit;
            s.IsNonContact = isNonContact;
            s.SpCost = spCost;
            s.EnergyGain = energyGain;
            s.BasePoiseDamage = poise;
            s.CastArchetype = archetype;
            s.Effects = new List<SkillEffectSO>(effects);
            EditorUtility.SetDirty(s);
            return s;
        }

        private static DriftfruitSO CreateFruit(
            string assetName, string id, string displayName, string lore, Rarity rarity,
            DriftfruitClass cls, ElementType elem, ElementType counter, int phaseStacks,
            SkillDefinitionSO skill, Color auraColor)
        {
            var f = LoadOrCreateAsset<DriftfruitSO>($"{DataRoot}/Fruits/{assetName}.asset");
            f.FruitId = id;
            f.DisplayName = displayName;
            f.LoreSummary = lore;
            f.Rarity = rarity;
            f.FruitClass = cls;
            f.FruitElement = elem;
            f.CounterElement = counter;
            f.StartingPhaseStacks = phaseStacks;
            f.FruitSkill = skill;
            f.AuraColor = auraColor;
            EditorUtility.SetDirty(f);
            return f;
        }

        private static CharacterDefinitionSO CreateCharacter(
            string assetName, string id, string displayName, string title, Rarity rarity,
            ElementType elem, Color accent, int maxHp, int atk, int def, int spd, int maxGuard, bool isBoss,
            bool canEquipFruit, DriftfruitSO defaultFruit,
            SkillDefinitionSO basic, SkillDefinitionSO style, SkillDefinitionSO oath, SkillDefinitionSO burst)
        {
            var c = LoadOrCreateAsset<CharacterDefinitionSO>($"{DataRoot}/Characters/{assetName}.asset");
            c.CharacterId = id;
            c.DisplayName = displayName;
            c.Title = title;
            c.Rarity = rarity;
            c.NativeElement = elem;
            c.SignatureAccentColor = accent;
            c.MaxHP = maxHp;
            c.BaseAttack = atk;
            c.BaseDefense = def;
            c.BaseSpeed = spd;
            c.MaxGuard = maxGuard;
            c.IsBoss = isBoss;
            c.CanEquipFruit = canEquipFruit;
            c.DefaultEquippedFruit = defaultFruit;
            c.BasicSkill = basic;
            c.StyleSkill = style;
            c.UnbittenOathSkill = oath;
            c.PersonalBurst = burst;
            EditorUtility.SetDirty(c);
            return c;
        }

        private static void GenerateAndBindCharacterBustPortraits(List<CharacterDefinitionSO> fallbackChars)
        {
            const string portraitDir = "Assets/_Project/Art/Portraits";
            EnsureFolderPath(portraitDir);

            // Reload fresh CharacterDefinitionSO assets directly from AssetDatabase (survives NewScene UnloadUnusedAssets!)
            var allChars = new List<CharacterDefinitionSO>();
            string[] charGuids = AssetDatabase.FindAssets("t:CharacterDefinitionSO", new[] { $"{DataRoot}/Characters" });
            foreach (string g in charGuids)
            {
                var loaded = AssetDatabase.LoadAssetAtPath<CharacterDefinitionSO>(AssetDatabase.GUIDToAssetPath(g));
                if (loaded != null) allChars.Add(loaded);
            }
            if (allChars.Count == 0 && fallbackChars != null)
                allChars.AddRange(fallbackChars.Where(x => x != null));
            if (allChars.Count == 0) return;

            bool hasGpu = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            string absDir = Path.GetFullPath(portraitDir);
            Directory.CreateDirectory(absDir);

            if (hasGpu)
            {
                var studioCamGo = new GameObject("TempPortraitStudioCam");
                Camera pCam = studioCamGo.AddComponent<Camera>();
                pCam.clearFlags = CameraClearFlags.SolidColor;
                pCam.fieldOfView = 30f;
                pCam.nearClipPlane = 0.10f;
                pCam.farClipPlane = 18f;
                var camData = studioCamGo.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.High;
                camData.dithering = true;

                // Soft 3-point studio fill & rim lights so hero faces glow evenly without harsh directional shadow splits!
                var fillLightGo = new GameObject("TempStudio_KeyFill");
                Light fillLight = fillLightGo.AddComponent<Light>();
                fillLight.type = LightType.Point;
                fillLight.color = new Color(1.00f, 0.96f, 0.92f);
                fillLight.intensity = 2.4f;
                fillLight.range = 6.5f;
                fillLight.shadows = LightShadows.None;
                fillLightGo.AddComponent<UniversalAdditionalLightData>();

                var rimLightGo = new GameObject("TempStudio_BackRim");
                Light rimLight = rimLightGo.AddComponent<Light>();
                rimLight.type = LightType.Point;
                rimLight.color = new Color(0.92f, 0.94f, 1.00f);
                rimLight.intensity = 3.2f;
                rimLight.range = 7.0f;
                rimLight.shadows = LightShadows.None;
                rimLightGo.AddComponent<UniversalAdditionalLightData>();

                var rtBust   = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32); rtBust.Create();
                var rtSplash = new RenderTexture(768, 1024, 24, RenderTextureFormat.ARGB32); rtSplash.Create();
                RenderTexture prevActive = RenderTexture.active;

                // 2-Pass Black/White Difference-Matte RGBA32 Cutout Helper (ZERO blue backdrop boxes, razor-crisp SMAA hair alpha!)
                Color CaptureTransparentCutout(RenderTexture targetRt, int w, int h, string absPng)
                {
                    pCam.targetTexture = targetRt;
                    pCam.clearFlags = CameraClearFlags.SolidColor;

                    // Pass 1: ACES-tonemapped full anime RGB over pure black
                    camData.renderPostProcessing = true;
                    pCam.backgroundColor = new Color(0f, 0f, 0f, 1f);
                    pCam.Render(); // Warm up URP RenderGraph/SSAO cleanly
                    pCam.Render();
                    RenderTexture.active = targetRt;
                    var texLit = new Texture2D(w, h, TextureFormat.RGB24, false);
                    texLit.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    texLit.Apply();
                    Color32[] litPx = texLit.GetPixels32();

                    // Pass 2A & 2B: Exact coverage alpha via no-PP difference matte over pure black vs pure white!
                    camData.renderPostProcessing = false;
                    pCam.backgroundColor = new Color(0f, 0f, 0f, 1f);
                    pCam.Render();
                    var texB = new Texture2D(w, h, TextureFormat.RGB24, false);
                    texB.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    texB.Apply();
                    Color32[] blkPx = texB.GetPixels32();

                    pCam.backgroundColor = new Color(1f, 1f, 1f, 1f);
                    pCam.Render();
                    var texW = new Texture2D(w, h, TextureFormat.RGB24, false);
                    texW.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    texW.Apply();
                    Color32[] whtPx = texW.GetPixels32();

                    var outPx = new Color32[w * h];
                    for (int i = 0; i < outPx.Length; i++)
                    {
                        int dr = Mathf.Max(0, whtPx[i].r - blkPx[i].r);
                        int dg = Mathf.Max(0, whtPx[i].g - blkPx[i].g);
                        int db = Mathf.Max(0, whtPx[i].b - blkPx[i].b);
                        int maxDiff = Mathf.Max(dr, Mathf.Max(dg, db));
                        float alpha = Mathf.Clamp01(1f - maxDiff / 255f);
                        if (alpha < 0.02f)
                        {
                            outPx[i] = new Color32(0, 0, 0, 0);
                        }
                        else
                        {
                            // Gentle edge un-premultiply eliminates any dark fringe on semi-transparent SMAA hair strands!
                            float invA = alpha < 0.98f ? (1f / Mathf.Max(alpha, 0.25f)) : 1f;
                            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(litPx[i].r * invA), 0, 255);
                            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(litPx[i].g * invA), 0, 255);
                            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(litPx[i].b * invA), 0, 255);
                            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                            outPx[i] = new Color32(r, g, b, a);
                        }
                    }

                    var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    outTex.SetPixels32(outPx);
                    outTex.Apply();
                    Color centerPx = outTex.GetPixel(w / 2, h / 2);
                    File.WriteAllBytes(absPng, outTex.EncodeToPNG());

                    UnityEngine.Object.DestroyImmediate(texLit);
                    UnityEngine.Object.DestroyImmediate(texB);
                    UnityEngine.Object.DestroyImmediate(texW);
                    UnityEngine.Object.DestroyImmediate(outTex);
                    camData.renderPostProcessing = true;
                    return centerPx;
                }

                try
                {
                    // Stage far below CloudSea & HorizonCloudBanks in empty studio space (zero cloud occlusion!)
                    Vector3 stageOrigin = new Vector3(0f, -240f, 0f);

                    foreach (CharacterDefinitionSO c in allChars)
                    {
                        if (c == null || c.CharacterPrefab == null) continue;
                        string bustFileName   = $"Portrait_{c.CharacterId}.png";
                        string splashFileName = $"Splash_{c.CharacterId}.png";
                        string absBustPath    = Path.Combine(absDir, bustFileName);
                        string absSplashPath  = Path.Combine(absDir, splashFileName);

                        // Instantiate in heroic 3/4 stance with signature weapons visible!
                        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(c.CharacterPrefab);
                        inst.transform.SetPositionAndRotation(stageOrigin, Quaternion.Euler(0f, 194f, 0f));

                        // Disable PhaseVeil translucent sphere during boss portrait capture so Veyr's horned helm & wings read crisply!
                        Transform veilTr = inst.transform.Find("PhaseVeil_RiftMistShell");
                        if (veilTr != null) veilTr.gameObject.SetActive(false);

                        var an = inst.GetComponentInChildren<Animator>();
                        var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
                        var portraitBaked = new List<(GameObject go, Mesh mesh)>();
                        try
                        {
                            if (an != null && an.runtimeAnimatorController != null)
                            {
                                an.enabled = true;
                                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                                an.Rebind();
                                an.Play("Idle", 0, 0.20f);
                                an.Update(0f);
                                an.Update(0.016f);
                                inst.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(an);
                            }

                            Bounds b = new Bounds(stageOrigin + Vector3.up * 1.1f, new Vector3(0.8f, 1.8f, 0.8f));
                            bool hasBounds = false;
                            foreach (var smr in smrs)
                            {
                                if (smr == null) continue;
                                var bm = new Mesh();
                                smr.BakeMesh(bm, true);
                                var bg = new GameObject("TempPortraitBaked_" + smr.name, typeof(MeshFilter), typeof(MeshRenderer));
                                bg.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                                bg.GetComponent<MeshFilter>().sharedMesh = bm;
                                var mr = bg.GetComponent<MeshRenderer>();
                                mr.sharedMaterials = smr.sharedMaterials;
                                smr.enabled = false;
                                portraitBaked.Add((bg, bm));
                                if (!hasBounds) { b = mr.bounds; hasBounds = true; }
                                else b.Encapsulate(mr.bounds);
                            }

                            // 1) Generous-headroom 512x512 RGBA32 Transparent Bust Portrait (zero clipped flame crown or ears!)
                            Transform headTr = (an != null && an.isHuman) ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                            float focusX = c.IsBoss ? b.center.x : (headTr != null ? headTr.position.x : stageOrigin.x);
                            float focusZ = c.IsBoss ? b.center.z : (headTr != null ? headTr.position.z : stageOrigin.z);
                            float bustY = c.IsBoss
                                ? Mathf.Lerp(b.min.y, b.max.y, 0.72f)
                                : (headTr != null ? headTr.position.y + 0.03f : Mathf.Lerp(b.min.y, b.max.y, 0.80f));
                            float bustDist = c.IsBoss ? 3.25f : 1.38f;

                            fillLightGo.transform.position = new Vector3(focusX - 1.25f, bustY + 0.35f, focusZ - 1.65f);
                            rimLightGo.transform.position  = new Vector3(focusX + 1.35f, bustY + 0.75f, focusZ + 1.45f);

                            pCam.fieldOfView = 30f;
                            pCam.transform.position = new Vector3(focusX + bustDist * 0.14f, bustY + (c.IsBoss ? 0.05f : 0.02f), focusZ - bustDist);
                            pCam.transform.LookAt(new Vector3(focusX, bustY, focusZ));
                            Color centerPx = CaptureTransparentCutout(rtBust, 512, 512, absBustPath);

                            // 2) Heroic 768x1024 RGBA32 Transparent Half-Body Splash Cutout (for 5* Reveals, Dialogue & 10-Pull Pillars!)
                            // Encapsulate equipped weapon / floating focus MeshRenderers so outstretched foci (Nyx Compass, Caelum Astrolabe, Kael Halberd) NEVER clip!
                            Bounds splashBounds = b;
                            foreach (var wmr in inst.GetComponentsInChildren<MeshRenderer>())
                            {
                                if (wmr == null || !wmr.enabled || !wmr.gameObject.activeInHierarchy) continue;
                                if (wmr.name.StartsWith("TempPortraitBaked_") || wmr.name.Contains("PhaseVeil")) continue;
                                splashBounds.Encapsulate(wmr.bounds);
                            }

                            float splashY = c.IsBoss
                                ? Mathf.Lerp(b.min.y, b.max.y, 0.56f)
                                : Mathf.Lerp(b.min.y, b.max.y, 0.58f);
                            float splashFocusX = c.IsBoss ? splashBounds.center.x : Mathf.Lerp(focusX, splashBounds.center.x, 0.55f);
                            float halfWidthNeed = Mathf.Max(Mathf.Abs(splashBounds.max.x - splashFocusX), Mathf.Abs(splashBounds.min.x - splashFocusX)) * 1.18f;
                            float splashFov = 32f;
                            float tanHalfV = Mathf.Tan(splashFov * 0.5f * Mathf.Deg2Rad);
                            float tanHalfH = tanHalfV * (768f / 1024f);
                            float distForWidth = halfWidthNeed / Mathf.Max(0.05f, tanHalfH);
                            float splashDist = Mathf.Max(c.IsBoss ? 4.65f : 2.75f, distForWidth);
                            pCam.fieldOfView = splashFov;
                            pCam.transform.position = new Vector3(splashFocusX + splashDist * 0.12f, splashY + 0.08f, focusZ - splashDist);
                            pCam.transform.LookAt(new Vector3(splashFocusX, splashY + 0.04f, focusZ));
                            CaptureTransparentCutout(rtSplash, 768, 1024, absSplashPath);

                            Debug.Log($"[BeyondTheBlue] Captured RGBA32 Cutout Portrait + Splash: {bustFileName} & {splashFileName} (headY={bustY - stageOrigin.y:F2}, smrs={smrs.Length}, centerRGBA=({centerPx.r:F2},{centerPx.g:F2},{centerPx.b:F2},{centerPx.a:F2}))");
                        }
                        finally
                        {
                            foreach (var pb in portraitBaked)
                            {
                                if (pb.go != null) UnityEngine.Object.DestroyImmediate(pb.go);
                                if (pb.mesh != null) UnityEngine.Object.DestroyImmediate(pb.mesh);
                            }
                            UnityEngine.Object.DestroyImmediate(inst);
                        }
                    }
                }
                finally
                {
                    pCam.targetTexture = null;
                    RenderTexture.active = prevActive;
                    rtBust.Release();
                    rtSplash.Release();
                    UnityEngine.Object.DestroyImmediate(rtBust);
                    UnityEngine.Object.DestroyImmediate(rtSplash);
                    UnityEngine.Object.DestroyImmediate(fillLightGo);
                    UnityEngine.Object.DestroyImmediate(rimLightGo);
                    UnityEngine.Object.DestroyImmediate(studioCamGo);
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            // Configure all generated Portrait & Splash RGBA32 PNGs as crisp transparent Sprites & bind onto CharacterDefinitionSO!
            int boundCount = 0;
            Sprite ImportCutoutSprite(string pngAssetPath)
            {
                if (!File.Exists(Path.GetFullPath(pngAssetPath))) return null;
                AssetDatabase.ImportAsset(pngAssetPath, ImportAssetOptions.ForceSynchronousImport);
                var imp = AssetImporter.GetAtPath(pngAssetPath) as TextureImporter;
                if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled || !imp.alphaIsTransparency))
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Sprite>(pngAssetPath);
            }

            foreach (CharacterDefinitionSO c in allChars)
            {
                if (c == null) continue;
                Sprite bustSp   = ImportCutoutSprite($"{portraitDir}/Portrait_{c.CharacterId}.png");
                Sprite splashSp = ImportCutoutSprite($"{portraitDir}/Splash_{c.CharacterId}.png");
                if (bustSp != null)
                {
                    c.PortraitSprite = bustSp;
                    boundCount++;
                }
                if (splashSp != null)
                {
                    c.SplashCutoutSprite = splashSp;
                }
                EditorUtility.SetDirty(c);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[BeyondTheBlue] Generated & bound {boundCount}/{allChars.Count} RGBA32 Transparent Cutout Portraits + Half-Body Splashes!");
        }

        private static Material LoadOrCreateMaterial(string assetPath, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static Texture2D ConfigureSharedToonMap(string assetPath, bool isRamp)
        {
            if (!File.Exists(assetPath)) return null;
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.mipmapEnabled != !isRamp) { ti.mipmapEnabled = !isRamp; dirty = true; }
                if (ti.filterMode != (isRamp ? FilterMode.Bilinear : FilterMode.Bilinear)) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static UiThemeAssets BuildOrUpdateUiThemeAssets()
        {
            const string fontDir = "Assets/_Project/Art/Fonts";
            const string uiDir = "Assets/_Project/Art/UI";
            const string iconDir = uiDir + "/Icons";
            EnsureFolderPath(fontDir);
            EnsureFolderPath(uiDir);
            EnsureFolderPath(iconDir);

            TMP_FontAsset fallbackFont = TMP_Settings.defaultFontAsset != null
                ? TMP_Settings.defaultFontAsset
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            TMP_FontAsset displayFont   = BuildOrLoadTmpSdfFont($"{fontDir}/CinzelDecorative-Bold.ttf", $"{fontDir}/Font_CinzelDecorative_SDF.asset", fallbackFont);
            TMP_FontAsset subheaderFont = BuildOrLoadTmpSdfFont($"{fontDir}/Marcellus-Regular.ttf",     $"{fontDir}/Font_Marcellus_SDF.asset",        fallbackFont);
            TMP_FontAsset bodyFont      = BuildOrLoadTmpSdfFont($"{fontDir}/Poppins-SemiBold.ttf",      $"{fontDir}/Font_Poppins_SDF.asset",          fallbackFont);
            TMP_FontAsset numericFont   = BuildOrLoadTmpSdfFont($"{fontDir}/Rajdhani-Bold.ttf",         $"{fontDir}/Font_Rajdhani_SDF.asset",         fallbackFont);

            Shader glassShader = Shader.Find("BeyondTheBlue/UI/CelestialGlass");
            Material glassMat = null;
            if (glassShader != null)
            {
                glassMat = LoadOrCreateMaterial($"{uiDir}/Mat_UI_CelestialGlass.mat", glassShader);
                glassMat.SetColor("_TopGlassTint", new Color(0.04f, 0.09f, 0.20f, 1f));
                glassMat.SetColor("_BottomGlassTint", new Color(0.02f, 0.05f, 0.12f, 1f));
                glassMat.SetColor("_RimGoldColor", new Color(0.99f, 0.85f, 0.44f, 1f));
                glassMat.SetFloat("_RimIntensity", 0.13f);
                glassMat.SetFloat("_SheenSpeed", 0.35f);
                glassMat.SetFloat("_SheenIntensity", 0.09f);
                EditorUtility.SetDirty(glassMat);
            }

            Shader holoShader = Shader.Find("BeyondTheBlue/UI/HoloSplashCard");
            Material holoGoldMat = null;
            Material holoVioletMat = null;
            if (holoShader != null)
            {
                holoGoldMat = LoadOrCreateMaterial($"{uiDir}/Mat_UI_HoloGoldCard.mat", holoShader);
                holoGoldMat.SetColor("_FoilColorA", new Color(1.00f, 0.86f, 0.34f, 1f));
                holoGoldMat.SetColor("_FoilColorB", new Color(0.32f, 0.94f, 1.00f, 1f));
                holoGoldMat.SetFloat("_FoilStrength", 0.56f);
                holoGoldMat.SetFloat("_SweepSpeed", 0.90f);
                holoGoldMat.SetFloat("_SparkleDensity", 0.52f);
                EditorUtility.SetDirty(holoGoldMat);

                holoVioletMat = LoadOrCreateMaterial($"{uiDir}/Mat_UI_HoloVioletCard.mat", holoShader);
                holoVioletMat.SetColor("_FoilColorA", new Color(0.84f, 0.56f, 1.00f, 1f));
                holoVioletMat.SetColor("_FoilColorB", new Color(0.38f, 0.86f, 1.00f, 1f));
                holoVioletMat.SetFloat("_FoilStrength", 0.42f);
                holoVioletMat.SetFloat("_SweepSpeed", 0.72f);
                holoVioletMat.SetFloat("_SparkleDensity", 0.36f);
                EditorUtility.SetDirty(holoVioletMat);
            }

            Sprite panelSprite   = ConfigureUiSprite($"{iconDir}/UI_CelestialPanel_9Slice.png", new Vector4(24, 24, 24, 24));
            Sprite filigreeSprite = ConfigureUiSprite($"{iconDir}/UI_GoldFiligree_9Slice.png",   new Vector4(24, 24, 24, 24));
            Sprite iconRiftMist  = ConfigureUiSprite($"{iconDir}/Icon_Fruit_RiftMist.png",       Vector4.zero);
            Sprite iconPrism     = ConfigureUiSprite($"{iconDir}/Icon_Fruit_PrismShatter.png",   Vector4.zero);
            Sprite iconRaptor    = ConfigureUiSprite($"{iconDir}/Icon_Fruit_ObsidianRaptor.png", Vector4.zero);
            Sprite iconScroll    = ConfigureUiSprite($"{iconDir}/Icon_Scroll_HorizonMettle.png", Vector4.zero);

            UiThemeAssets theme = LoadOrCreateAsset<UiThemeAssets>($"{DataRoot}/BTB_UiThemeAssets.asset");
            theme.DisplayFont = displayFont ?? fallbackFont;
            theme.SubheaderFont = subheaderFont ?? bodyFont ?? fallbackFont;
            theme.BodyFont = bodyFont ?? fallbackFont;
            theme.NumericFont = numericFont ?? fallbackFont;
            theme.CelestialGlassMat = glassMat;
            theme.HoloGoldCardMat = holoGoldMat;
            theme.HoloVioletCardMat = holoVioletMat;
            theme.CelestialPanelSprite = panelSprite;
            theme.GoldFiligreeFrameSprite = filigreeSprite;
            theme.IconRiftMist = iconRiftMist;
            theme.IconPrismShatter = iconPrism;
            theme.IconObsidianRaptor = iconRaptor;
            theme.IconHorizonScroll = iconScroll;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BeyondTheBlue] Built Track 4 UiThemeAssets (Display={(theme.DisplayFont != null ? theme.DisplayFont.name : "null")}, Body={(theme.BodyFont != null ? theme.BodyFont.name : "null")}, Numeric={(theme.NumericFont != null ? theme.NumericFont.name : "null")})!");
            return theme;
        }

        private static TMP_FontAsset BuildOrLoadTmpSdfFont(string ttfPath, string assetPath, TMP_FontAsset fallback)
        {
            if (!File.Exists(ttfPath)) return fallback;
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null && existing.material != null && existing.atlasTexture != null)
            {
                if (fallback != null && (existing.fallbackFontAssetTable == null || !existing.fallbackFontAssetTable.Contains(fallback)))
                {
                    existing.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                AssetDatabase.ImportAsset(ttfPath, ImportAssetOptions.ForceSynchronousImport);
                sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            }
            if (sourceFont == null) return fallback;

            TMP_FontAsset sdf = TMP_FontAsset.CreateFontAsset(sourceFont, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (sdf == null) return fallback;

            sdf.name = Path.GetFileNameWithoutExtension(assetPath);
            if (sdf.atlasTexture != null) sdf.atlasTexture.name = sdf.name + " Atlas";
            if (sdf.material != null) sdf.material.name = sdf.name + " Material";
            if (fallback != null) sdf.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };

            // Pre-bake full printable ASCII + typographic punctuation into the atlas cleanly!
            const string preloadChars =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
                " !@#$%^&*()-_=+[]{}|;:'\",.<>?/`~\\•—–…";
            sdf.TryAddCharacters(preloadChars, out _);

            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(sdf, assetPath);
            if (sdf.material != null) AssetDatabase.AddObjectToAsset(sdf.material, sdf);
            if (sdf.atlasTexture != null) AssetDatabase.AddObjectToAsset(sdf.atlasTexture, sdf);
            EditorUtility.SetDirty(sdf);
            AssetDatabase.SaveAssets();
            return sdf;
        }

        private static Sprite ConfigureUiSprite(string assetPath, Vector4 border)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.spriteBorder != border) { ti.spriteBorder = border; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Mesh LoadVfxMeshAsset(string fbxPath)
        {
            if (!File.Exists(fbxPath)) return null;
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; dirty = true; }
                if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
                if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (subAssets != null)
            {
                foreach (UnityEngine.Object obj in subAssets)
                {
                    if (obj is Mesh m) return m;
                }
            }
            return null;
        }

        private static Texture2D ConfigureEnvTexture(string assetPath, bool isNormal, bool srgb, bool clampV, int maxSize, bool alphaTransparency = false, bool clampU = false)
        {
            if (!File.Exists(assetPath)) return null;
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                TextureImporterType targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != targetType) { ti.textureType = targetType; dirty = true; }
                if (!isNormal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; dirty = true; }
                TextureWrapMode wrapU = clampU ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (ti.wrapModeU != wrapU) { ti.wrapModeU = wrapU; dirty = true; }
                TextureWrapMode wrapV = clampV ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (ti.wrapModeV != wrapV) { ti.wrapModeV = wrapV; dirty = true; }
                if (ti.alphaIsTransparency != alphaTransparency) { ti.alphaIsTransparency = alphaTransparency; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed && (isNormal || !srgb))
                {
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    dirty = true;
                }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void ConfigureArchMaterial(
            Material mat, Texture2D baseTex, Texture2D normalTex, Texture2D maskTex,
            Color baseColor, float bumpScale, float metallicScale, float smoothnessScale,
            Color shadowTint, float shadowFloor, float mossStrength, float edgeWear,
            float rimStrength, float aerial, float heightFog,
            bool useArmPacking = false, float envReflect = 0.85f, float cullMode = 2f)
        {
            if (mat == null) return;
            if (baseTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (normalTex != null && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", normalTex);
            if (maskTex != null && mat.HasProperty("_MaskMap")) mat.SetTexture("_MaskMap", maskTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", cullMode);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            if (mat.HasProperty("_UseArmPacking")) mat.SetFloat("_UseArmPacking", useArmPacking ? 1f : 0f);
            if (mat.HasProperty("_MetallicScale")) mat.SetFloat("_MetallicScale", metallicScale);
            if (mat.HasProperty("_SmoothnessScale")) mat.SetFloat("_SmoothnessScale", smoothnessScale);
            if (mat.HasProperty("_EnvReflectStrength")) mat.SetFloat("_EnvReflectStrength", envReflect);
            if (mat.HasProperty("_ShadowTint")) mat.SetColor("_ShadowTint", shadowTint);
            if (mat.HasProperty("_ShadowFloor")) mat.SetFloat("_ShadowFloor", shadowFloor);
            if (mat.HasProperty("_MossStrength")) mat.SetFloat("_MossStrength", mossStrength);
            if (mat.HasProperty("_EdgeWearStrength")) mat.SetFloat("_EdgeWearStrength", edgeWear);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", rimStrength);
            if (mat.HasProperty("_AerialStrength")) mat.SetFloat("_AerialStrength", aerial);
            if (mat.HasProperty("_HeightFogStrength")) mat.SetFloat("_HeightFogStrength", heightFog);
            EditorUtility.SetDirty(mat);
        }

        private static Texture2D ConfigureHdriPanorama(string assetPath, int maxSize = 2048, bool isSrgb = false)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (ti.textureShape != TextureImporterShape.Texture2D) { ti.textureShape = TextureImporterShape.Texture2D; dirty = true; }
                if (ti.sRGBTexture != isSrgb) { ti.sRGBTexture = isSrgb; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                if (ti.wrapModeU != TextureWrapMode.Repeat) { ti.wrapModeU = TextureWrapMode.Repeat; dirty = true; }
                if (ti.wrapModeV != TextureWrapMode.Clamp) { ti.wrapModeV = TextureWrapMode.Clamp; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Cubemap ConfigureHdriCubemap(string assetPath, int maxSize = 512, bool isSrgb = false)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (ti.textureShape != TextureImporterShape.TextureCube) { ti.textureShape = TextureImporterShape.TextureCube; dirty = true; }
                if (ti.generateCubemap != TextureImporterGenerateCubemap.Cylindrical) { ti.generateCubemap = TextureImporterGenerateCubemap.Cylindrical; dirty = true; }
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                if (settings.cubemapConvolution != TextureImporterCubemapConvolution.Specular)
                {
                    settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
                    dirty = true;
                }
                if (!settings.seamlessCubemap)
                {
                    settings.seamlessCubemap = true;
                    dirty = true;
                }
                if (dirty) ti.SetTextureSettings(settings);
                if (ti.sRGBTexture != isSrgb) { ti.sRGBTexture = isSrgb; dirty = true; }
                if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Cubemap>(assetPath);
        }

        private static MeshRenderer AttachKatanaToRightHand(GameObject heroRoot, Animator anim, Shader toonShader)
        {
            const string katFbxPath = "Assets/_Project/Art/Weapons/Katana_GalePrism.fbx";
            const string katTexDir  = "Assets/_Project/Art/Weapons/GachaKatana_Textures";
            if (!File.Exists(katFbxPath) || anim == null || !anim.isHuman) return null;

            Texture2D bladeTex = ConfigureEnvTexture($"{katTexDir}/Katana_Blade_BaseMap.png", isNormal: false, srgb: true, clampV: true, maxSize: 512);
            Texture2D goldTex  = ConfigureEnvTexture($"{katTexDir}/Katana_Gold_BaseMap.png",  isNormal: false, srgb: true, clampV: true, maxSize: 512);
            Texture2D hiltTex  = ConfigureEnvTexture($"{katTexDir}/Katana_Hilt_BaseMap.png",  isNormal: false, srgb: true, clampV: true, maxSize: 512);

            Material MakeKatMat(string mName, Texture2D tex, float metal, float smooth, Color emisCol)
            {
                Material m = LoadOrCreateMaterial($"Assets/_Project/Art/Weapons/{mName}.mat", toonShader);
                if (tex != null) m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_UseORMMap", 0f);
                m.SetFloat("_UseILMMap", 0f);
                m.SetFloat("_BumpScale", 0f);
                m.SetFloat("_EnvReflectStrength", 1.35f);
                m.SetFloat("_MetallicOverride", metal);
                m.SetFloat("_SmoothnessOverride", smooth);
                m.SetFloat("_AmbientLift", 0.18f);
                m.SetFloat("_ShadowFloor", 0.28f);
                m.SetFloat("_OutlineWidth", 0.0014f);
                if (emisCol.maxColorComponent > 0.01f && tex != null)
                {
                    m.SetTexture("_EmissionMap", tex);
                    m.SetColor("_EmissionMapColor", emisCol);
                }
                else
                {
                    m.SetColor("_EmissionMapColor", Color.black);
                }
                EditorUtility.SetDirty(m);
                return m;
            }

            Material matBlade = MakeKatMat("Mat_Katana_Blade", bladeTex, 0.72f, 0.88f, new Color(0.18f, 0.75f, 1.15f, 1f));
            Material matGold  = MakeKatMat("Mat_Katana_Gold",  goldTex,  0.90f, 0.84f, Color.black);
            Material matHilt  = MakeKatMat("Mat_Katana_Hilt",  hiltTex,  0.08f, 0.42f, Color.black);

            var imp = AssetImporter.GetAtPath(katFbxPath) as ModelImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; dirty = true; }
                if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; dirty = true; }
                if (dirty) imp.SaveAndReimport();

                var remaps = new Dictionary<string, Material>
                {
                    { "Mat_Katana_Blade", matBlade },
                    { "Mat_Katana_Gold",  matGold  },
                    { "Mat_Katana_Hilt",  matHilt  },
                };
                var ext = imp.GetExternalObjectMap();
                bool remapDirty = false;
                foreach (var kv in remaps)
                {
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                    if (!ext.TryGetValue(id, out UnityEngine.Object cur) || cur != kv.Value)
                    {
                        imp.AddRemap(id, kv.Value);
                        remapDirty = true;
                    }
                }
                if (remapDirty) imp.SaveAndReimport();
            }

            Transform rh = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (rh == null) return null;
            Transform mp = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            Vector3 palmWorld = mp != null ? Vector3.Lerp(rh.position, mp.position, 0.65f) : rh.position + rh.right * 0.06f;

            var socketGo = new GameObject("WeaponSocket_RightHand");
            socketGo.transform.position = palmWorld;
            socketGo.transform.rotation = Quaternion.Euler(72f, 10f, -15f);
            socketGo.transform.SetParent(rh, worldPositionStays: true);

            GameObject katAsset = AssetDatabase.LoadAssetAtPath<GameObject>(katFbxPath);
            if (katAsset == null) return null;
            GameObject katInst = (GameObject)PrefabUtility.InstantiatePrefab(katAsset);
            katInst.name = "Katana_GalePrism";
            katInst.transform.SetParent(socketGo.transform, false);
            katInst.transform.localPosition = Vector3.zero;
            katInst.transform.localRotation = katAsset.transform.localRotation;
            katInst.transform.localScale = Vector3.one;

            return katInst.GetComponentInChildren<MeshRenderer>();
        }

        private static Texture2D EnsureRadialGlowTexture(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                const int sz = 64;
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                var cols = new Color[sz * sz];
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = (x + 0.5f) / sz * 2f - 1f;
                        float dy = (y + 0.5f) / sz * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float body = Mathf.Clamp01(1f - Mathf.SmoothStep(0.15f, 0.95f, d));
                        float core = Mathf.Clamp01(1f - Mathf.SmoothStep(0.0f, 0.42f, d));
                        cols[y * sz + x] = new Color(body, core, body, body);
                    }
                }
                tex.SetPixels(cols);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }
            return ConfigureEnvTexture(assetPath, isNormal: false, srgb: false, clampV: true, maxSize: 64, alphaTransparency: true);
        }

        private static void CreateAmbientSunMotes(Transform parent, Shader vfxShader)
        {
            var go = new GameObject("Ambient_GoldenSunMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 3.2f, 2.2f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.94f, 0.72f, 0.82f),
                new Color(0.80f, 0.96f, 1.00f, 0.70f));
            main.maxParticles = 85;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(16f, 5.5f, 14f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            vel.y = new ParticleSystem.MinMaxCurve(0.06f, 0.24f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.10f, 0.18f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            Texture2D glowTex = EnsureRadialGlowTexture("Assets/_Project/Art/Environment/Textures/SunMote_RadialGlow.png");
            var psr = go.GetComponent<ParticleSystemRenderer>();
            Material moteMat = LoadOrCreateMaterial("Assets/_Project/Art/Environment/Mat_SunMote.mat", vfxShader);
            if (glowTex != null && moteMat.HasProperty("_MainTex")) moteMat.SetTexture("_MainTex", glowTex);
            if (moteMat.HasProperty("_RimDarkColor")) moteMat.SetColor("_RimDarkColor", new Color(0.95f, 0.78f, 0.32f, 1f));
            if (moteMat.HasProperty("_OuterColor")) moteMat.SetColor("_OuterColor", new Color(1.55f, 1.38f, 0.78f, 1f));
            if (moteMat.HasProperty("_CoreColor")) moteMat.SetColor("_CoreColor", new Color(2.20f, 2.05f, 1.65f, 1f));
            if (moteMat.HasProperty("_Alpha")) moteMat.SetFloat("_Alpha", 0.78f);
            EditorUtility.SetDirty(moteMat);
            psr.sharedMaterial = moteMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
        }

        private static GameObject CreateFloorReticleRing(
            Transform parent, string name, string sizeSuffix,
            float innerRadius, float outerRadius, float yOffset,
            Shader ringShader, Color rimCol, Color outerCol, Color coreCol, float alpha)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, yOffset, 0f);

            const int segs = 44;
            var verts = new Vector3[segs * 2];
            var uvs = new Vector2[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (Mathf.PI * 2f * i) / segs;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2]     = new Vector3(c * innerRadius, 0f, s * innerRadius);
                verts[i * 2 + 1] = new Vector3(c * outerRadius, 0f, s * outerRadius);
                uvs[i * 2]       = new Vector2((float)i / segs, 0f);
                uvs[i * 2 + 1]   = new Vector2((float)i / segs, 1f);

                int next = (i + 1) % segs;
                int t = i * 6;
                tris[t]     = i * 2;
                tris[t + 1] = next * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = next * 2;
                tris[t + 5] = next * 2 + 1;
            }

            string meshPath = $"{DataRoot}/Mesh_{name}_{sizeSuffix}.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = $"Mesh_{name}_{sizeSuffix}" };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;

            Material mat = LoadOrCreateMaterial($"{DataRoot}/Mat_{name}.mat", ringShader);
            if (mat.HasProperty("_RimDarkColor")) mat.SetColor("_RimDarkColor", rimCol);
            if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outerCol);
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreCol);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            if (mat.HasProperty("_UseSweep")) mat.SetFloat("_UseSweep", 0f);
            EditorUtility.SetDirty(mat);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static GameObject InstantiateEnvMesh(string fbxPath, string name, Transform parent, Vector3 pos, Vector3 scale, Dictionary<string, Material> materialRemaps, Quaternion? worldRot = null, bool applyImporterRemap = true)
        {
            if (!File.Exists(fbxPath)) return null;
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null)
            {
                bool dirty = false;
                // ImportStandard + exact named AddRemap binds EVERY submesh by Blender material name (100% immune to submesh reordering!)
                if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
                {
                    imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    dirty = true;
                }
                if (imp.importNormals != ModelImporterNormals.Import)
                {
                    imp.importNormals = ModelImporterNormals.Import;
                    dirty = true;
                }
                if (imp.importTangents != ModelImporterTangents.CalculateMikk)
                {
                    imp.importTangents = ModelImporterTangents.CalculateMikk;
                    dirty = true;
                }
                if (dirty) imp.SaveAndReimport();

                // Bind ONLY base material remaps on the FBX importer; per-instance variants (Sakura trees, Luxurious Chest,
                // Distant Islets) pass applyImporterRemap: false so SaveAndReimport NEVER resets already-placed PrefabInstances!
                if (applyImporterRemap && materialRemaps != null)
                {
                    var embeddedMatNames = new HashSet<string>();
                    foreach (UnityEngine.Object sub in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                    {
                        if (sub is Material subMat && !string.IsNullOrEmpty(subMat.name))
                            embeddedMatNames.Add(subMat.name);
                    }
                    var existingMap = imp.GetExternalObjectMap();
                    bool remapDirty = false;
                    foreach (var kv in materialRemaps)
                    {
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
                        bool belongsToFbx = embeddedMatNames.Contains(kv.Key) || existingMap.ContainsKey(id);
                        if (belongsToFbx && (!existingMap.TryGetValue(id, out UnityEngine.Object cur) || cur != kv.Value))
                        {
                            imp.AddRemap(id, kv.Value);
                            remapDirty = true;
                        }
                    }
                    if (remapDirty) imp.SaveAndReimport();
                }
            }

            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.name = name;
            Quaternion fbxRot = asset.transform.localRotation;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = worldRot.HasValue ? worldRot.Value * fbxRot : fbxRot;
            inst.transform.localScale = scale;

            // Also enforce per-instance remaps cleanly across ALL child renderers (supports multi-part FBXs like SanctuaryTree_Anime & DistantSkyIslet)!
            if (materialRemaps != null)
            {
                foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>())
                {
                    if (mr == null || mr.sharedMaterials == null || mr.sharedMaterials.Length == 0) continue;
                    Material[] cur = mr.sharedMaterials;
                    Material[] updated = new Material[cur.Length];
                    bool changed = false;
                    for (int i = 0; i < cur.Length; i++)
                    {
                        Material m = cur[i];
                        if (m != null && materialRemaps.TryGetValue(m.name, out Material overrideMat) && overrideMat != m)
                        {
                            updated[i] = overrideMat;
                            changed = true;
                        }
                        else
                        {
                            updated[i] = m;
                        }
                    }
                    if (changed) mr.sharedMaterials = updated;
                }
            }
            return inst;
        }

        private static Transform CreateSpawnMarker(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            return go.transform;
        }

        private static void ApplySceneMaterial(GameObject go, Shader lit, Color baseColor, Color emission)
        {
            string matPath = $"Assets/_Project/Data/Mat_{go.name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetColor("_BaseColor", baseColor);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
#endif
