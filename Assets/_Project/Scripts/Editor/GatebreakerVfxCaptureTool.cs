using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BeyondTheBlue.Character;
using BeyondTheBlue.Combat;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using BeyondTheBlue.VFX.Sequencer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BeyondTheBlue.Editor
{
    /// <summary>
    /// Flagship DECREE: GATEBREAKER Asset Binder + Automated Unity 6 GPU Verification Suite.
    /// Builds/validates VfxShaderLibrarySO, Seq_DecreeGatebreaker, wires AnimeImpactFrameFeature onto PC_Renderer.asset,
    /// wires Bokeh DepthOfField onto SkyArena_VolumeProfile.asset, binds UltimateDirector in Step0_SkyArena.unity,
    /// and renders the 16-frame contact sheet, Daylight vs. Domain A/B proof, 360° close-up orbit, and 228-frame 60fps MP4 sequence!
    /// </summary>
    public static class GatebreakerVfxCaptureTool
    {
        private const string ScenePath = "Assets/_Project/Scenes/Step0_SkyArena.unity";
        private const string TexDir = "Assets/_Project/Art/VFX/Textures/Gatebreaker";
        private const string MeshDir = "Assets/_Project/Art/VFX/Meshes/Gatebreaker";
        private const string DataDir = "Assets/_Project/Data/VFX";
        private const string LibraryAssetPath = DataDir + "/BTB_VfxShaderLibrary.asset";
        private const string SequenceAssetPath = DataDir + "/Seq_DecreeGatebreaker.asset";
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string VolumeProfilePath = "Assets/_Project/Data/SkyArena_VolumeProfile.asset";

        [MenuItem("Beyond The Blue/Build & Bind Gatebreaker VFX Assets")]
        public static void BuildAndBindGatebreakerAssets()
        {
            EnsureFolderPath(DataDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure all 10 2K Texture / Flipbook / LUT Importers cleanly
            ConfigureVfxTexture($"{TexDir}/T_GB_ColorRamp_LUT.png", 512, sRGB: true, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: false, uncompressed: true);
            ConfigureVfxTexture($"{TexDir}/T_GB_CleaveBrush_2K.png", 2048, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: true, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_FiberErosion_Flow_2K.png", 2048, sRGB: false, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Repeat, mipmap: true, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_AstrolabeMeridian_2K.png", 2048, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: true, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_CraterFracture_2K.png", 2048, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: true, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_PlasmaPillar_Stepped_4x4.png", 2048, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: false, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_LightningArc_4x2.png", 2048, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: false, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_AnimeSmokeDust_4x4.png", 2048, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: false, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_SparkGlint_4x4.png", 1024, sRGB: false, wrapU: TextureWrapMode.Clamp, wrapV: TextureWrapMode.Clamp, mipmap: false, uncompressed: false);
            ConfigureVfxTexture($"{TexDir}/T_GB_Speedlines_Polar.png", 2048, sRGB: false, wrapU: TextureWrapMode.Repeat, wrapV: TextureWrapMode.Clamp, mipmap: false, uncompressed: false);

            // 2. Configure all 13 Blender 5.3 Dual-UV / Linear-VCol FBX Mesh Importers
            string[] meshNames =
            {
                "VFX_GB_CleaveDish_Outer.fbx",
                "VFX_GB_CleaveDish_Core.fbx",
                "VFX_GB_SkyPillar_Jacket.fbx",
                "VFX_GB_SkyPillar_Core.fbx",
                "VFX_GB_ShockBellCrown.fbx",
                "VFX_GB_HelixRibbon_Dual.fbx",
                "VFX_GB_LightningArc_Coil.fbx",
                "VFX_GB_RefractionDome.fbx",
                "VFX_GB_CraterDisc_Hero.fbx",
                "VFX_GB_MarbleDebris_A.fbx",
                "VFX_GB_MarbleDebris_B.fbx",
                "VFX_GB_MarbleDebris_C.fbx",
                "VFX_GB_PlungeSpearCone.fbx"
            };
            foreach (string fn in meshNames)
                ConfigureVfxFbx($"{MeshDir}/{fn}");

            // 3. Create / Populate VfxShaderLibrarySO
            VfxShaderLibrarySO lib = AssetDatabase.LoadAssetAtPath<VfxShaderLibrarySO>(LibraryAssetPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VfxShaderLibrarySO>();
                AssetDatabase.CreateAsset(lib, LibraryAssetPath);
            }

            lib.AnimeVfxUberShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/BTB_AnimeVfxUber.shader");
            lib.ParallaxCraterShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/BTB_ParallaxCraterDecal.shader");
            lib.ShockRefractionShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/BTB_ShockRefraction.shader");
            lib.ImpactFrameV2Shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/BTB_ImpactFrameV2.shader");

            lib.ColorRampLut = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_ColorRamp_LUT.png");
            lib.CleaveBrush2K = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_CleaveBrush_2K.png");
            lib.FiberErosionFlow2K = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_FiberErosion_Flow_2K.png");
            lib.AstrolabeMeridian2K = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_AstrolabeMeridian_2K.png");
            lib.CraterFracture2K = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_CraterFracture_2K.png");
            lib.PlasmaPillar4x4 = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_PlasmaPillar_Stepped_4x4.png");
            lib.LightningArc4x2 = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_LightningArc_4x2.png");
            lib.AnimeSmokeDust4x4 = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_AnimeSmokeDust_4x4.png");
            lib.SparkGlint4x4 = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_SparkGlint_4x4.png");
            lib.SpeedlinesPolar = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_GB_Speedlines_Polar.png");

            lib.CleaveDishOuter = LoadMeshFromFbx($"{MeshDir}/VFX_GB_CleaveDish_Outer.fbx");
            lib.CleaveDishCore = LoadMeshFromFbx($"{MeshDir}/VFX_GB_CleaveDish_Core.fbx");
            lib.SkyPillarJacket = LoadMeshFromFbx($"{MeshDir}/VFX_GB_SkyPillar_Jacket.fbx");
            lib.SkyPillarCore = LoadMeshFromFbx($"{MeshDir}/VFX_GB_SkyPillar_Core.fbx");
            lib.ShockBellCrown = LoadMeshFromFbx($"{MeshDir}/VFX_GB_ShockBellCrown.fbx");
            lib.HelixRibbonDual = LoadMeshFromFbx($"{MeshDir}/VFX_GB_HelixRibbon_Dual.fbx");
            lib.LightningArcCoil = LoadMeshFromFbx($"{MeshDir}/VFX_GB_LightningArc_Coil.fbx");
            lib.RefractionDome = LoadMeshFromFbx($"{MeshDir}/VFX_GB_RefractionDome.fbx");
            lib.CraterDiscHero = LoadMeshFromFbx($"{MeshDir}/VFX_GB_CraterDisc_Hero.fbx");
            lib.MarbleDebrisA = LoadMeshFromFbx($"{MeshDir}/VFX_GB_MarbleDebris_A.fbx");
            lib.MarbleDebrisB = LoadMeshFromFbx($"{MeshDir}/VFX_GB_MarbleDebris_B.fbx");
            lib.MarbleDebrisC = LoadMeshFromFbx($"{MeshDir}/VFX_GB_MarbleDebris_C.fbx");
            lib.PlungeSpearCone = LoadMeshFromFbx($"{MeshDir}/VFX_GB_PlungeSpearCone.fbx");
            EditorUtility.SetDirty(lib);

            if (!lib.ValidateComplete(out string missing))
                throw new InvalidOperationException($"[GatebreakerVFX] VfxShaderLibrarySO incomplete! Missing: {missing}");

            // 4. Create / Populate Seq_DecreeGatebreaker.asset
            VfxSequenceAssetSO seq = AssetDatabase.LoadAssetAtPath<VfxSequenceAssetSO>(SequenceAssetPath);
            if (seq == null)
            {
                seq = ScriptableObject.CreateInstance<VfxSequenceAssetSO>();
                AssetDatabase.CreateAsset(seq, SequenceAssetPath);
            }
            GatebreakerSequenceFactory.CreateRuntimeOrPopulate(seq);
            EditorUtility.SetDirty(seq);

            // 5. Wire AnimeImpactFrameFeature cleanly onto Assets/Settings/PC_Renderer.asset
            EnsureImpactFrameRendererFeature(lib.ImpactFrameV2Shader, lib.SpeedlinesPolar);

            // 6. Wire Bokeh DepthOfField (default inactive) onto SkyArena_VolumeProfile.asset
            EnsureBokehDofInVolumeProfile();

            AssetDatabase.SaveAssets();

            // 7. Wire library & sequence onto UltimateDirector (creating it directly on CombatStateMachine if missing!) in Step0_SkyArena.unity
            if (File.Exists(Path.GetFullPath(ScenePath)))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                VfxShaderLibrarySO reloadedLib = AssetDatabase.LoadAssetAtPath<VfxShaderLibrarySO>(LibraryAssetPath);
                VfxSequenceAssetSO reloadedSeq = AssetDatabase.LoadAssetAtPath<VfxSequenceAssetSO>(SequenceAssetPath);
                var ult = UnityEngine.Object.FindAnyObjectByType<UltimateDirector>();
                if (ult == null)
                {
                    var battleSm = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>();
                    if (battleSm != null)
                        ult = battleSm.gameObject.AddComponent<UltimateDirector>();
                }
                if (ult != null)
                {
                    ult.ConfigureFlagshipVfx(reloadedLib, reloadedSeq);
                    EditorUtility.SetDirty(ult);
                    EditorSceneManager.MarkSceneDirty(ult.gameObject.scene);
                    EditorSceneManager.SaveOpenScenes();
                }
            }

            Debug.Log("[GatebreakerVFX] Built & validated VfxShaderLibrarySO (4 shaders, 10 2K textures, 13 Blender meshes), Seq_DecreeGatebreaker, PC_Renderer AnimeImpactFrameFeature, Bokeh DoF & UltimateDirector!");
        }

        /// <summary>
        /// Batchmode GPU entry point: builds/binds assets and renders the full Gatebreaker verification suite
        /// (16-frame contact sheet, individual hero frames, Daylight vs Domain A/B, 360° orbit, and optional 228-frame MP4 sequence).
        /// </summary>
        public static void RunGatebreakerGpuVerificationSuite()
        {
            try
            {
                BuildAndBindGatebreakerAssets();

                string outDir = Environment.GetEnvironmentVariable("BTB_GATEBREAKER_OUT_DIR");
                if (string.IsNullOrEmpty(outDir))
                    outDir = Path.Combine(Path.GetFullPath("Temp"), "GatebreakerVerify");
                Directory.CreateDirectory(outDir);

                bool exportAllFrames = string.Equals(Environment.GetEnvironmentVariable("BTB_EXPORT_MP4_FRAMES"), "1", StringComparison.OrdinalIgnoreCase);

                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                VfxShaderLibrarySO lib = AssetDatabase.LoadAssetAtPath<VfxShaderLibrarySO>(LibraryAssetPath);
                VfxSequenceAssetSO seq = AssetDatabase.LoadAssetAtPath<VfxSequenceAssetSO>(SequenceAssetPath);
                var battle = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>();
                var hud = UnityEngine.Object.FindAnyObjectByType<Step0BattleHUD>();
                var atmo = UnityEngine.Object.FindAnyObjectByType<SkyArenaAtmosphereController>();
                var bCam = UnityEngine.Object.FindAnyObjectByType<BattleCameraController>();
                Camera cam = Camera.main;

                if (battle == null || cam == null || lib == null || seq == null)
                    throw new InvalidOperationException($"Missing scene or VFX sequence dependencies: battle={battle != null}, cam={cam != null}, lib={lib != null}, seq={seq != null}");

                cam.nearClipPlane = 0.05f;
                GameObject owActors = GameObject.Find("Overworld_CitadelActors");
                if (owActors != null) owActors.SetActive(false);

                battle.SetupEditorPreviewSnapshot(temperTier: 2, addEchoMark: true);
                if (hud != null && hud.HudCanvas != null) hud.HudCanvas.gameObject.SetActive(false);

                CombatUnitRuntime kael = battle.PlayerUnits.Count > 1 ? battle.PlayerUnits[1] : null;
                CombatUnitRuntime boss = battle.EnemyUnits.Count > 0 ? battle.EnemyUnits[0] : null;
                if (kael == null || kael.InstanceRoot == null || boss == null || boss.InstanceRoot == null)
                    throw new InvalidOperationException("Kael or Boss missing from Battle preview snapshot.");

                // Hide ALL flat white TurnRing & TemperAura floor circles across all spawned units during Ultimate cinema!
                foreach (var pu in battle.PlayerUnits)
                {
                    if (pu?.InstanceRoot == null) continue;
                    pu.Visuals?.SetActiveTurnHighlight(false);
                    pu.Visuals?.SetTemperCoating(0);
                    foreach (Transform tr in pu.InstanceRoot.GetComponentsInChildren<Transform>(true))
                        if (tr.name == "TurnRing" || tr.name == "SelectionRing" || tr.name == "TemperAura") tr.gameObject.SetActive(false);

                    var pAn = pu.InstanceRoot.GetComponentInChildren<Animator>();
                    if (pAn != null)
                    {
                        pAn.enabled = true;
                        pAn.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        pAn.Rebind();
                        pAn.Play("Idle", 0, 0.25f);
                        pAn.Update(0f);
                        pAn.Update(0.016f);
                    }
                    pu.InstanceRoot.GetComponent<HeroIdentityController>()?.ApplyPreviewStancePose(pAn);
                }
                foreach (var eu in battle.EnemyUnits)
                {
                    if (eu?.InstanceRoot == null) continue;
                    foreach (Transform tr in eu.InstanceRoot.GetComponentsInChildren<Transform>(true))
                        if (tr.name == "TurnRing" || tr.name == "SelectionRing" || tr.name == "TemperAura") tr.gameObject.SetActive(false);
                }

                Animator kaelAnim = kael.InstanceRoot.GetComponentInChildren<Animator>();
                if (kaelAnim != null)
                {
                    kaelAnim.enabled = true;
                    kaelAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    kaelAnim.Rebind();
                }

                Vector3 kaelHomePos = kael.InstanceRoot.transform.position;
                Vector3 bossPos = boss.InstanceRoot.transform.position;
                WeaponTrailController weaponTrail = kael.InstanceRoot.GetComponentInChildren<WeaponTrailController>(true);
                Transform weaponTip = weaponTrail != null ? weaponTrail.WeaponTipSocket : null;

                var playerGo = new GameObject("Temp_GatebreakerVerifier");
                var player = playerGo.AddComponent<VfxSequencePlayer>();

                try
                {
                    var ctx = new VfxSequenceContext
                    {
                        CasterTransform = kael.InstanceRoot.transform,
                        CasterHomePosition = kaelHomePos,
                        TargetTransform = boss.InstanceRoot.transform,
                        TargetPosition = bossPos,
                        WeaponTipTransform = weaponTip,
                        WeaponTrail = null, // Trail is dynamic motion-history; disable during jump-scrubbed stills, enable for sequential MP4!
                        WorldCamera = cam,
                        BattleCamera = bCam,
                        Atmosphere = atmo,
                        Audio = null,
                        DriveCamera = true,
                        DriveCharacterMotion = true,
                        DriveAtmosphere = true,
                        ForceDaylightOverride = false,
                        ScrubDeterministicMode = true
                    };
                    player.Bind(seq, lib, ctx);

                    // Helper to sync Kael's UltimatePose clip to exact frameF (respecting 10f hitstop freeze f100-f110!)
                    void SampleKaelAtFrame(int frame)
                    {
                        if (kaelAnim == null) return;
                        float animFrame = frame <= 100 ? frame : (frame <= 110 ? 100f + (frame - 100f) * 0.05f : frame - 9.5f);
                        float norm = Mathf.Clamp01(animFrame / 186f);
                        kaelAnim.Play("Cast_UltimatePose", 0, norm);
                        kaelAnim.Update(0f);
                        kaelAnim.Update(0.001f);
                    }

                    // Warm up shaders with 2 throwaway renders so zero Unity async-compile cyan frames appear!
                    SampleKaelAtFrame(104);
                    player.EvaluateAtFrame(104);
                    CaptureCameraTexture2D(cam, 320, 180, destroyImmediateAfter: true);
                    SampleKaelAtFrame(12);
                    player.EvaluateAtFrame(12);
                    CaptureCameraTexture2D(cam, 320, 180, destroyImmediateAfter: true);

                    // ===== 1. 16-FRAME MASTER CONTACT SHEET + KEY HERO FULL-RES PNGS =====
                    int[] keyFrames = { 12, 35, 58, 84, 95, 96, 98, 100, 104, 112, 126, 144, 160, 180, 205, 225 };
                    var heroExports = new Dictionary<int, string>
                    {
                        { 12, "f012_decree_sigil.png" },
                        { 58, "f058_valkyrie_apex.png" },
                        { 84, "f084_apex_telegraph.png" },
                        { 96, "f096_impact_beatA_ink.png" },
                        { 98, "f098_impact_beatB_gold.png" },
                        { 100, "f100_detonation_f0.png" },
                        { 104, "f104_detonation_peak.png" },
                        { 112, "f112_debris_cross_shear.png" },
                        { 126, "f126_pillar_arcs_hold.png" },
                        { 144, "f144_shatter_exit.png" },
                        { 180, "f180_parallax_crater_embers.png" },
                        { 225, "f225_daylight_aftermath.png" }
                    };

                    var sheetTiles = new List<Texture2D>(16);
                    for (int i = 0; i < keyFrames.Length; i++)
                    {
                        int f = keyFrames[i];
                        SampleKaelAtFrame(f);
                        player.EvaluateAtFrame(f);

                        if (heroExports.TryGetValue(f, out string heroName))
                        {
                            Texture2D hi = CaptureCameraTexture2D(cam, 1280, 720);
                            File.WriteAllBytes(Path.Combine(outDir, heroName), hi.EncodeToPNG());
                            UnityEngine.Object.DestroyImmediate(hi);
                        }

                        Texture2D tile = CaptureCameraTexture2D(cam, 640, 360);
                        sheetTiles.Add(tile);
                    }
                    SaveGridContactSheet(sheetTiles, 4, 4, 640, 360, Path.Combine(outDir, "gatebreaker_contact_sheet_16f.png"));
                    foreach (var t in sheetTiles) UnityEngine.Object.DestroyImmediate(t);

                    // ===== 2. DAYLIGHT vs. DOMAIN A/B PROOF STRIP (f104 & f120) =====
                    var abTiles = new List<Texture2D>(4);
                    int[] abFrames = { 104, 120 };
                    for (int mode = 0; mode < 2; mode++)
                    {
                        ctx.ForceDaylightOverride = (mode == 1);
                        player.Bind(seq, lib, ctx);
                        foreach (int f in abFrames)
                        {
                            SampleKaelAtFrame(f);
                            player.EvaluateAtFrame(f);
                            Texture2D shot = CaptureCameraTexture2D(cam, 1280, 720);
                            if (mode == 1 && f == 104)
                                File.WriteAllBytes(Path.Combine(outDir, "f104_pure_daylight_proof.png"), shot.EncodeToPNG());
                            abTiles.Add(shot);
                        }
                    }
                    SaveGridContactSheet(abTiles, 2, 2, 1280, 720, Path.Combine(outDir, "gatebreaker_daylight_vs_domain.png"));
                    foreach (var t in abTiles) UnityEngine.Object.DestroyImmediate(t);

                    // ===== 3. 360° CLOSE-UP 4-ANGLE ORBIT AT PEAK f104 (4.6m radius around Boss!) =====
                    ctx.ForceDaylightOverride = false;
                    ctx.DriveCamera = false;
                    player.Bind(seq, lib, ctx);
                    SampleKaelAtFrame(104);
                    player.EvaluateAtFrame(104);
                    if (atmo != null) atmo.SetCinematicBokehDof(false, 10f, 5.6f);

                    var orbitTiles = new List<Texture2D>(4);
                    float[] orbitAngles = { 0f, 90f, 180f, 270f };
                    Vector3 orbitCenter = bossPos + Vector3.up * 1.45f;
                    for (int a = 0; a < orbitAngles.Length; a++)
                    {
                        float rad = orbitAngles[a] * Mathf.Deg2Rad;
                        Vector3 oPos = bossPos + new Vector3(Mathf.Sin(rad) * 4.8f, 2.15f, -Mathf.Cos(rad) * 4.8f);
                        cam.transform.position = oPos;
                        cam.transform.LookAt(orbitCenter);
                        cam.fieldOfView = 50f;
                        orbitTiles.Add(CaptureCameraTexture2D(cam, 1280, 720));
                    }
                    SaveGridContactSheet(orbitTiles, 2, 2, 1280, 720, Path.Combine(outDir, "gatebreaker_orbit_360_f104.png"));
                    foreach (var t in orbitTiles) UnityEngine.Object.DestroyImmediate(t);

                    // ===== 4. FULL 228-FRAME 60FPS SEQUENCE FOR MP4 EXPORT (if BTB_EXPORT_MP4_FRAMES=1) =====
                    if (exportAllFrames)
                    {
                        string framesDir = Path.Combine(outDir, "frames_60fps");
                        Directory.CreateDirectory(framesDir);

                        ctx.DriveCamera = true;
                        ctx.ForceDaylightOverride = false;
                        player.Bind(seq, lib, ctx);

                        for (int f = 0; f <= seq.TotalFrames; f++)
                        {
                            SampleKaelAtFrame(f);
                            player.EvaluateAtFrame(f);
                            Texture2D frameTex = CaptureCameraTexture2D(cam, 1280, 720);
                            File.WriteAllBytes(Path.Combine(framesDir, $"frame_{f:D4}.png"), frameTex.EncodeToPNG());
                            UnityEngine.Object.DestroyImmediate(frameTex);
                        }
                        Debug.Log($"[GatebreakerVFX] Exported {seq.TotalFrames + 1} sequential 60fps PNG frames to {framesDir}!");
                    }

                    Debug.Log($"[GatebreakerVFX] GATEBREAKER GPU VERIFICATION SUITE COMPLETED -> {outDir}");
                }
                finally
                {
                    player.Cleanup();
                    AnimeImpactFrameFeature.ClearImpactState();
                    if (atmo != null)
                    {
                        atmo.SetDecreeDomainDim(0f);
                        atmo.ResetImpactPostProcess();
                    }
                    UnityEngine.Object.DestroyImmediate(playerGo);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GatebreakerVFX] Verification suite FAILED: {ex}");
                EditorApplication.Exit(1);
            }
        }

        private static Texture2D CaptureCameraTexture2D(Camera cam, int width, int height, bool destroyImmediateAfter = false)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            rt.Create();
            RenderTexture prevRt = RenderTexture.active;
            RenderTexture prevCamRt = cam.targetTexture;

            try
            {
                cam.targetTexture = rt;
                cam.aspect = (float)width / height;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply(false, false);
                if (destroyImmediateAfter)
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                    return null;
                }
                return tex;
            }
            finally
            {
                cam.targetTexture = prevCamRt;
                RenderTexture.active = prevRt;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void SaveGridContactSheet(List<Texture2D> tiles, int cols, int rows, int tileW, int tileH, string absOutPath)
        {
            var grid = new Texture2D(cols * tileW, rows * tileH, TextureFormat.RGBA32, false);
            for (int idx = 0; idx < tiles.Count && idx < cols * rows; idx++)
            {
                int col = idx % cols;
                int rowFromTop = idx / cols;
                int y = (rows - 1 - rowFromTop) * tileH;
                Color32[] px = tiles[idx].GetPixels32();
                grid.SetPixels32(col * tileW, y, tileW, tileH, px);
            }
            grid.Apply(false, false);
            File.WriteAllBytes(absOutPath, grid.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(grid);
        }

        private static void EnsureImpactFrameRendererFeature(Shader impactShader, Texture2D speedlineTex)
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (rendererData == null)
            {
                Debug.LogWarning($"[GatebreakerVFX] Could not load {PcRendererPath}");
                return;
            }

            AnimeImpactFrameFeature existing = null;
            foreach (ScriptableRendererFeature feat in rendererData.rendererFeatures)
            {
                if (feat is AnimeImpactFrameFeature aif)
                {
                    existing = aif;
                    break;
                }
            }

            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<AnimeImpactFrameFeature>();
                existing.name = "AnimeImpactFrameFeature";
                existing.ImpactShader = impactShader;
                existing.DefaultSpeedlineTex = speedlineTex;
                AssetDatabase.AddObjectToAsset(existing, rendererData);

                var so = new SerializedObject(rendererData);
                SerializedProperty featuresProp = so.FindProperty("m_RendererFeatures");
                SerializedProperty mapProp = so.FindProperty("m_RendererFeatureMap");
                int newIdx = featuresProp.arraySize;
                featuresProp.InsertArrayElementAtIndex(newIdx);
                featuresProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = existing;
                if (mapProp != null && mapProp.isArray)
                {
                    mapProp.InsertArrayElementAtIndex(newIdx);
                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing, out _, out long localId))
                        mapProp.GetArrayElementAtIndex(newIdx).longValue = localId;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                existing.ImpactShader = impactShader;
                existing.DefaultSpeedlineTex = speedlineTex;
            }

            existing.SetActive(true);
            EditorUtility.SetDirty(existing);
            EditorUtility.SetDirty(rendererData);
            rendererData.SetDirty();

            // Invoke ValidateRendererFeatures if available so URP refreshes its internal feature map immediately
            MethodInfo validate = typeof(ScriptableRendererData).GetMethod("ValidateRendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (validate != null) validate.Invoke(rendererData, null);
        }

        private static void EnsureBokehDofInVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null) return;

            if (!profile.TryGet(out DepthOfField dof))
            {
                dof = profile.Add<DepthOfField>(false);
                AssetDatabase.AddObjectToAsset(dof, profile);
            }
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Bokeh;
            dof.focusDistance.overrideState = true;
            dof.focusDistance.value = 10f;
            dof.focalLength.overrideState = true;
            dof.focalLength.value = 52f;
            dof.aperture.overrideState = true;
            dof.aperture.value = 5.6f;
            dof.active = false; // Default OFF in Battle Overview; activated dynamically during Ultimate cut-ins!
            EditorUtility.SetDirty(dof);
            EditorUtility.SetDirty(profile);
        }

        private static void ConfigureVfxTexture(string assetPath, int maxSize, bool sRGB, TextureWrapMode wrapU, TextureWrapMode wrapV, bool mipmap, bool uncompressed)
        {
            if (!File.Exists(Path.GetFullPath(assetPath))) return;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;

            bool dirty = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
            if (ti.sRGBTexture != sRGB) { ti.sRGBTexture = sRGB; dirty = true; }
            if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
            if (ti.mipmapEnabled != mipmap) { ti.mipmapEnabled = mipmap; dirty = true; }
            if (ti.wrapModeU != wrapU) { ti.wrapModeU = wrapU; dirty = true; }
            if (ti.wrapModeV != wrapV) { ti.wrapModeV = wrapV; dirty = true; }
            if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
            TextureImporterCompression targetComp = uncompressed ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            if (ti.textureCompression != targetComp) { ti.textureCompression = targetComp; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        private static void ConfigureVfxFbx(string assetPath)
        {
            if (!File.Exists(Path.GetFullPath(assetPath))) return;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var mi = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (mi == null) return;

            bool dirty = false;
            if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
            if (mi.meshCompression != ModelImporterMeshCompression.Off) { mi.meshCompression = ModelImporterMeshCompression.Off; dirty = true; }
            if (mi.importCameras) { mi.importCameras = false; dirty = true; }
            if (mi.importLights) { mi.importLights = false; dirty = true; }
            if (mi.importBlendShapes) { mi.importBlendShapes = false; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (dirty) mi.SaveAndReimport();
        }

        private static Mesh LoadMeshFromFbx(string fbxPath)
        {
            UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (objs != null)
            {
                foreach (UnityEngine.Object o in objs)
                    if (o is Mesh m) return m;
            }
            return AssetDatabase.LoadAssetAtPath<Mesh>(fbxPath);
        }

        private static void EnsureFolderPath(string unityFolderPath)
        {
            string[] parts = unityFolderPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
