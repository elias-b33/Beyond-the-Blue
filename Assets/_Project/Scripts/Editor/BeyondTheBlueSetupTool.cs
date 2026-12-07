#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.Story;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BeyondTheBlue.Editor
{
    /// <summary>
    /// One-click & batchmode project generator for Beyond the Blue (Step 0 Prototype).
    /// Creates all starter ScriptableObjects, builds Step0_SkyArena.unity, and runs math/gacha self-tests.
    /// </summary>
    public static class BeyondTheBlueSetupTool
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
                battle.SetupEditorPreviewSnapshot(temperTier: 0, addEchoMark: true);
                hud.InitializeForPreviewCapture();

                CaptureCanvasView(cam, hud.HudCanvas, 1024, 458, Path.Combine(outDir, "hud_preview_1024x458.png"));
                CaptureCanvasView(cam, hud.HudCanvas, 1280, 720, Path.Combine(outDir, "hud_preview_1280x720.png"));

                battle.SetupEditorPreviewSnapshot(temperTier: 2, addEchoMark: true);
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
                        // BakeMesh computes the exact Play-Mode skinned mesh synchronously so we visually verify real fingers & grip!
                        var smr = kael.InstanceRoot.GetComponentInChildren<SkinnedMeshRenderer>();
                        GameObject bakedGo = null;
                        Mesh bakedMesh = null;
                        bool prevSmrEnabled = smr != null && smr.enabled;
                        try
                        {
                            if (smr != null)
                            {
                                bakedMesh = new Mesh();
                                smr.BakeMesh(bakedMesh, true);
                                bakedGo = new GameObject("TempBakedKaelPreview", typeof(MeshFilter), typeof(MeshRenderer));
                                bakedGo.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                                bakedGo.GetComponent<MeshFilter>().sharedMesh = bakedMesh;
                                bakedGo.GetComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                                smr.enabled = false;
                            }
                            renderFn();
                        }
                        finally
                        {
                            if (smr != null) smr.enabled = prevSmrEnabled;
                            if (bakedGo != null) UnityEngine.Object.DestroyImmediate(bakedGo);
                            if (bakedMesh != null) UnityEngine.Object.DestroyImmediate(bakedMesh);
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
                            var s = u.InstanceRoot.GetComponentInChildren<SkinnedMeshRenderer>();
                            if (an != null && an.runtimeAnimatorController != null)
                            {
                                an.enabled = true;
                                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                                an.Rebind();
                                an.Play("Idle", 0, 0.22f);
                                an.Update(0f);
                                an.Update(0.016f);
                            }
                            if (s != null)
                            {
                                var bm = new Mesh();
                                s.BakeMesh(bm, true);
                                var bg = new GameObject("TempBakedUnit_" + u.DisplayName, typeof(MeshFilter), typeof(MeshRenderer));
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

                        // Beat 1: Decree Callout + Cut-In Banner + Golden Halo + Decree Domain Dim + Dutch Angle!
                        kael.Visuals?.SetActiveTurnHighlight(false);
                        atmoUlt?.SetDecreeDomainDim(0.88f);
                        atmoUlt?.SetKeystoneColor(new Color(3.4f, 1.85f, 0.35f, 1f));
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
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "ult_beat2_apex.png"));
                        });

                        // Beat 3: Gatebreaker Plunge Impact + Giant Vertical Sky-Cleaving Golden Crescent Wave!
                        kael.InstanceRoot.transform.position = uStrike;
                        vfxUlt.ClearAllActive();
                        vfxUlt.SpawnGatebreakerSkyCleave(bPos, uFwd);
                        vfxUlt.FreezeActiveAtPeakForPreview();
                        PoseAndRender("Cast_UltimatePose", 112f / 186f, () =>
                        {
                            cam.fieldOfView = 50f;
                            cam.transform.position = bPos - uFwd * 5.2f + uRight * 2.4f + Vector3.up * 2.25f;
                            cam.transform.LookAt(bPos + Vector3.up * 1.25f);
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "ult_beat3_impact.png"));
                        });

                        // Restore everything cleanly!
                        kael.InstanceRoot.transform.position = kHome;
                        kael.Visuals?.SetActiveTurnHighlight(true);
                        vfxUlt.ClearAllActive();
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

                            // Milestone 3A verification: clean sunlit sanctuary & Decree Domain dimmed sky comparison!
                            hud.HudCanvas.gameObject.SetActive(false);
                            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "arena_m3a_daylight.png"));
                            var atmo = UnityEngine.Object.FindAnyObjectByType<SkyArenaAtmosphereController>();
                            if (atmo != null)
                            {
                                atmo.SetDecreeDomainDim(0.88f);
                                CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "arena_m3a_domain.png"));
                                atmo.SetDecreeDomainDim(0f);
                            }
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
                        var s = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                        if (an != null && an.runtimeAnimatorController != null)
                        {
                            an.enabled = true;
                            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                            an.Rebind();
                            an.Play("Idle", 0, 0.22f);
                            an.Update(0f);
                            an.Update(0.016f);
                        }
                        if (s != null)
                        {
                            var bm = new Mesh();
                            s.BakeMesh(bm, true);
                            var bg = new GameObject("TempBakedHub_" + rig.name, typeof(MeshFilter), typeof(MeshRenderer));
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

                    // 2. Squad & Driftfruit Loadout Screen (select Slot 0 Ren Vance to verify all Driftfruit cards!)
                    atmoHub?.SetDecreeDomainDim(0.18f);
                    hubCtrl.ShowPreviewView(SkyHubView.SquadLoadout, previewSlot: 0);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "hub_m4_squad_loadout.png"));

                    foreach (var hb in hubBaked)
                    {
                        if (hb.smr != null) hb.smr.enabled = true;
                        if (hb.bakedGo != null) UnityEngine.Object.DestroyImmediate(hb.bakedGo);
                        if (hb.bakedMesh != null) UnityEngine.Object.DestroyImmediate(hb.bakedMesh);
                    }

                    // 3. Horizon Gate Banner View (framing the live 3D Meridian Gate!)
                    battle.SetHubSquadVisible(false);
                    Vector3 gateC = atmoHub != null ? atmoHub.GetMeridianGateCenter() : new Vector3(0f, 5.4f, 7.2f);
                    atmoHub?.SetDecreeDomainDim(0.28f);
                    atmoHub?.ResetKeystoneColor();
                    cam.fieldOfView = 50f;
                    cam.transform.position = new Vector3(0.0f, 2.45f, -5.8f);
                    cam.transform.LookAt(gateC - Vector3.up * 0.65f);
                    hubCtrl.ShowPreviewView(SkyHubView.HorizonGate);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "hub_m4_horizon_gate.png"));

                    // 4. 3D Meridian Gate Pull Ritual Beat 3 — 5-Star DOUBLE MIRACLE UNBITTEN SLASH!
                    PullRitualDirector.SetupFrozenFiveStarSlashPreview(cam, atmoHub, vfxHub);
                    hubCtrl.ShowPreviewView(SkyHubView.PullRitual);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "ritual_m4_5star_slash.png"));

                    // 5. 10-Pull Results Showcase Grid over starry Meridian Gate!
                    vfxHub.ClearAllActive();
                    atmoHub?.SetDecreeDomainDim(0.62f);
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
                    hubCtrl.ShowPreviewView(SkyHubView.PullResults, sample10Pull);
                    CaptureCanvasView(cam, hubCtrl.HubCanvas, 1280, 720, Path.Combine(outDir, "ritual_m4_results.png"));

                    // ===== MILESTONE 5 GPU VERIFICATION: CHRONICLE & DREAMS + PORTRAIT DIALOGUE + NYX VALEN 3D RIG =====
                    // 6. Chronicle & Hero Dream Vignettes (showing all 4 URP Bust Portraits!)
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
                            var s = rig.GetComponentInChildren<SkinnedMeshRenderer>();
                            if (an != null && an.runtimeAnimatorController != null)
                            {
                                an.enabled = true;
                                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                                an.Rebind();
                                an.Play("Idle", 0, 0.22f);
                                an.Update(0f);
                                an.Update(0.016f);
                            }
                            if (s != null)
                            {
                                var bm = new Mesh();
                                s.BakeMesh(bm, true);
                                var bg = new GameObject("TempBakedNyx_" + rig.name, typeof(MeshFilter), typeof(MeshRenderer));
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

                    // Clean restore!
                    atmoHub?.SetDecreeDomainDim(0f);
                    atmoHub?.ResetKeystoneColor();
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

        private static void CaptureCanvasView(Camera cam, Canvas canvas, int width, int height, string filePath)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            RenderMode prevMode = canvas.renderMode;
            Camera prevCam = canvas.worldCamera;
            float prevPlane = canvas.planeDistance;

            try
            {
                cam.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 0.15f;

                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler != null)
                {
                    scaler.enabled = false;
                    scaler.enabled = true;
                }
                Canvas.ForceUpdateCanvases();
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
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevPlane;
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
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

            // Directional Sun (Warm High-Blue Daylight + Soft Shadows + URP Light Data)
            var sunGo = new GameObject("SunLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.48f;
            sun.color = new Color(1.0f, 0.96f, 0.89f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.58f;
            sunGo.AddComponent<UniversalAdditionalLightData>();
            sunGo.transform.rotation = Quaternion.Euler(38f, -28f, 0f);

            // Subtle High-Blue Sky Hemisphere Ambient Lighting
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.78f, 1.00f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.78f, 0.92f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.42f, 0.56f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.66f, 0.86f, 1.00f);
            RenderSettings.fogDensity = 0.0055f;

            // Milestone 3A Environment Materials (Custom URP Sky Dome, Cloud Sea, SkyStone Arena, Marble, Gold, Crystal)
            const string envDir = "Assets/_Project/Art/Environment";
            EnsureFolderPath(envDir);

            Shader skyShader = Shader.Find("BeyondTheBlue/AnimeSkyDome");
            Material skyMat = LoadOrCreateMaterial($"{envDir}/Mat_AnimeSkyDome.mat", skyShader ?? unlit);
            if (skyShader != null)
            {
                skyMat.SetVector("_SunDirection", -sunGo.transform.forward);
                skyMat.SetFloat("_DomainDim", 0f);
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            Shader cloudShader = Shader.Find("BeyondTheBlue/StylizedCloudSea");
            Material cloudMat = LoadOrCreateMaterial($"{envDir}/Mat_StylizedCloudSea.mat", cloudShader ?? lit);
            if (cloudShader != null)
            {
                cloudMat.SetFloat("_DomainDim", 0f);
                EditorUtility.SetDirty(cloudMat);
            }

            Shader arenaShader = Shader.Find("BeyondTheBlue/SkyStoneArena");
            Material arenaDeckMat = LoadOrCreateMaterial($"{envDir}/Mat_SkyStoneArena.mat", arenaShader ?? lit);
            EditorUtility.SetDirty(arenaDeckMat);

            Material marbleMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Marble.mat", lit);
            if (marbleMat.HasProperty("_BaseColor")) marbleMat.SetColor("_BaseColor", new Color(0.84f, 0.88f, 0.94f));
            if (marbleMat.HasProperty("_Smoothness")) marbleMat.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(marbleMat);

            Material goldMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Gold.mat", lit);
            if (goldMat.HasProperty("_BaseColor")) goldMat.SetColor("_BaseColor", new Color(0.95f, 0.76f, 0.30f));
            if (goldMat.HasProperty("_Metallic")) goldMat.SetFloat("_Metallic", 0.72f);
            if (goldMat.HasProperty("_Smoothness")) goldMat.SetFloat("_Smoothness", 0.68f);
            EditorUtility.SetDirty(goldMat);

            Material crystalMat = LoadOrCreateMaterial($"{envDir}/Mat_Sanctuary_Crystal.mat", unlit);
            if (crystalMat.HasProperty("_BaseColor")) crystalMat.SetColor("_BaseColor", new Color(0.28f, 1.85f, 2.55f, 1f));
            EditorUtility.SetDirty(crystalMat);

            Material distantIsleMat = LoadOrCreateMaterial($"{envDir}/Mat_DistantSkyIslet.mat", lit);
            if (distantIsleMat.HasProperty("_BaseColor")) distantIsleMat.SetColor("_BaseColor", new Color(0.56f, 0.70f, 0.86f));
            if (distantIsleMat.HasProperty("_Smoothness")) distantIsleMat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(distantIsleMat);

            // Sky Camera + URP Camera Data (Post-Processing + FXAA enabled!) + BattleCameraController
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = skyShader != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.26f, 0.62f, 0.95f);
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 260f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0.3f, 3.6f, -9.2f);
            camGo.transform.LookAt(new Vector3(0f, 1.9f, 2.2f));
            BattleCameraController camCtrl = camGo.AddComponent<BattleCameraController>();

            // URP Global Post-Processing Volume (Subtle Anime Bloom + ACES Tonemapping + Crisp Daylight Grading!)
            var volGo = new GameObject("GlobalPostProcessVolume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            VolumeProfile profile = LoadOrCreateAsset<VolumeProfile>($"{DataRoot}/SkyArena_VolumeProfile.asset");
            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true; bloom.scatter.value = 0.64f;

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.overrideState = true; tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true; colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true; colorAdj.contrast.value = 8f;
            colorAdj.saturation.overrideState = true; colorAdj.saturation.value = 14f;
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;

            // Floating High-Blue Sky Sanctuary Environment Root
            var envRoot = new GameObject("Environment_HighBlueSkyIsland");
            var floaters = new List<Transform>();

            // 1. Sculpted Sky-Island Arena Plinth (with procedural engraved brass Meridian Compass shader!)
            GameObject plinth = InstantiateEnvMesh($"{envDir}/SkySanctuary_Plinth.fbx", "SkySanctuary_Plinth", envRoot.transform,
                Vector3.zero, Vector3.one, new[] { arenaDeckMat, marbleMat, goldMat });
            if (plinth == null)
            {
                GameObject island = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                island.name = "SkyIsland_Deck";
                island.transform.SetParent(envRoot.transform);
                island.transform.position = new Vector3(0f, -0.5f, 0.5f);
                island.transform.localScale = new Vector3(15.6f, 0.5f, 15.6f);
                island.GetComponent<Renderer>().sharedMaterial = arenaDeckMat;
            }

            // 2. Monumental Meridian Gate Archway + Glowing Floating Keystone Crystal (framed cleanly inside Battle Camera!)
            InstantiateEnvMesh($"{envDir}/MeridianGate_Arch.fbx", "MeridianGate_Arch", envRoot.transform,
                Vector3.zero, new Vector3(0.88f, 0.72f, 0.88f), new[] { marbleMat, goldMat });
            GameObject keystone = InstantiateEnvMesh($"{envDir}/MeridianGate_Keystone.fbx", "MeridianGate_Keystone", envRoot.transform,
                Vector3.zero, new Vector3(0.88f, 0.72f, 0.88f), new[] { crystalMat });
            Renderer keystoneRenderer = keystone != null ? keystone.GetComponentInChildren<Renderer>() : null;
            if (keystone != null) floaters.Add(keystone.transform);

            // 3. Four Perimeter Floating Sky-Crystal Braziers
            Vector3[] brazierPositions =
            {
                new Vector3(-6.4f, 1.9f, -1.8f),
                new Vector3(6.4f, 1.9f, -1.8f),
                new Vector3(-6.8f, 2.6f, 4.6f),
                new Vector3(6.8f, 2.6f, 4.6f)
            };
            for (int b = 0; b < brazierPositions.Length; b++)
            {
                GameObject br = InstantiateEnvMesh($"{envDir}/SkyBrazier_Crystal.fbx", $"SkyBrazier_{b}", envRoot.transform,
                    brazierPositions[b], Vector3.one, new[] { marbleMat, goldMat, crystalMat });
                if (br != null) floaters.Add(br.transform);
            }

            // 4. Three Distant Ethereal Floating Sky-Islets framing left/right horizon (leaving center Gate opening clean!)
            (Vector3 pos, Vector3 scale)[] distantIslets =
            {
                (new Vector3(-36f, 1.5f, 48f), new Vector3(1.6f, 1.6f, 1.6f)),
                (new Vector3(40f, 4.2f, 56f), new Vector3(1.9f, 1.9f, 1.9f)),
                (new Vector3(-24f, 9.5f, 82f), new Vector3(2.4f, 2.4f, 2.4f))
            };
            for (int k = 0; k < distantIslets.Length; k++)
            {
                GameObject isl = InstantiateEnvMesh($"{envDir}/DistantSkyIslet.fbx", $"DistantSkyIslet_{k}", envRoot.transform,
                    distantIslets[k].pos, distantIslets[k].scale, new[] { distantIsleMat, marbleMat });
                if (isl != null) floaters.Add(isl.transform);
            }

            // 5. Endless Scrolling Stylized Cloud Sea Below the Sanctuary
            GameObject clouds = GameObject.CreatePrimitive(PrimitiveType.Plane);
            UnityEngine.Object.DestroyImmediate(clouds.GetComponent<Collider>());
            clouds.name = "HighBlue_CloudSea";
            clouds.transform.SetParent(envRoot.transform);
            clouds.transform.position = new Vector3(0f, -5.8f, 10f);
            clouds.transform.localScale = new Vector3(26f, 1f, 26f);
            clouds.GetComponent<Renderer>().sharedMaterial = cloudMat;

            // Wire Atmosphere Controller (drives floating braziers, Ultimate Decree Domain dim, and Gate Pull Ritual glow!)
            var atmoCtrl = envRoot.AddComponent<SkyArenaAtmosphereController>();
            atmoCtrl.Configure(sun, skyMat, cloudMat, keystoneRenderer, floaters);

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
                CreateSpawnMarker(spawnsRoot.transform, "EnemySpawn_Boss", new Vector3(0.0f, 0f, 3.4f))
            };

            // Battle Manager + Step 0 HUD + Milestone 4 Sky Sanctuary Hub + Milestone 5 Act 0 Story Overlay!
            var battleGo = new GameObject("BattleSystem");
            CombatStateMachine sm = battleGo.AddComponent<CombatStateMachine>();
            sm.ConfigureEncounter(players, startingFruits, enemies, testFruits, pSpawns, eSpawns, camCtrl, autoStartOnPlay: false);

            // Serialize direct Shader reference onto CombatVfxController so standalone Player Builds NEVER strip BTB_LuminousVFX!
            CombatVfxController vfxCtrl = battleGo.AddComponent<CombatVfxController>();
            vfxCtrl.ConfigureShader(Shader.Find("BeyondTheBlue/LuminousVFX"));

            Step0BattleHUD hud = battleGo.AddComponent<Step0BattleHUD>();
            hud.Configure(sm, banner);

            battleGo.AddComponent<PullRitualDirector>();
            battleGo.AddComponent<StoryDialogueOverlay>();
            SkyHubController hub = battleGo.AddComponent<SkyHubController>();
            hub.Configure(sm, hud, camCtrl, atmoCtrl, banner, allPlayableHeroes, testFruits, allStoryChars);

            // Auto-capture crisp 512x512 URP Toon Bust Portraits when GPU is available (or bind existing committed Sprites)!
            GenerateAndBindCharacterBustPortraits(allStoryChars);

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

            if (baseTex != null) toonMat.SetTexture("_BaseMap", baseTex);
            if (normTex != null) toonMat.SetTexture("_BumpMap", normTex);
            if (ormTex != null) toonMat.SetTexture("_ORMMap", ormTex);
            toonMat.SetFloat("_BumpScale", 0.08f);
            toonMat.SetFloat("_AmbientLift", 0.34f);
            toonMat.SetColor("_ShadowColor", new Color(0.84f, 0.72f, 0.78f, 1f));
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

            // Add TemperAura + TurnRing rings cleanly under root
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            GameObject temperAura = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(temperAura.GetComponent<Collider>());
            temperAura.name = "TemperAura";
            temperAura.transform.SetParent(tempRoot.transform, false);
            temperAura.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            temperAura.transform.localScale = new Vector3(1.55f, 0.03f, 1.55f);
            ApplySceneMaterial(temperAura, lit, new Color(1.0f, 0.65f, 0.12f), new Color(1.0f, 0.55f, 0.10f) * 2.2f);
            temperAura.SetActive(false);

            GameObject turnRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(turnRing.GetComponent<Collider>());
            turnRing.name = "TurnRing";
            turnRing.transform.SetParent(tempRoot.transform, false);
            turnRing.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            turnRing.transform.localScale = new Vector3(1.35f, 0.02f, 1.35f);
            ApplySceneMaterial(turnRing, lit, new Color(0.25f, 0.92f, 1.0f), new Color(0.15f, 0.85f, 1.0f) * 1.5f);
            turnRing.SetActive(false);

            UnitVisualController visuals = tempRoot.AddComponent<UnitVisualController>();
            Animator anim = tempRoot.GetComponentInChildren<Animator>();
            Transform headBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : tempRoot.transform;
            Transform chestBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.UpperChest) : tempRoot.transform;
            Transform handBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : tempRoot.transform;

            // Attach Kael's 3D Null-Brine Halberd cleanly in Unity T-pose world space (eliminates Blender->Unity axis flips!)
            MeshRenderer halberdRenderer = AttachNullBrineHalberd(tempRoot, anim, toon);

            visuals.ConfigurePrototypeParts(smr, halberdRenderer, null, null, temperAura, turnRing, headBone, chestBone, handBone);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            Debug.Log("[BeyondTheBlue] Built Humanoid Prefab_SoraiaKael with Null-Brine Halberd, BTB_AnimeToon shader & AC_CombatMaster!");
            return savedPrefab;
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
            string texPath = $"{charDir}/{assetName}_BaseMap.png";
            string toonMatPath = $"{charDir}/Mat_{assetName}_Toon.mat";
            string glowMatPath = $"{charDir}/Mat_{assetName}_Glow.mat";
            string prefabPath = $"Assets/_Project/Prefabs/{prefabName}.prefab";

            if (!File.Exists(fbxPath)) return null;

            var modelImp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (modelImp != null && (modelImp.animationType != ModelImporterAnimationType.Human || modelImp.materialImportMode != ModelImporterMaterialImportMode.None))
            {
                modelImp.animationType = ModelImporterAnimationType.Human;
                modelImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImp.materialImportMode = ModelImporterMaterialImportMode.None;
                modelImp.SaveAndReimport();
            }

            Shader toon = Shader.Find("BeyondTheBlue/AnimeToon") ?? Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material toonMat = LoadOrCreateMaterial(toonMatPath, toon);
            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (baseTex != null) toonMat.SetTexture("_BaseMap", baseTex);
            toonMat.SetFloat("_BumpScale", 0f);
            toonMat.SetFloat("_AmbientLift", 0.36f);
            toonMat.SetFloat("_SpecIntensity", 0.62f);
            toonMat.SetFloat("_OutlineWidth", addPhaseShell ? 0.0038f : 0.0028f);
            toonMat.SetFloat("_UseBakedSmoothNormals", 1f);
            toonMat.SetColor("_ShadowColor", new Color(0.76f, 0.74f, 0.84f, 1f));
            EditorUtility.SetDirty(toonMat);

            Material glowMat = LoadOrCreateMaterial(glowMatPath, unlit);
            if (glowMat.HasProperty("_BaseColor")) glowMat.SetColor("_BaseColor", hdrGlowColor);
            EditorUtility.SetDirty(glowMat);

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

            SkinnedMeshRenderer smr = tempRoot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                smr.sharedMaterials = new[] { toonMat, glowMat };
                smr.updateWhenOffscreen = true;
            }

            // Add Swirling URP Rift-Mist Phase Veil Shell for Boss Warden Veyr!
            GameObject phaseShell = null;
            if (addPhaseShell)
            {
                phaseShell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(phaseShell.GetComponent<Collider>());
                phaseShell.name = "PhaseVeil_RiftMistShell";
                phaseShell.transform.SetParent(tempRoot.transform, false);
                phaseShell.transform.localPosition = new Vector3(0f, 1.28f, 0f);
                phaseShell.transform.localScale = new Vector3(2.15f, 2.68f, 2.15f);

                Shader veilShader = Shader.Find("BeyondTheBlue/PhaseVeilMist") ?? unlit;
                Material veilMat = LoadOrCreateMaterial($"{charDir}/Mat_{assetName}_PhaseVeil.mat", veilShader);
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

            // Add TemperAura + TurnRing rings cleanly under root
            GameObject temperAura = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(temperAura.GetComponent<Collider>());
            temperAura.name = "TemperAura";
            temperAura.transform.SetParent(tempRoot.transform, false);
            temperAura.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            temperAura.transform.localScale = new Vector3(addPhaseShell ? 2.1f : 1.45f, 0.03f, addPhaseShell ? 2.1f : 1.45f);
            ApplySceneMaterial(temperAura, lit, new Color(1.0f, 0.65f, 0.12f), new Color(1.0f, 0.55f, 0.10f) * 2.2f);
            temperAura.SetActive(false);

            GameObject turnRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(turnRing.GetComponent<Collider>());
            turnRing.name = "TurnRing";
            turnRing.transform.SetParent(tempRoot.transform, false);
            turnRing.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            turnRing.transform.localScale = new Vector3(addPhaseShell ? 1.85f : 1.30f, 0.02f, addPhaseShell ? 1.85f : 1.30f);
            ApplySceneMaterial(turnRing, lit, new Color(0.25f, 0.92f, 1.0f), new Color(0.15f, 0.85f, 1.0f) * 1.5f);
            turnRing.SetActive(false);

            UnitVisualController visuals = tempRoot.AddComponent<UnitVisualController>();
            bool hasHumanAvatar = anim != null && anim.avatar != null && anim.avatar.isHuman;
            Transform headBone = hasHumanAvatar ? anim.GetBoneTransform(HumanBodyBones.Head) : tempRoot.transform;
            Transform chestBone = hasHumanAvatar ? anim.GetBoneTransform(HumanBodyBones.UpperChest) : tempRoot.transform;
            Transform handBone = hasHumanAvatar ? anim.GetBoneTransform(HumanBodyBones.RightHand) : tempRoot.transform;
            visuals.ConfigurePrototypeParts(smr, null, phaseShell, shiftWings, temperAura, turnRing, headBone, chestBone, handBone);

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
            if (hTex != null) metalMat.SetTexture("_BaseMap", hTex);
            metalMat.SetFloat("_BumpScale", 0.0f);
            metalMat.SetFloat("_AmbientLift", 0.36f);
            metalMat.SetFloat("_SpecIntensity", 0.72f);
            metalMat.SetFloat("_OutlineWidth", 0.0026f);
            metalMat.SetFloat("_UseBakedSmoothNormals", 1f);
            metalMat.SetColor("_ShadowColor", new Color(0.76f, 0.74f, 0.84f, 1f));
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
                pCam.nearClipPlane = 0.05f;
                pCam.farClipPlane = 30f;
                var camData = studioCamGo.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

                var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
                rt.Create();
                RenderTexture prevActive = RenderTexture.active;

                try
                {
                    Vector3 stageOrigin = new Vector3(180f, 0f, 0f);
                    foreach (CharacterDefinitionSO c in allChars)
                    {
                        if (c == null || c.CharacterPrefab == null) continue;
                        string fileName = $"Portrait_{c.CharacterId}.png";
                        string absPngPath = Path.Combine(absDir, fileName);

                        // Instantiate facing -Z so High-Blue directional Sun illuminates front-3/4 cleanly!
                        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(c.CharacterPrefab);
                        inst.transform.SetPositionAndRotation(stageOrigin, Quaternion.Euler(0f, 180f, 0f));

                        // Disable PhaseVeil translucent sphere during boss portrait capture so Veyr's horned helm & cyan visor shine crisply!
                        Transform veilTr = inst.transform.Find("PhaseVeil_RiftMistShell");
                        if (veilTr != null) veilTr.gameObject.SetActive(false);

                        var an = inst.GetComponentInChildren<Animator>();
                        var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                        GameObject bakedGo = null;
                        Mesh bakedMesh = null;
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
                            }

                            Bounds b = new Bounds(stageOrigin + Vector3.up * 1.1f, new Vector3(0.8f, 1.8f, 0.8f));
                            if (smr != null)
                            {
                                bakedMesh = new Mesh();
                                smr.BakeMesh(bakedMesh, true);
                                bakedGo = new GameObject("TempPortraitBaked", typeof(MeshFilter), typeof(MeshRenderer));
                                bakedGo.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                                bakedGo.GetComponent<MeshFilter>().sharedMesh = bakedMesh;
                                var mr = bakedGo.GetComponent<MeshRenderer>();
                                mr.sharedMaterials = smr.sharedMaterials;
                                smr.enabled = false;
                                b = mr.bounds;
                            }

                            // Frame upper torso + head + crown/horns/halo cleanly in 1:1 square bust portrait!
                            float bustY = Mathf.Lerp(b.min.y, b.max.y, c.IsBoss ? 0.72f : 0.76f);
                            float dist = Mathf.Clamp(b.size.y * (c.IsBoss ? 0.96f : 0.78f), 1.05f, 2.75f);
                            pCam.backgroundColor = Color.Lerp(new Color(0.05f, 0.09f, 0.19f, 1f), c.SignatureAccentColor * 0.34f, 0.48f);
                            pCam.transform.position = new Vector3(stageOrigin.x + dist * 0.22f, bustY + 0.05f, stageOrigin.z - dist);
                            pCam.transform.LookAt(new Vector3(stageOrigin.x, bustY, stageOrigin.z));

                            pCam.targetTexture = rt;
                            pCam.Render();
                            RenderTexture.active = rt;
                            var tex = new Texture2D(512, 512, TextureFormat.RGB24, false);
                            tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                            tex.Apply();
                            byte[] pngBytes = tex.EncodeToPNG();
                            File.WriteAllBytes(absPngPath, pngBytes);
                            UnityEngine.Object.DestroyImmediate(tex);
                            Debug.Log($"[BeyondTheBlue] Captured URP Portrait: {fileName} ({pngBytes.Length} bytes, boundsH={b.size.y:F2})");
                        }
                        finally
                        {
                            if (bakedGo != null) UnityEngine.Object.DestroyImmediate(bakedGo);
                            if (bakedMesh != null) UnityEngine.Object.DestroyImmediate(bakedMesh);
                            UnityEngine.Object.DestroyImmediate(inst);
                        }
                    }
                }
                finally
                {
                    pCam.targetTexture = null;
                    RenderTexture.active = prevActive;
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(studioCamGo);
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            // Configure all generated portrait PNGs as crisp Sprites & bind onto CharacterDefinitionSO!
            int boundCount = 0;
            foreach (CharacterDefinitionSO c in allChars)
            {
                if (c == null) continue;
                string pngPath = $"{portraitDir}/Portrait_{c.CharacterId}.png";
                if (!File.Exists(Path.GetFullPath(pngPath))) continue;

                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
                var imp = AssetImporter.GetAtPath(pngPath) as TextureImporter;
                if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.mipmapEnabled))
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.mipmapEnabled = false;
                    imp.SaveAndReimport();
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
                if (sp != null)
                {
                    c.PortraitSprite = sp;
                    EditorUtility.SetDirty(c);
                    boundCount++;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[BeyondTheBlue] Generated & bound {boundCount}/{allChars.Count} URP Toon Bust Portraits!");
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

        private static GameObject InstantiateEnvMesh(string fbxPath, string name, Transform parent, Vector3 pos, Vector3 scale, Material[] materials)
        {
            if (!File.Exists(fbxPath)) return null;
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null && imp.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
            }

            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.name = name;
            Quaternion fbxRot = asset.transform.localRotation;
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = pos;
            inst.transform.localRotation = fbxRot;
            inst.transform.localScale = scale;

            MeshRenderer mr = inst.GetComponentInChildren<MeshRenderer>();
            if (mr != null && materials != null && materials.Length > 0)
                mr.sharedMaterials = materials;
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
