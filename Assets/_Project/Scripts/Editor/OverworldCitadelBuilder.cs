using System;
using System.Collections.Generic;
using System.IO;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Overworld;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BeyondTheBlue.Editor
{
    /// <summary>
    /// Modular editor builder for the Honkai: Star Rail–style semi-open-world zone:
    /// "High-Blue Citadel: Meridian Promenade" (114m x 94m, 4 interconnected floating islands
    /// stepping smoothly up into the existing Y=0.00 Meridian Gate Boss Sanctum).
    /// </summary>
    public static partial class BeyondTheBlueSetupTool
    {
        private static void BuildHighBlueCitadelOverworld(
            Transform envRoot,
            Camera cam,
            CombatStateMachine sm,
            CombatVfxController vfxCtrl,
            SkyHubController hub,
            UiThemeAssets uiTheme,
            Dictionary<string, Material> envMatMap,
            Dictionary<string, Material> distantMatMap,
            List<CharacterDefinitionSO> allPlayableHeroes,
            CharacterDefinitionSO bossVeyr,
            Shader archShader,
            Shader foliageShader,
            Shader unlitShader,
            Shader vfxShader,
            Texture2D gachaMarbleNorm,
            Texture2D gachaMarbleArm,
            Texture2D gachaBarkDiff,
            Texture2D gachaBarkNorm,
            Texture2D gachaBarkArm,
            Texture2D leafTex)
        {
            const string envDir = "Assets/_Project/Art/Environment";
            const string gachaTexDir = envDir + "/GachaTextures";

            // 1. Configure Hand-Painted Stylized Citadel Texture Sets (2K 4x4 Travertine Plaza!) & Materials
            Texture2D plazaDiff = ConfigureEnvTexture($"{gachaTexDir}/Plaza_Tile_Albedo.png",    isNormal: false, srgb: true,  clampV: false, maxSize: 2048);
            Texture2D plazaNorm = ConfigureEnvTexture($"{gachaTexDir}/Plaza_Tile_Normal.png",    isNormal: true,  srgb: false, clampV: false, maxSize: 2048);
            Texture2D plazaArm  = ConfigureEnvTexture($"{gachaTexDir}/Plaza_Tile_ARM.png",       isNormal: false, srgb: false, clampV: false, maxSize: 2048);

            Texture2D waterDiff = ConfigureEnvTexture($"{gachaTexDir}/Water_Fountain_Albedo.png", isNormal: false, srgb: true,  clampV: false, maxSize: 512);

            Texture2D chestDiff = ConfigureEnvTexture($"{gachaTexDir}/Chest_GoldBlue_Albedo.png", isNormal: false, srgb: true,  clampV: false, maxSize: 1024);
            Texture2D chestNorm = ConfigureEnvTexture($"{gachaTexDir}/Chest_GoldBlue_Normal.png", isNormal: true,  srgb: false, clampV: false, maxSize: 1024);
            Texture2D chestArm  = ConfigureEnvTexture($"{gachaTexDir}/Chest_GoldBlue_ARM.png",    isNormal: false, srgb: false, clampV: false, maxSize: 1024);

            Material plazaTileMat = LoadOrCreateMaterial($"{envDir}/Mat_Plaza_Tile.mat", archShader);
            ConfigureArchMaterial(plazaTileMat, plazaDiff, plazaNorm, plazaArm,
                baseColor: new Color(0.82f, 0.79f, 0.74f, 1f), bumpScale: 0.72f,
                metallicScale: 0.0f, smoothnessScale: 0.36f,
                shadowTint: new Color(0.34f, 0.50f, 0.84f, 1f), shadowFloor: 0.30f,
                mossStrength: 0.0f, edgeWear: 0.04f, rimStrength: 0.16f, aerial: 0.52f, heightFog: 0.45f,
                useArmPacking: true, envReflect: 0.38f);
            if (plazaTileMat.HasProperty("_MacroVarStrength")) plazaTileMat.SetFloat("_MacroVarStrength", 0.24f);
            EditorUtility.SetDirty(plazaTileMat);

            // Dedicated Painterly Anime Grass Meadow Shader for Whispering Blossom Garden (zero marble brick seams!)
            Shader grassGroundShader = Shader.Find("BeyondTheBlue/StylizedGrassGround") ?? archShader;
            Material gardenLawnMat = LoadOrCreateMaterial($"{envDir}/Mat_Garden_Lawn.mat", grassGroundShader);
            if (grassGroundShader != null && grassGroundShader.name == "BeyondTheBlue/StylizedGrassGround")
            {
                gardenLawnMat.SetTexture("_BaseMap", null);
                gardenLawnMat.SetTexture("_BumpMap", null);
                gardenLawnMat.SetColor("_SunlitColor",      new Color(0.54f, 0.76f, 0.42f, 1f));
                gardenLawnMat.SetColor("_EmeraldColor",     new Color(0.28f, 0.58f, 0.38f, 1f));
                gardenLawnMat.SetColor("_GrassShadowColor", new Color(0.24f, 0.46f, 0.66f, 1f));
                gardenLawnMat.SetColor("_PetalColor",       new Color(1.00f, 0.72f, 0.85f, 1f));
                gardenLawnMat.SetFloat("_PetalDensity", 0.58f);
                gardenLawnMat.SetFloat("_WindSpeed", 1.25f);
                gardenLawnMat.SetFloat("_WindSheenStrength", 0.22f);
                gardenLawnMat.SetFloat("_RimStrength", 0.20f);
                EditorUtility.SetDirty(gardenLawnMat);
            }
            else
            {
                ConfigureArchMaterial(gardenLawnMat, null, gachaMarbleNorm, gachaMarbleArm,
                    baseColor: new Color(0.32f, 0.72f, 0.36f, 1f), bumpScale: 0.42f,
                    metallicScale: 0.0f, smoothnessScale: 0.14f,
                    shadowTint: new Color(0.18f, 0.44f, 0.56f, 1f), shadowFloor: 0.34f,
                    mossStrength: 0.48f, edgeWear: 0.12f, rimStrength: 0.28f, aerial: 0.58f, heightFog: 0.48f,
                    useArmPacking: true, envReflect: 0.22f);
            }

            Material blossomLeafMat = LoadOrCreateMaterial($"{envDir}/Mat_BlossomFoliage.mat", foliageShader);
            if (leafTex != null && blossomLeafMat.HasProperty("_BaseMap")) blossomLeafMat.SetTexture("_BaseMap", leafTex);
            blossomLeafMat.SetColor("_TopColor", new Color(0.94f, 0.56f, 0.74f, 1f));
            blossomLeafMat.SetColor("_BottomColor", new Color(0.62f, 0.24f, 0.46f, 1f));
            blossomLeafMat.SetColor("_HighlightColor", new Color(1.00f, 0.86f, 0.90f, 1f));
            blossomLeafMat.SetColor("_BacklitColor", new Color(1.00f, 0.66f, 0.82f, 1f));
            blossomLeafMat.SetFloat("_Cutoff", 0.42f);
            blossomLeafMat.SetFloat("_WindSpeed", 1.65f);
            blossomLeafMat.SetFloat("_WindAmplitude", 0.12f);
            if (blossomLeafMat.HasProperty("_ColorReplace")) blossomLeafMat.SetFloat("_ColorReplace", 0.92f);
            EditorUtility.SetDirty(blossomLeafMat);

            // Warm Honey-Amber Lantern Globe Material (triggers clean selective Bloom > 1.28 inside cool sapphire shade!)
            Material warmLanternGlassMat = LoadOrCreateMaterial($"{envDir}/Mat_Lantern_WarmAmber.mat", unlitShader);
            if (warmLanternGlassMat.HasProperty("_BaseColor"))
                warmLanternGlassMat.SetColor("_BaseColor", new Color(2.40f, 1.38f, 0.42f, 1f));
            EditorUtility.SetDirty(warmLanternGlassMat);

            // Dedicated Animated Translucent Anime Water Shader for the Astrolabe Fountain!
            Shader waterShader = Shader.Find("BeyondTheBlue/StylizedWater") ?? archShader;
            Material fountainWaterMat = LoadOrCreateMaterial($"{envDir}/Mat_Fountain_Water.mat", waterShader);
            if (waterShader != null && waterShader.name == "BeyondTheBlue/StylizedWater")
            {
                if (waterDiff != null) fountainWaterMat.SetTexture("_BaseMap", waterDiff);
                fountainWaterMat.SetColor("_ShallowColor", new Color(0.18f, 0.84f, 0.92f, 0.84f));
                fountainWaterMat.SetColor("_DeepColor",    new Color(0.06f, 0.38f, 0.80f, 0.94f));
                fountainWaterMat.SetColor("_CausticColor", new Color(0.78f, 1.00f, 1.00f, 1.00f));
                fountainWaterMat.SetColor("_FoamColor",    new Color(1.00f, 0.99f, 0.96f, 1.00f));
                fountainWaterMat.SetFloat("_FlowSpeed", 0.42f);
                fountainWaterMat.SetFloat("_CausticScale", 1.35f);
                fountainWaterMat.SetFloat("_RippleScale", 2.8f);
                fountainWaterMat.SetFloat("_FresnelPower", 3.2f);
                fountainWaterMat.SetFloat("_DepthFade", 1.4f);
                fountainWaterMat.SetFloat("_RefractionStrength", 0.018f);
                EditorUtility.SetDirty(fountainWaterMat);
            }
            else
            {
                ConfigureArchMaterial(fountainWaterMat, waterDiff, null, null,
                    baseColor: new Color(0.76f, 0.98f, 1.08f, 1f), bumpScale: 0.0f,
                    metallicScale: 0.12f, smoothnessScale: 0.88f,
                    shadowTint: new Color(0.24f, 0.64f, 0.92f, 1f), shadowFloor: 0.55f,
                    mossStrength: 0.0f, edgeWear: 0.0f, rimStrength: 0.48f, aerial: 0.48f, heightFog: 0.40f,
                    useArmPacking: false, envReflect: 1.35f, cullMode: 0f);
            }

            Material chestMat = LoadOrCreateMaterial($"{envDir}/Mat_Chest_GoldBlue.mat", archShader);
            ConfigureArchMaterial(chestMat, chestDiff, chestNorm, chestArm,
                baseColor: Color.white, bumpScale: 0.75f,
                metallicScale: 0.0f, smoothnessScale: 0.68f,
                shadowTint: new Color(0.26f, 0.36f, 0.64f, 1f), shadowFloor: 0.28f,
                mossStrength: 0.0f, edgeWear: 0.16f, rimStrength: 0.42f, aerial: 0.50f, heightFog: 0.45f,
                useArmPacking: true, envReflect: 1.20f);

            Material chestLuxMat = LoadOrCreateMaterial($"{envDir}/Mat_Chest_Luxurious.mat", archShader);
            ConfigureArchMaterial(chestLuxMat, chestDiff, chestNorm, chestArm,
                baseColor: new Color(1.08f, 0.86f, 0.72f, 1f), bumpScale: 0.75f,
                metallicScale: 0.18f, smoothnessScale: 0.78f,
                shadowTint: new Color(0.42f, 0.24f, 0.38f, 1f), shadowFloor: 0.30f,
                mossStrength: 0.0f, edgeWear: 0.20f, rimStrength: 0.55f, aerial: 0.45f, heightFog: 0.40f,
                useArmPacking: true, envReflect: 1.45f);

            Material skiffWoodMat = LoadOrCreateMaterial($"{envDir}/Mat_Skiff_Wood.mat", archShader);
            ConfigureArchMaterial(skiffWoodMat, gachaBarkDiff, gachaBarkNorm, gachaBarkArm,
                baseColor: new Color(1.00f, 0.72f, 0.48f, 1f), bumpScale: 0.55f,
                metallicScale: 0.0f, smoothnessScale: 0.52f,
                shadowTint: new Color(0.38f, 0.30f, 0.44f, 1f), shadowFloor: 0.38f,
                mossStrength: 0.0f, edgeWear: 0.14f, rimStrength: 0.30f, aerial: 0.52f, heightFog: 0.45f,
                useArmPacking: true, envReflect: 0.65f);

            // Translucent Crystalline Hard-Light Meridian Shortcut Bridge Shader (replaces flat yellow unlit plank!)
            Shader bridgeShader = Shader.Find("BeyondTheBlue/MeridianLightBridge") ?? unlitShader;
            Material energyBridgeMat = LoadOrCreateMaterial($"{envDir}/Mat_EnergyBridge_Gold.mat", bridgeShader);
            if (bridgeShader != null && bridgeShader.name == "BeyondTheBlue/MeridianLightBridge")
            {
                energyBridgeMat.SetColor("_CoreColor", new Color(1.55f, 1.25f, 0.58f, 1f));
                energyBridgeMat.SetColor("_RimColor",  new Color(0.55f, 1.45f, 1.85f, 1f));
                if (energyBridgeMat.HasProperty("_BridgeLengthUV")) energyBridgeMat.SetFloat("_BridgeLengthUV", 8.0f);
                if (energyBridgeMat.HasProperty("_EndFade")) energyBridgeMat.SetFloat("_EndFade", 0.72f);
                if (energyBridgeMat.HasProperty("_Opacity")) energyBridgeMat.SetFloat("_Opacity", 0.88f);
            }
            else
            {
                if (energyBridgeMat.HasProperty("_BaseColor")) energyBridgeMat.SetColor("_BaseColor", new Color(1.68f, 1.34f, 0.48f, 1f));
                if (energyBridgeMat.HasProperty("_Cull")) energyBridgeMat.SetFloat("_Cull", 0f);
            }
            EditorUtility.SetDirty(energyBridgeMat);

            // Soaring Stylized Sky-Dove GPU Wing-Flap Material
            Shader skyBirdShader = Shader.Find("BeyondTheBlue/SkyBirdFlap") ?? unlitShader;
            Material skyDoveMat = LoadOrCreateMaterial($"{envDir}/Mat_SkyDove.mat", skyBirdShader);
            if (skyBirdShader != null && skyBirdShader.name == "BeyondTheBlue/SkyBirdFlap")
            {
                skyDoveMat.SetColor("_BaseColor",   new Color(0.98f, 0.96f, 0.92f, 1f));
                skyDoveMat.SetColor("_TipColor",    new Color(1.00f, 0.82f, 0.42f, 1f));
                skyDoveMat.SetColor("_ShadowColor", new Color(0.46f, 0.64f, 0.90f, 1f));
                skyDoveMat.SetFloat("_FlapSpeed", 6.2f);
                skyDoveMat.SetFloat("_FlapAmplitude", 0.24f);
            }
            EditorUtility.SetDirty(skyDoveMat);

            // Register all new materials into envMatMap & create sakura-blossom variant map
            envMatMap["Mat_Plaza_Tile"] = plazaTileMat;
            envMatMap["Mat_Garden_Lawn"] = gardenLawnMat;
            envMatMap["Mat_BlossomFoliage"] = blossomLeafMat;
            envMatMap["Mat_Fountain_Water"] = fountainWaterMat;
            envMatMap["Mat_Chest_GoldBlue"] = chestMat;
            envMatMap["Mat_Skiff_Wood"] = skiffWoodMat;
            envMatMap["Mat_EnergyBridge_Gold"] = energyBridgeMat;
            envMatMap["Mat_SkyDove"] = skyDoveMat;

            var blossomMatMap = new Dictionary<string, Material>(envMatMap)
            {
                ["Mat_SanctuaryFoliage"] = blossomLeafMat
            };
            var luxChestMatMap = new Dictionary<string, Material>(envMatMap)
            {
                ["Mat_Chest_GoldBlue"] = chestLuxMat
            };

            // 2. Create Dedicated Overworld Hierarchy Roots
            var citadelRoot = new GameObject("HighBlue_Citadel_Overworld").transform;
            citadelRoot.SetParent(envRoot, false);
            var archRoot = new GameObject("Citadel_Architecture").transform;
            archRoot.SetParent(citadelRoot, false);
            var propsRoot = new GameObject("Citadel_LandmarksAndProps").transform;
            propsRoot.SetParent(citadelRoot, false);
            var collidersRoot = new GameObject("Citadel_WalkableColliders").transform;
            collidersRoot.SetParent(citadelRoot, false);
            var actorsRoot = new GameObject("Overworld_CitadelActors").transform;
            actorsRoot.SetParent(citadelRoot, false);

            // 3. Instantiate All 10 Modular World Terraces, Grand Stairways, Bridges & Arches (100% Verified Coordinates!)
            InstantiateEnvMesh($"{envDir}/Terrace_SkiffWharf.fbx",      "Terrace_SkiffWharf",      archRoot, new Vector3(0f, -4.80f, -66.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Stairway_WharfToPlaza.fbx",   "Stairway_WharfToPlaza",   archRoot, new Vector3(0f, -4.80f, -57.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Terrace_ColonnadePlaza.fbx",  "Terrace_ColonnadePlaza",  archRoot, new Vector3(0f, -2.40f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Terrace_BlossomGarden.fbx",   "Terrace_BlossomGarden",   archRoot, new Vector3(-43.0f, -2.40f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Terrace_ObservatoryDeck.fbx", "Terrace_ObservatoryDeck", archRoot, new Vector3( 43.0f, -2.40f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Stairway_GrandAscent.fbx",    "Stairway_GrandAscent",    archRoot, new Vector3(0f, -2.40f, -19.8f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/SkyBridge_MarbleArch.fbx",    "SkyBridge_West",          archRoot, new Vector3(-23.0f, -2.40f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/SkyBridge_MarbleArch.fbx",    "SkyBridge_East",          archRoot, new Vector3( 23.0f, -2.40f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Arch_PromenadeTriumph.fbx",   "Arch_PromenadeTriumph",   archRoot, new Vector3(0f, -2.40f, -20.6f), Vector3.one, envMatMap);

            // 4 Curved Celestia Colonnade Arcades + Phase 2 Exact-Fit Royal Silk Canopies & Cascading Bougainvillea Vines!
            (string name, Vector3 pos, float yaw)[] colonnades =
            {
                ("Colonnade_NW", new Vector3(-11.4f, -2.40f, -25.4f),  -48f),
                ("Colonnade_NE", new Vector3( 11.4f, -2.40f, -25.4f),   48f),
                ("Colonnade_SW", new Vector3(-11.4f, -2.40f, -42.6f), -132f),
                ("Colonnade_SE", new Vector3( 11.4f, -2.40f, -42.6f),  132f),
            };
            foreach (var col in colonnades)
            {
                Quaternion rot = Quaternion.Euler(0f, col.yaw, 0f);
                InstantiateEnvMesh($"{envDir}/Arch_ColonnadeArc.fbx", col.name, archRoot, col.pos, Vector3.one, envMatMap, rot);
                InstantiateEnvMesh($"{envDir}/Overlay_ColonnadeCanopyVines.fbx", $"{col.name}_CanopyVines", archRoot, col.pos, Vector3.one, envMatMap, rot);
            }

            // Ceremonial Royal-Sapphire & Gold Carpet Runners + Triumphal Arch Drapes (creating an unbroken leading line Wharf -> Meridian Gate!)
            InstantiateEnvMesh($"{envDir}/Prop_CarpetRunner_StairA.fbx",   "CarpetRunner_StairA",   archRoot, new Vector3(0f, -4.80f, -57.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Prop_CarpetRunner_StairB.fbx",   "CarpetRunner_StairB",   archRoot, new Vector3(0f, -2.40f, -19.8f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Overlay_TriumphArchDrapes.fbx",  "TriumphArch_Drapes",    archRoot, new Vector3(0f, -2.40f, -20.6f), Vector3.one, envMatMap);

            // Unlockable Golden Meridian Shortcut Sky-Bridge (Blossom Garden NE Pier -> Stairway B Mid-Landing West!)
            GameObject goldenBridge = InstantiateEnvMesh($"{envDir}/SkyBridge_MeridianLight.fbx", "SkyBridge_MeridianLight", archRoot,
                new Vector3(-28.9f, -2.40f, -21.65f), Vector3.one, envMatMap, Quaternion.Euler(0f, 72.45f, 0f));
            if (goldenBridge != null)
            {
                // Flush smooth inclined BoxCollider inside the golden bridge so it activates cleanly when the puzzle is solved!
                var gbColGo = new GameObject("GoldenBridge_WalkDeck");
                gbColGo.transform.SetParent(goldenBridge.transform, false);
                gbColGo.transform.localPosition = new Vector3(0f, 0.58f, 12.8f);
                gbColGo.transform.localRotation = Quaternion.Euler(-2.7f, 0f, 0f);
                var gbBox = gbColGo.AddComponent<BoxCollider>();
                gbBox.size = new Vector3(3.3f, 0.50f, 26.0f);
                goldenBridge.SetActive(false); // Unlocks via 3-Pylon Meridian Resonance Puzzle!
            }

            // 4. Build Snag-Free Walkable Floor Slabs, Smooth Inclined Stair Ramps & Stone-Aligned Perimeter Colliders!
            BuildCitadelWalkableColliders(collidersRoot);

            // 5. Instantiate Hero Landmarks & Animated Ambient Spinners!
            // Zone 1: Docked High-Blue Sky-Skiff gently bobbing beside SW Jetty!
            GameObject skiff = InstantiateEnvMesh($"{envDir}/Prop_HighBlueSkySkiff.fbx", "Prop_HighBlueSkySkiff", propsRoot,
                new Vector3(-11.4f, -4.55f, -77.5f), Vector3.one, envMatMap, Quaternion.Euler(0f, 28f, 0f));
            if (skiff != null)
            {
                var bob = skiff.AddComponent<OverworldAmbientSpinner>();
                bob.spinDegreesPerSecond = Vector3.zero;
                bob.bobAmplitude = 0.14f;
                bob.bobFrequency = 0.75f;
            }

            // Zone 2: Astrolabe Fountain Centerpiece with spinning golden armillary ring!
            GameObject fountain = InstantiateEnvMesh($"{envDir}/Hero_AstrolabeFountain.fbx", "Hero_AstrolabeFountain", propsRoot,
                new Vector3(0f, -2.40f, -34.0f), Vector3.one, envMatMap);
            if (fountain != null)
            {
                Transform ring = FindChildDeep(fountain.transform, "Fountain_AstrolabeRing");
                if (ring != null)
                {
                    var sp = ring.gameObject.AddComponent<OverworldAmbientSpinner>();
                    sp.spinDegreesPerSecond = new Vector3(0f, 22f, 0f);
                    sp.bobAmplitude = 0.06f;
                    sp.bobFrequency = 1.2f;
                }
                AddStaticCylinderCollider(collidersRoot, "Col_AstrolabeFountain", new Vector3(0f, -1.20f, -34.0f), 4.25f, 2.4f);
            }

            // Zone 3A (West): Classical Marble Gazebo + Cascading Wisteria Canopy + Spring Spillway + Dual Sky-Waterfalls!
            InstantiateEnvMesh($"{envDir}/Hero_MarbleGazebo.fbx", "Hero_MarbleGazebo", propsRoot,
                new Vector3(-48.5f, -2.00f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Overlay_GazeboWisteriaCanopy.fbx", "Gazebo_WisteriaCanopy", propsRoot,
                new Vector3(-48.5f, -2.00f, -34.0f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Prop_GardenSpringSpillway.fbx", "Garden_SpringSpillway", propsRoot,
                new Vector3(-53.2f, -2.40f, -25.4f), Vector3.one, envMatMap, Quaternion.Euler(0f, 128f, 0f));
            InstantiateEnvMesh($"{envDir}/SkyWaterfall.fbx", "HighBlue_GardenWaterfall", propsRoot,
                new Vector3(-53.8f, -2.42f, -24.8f), new Vector3(1.15f, 1.35f, 1.15f), envMatMap, Quaternion.Euler(0f, 128f, 0f));
            InstantiateEnvMesh($"{envDir}/SkyWaterfall.fbx", "HighBlue_GardenSouthCascade", propsRoot,
                new Vector3(-45.5f, -2.42f, -47.9f), new Vector3(0.78f, 1.25f, 0.78f), envMatMap, Quaternion.Euler(0f, 180f, 0f));

            // Fix Bug #1 (Floating Wharf Trees): Anchor both Wharf flank trees onto sculpted cantilevered cliff-and-marble balconies!
            InstantiateEnvMesh($"{envDir}/Prop_CantileverTreeBalcony.fbx", "WharfTreeBalcony_West", propsRoot,
                new Vector3(-13.2f, -4.85f, -60.5f), Vector3.one, envMatMap, Quaternion.Euler(0f, 25f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_CantileverTreeBalcony.fbx", "WharfTreeBalcony_East", propsRoot,
                new Vector3( 13.2f, -4.85f, -63.0f), Vector3.one, envMatMap, Quaternion.Euler(0f, -140f, 0f));

            // Fix Bug #2 (Buried Garden Tree Roots) + Upgrade 3 Blossom Garden Trees to Distinct Weeping Sakura Silhouettes!
            (string fbx, Vector3 pos, float yaw, float sc, bool blossom)[] citadelTrees =
            {
                ("SanctuaryTree_Anime.fbx",     new Vector3(-13.2f, -4.85f, -60.5f),   25f, 1.05f, false), // Wharf West (on Cantilever Balcony)
                ("SanctuaryTree_Anime.fbx",     new Vector3( 13.2f, -4.85f, -63.0f), -140f, 1.02f, false), // Wharf East (on Cantilever Balcony)
                ("Flora_SakuraWeepingTree.fbx", new Vector3(-35.5f, -2.14f, -25.5f),   40f, 1.08f, true),  // Blossom Garden NE Weeping Sakura
                ("Flora_SakuraWeepingTree.fbx", new Vector3(-52.5f, -2.14f, -28.0f),  -65f, 1.04f, true),  // Blossom Garden NW Weeping Sakura
                ("Flora_SakuraWeepingTree.fbx", new Vector3(-52.0f, -2.14f, -42.5f),  115f, 1.12f, true),  // Blossom Garden SW Weeping Sakura
                ("SanctuaryTree_Anime.fbx",     new Vector3(-36.5f, -2.14f, -44.0f),  -20f, 1.10f, false), // Blossom Garden SE Emerald Contrast
                ("SanctuaryTree_Anime.fbx",     new Vector3(-43.5f, -2.14f, -21.5f),  170f, 1.04f, true),  // Blossom Garden North Classic Sakura
            };
            for (int t = 0; t < citadelTrees.Length; t++)
            {
                var tr = citadelTrees[t];
                bool useBlossomRemap = tr.blossom && tr.fbx == "SanctuaryTree_Anime.fbx";
                InstantiateEnvMesh($"{envDir}/{tr.fbx}", $"CitadelTree_{t}", propsRoot,
                    tr.pos, new Vector3(tr.sc, tr.sc, tr.sc), useBlossomRemap ? blossomMatMap : envMatMap,
                    Quaternion.Euler(0f, tr.yaw, 0f), applyImporterRemap: !useBlossomRemap);
                AddStaticCylinderCollider(collidersRoot, $"Col_TreeTrunk_{t}", tr.pos + Vector3.up * 1.4f, 0.48f, 2.8f);
            }

            // Zone 3B (East): Giant Rotating Brass-and-Marble Sky-Astrolabe Orrery + 2 Star-Sighting Telescopes!
            GameObject orrery = InstantiateEnvMesh($"{envDir}/Hero_AstralOrrery.fbx", "Hero_AstralOrrery", propsRoot,
                new Vector3(43.0f, -1.80f, -34.0f), Vector3.one, envMatMap);
            if (orrery != null)
            {
                AttachSpinner(FindChildDeep(orrery.transform, "Orrery_RingOuter"), new Vector3(0f,  10f, 0f));
                AttachSpinner(FindChildDeep(orrery.transform, "Orrery_RingMid"),   new Vector3(8f, -16f, 4f));
                AttachSpinner(FindChildDeep(orrery.transform, "Orrery_RingInner"), new Vector3(-12f, 24f, -8f));
                AttachSpinner(FindChildDeep(orrery.transform, "Orrery_CoreSun"),   new Vector3(0f,  35f, 0f), bobAmp: 0.08f, bobFreq: 1.5f);
                AddStaticCylinderCollider(collidersRoot, "Col_AstralOrrery", new Vector3(43.0f, -0.50f, -34.0f), 2.35f, 2.6f);
            }
            InstantiateEnvMesh($"{envDir}/Prop_StarTelescope.fbx", "StarTelescope_NE", propsRoot, new Vector3(52.8f, -2.40f, -28.0f), Vector3.one, envMatMap, Quaternion.Euler(0f,  52f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_StarTelescope.fbx", "StarTelescope_SE", propsRoot, new Vector3(52.8f, -2.40f, -40.0f), Vector3.one, envMatMap, Quaternion.Euler(0f, 128f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_StarTelescope.fbx", "StarTelescope_N",  propsRoot, new Vector3(44.2f, -2.40f, -21.8f), Vector3.one, envMatMap, Quaternion.Euler(0f,  14f, 0f));

            // Zone 4 Threshold Bollards (outside Battle Camera X frustum!) & Additional Distant Horizon Sky-Islets (360° vista!)
            InstantiateEnvMesh($"{envDir}/Prop_ThresholdBollard.fbx", "ThresholdBollard_West", propsRoot, new Vector3(-4.35f, 0.0f, -8.35f), Vector3.one, envMatMap);
            InstantiateEnvMesh($"{envDir}/Prop_ThresholdBollard.fbx", "ThresholdBollard_East", propsRoot, new Vector3( 4.35f, 0.0f, -8.35f), Vector3.one, envMatMap);

            // Phase 2 Sculpted 360-Degree Horizon Landmarks + Distant Cloud Collars (strictly below horizon spire tips!)
            (string fbx, Vector3 pos, Vector3 sc, float yaw, string collarFbx, float collarY, Vector3 collarSc)[] extraLandmarks =
            {
                ("DistantLandmark_AqueductSanctuary.fbx", new Vector3( 205f,  1.0f,  -24f), new Vector3(2.4f, 2.1f, 2.4f),  -78f, "CloudCollar_BillowRing_A.fbx", -24f, new Vector3(2.0f, 1.0f, 2.0f)),
                ("DistantLandmark_BlossomBelvedere.fbx",  new Vector3(-196f, -1.0f,  -18f), new Vector3(2.3f, 2.0f, 2.3f),   64f, "CloudCollar_BillowRing_B.fbx", -23f, new Vector3(1.9f, 1.0f, 1.9f)),
                ("DistantLandmark_AstralMonolith.fbx",    new Vector3( 168f, -4.0f, -138f), new Vector3(2.0f, 1.9f, 2.0f),  112f, "CloudCollar_BillowRing_A.fbx", -22f, new Vector3(1.8f, 0.95f, 1.8f)),
                ("DistantLandmark_AqueductSanctuary.fbx", new Vector3(-170f, -6.0f, -142f), new Vector3(2.1f, 1.8f, 2.1f), -130f, "CloudCollar_BillowRing_B.fbx", -22f, new Vector3(1.8f, 0.95f, 1.8f)),
            };
            for (int k = 0; k < extraLandmarks.Length; k++)
            {
                var el = extraLandmarks[k];
                InstantiateEnvMesh($"{envDir}/{el.fbx}", $"DistantCitadelLandmark_{k}", propsRoot, el.pos, el.sc, distantMatMap,
                    Quaternion.Euler(0f, el.yaw, 0f), applyImporterRemap: false);
                if (!string.IsNullOrEmpty(el.collarFbx))
                {
                    InstantiateEnvMesh($"{envDir}/{el.collarFbx}", $"DistantCitadelCloudCollar_{k}", propsRoot, el.pos + Vector3.up * el.collarY,
                        el.collarSc, distantMatMap, Quaternion.Euler(0f, el.yaw + 30f, 0f), applyImporterRemap: false);
                }
            }

            // Sky-Lantern Planters (warm amber glass + Forward+ practical golden point lights!) & Banners
            var lanternMatMap = new Dictionary<string, Material>(envMatMap)
            {
                ["Mat_Sanctuary_Crystal"] = warmLanternGlassMat
            };
            var warmLightsRoot = new GameObject("Citadel_WarmLanternLights").transform;
            warmLightsRoot.SetParent(citadelRoot, false);

            void SpawnWarmPoolLight(string lightName, Vector3 worldPos, Color col, float intensity, float range)
            {
                var lGo = new GameObject(lightName);
                lGo.transform.SetParent(warmLightsRoot, false);
                lGo.transform.position = worldPos;
                Light pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = col;
                pt.intensity = intensity;
                pt.range = range;
                pt.shadows = LightShadows.None;
                lGo.AddComponent<UniversalAdditionalLightData>();
            }

            (Vector3 pos, float yaw)[] lanterns =
            {
                (new Vector3(-4.9f, -4.80f, -57.8f),   0f),
                (new Vector3( 4.9f, -4.80f, -57.8f), 180f),
                (new Vector3(-6.5f, -2.40f, -45.5f),  25f),
                (new Vector3( 6.5f, -2.40f, -45.5f), -25f),
                (new Vector3(-6.5f, -2.40f, -22.5f), 155f),
                (new Vector3( 6.5f, -2.40f, -22.5f),-155f),
                (new Vector3(-15.2f,-2.40f, -38.2f),  90f),
                (new Vector3(-15.2f,-2.40f, -29.8f),  90f),
                (new Vector3( 15.2f,-2.40f, -38.2f), -90f),
                (new Vector3( 15.2f,-2.40f, -29.8f), -90f),
                (new Vector3(-30.5f,-2.40f, -37.2f), -90f),
                (new Vector3(-30.5f,-2.40f, -30.8f), -90f),
                (new Vector3(-42.5f,-2.40f, -28.6f),  35f),
                (new Vector3(-42.5f,-2.40f, -39.4f), 145f),
            };
            Color lanternAmber = new Color(1.00f, 0.66f, 0.26f);
            for (int i = 0; i < lanterns.Length; i++)
            {
                InstantiateEnvMesh($"{envDir}/Prop_SkyLanternPlanter.fbx", $"SkyLanternPlanter_{i}", propsRoot,
                    lanterns[i].pos, Vector3.one, lanternMatMap, Quaternion.Euler(0f, lanterns[i].yaw, 0f), applyImporterRemap: false);
                SpawnWarmPoolLight($"LanternWarmLight_{i}", lanterns[i].pos + Vector3.up * 2.25f, lanternAmber, 3.0f, 8.5f);
            }

            // Warm Hero Landmark Focal Pools (Gazebo Chandelier, Triumphal Arch Sconces, Fountain Armillary, Observatory Solar Core!)
            SpawnWarmPoolLight("Gazebo_ChandelierGlow",  new Vector3(-48.5f,  0.85f, -34.0f), new Color(1.00f, 0.70f, 0.30f), 4.6f, 12.5f);
            SpawnWarmPoolLight("TriumphArch_SconceWest", new Vector3( -4.8f,  0.40f, -20.6f), new Color(1.00f, 0.68f, 0.28f), 3.6f, 10.0f);
            SpawnWarmPoolLight("TriumphArch_SconceEast", new Vector3(  4.8f,  0.40f, -20.6f), new Color(1.00f, 0.68f, 0.28f), 3.6f, 10.0f);
            SpawnWarmPoolLight("Fountain_ArmillaryGlow", new Vector3(  0.0f,  0.45f, -34.0f), new Color(1.00f, 0.78f, 0.42f), 3.2f, 10.5f);
            SpawnWarmPoolLight("Orrery_SolarCoreGlow",   new Vector3( 43.0f,  1.40f, -34.0f), new Color(1.00f, 0.72f, 0.28f), 4.8f, 13.0f);

            InstantiateEnvMesh($"{envDir}/SanctuaryBanner.fbx", "WharfBanner_West", propsRoot, new Vector3(-10.5f, -1.6f, -61.0f), new Vector3(0.9f, 0.9f, 0.9f), envMatMap);
            InstantiateEnvMesh($"{envDir}/SanctuaryBanner.fbx", "WharfBanner_East", propsRoot, new Vector3( 10.5f, -1.6f, -61.0f), new Vector3(0.9f, 0.9f, 0.9f), envMatMap);

            // Fix Bug #2 (Buried Blossom Garden Grass): Lift all grass tufts cleanly onto raised beds (Y=-2.14) + dense wildflower shrubs breaking straight curbs!
            Vector3[] gardenGrass =
            {
                new Vector3(-34.2f, -2.14f, -27.2f), new Vector3(-37.4f, -2.14f, -24.5f), new Vector3(-33.4f, -2.14f, -24.8f),
                new Vector3(-49.8f, -2.14f, -26.8f), new Vector3(-53.4f, -2.14f, -25.4f), new Vector3(-47.2f, -2.14f, -24.2f),
                new Vector3(-51.6f, -2.14f, -39.5f), new Vector3(-54.2f, -2.14f, -43.0f), new Vector3(-48.6f, -2.14f, -44.2f),
                new Vector3(-36.2f, -2.14f, -42.5f), new Vector3(-41.5f, -2.14f, -44.2f), new Vector3(-33.2f, -2.14f, -42.0f),
                new Vector3(-44.8f, -2.14f, -22.8f), new Vector3(-32.8f, -2.14f, -39.5f), new Vector3(-38.8f, -2.14f, -40.8f),
                new Vector3(-36.5f, -2.14f, -27.5f), new Vector3(-53.2f, -2.14f, -29.8f), new Vector3(-50.2f, -2.14f, -41.6f),
                // Expanded meadow lushness around trees, curbs & gazebo edge
                new Vector3(-35.2f, -2.12f, -26.2f), new Vector3(-38.5f, -2.12f, -26.8f), new Vector3(-39.6f, -2.14f, -23.6f),
                new Vector3(-48.0f, -2.12f, -27.6f), new Vector3(-51.4f, -2.12f, -28.6f), new Vector3(-46.0f, -2.14f, -26.0f),
                new Vector3(-53.0f, -2.12f, -40.8f), new Vector3(-50.4f, -2.12f, -43.4f), new Vector3(-47.2f, -2.14f, -41.4f),
                new Vector3(-34.6f, -2.12f, -44.2f), new Vector3(-38.0f, -2.12f, -43.8f), new Vector3(-40.4f, -2.14f, -41.2f),
                new Vector3(-35.0f, -2.14f, -39.8f), new Vector3(-37.2f, -2.14f, -23.0f), new Vector3(-51.8f, -2.14f, -24.2f),
                new Vector3(-53.8f, -2.14f, -38.8f), new Vector3(-46.5f, -2.14f, -44.6f), new Vector3(-34.0f, -2.14f, -28.4f),
            };
            for (int g = 0; g < gardenGrass.Length; g++)
                InstantiateEnvMesh($"{envDir}/SanctuaryGrassTuft_Anime.fbx", $"GardenGrass_{g}", propsRoot,
                    gardenGrass[g], new Vector3(1.38f, 1.38f, 1.38f), envMatMap, Quaternion.Euler(0f, g * 47f, 0f));

            // 20 Lush Flowering Shrubs breaking Blossom Garden's straight marble curbs & colonnade bases!
            (Vector3 pos, float yaw, float sc, bool pink)[] gardenShrubs =
            {
                (new Vector3(-33.5f, -2.18f, -28.6f),  15f, 1.05f, false),
                (new Vector3(-36.2f, -2.18f, -28.6f),  80f, 0.96f, true),
                (new Vector3(-39.2f, -2.18f, -27.2f), 140f, 1.08f, false),
                (new Vector3(-35.8f, -2.16f, -24.0f),  45f, 1.15f, true),
                (new Vector3(-47.0f, -2.18f, -28.2f),  25f, 1.02f, true),
                (new Vector3(-51.8f, -2.16f, -27.2f), 110f, 1.14f, false),
                (new Vector3(-54.0f, -2.18f, -28.8f), 195f, 1.00f, true),
                (new Vector3(-48.4f, -2.18f, -23.6f), 260f, 1.06f, false),
                (new Vector3(-47.4f, -2.18f, -39.6f),  35f, 1.04f, true),
                (new Vector3(-52.4f, -2.16f, -41.8f), 130f, 1.18f, true),
                (new Vector3(-54.0f, -2.18f, -40.2f), 215f, 0.98f, false),
                (new Vector3(-49.2f, -2.18f, -45.2f), 305f, 1.08f, false),
                (new Vector3(-33.6f, -2.18f, -39.2f),  65f, 1.05f, true),
                (new Vector3(-36.8f, -2.18f, -39.2f), 155f, 0.95f, false),
                (new Vector3(-39.6f, -2.18f, -40.6f), 225f, 1.12f, true),
                (new Vector3(-36.4f, -2.16f, -44.6f), 310f, 1.16f, false),
                (new Vector3(-42.0f, -2.18f, -45.2f),  90f, 1.02f, true),
                (new Vector3(-42.8f, -2.18f, -22.2f), 185f, 1.04f, true),
                // Colonnade outer base floral clusters
                (new Vector3(-13.8f, -2.40f, -23.6f),  40f, 0.92f, false),
                (new Vector3( 13.8f, -2.40f, -23.6f), -40f, 0.92f, false),
            };
            for (int sh = 0; sh < gardenShrubs.Length; sh++)
            {
                var s = gardenShrubs[sh];
                string shrubFbx = s.pink ? "Flora_BlossomShrub_B.fbx" : "Flora_BlossomShrub_A.fbx";
                InstantiateEnvMesh($"{envDir}/{shrubFbx}", $"GardenShrub_{sh}", propsRoot,
                    s.pos, new Vector3(s.sc, s.sc, s.sc), envMatMap, Quaternion.Euler(0f, s.yaw, 0f));
            }

            // Phase 2 Environmental Storytelling Vignettes, Harbor Props, Benches, Cypresses, Amphorae & Balustrade Vines!
            // Zone 1 — Skiff Wharf Harbor Life (all clear of Stairway A, Waypoint & spawn!)
            InstantiateEnvMesh($"{envDir}/Prop_WharfGangplankAndMooring.fbx", "Wharf_GangplankMooring", propsRoot,
                new Vector3(-7.9f, -4.80f, -78.2f), Vector3.one, envMatMap, Quaternion.Euler(0f, 18f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_WharfCargoCluster.fbx", "Wharf_CargoWestA", propsRoot,
                new Vector3(-9.2f, -4.80f, -72.2f), Vector3.one, envMatMap, Quaternion.Euler(0f, 22f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_WharfCargoCluster.fbx", "Wharf_CargoWestB", propsRoot,
                new Vector3(-10.1f, -4.80f, -65.5f), new Vector3(0.92f, 0.92f, 0.92f), envMatMap, Quaternion.Euler(0f, -15f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_WharfKioskAwning.fbx", "Wharf_HarborKiosk", propsRoot,
                new Vector3(9.4f, -4.80f, -72.4f), Vector3.one, envMatMap, Quaternion.Euler(0f, -145f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_MarbleBench_Straight.fbx", "Wharf_BenchWest", propsRoot,
                new Vector3(-8.4f, -4.80f, -59.5f), Vector3.one, envMatMap, Quaternion.Euler(0f, 90f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_MarbleBench_Straight.fbx", "Wharf_BenchEast", propsRoot,
                new Vector3( 8.4f, -4.80f, -59.5f), Vector3.one, envMatMap, Quaternion.Euler(0f, -90f, 0f));

            // Zone 2 — Starlight Plaza NPC Workstations (Archivist Lyra & Skiffwright Taro), Benches & Bridgehead Amphorae!
            InstantiateEnvMesh($"{envDir}/Prop_ArchivistStation.fbx", "Plaza_LyraArchivistStation", propsRoot,
                new Vector3(-8.5f, -2.40f, -26.2f), Vector3.one, envMatMap, Quaternion.Euler(0f, 138f, 0f));
            InstantiateEnvMesh($"{envDir}/Prop_SkiffwrightBench.fbx", "Plaza_TaroSkiffwrightBench", propsRoot,
                new Vector3( 9.3f, -2.40f, -41.5f), Vector3.one, envMatMap, Quaternion.Euler(0f, -42f, 0f));

            (Vector3 pos, float yaw)[] curvedBenches =
            {
                // Starlight Plaza Fountain Ring (4 clear slots)
                (new Vector3( 6.0f, -2.40f, -28.0f), -135f),
                (new Vector3(-6.0f, -2.40f, -39.8f),   45f),
                (new Vector3( 6.2f, -2.40f, -40.2f),  -45f),
                (new Vector3(-8.8f, -2.40f, -31.2f),  108f),
                // Blossom Garden scenic seats
                (new Vector3(-43.0f, -2.40f, -46.2f),    0f),
                (new Vector3(-38.0f, -2.40f, -30.6f), -135f),
                (new Vector3(-48.5f, -2.40f, -21.2f),  180f),
                // Observatory Deck perimeter seats (outside patrol ring!)
                (new Vector3(51.8f, -2.40f, -25.2f), -135f),
                (new Vector3(51.8f, -2.40f, -42.8f),  -45f),
                (new Vector3(35.2f, -2.40f, -42.6f),   45f),
            };
            for (int cb = 0; cb < curvedBenches.Length; cb++)
                InstantiateEnvMesh($"{envDir}/Prop_MarbleBench_Curved.fbx", $"CitadelBench_{cb}", propsRoot,
                    curvedBenches[cb].pos, Vector3.one, envMatMap, Quaternion.Euler(0f, curvedBenches[cb].yaw, 0f));

            // Zone 3B — Astral Observatory Star-Chart Podiums (4 perimeter slots!)
            (Vector3 pos, float yaw)[] starPodiums =
            {
                (new Vector3(32.2f, -2.40f, -30.4f),  65f),
                (new Vector3(32.2f, -2.40f, -37.6f), 115f),
                (new Vector3(43.0f, -2.40f, -22.2f), 180f),
                (new Vector3(43.0f, -2.40f, -45.8f),   0f),
            };
            for (int sp = 0; sp < starPodiums.Length; sp++)
                InstantiateEnvMesh($"{envDir}/Prop_ObservatoryStarPodium.fbx", $"ObservatoryStarPodium_{sp}", propsRoot,
                    starPodiums[sp].pos, Vector3.one, envMatMap, Quaternion.Euler(0f, starPodiums[sp].yaw, 0f));

            // Classical Floral Amphora Alcove Urns (Bridge Mouths + Orrery Dais Diagonals!)
            Vector3[] alcoveUrnPositions =
            {
                new Vector3(-16.2f, -2.40f, -30.2f), new Vector3(-16.2f, -2.40f, -37.8f),
                new Vector3( 16.2f, -2.40f, -30.2f), new Vector3( 16.2f, -2.40f, -37.8f),
                new Vector3( 37.5f, -2.40f, -28.5f), new Vector3( 48.5f, -2.40f, -28.5f),
                new Vector3( 37.5f, -2.40f, -39.5f), new Vector3( 48.5f, -2.40f, -39.5f),
            };
            for (int au = 0; au < alcoveUrnPositions.Length; au++)
                InstantiateEnvMesh($"{envDir}/Prop_AmphoraAlcoveUrn.fbx", $"CitadelAmphora_{au}", propsRoot,
                    alcoveUrnPositions[au], Vector3.one, envMatMap, Quaternion.Euler(0f, au * 45f, 0f));

            // Tall Sculpted Mediterranean Columnar Cypresses in Marble Urns (instant vertical Okhema punctuation!)
            Vector3[] cypressPositions =
            {
                new Vector3(-10.6f, -4.80f, -58.2f), new Vector3( 10.6f, -4.80f, -58.2f),
                new Vector3( 10.8f, -4.80f, -73.4f), new Vector3(-10.6f, -4.80f, -73.4f),
                new Vector3( -6.3f, -2.40f, -21.2f), new Vector3(  6.3f, -2.40f, -21.2f),
                new Vector3( -5.8f, -2.40f, -46.8f), new Vector3(  5.8f, -2.40f, -46.8f),
                new Vector3( 29.8f, -2.40f, -27.2f), new Vector3( 29.8f, -2.40f, -40.8f),
            };
            for (int cy = 0; cy < cypressPositions.Length; cy++)
                InstantiateEnvMesh($"{envDir}/Flora_CypressColumnar.fbx", $"CitadelCypress_{cy}", propsRoot,
                    cypressPositions[cy], Vector3.one, envMatMap, Quaternion.Euler(0f, cy * 37f, 0f));

            // Cascading Bougainvillea & Ivy Balustrade Vine Garlands across Wharf, Plaza, Bridges, Garden & Observatory!
            (Vector3 pos, float yaw, bool alt)[] balustradeVines =
            {
                (new Vector3(-11.8f, -4.80f, -68.0f),  90f, false), (new Vector3( 11.8f, -4.80f, -68.0f), -90f, true),
                (new Vector3(-23.0f, -2.40f, -31.1f),   0f, false), (new Vector3(-23.0f, -2.40f, -36.9f), 180f, true),
                (new Vector3( 23.0f, -2.40f, -31.1f),   0f, true),  (new Vector3( 23.0f, -2.40f, -36.9f), 180f, false),
                (new Vector3(-36.5f, -2.40f, -47.8f), 180f, false), (new Vector3(-50.5f, -2.40f, -47.8f), 180f, true),
                (new Vector3(-55.6f, -2.40f, -34.0f),  90f, false), (new Vector3(-43.0f, -2.40f, -20.2f),   0f, true),
                (new Vector3( 43.0f, -2.40f, -20.6f),   0f, false), (new Vector3( 56.2f, -2.40f, -34.0f), -90f, true),
                (new Vector3( 43.0f, -2.40f, -47.4f), 180f, false), (new Vector3(-10.0f, -2.40f, -47.4f), 180f, true),
                (new Vector3( 10.0f, -2.40f, -47.4f), 180f, false), (new Vector3(  0.0f, -4.80f, -74.6f), 180f, true),
            };
            for (int bv = 0; bv < balustradeVines.Length; bv++)
            {
                var v = balustradeVines[bv];
                string vineFbx = v.alt ? "Prop_BalustradeVineDrape_B.fbx" : "Prop_BalustradeVineDrape_A.fbx";
                InstantiateEnvMesh($"{envDir}/{vineFbx}", $"CitadelBalustradeVine_{bv}", propsRoot,
                    v.pos, Vector3.one, envMatMap, Quaternion.Euler(0f, v.yaw, 0f));
            }

            // Phase 2 Living-World Ambient VFX (3D Sakura Petals, Fountain Splash & Mist, Lantern Fireflies, Waterfall Plumes!)
            Mesh petalMesh = LoadVfxMeshAsset($"{envDir}/VFX_SakuraPetal3D.fbx");
            Vector3[] lanternPositions = new Vector3[lanterns.Length];
            for (int li = 0; li < lanterns.Length; li++) lanternPositions[li] = lanterns[li].pos;
            OverworldLivingWorldVfx.BuildLivingWorldVfx(citadelRoot, petalMesh, vfxShader, lanternPositions);

            // Phase 2 Soaring Stylized Sky-Dove Flocks (3 flocks, 18 vertex-flapping celestial doves!)
            var flocksRoot = new GameObject("Citadel_SkyDoveFlocks").transform;
            flocksRoot.SetParent(citadelRoot, false);
            (string flockName, Vector3 center, float rx, float rz, float speed, int count)[] flockSpecs =
            {
                ("SkyFlock_PlazaGarden",   new Vector3(-16f, 11.5f, -34f), 26f, 20f,  0.22f, 7),
                ("SkyFlock_OrrerySanctum", new Vector3( 20f, 13.0f, -18f), 22f, 18f, -0.25f, 6),
                ("SkyFlock_WharfVista",    new Vector3(  4f,  7.5f, -56f), 18f, 14f,  0.28f, 5),
            };
            for (int fl = 0; fl < flockSpecs.Length; fl++)
            {
                var fs = flockSpecs[fl];
                var flockGo = new GameObject(fs.flockName);
                flockGo.transform.SetParent(flocksRoot, false);
                var flockCtrl = flockGo.AddComponent<OverworldSkyFlockController>();
                var birds = new List<Transform>();
                for (int b = 0; b < fs.count; b++)
                {
                    GameObject birdGo = InstantiateEnvMesh($"{envDir}/VFX_SkyDove.fbx", $"{fs.flockName}_Bird_{b}",
                        flockGo.transform, fs.center, new Vector3(0.85f, 0.85f, 0.85f), envMatMap);
                    if (birdGo != null) birds.Add(birdGo.transform);
                }
                flockCtrl.ConfigureFlock(fs.center, fs.rx, fs.rz, fs.speed, birds);
            }

            // 6. Wire ALL Interactive HSR Overworld Gameplay Objects!
            var allInteractables = new List<OverworldInteractable>();

            // 6a. 3 Space-Anchor / Meridian Waypoint Beacons (Heal + Fast-Travel!)
            allInteractables.Add(CreateWaypointAnchor(envDir, propsRoot, envMatMap, "wp_skiff_wharf", "Meridian Skiff Wharf",
                new Vector3(5.2f, -4.80f, -66.5f), new Vector3(2.8f, -4.80f, -66.5f), 0f));
            allInteractables.Add(CreateWaypointAnchor(envDir, propsRoot, envMatMap, "wp_colonnade_plaza", "Starlight Colonnade Plaza",
                new Vector3(-11.2f, -2.40f, -39.5f), new Vector3(-8.8f, -2.40f, -38.5f), 35f));
            allInteractables.Add(CreateWaypointAnchor(envDir, propsRoot, envMatMap, "wp_meridian_sanctum", "Upper Meridian Sanctum",
                new Vector3(4.35f, -1.20f, -14.1f), new Vector3(1.2f, -1.20f, -14.1f), 0f));

            // 6b. 5 Ornate Hinged Treasure Chests (Common, Bountiful & Locked Luxurious Puzzle Reward!)
            allInteractables.Add(CreateTreasureChest(envDir, propsRoot, envMatMap, "chest_wharf_01", "Sanctuary Coffer",
                ChestTier.Common, 160, 1, new Vector3(10.2f, -4.80f, -62.5f), -135f, startsLocked: false, isVariantMat: false));
            allInteractables.Add(CreateTreasureChest(envDir, propsRoot, envMatMap, "chest_plaza_nw", "Colonnade Coffer",
                ChestTier.Common, 160, 1, new Vector3(-13.8f, -2.40f, -22.4f), 135f, startsLocked: false, isVariantMat: false));
            allInteractables.Add(CreateTreasureChest(envDir, propsRoot, envMatMap, "chest_plaza_ne", "Bountiful Starlight Chest",
                ChestTier.Bountiful, 320, 2, new Vector3(14.2f, -2.40f, -23.0f), -135f, startsLocked: false, isVariantMat: false));
            OverworldInteractable luxChest = CreateTreasureChest(envDir, propsRoot, luxChestMatMap, "chest_garden_luxurious", "Luxurious Meridian Relic Chest",
                ChestTier.Luxurious, 800, 5, new Vector3(-31.2f, -2.40f, -22.2f), -135f, startsLocked: true, isVariantMat: true);
            allInteractables.Add(luxChest);
            allInteractables.Add(CreateTreasureChest(envDir, propsRoot, envMatMap, "chest_observatory_bountiful", "Astral Observatory Bountiful Chest",
                ChestTier.Bountiful, 320, 2, new Vector3(54.4f, -2.40f, -34.0f), -90f, startsLocked: false, isVariantMat: false));

            // 6c. 3-Pylon Meridian Resonance Puzzle (West Blossom Garden -> unlocks Golden Shortcut Bridge + Luxurious Chest!)
            var puzzleGo = new GameObject("Puzzle_MeridianResonance");
            puzzleGo.transform.SetParent(propsRoot, false);
            var puzzleCtrl = puzzleGo.AddComponent<ResonancePuzzleBridgeController>();
            var pylons = new List<OverworldInteractable>
            {
                CreateResonancePylon(envDir, puzzleGo.transform, envMatMap, "pylon_garden_01", "Resonance Pylon I",   0, new Vector3(-34.8f, -2.40f, -41.2f), puzzleCtrl),
                CreateResonancePylon(envDir, puzzleGo.transform, envMatMap, "pylon_garden_02", "Resonance Pylon II",  1, new Vector3(-48.5f, -2.00f, -34.0f), puzzleCtrl),
                CreateResonancePylon(envDir, puzzleGo.transform, envMatMap, "pylon_garden_03", "Resonance Pylon III", 2, new Vector3(-46.8f, -2.40f, -23.6f), puzzleCtrl),
            };
            puzzleCtrl.Configure(pylons, goldenBridge, luxChest);
            allInteractables.AddRange(pylons);

            // 6d. 12 Breakable Sky-Amphorae + 4 Breakable Meridian Crystal Nodes (Layer 2 = Ignore Raycast for clean camera!)
            Vector3[] amphoraPositions =
            {
                new Vector3( 8.6f, -4.80f, -69.2f), new Vector3( 9.3f, -4.80f, -68.4f), new Vector3( 8.9f, -4.80f, -70.0f),
                new Vector3(-12.6f,-2.40f, -42.8f), new Vector3(-13.3f,-2.40f, -42.1f), new Vector3(-12.2f,-2.40f, -43.5f),
                new Vector3( 12.6f,-2.40f, -25.2f), new Vector3( 13.2f,-2.40f, -24.5f), new Vector3( 12.1f,-2.40f, -26.0f),
                new Vector3(-39.5f,-2.40f, -45.2f), new Vector3(-40.3f,-2.40f, -45.6f), new Vector3(-38.8f,-2.40f, -45.8f),
            };
            for (int a = 0; a < amphoraPositions.Length; a++)
                allInteractables.Add(CreateBreakableProp(envDir, "Prop_BreakableAmphora.fbx", propsRoot, envMatMap, $"amphora_{a}", "Celestial Amphora", 60, amphoraPositions[a], a * 53f));

            Vector3[] crystalNodePositions =
            {
                new Vector3(41.5f, -2.40f, -22.2f), new Vector3(46.2f, -2.40f, -23.0f),
                new Vector3(39.0f, -2.40f, -44.8f), new Vector3(48.4f, -2.40f, -44.2f),
            };
            for (int c = 0; c < crystalNodePositions.Length; c++)
                allInteractables.Add(CreateBreakableProp(envDir, "Prop_BreakableCrystalNode.fbx", propsRoot, envMatMap, $"crystal_node_{c}", "Meridian Crystal Cluster", 80, crystalNodePositions[c], c * 85f));

            // 6e. 2 Friendly Interactive Sanctuary NPCs (Archivist Lyra & Skiffwright Taro!)
            CharacterDefinitionSO nyxHero = allPlayableHeroes.Find(h => h != null && h.CharacterId == "char_nyx_valen");
            CharacterDefinitionSO renHero = allPlayableHeroes.Find(h => h != null && h.CharacterId == "char_ren_vance");
            CharacterDefinitionSO caelumHero = allPlayableHeroes.Find(h => h != null && h.CharacterId == "char_caelum_orin");
            CharacterDefinitionSO kaelHero = allPlayableHeroes.Find(h => h != null && h.CharacterId == "char_soraia_kael");

            allInteractables.Add(CreateFriendlyNpc(actorsRoot, "npc_archivist_lyra", "Archivist Lyra", "char_nyx_valen",
                nyxHero != null ? nyxHero.CharacterPrefab : null,
                new Vector3(-7.2f, -2.40f, -27.4f), 135f, new Color(0.76f, 0.58f, 1.0f),
                new[]
                {
                    "Welcome back to the Meridian Promenade, Captain. The High-Blue winds grow restless near the upper sanctum.",
                    "Three Resonance Pylons in the Whispering Blossom Garden to the west still sleep. Awaken all three to summon the Golden Meridian Bridge and unseal the ancient relic chest!",
                    "And beware the patrolling Rift-Mist Sentinels — strike first with [Left Click] to shatter their guard before battle begins!"
                }));

            allInteractables.Add(CreateFriendlyNpc(actorsRoot, "npc_skiffwright_taro", "Skiffwright Taro", "char_caelum_orin",
                caelumHero != null ? caelumHero.CharacterPrefab : null,
                new Vector3(7.8f, -2.40f, -40.2f), -45f, new Color(0.32f, 0.88f, 0.72f),
                new[]
                {
                    "Your High-Blue Sky-Skiff is moored safely at the South Wharf. The levitation crystals are humming at peak resonance!",
                    "Take the East Sky-Bridge to the Astral Observatory Deck if you want a clear look at the brass Orrery — I spotted an unguarded Bountiful Chest overlooking the cloud sea."
                }));

            // 7. Create Lightweight Patrol Enemy SOs & Overworld Patrols + Overworld Boss Warden Veyr!
            CharacterDefinitionSO sentinelDef = CreateOverworldPatrolEnemyDef(bossVeyr, "Enemy_RiftSentinel", "enemy_rift_sentinel", "Rift-Mist Sentinel", 4200, 320, 40);
            CharacterDefinitionSO vanguardDef = CreateOverworldPatrolEnemyDef(bossVeyr, "Enemy_AstralVanguard", "enemy_astral_vanguard", "Astral Meridian Vanguard", 4800, 350, 50);

            // Spawn Player Overworld Exploration Controller + Camera + HUD!
            var spawnPtGo = new GameObject("Overworld_PlayerSpawn");
            spawnPtGo.transform.SetParent(citadelRoot, false);
            spawnPtGo.transform.position = new Vector3(0.0f, -4.80f, -71.5f);
            spawnPtGo.transform.rotation = Quaternion.identity;

            var playerRoot = new GameObject("OverworldPlayerRoot");
            playerRoot.transform.SetParent(actorsRoot, false);
            playerRoot.transform.position = spawnPtGo.transform.position;
            playerRoot.transform.rotation = spawnPtGo.transform.rotation;
            var explorer = playerRoot.AddComponent<OverworldExplorationController>();

            var owCam = cam.gameObject.GetComponent<OverworldCameraController>();
            if (owCam == null) owCam = cam.gameObject.AddComponent<OverworldCameraController>();
            owCam.Configure(playerRoot.transform);
            owCam.enabled = false; // Enabled cleanly on Play by SkyHubController.EnterOverworldMode so EditMode legacy captures stay 100% untouched!

            var owHud = sm.gameObject.GetComponent<OverworldHudController>();
            if (owHud == null) owHud = sm.gameObject.AddComponent<OverworldHudController>();
            owHud.Configure(explorer, owCam, hub, uiTheme);
            owHud.SetWorldMapBounds(new Vector2(-60f, -85f), new Vector2(60f, 15f));

            CombatAudioService audioSvc = sm.GetComponent<CombatAudioService>() ?? sm.gameObject.AddComponent<CombatAudioService>();
            explorer.Configure(owCam, hub, owHud, vfxCtrl, audioSvc, spawnPtGo.transform);

            // Overworld Patrol #1 (West Blossom Garden) & Patrol #2 (East Observatory Deck)
            var patrols = new List<OverworldEnemyPatrol>
            {
                CreateOverworldPatrol(actorsRoot, "patrol_garden_sentinel", "Rift-Mist Sentinel",
                    new List<CharacterDefinitionSO> { sentinelDef },
                    new[] { new Vector3(-34.5f, -2.40f, -34.0f), new Vector3(-41.0f, -2.40f, -29.5f), new Vector3(-41.0f, -2.40f, -38.5f) },
                    bossVeyr != null ? bossVeyr.CharacterPrefab : null, 0.62f, hub, explorer, vfxCtrl, audioSvc, 240, 2),
                CreateOverworldPatrol(actorsRoot, "patrol_observatory_vanguard", "Astral Meridian Vanguard",
                    new List<CharacterDefinitionSO> { vanguardDef, sentinelDef },
                    new[] { new Vector3(43.0f, -2.40f, -24.5f), new Vector3(51.5f, -2.40f, -34.0f), new Vector3(43.0f, -2.40f, -43.5f), new Vector3(34.5f, -2.40f, -34.0f) },
                    bossVeyr != null ? bossVeyr.CharacterPrefab : null, 0.66f, hub, explorer, vfxCtrl, audioSvc, 320, 3),
            };

            // Overworld Boss Challenge Anchor: Warden Veyr hovering majestically on Zone 4 Meridian Sanctum!
            GameObject bossAnchor = CreateOverworldBossChallenge(actorsRoot, bossVeyr, new Vector3(0f, 0f, 2.55f), allInteractables);

            owHud.RegisterWorldObjects(allInteractables, patrols);
            hub.ConfigureOverworld(explorer, owCam, owHud, bossAnchor, startInOverworld: true);

            // Keep default hero roster serialized cleanly on explorer for preview safety
            var previewRoster = new List<CharacterDefinitionSO>();
            if (kaelHero != null) previewRoster.Add(kaelHero);
            if (renHero != null) previewRoster.Add(renHero);
            if (caelumHero != null) previewRoster.Add(caelumHero);
            if (nyxHero != null) previewRoster.Add(nyxHero);
            explorer.RefreshPartyRoster(previewRoster, 0);
            explorer.SetAvatarVisible(false); // Shown cleanly on Play Mode start or during Overworld preview captures!

            Debug.Log("[BeyondTheBlue] Built complete 114m x 94m High-Blue Citadel Semi-Open-World (4 islands, 3 bridges, 12 landmarks/props, 3-pylon puzzle, 5 chests, 2 NPCs, 2 patrols, HSR HUD & Minimap)!");
        }

        // ==================== Snag-Free Walkable Collider Builder ====================
        private static void BuildCitadelWalkableColliders(Transform root)
        {
            // Zone 1: Skiff Wharf (Y = -4.80) + SW Jetty
            AddBoxCol(root, "Floor_Wharf",       new Vector3(0f, -5.20f, -66.0f),    new Vector3(24.4f, 0.80f, 18.4f));
            AddBoxCol(root, "Floor_WharfJetty",  new Vector3(-5.5f, -5.20f, -78.5f), new Vector3(5.4f, 0.80f, 7.6f));

            // Stairway A: Wharf (-4.80 at Z=-57) -> Plaza (-2.40 at Z=-48), 14.93 deg smooth inclined ramp!
            AddRampCol(root, "Ramp_StairwayA",   new Vector3(0f, -3.60f, -52.5f), new Vector3(8.2f, 0.60f, 9.8f), -14.93f);
            AddBoxCol(root,  "Rail_StairA_W",    new Vector3(-4.45f, -2.8f, -52.5f), new Vector3(0.70f, 3.2f, 9.2f));
            AddBoxCol(root,  "Rail_StairA_E",    new Vector3( 4.45f, -2.8f, -52.5f), new Vector3(0.70f, 3.2f, 9.2f));

            // Zone 2: Starlight Colonnade Plaza (Y = -2.40)
            AddBoxCol(root, "Floor_Plaza",       new Vector3(0f, -2.80f, -34.0f), new Vector3(34.6f, 0.80f, 28.6f));

            // West & East Marble Sky-Bridges (3-segment smooth parabolic deck + North/South stone rail barriers!)
            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "W" : "E";
                float cx = side * 23.0f;
                AddRampCol(root, $"Bridge_{tag}_Seg1", new Vector3(cx - 4.0f, -2.18f, -34.0f), new Vector3(4.5f, 0.55f, 5.6f), 0f, -11.5f);
                AddBoxCol(root,  $"Bridge_{tag}_Apex", new Vector3(cx,        -1.82f, -34.0f), new Vector3(4.4f, 0.55f, 5.6f));
                AddRampCol(root, $"Bridge_{tag}_Seg3", new Vector3(cx + 4.0f, -2.18f, -34.0f), new Vector3(4.5f, 0.55f, 5.6f), 0f,  11.5f);
                AddBoxCol(root,  $"Bridge_{tag}_RailN", new Vector3(cx, -1.20f, -30.95f), new Vector3(12.2f, 2.2f, 0.55f));
                AddBoxCol(root,  $"Bridge_{tag}_RailS", new Vector3(cx, -1.20f, -37.05f), new Vector3(12.2f, 2.2f, 0.55f));
            }

            // Zone 3A (West): Whispering Blossom Garden (Y = -2.40) + Gazebo Dais (Y = -2.00) + NE Promontory Pier
            AddBoxCol(root, "Floor_BlossomGarden", new Vector3(-43.0f, -2.80f, -34.0f), new Vector3(28.6f, 0.80f, 28.6f));
            AddBoxCol(root, "Floor_GazeboDais",    new Vector3(-48.5f, -2.20f, -34.0f), new Vector3(9.4f, 0.40f, 9.4f));
            AddBoxCol(root, "Floor_GardenNEPier",  new Vector3(-28.6f, -2.80f, -21.6f), new Vector3(4.6f, 0.80f, 4.6f));

            // Zone 3B (East): Astral Observatory Deck (Y = -2.40) + Stepped Orrery Dais (Y = -1.80)
            AddBoxCol(root, "Floor_Observatory",   new Vector3(43.0f, -2.80f, -34.0f), new Vector3(28.6f, 0.80f, 28.6f));
            AddBoxCol(root, "Floor_OrreryDais",    new Vector3(43.0f, -2.10f, -34.0f), new Vector3(12.6f, 0.60f, 12.6f));

            // Stairway B (Grand Ascent): Plaza (-2.40 at Z=-19.8) -> Mid-Landing (-1.20 at Z=-15.3..-12.9) -> Sanctum (0.00 at Z=-8.4)
            AddRampCol(root, "Ramp_StairB1",       new Vector3(0f, -1.80f, -17.55f), new Vector3(7.2f, 0.60f, 5.2f), -14.93f);
            AddBoxCol(root,  "Floor_MidLanding",   new Vector3(0.4f, -1.55f, -14.1f), new Vector3(11.4f, 0.70f, 2.9f));
            AddRampCol(root, "Ramp_StairB2",       new Vector3(0f, -0.60f, -10.65f), new Vector3(7.2f, 0.60f, 5.2f), -14.93f);
            AddBoxCol(root,  "Floor_StairB_Apron", new Vector3(0f, -0.35f,  -7.85f), new Vector3(7.6f, 0.70f, 1.8f));

            // Zone 4: Upper Meridian Gate Sanctum Deck (Y = 0.00, R = 8.05) + Gate Pillars (NEVER block arch center!)
            AddBoxCol(root, "Floor_SanctumDeck",   new Vector3(0f, -0.40f, 0f),      new Vector3(16.4f, 0.80f, 16.4f));
            AddBoxCol(root, "Col_GatePillar_W",    new Vector3(-4.45f, 3.0f, 7.6f),  new Vector3(2.2f, 6.0f, 2.2f));
            AddBoxCol(root, "Col_GatePillar_E",    new Vector3( 4.45f, 3.0f, 7.6f),  new Vector3(2.2f, 6.0f, 2.2f));

            // Stone-aligned perimeter rail barriers on outer drop-offs (open at all stairways & bridges!)
            AddBoxCol(root, "Wall_Wharf_S_E",      new Vector3( 4.5f, -3.8f, -75.2f), new Vector3(15.0f, 2.0f, 0.6f));
            AddBoxCol(root, "Wall_Wharf_S_W",      new Vector3(-10.2f,-3.8f, -75.2f), new Vector3(4.0f, 2.0f, 0.6f));
            AddBoxCol(root, "Wall_Wharf_W",        new Vector3(-12.2f,-3.8f, -66.0f), new Vector3(0.6f, 2.0f, 18.4f));
            AddBoxCol(root, "Wall_Wharf_E",        new Vector3( 12.2f,-3.8f, -66.0f), new Vector3(0.6f, 2.0f, 18.4f));
            AddBoxCol(root, "Wall_Garden_W",       new Vector3(-57.2f,-1.4f, -34.0f), new Vector3(0.6f, 2.0f, 28.4f));
            AddBoxCol(root, "Wall_Garden_S",       new Vector3(-43.0f,-1.4f, -48.2f), new Vector3(28.4f, 2.0f, 0.6f));
            AddBoxCol(root, "Wall_Garden_N",       new Vector3(-44.5f,-1.4f, -19.8f), new Vector3(25.0f, 2.0f, 0.6f));
            AddBoxCol(root, "Wall_Obs_E",          new Vector3( 57.2f,-1.4f, -34.0f), new Vector3(0.6f, 2.0f, 28.4f));
            AddBoxCol(root, "Wall_Obs_N",          new Vector3( 43.0f,-1.4f, -19.8f), new Vector3(28.4f, 2.0f, 0.6f));
            AddBoxCol(root, "Wall_Obs_S",          new Vector3( 43.0f,-1.4f, -48.2f), new Vector3(28.4f, 2.0f, 0.6f));
            AddBoxCol(root, "Wall_Sanctum_N",      new Vector3(0f, 1.0f, 8.2f),       new Vector3(16.4f, 2.2f, 0.8f));
        }

        private static void AddBoxCol(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static void AddRampCol(Transform parent, string name, Vector3 pos, Vector3 size, float pitchX, float rollZ = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(pitchX, 0f, rollZ);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static void AddStaticCylinderCollider(Transform parent, string name, Vector3 pos, float radius, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var cc = go.AddComponent<CapsuleCollider>();
            cc.radius = radius;
            cc.height = height;
        }

        private static void AttachSpinner(Transform target, Vector3 spinDeg, float bobAmp = 0f, float bobFreq = 1f)
        {
            if (target == null) return;
            var sp = target.gameObject.AddComponent<OverworldAmbientSpinner>();
            sp.spinDegreesPerSecond = spinDeg;
            sp.bobAmplitude = bobAmp;
            sp.bobFrequency = bobFreq;
        }

        private static Transform FindChildDeep(Transform root, string exactName)
        {
            if (root == null) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindChildDeep(root.GetChild(i), exactName);
                if (f != null) return f;
            }
            return null;
        }

        // ==================== Interactive Overworld Entity Factories ====================
        private static OverworldInteractable CreateWaypointAnchor(
            string envDir, Transform parent, Dictionary<string, Material> matMap,
            string id, string zoneName, Vector3 pos, Vector3 spawnPos, float spawnYaw)
        {
            GameObject go = InstantiateEnvMesh($"{envDir}/Prop_WaypointAnchor.fbx", $"Waypoint_{id}", parent, pos, Vector3.one, matMap);
            if (go == null) go = new GameObject($"Waypoint_{id}");
            var inter = go.AddComponent<OverworldInteractable>();
            inter.InteractableId = id;
            inter.Kind = InteractableKind.WaypointBeacon;
            inter.DisplayName = zoneName;
            inter.ZoneName = zoneName;
            inter.ActionPrompt = $"Attune {zoneName}";
            inter.InteractRadius = 3.4f;
            inter.MarkerOffset = new Vector3(0f, 3.6f, 0f);

            var spGo = new GameObject("FastTravelSpawn");
            spGo.transform.SetParent(go.transform, false);
            spGo.transform.position = spawnPos;
            spGo.transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
            inter.FastTravelSpawnPoint = spGo.transform;

            Transform crys = FindChildDeep(go.transform, "Anchor_Crystal");
            if (crys != null)
            {
                AttachSpinner(crys, new Vector3(0f, 32f, 0f), bobAmp: 0.12f, bobFreq: 1.6f);
                inter.GlowAccentRenderer = crys.GetComponentInChildren<Renderer>();
            }
            var lGo = new GameObject("AnchorLight");
            lGo.transform.SetParent(go.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 2.4f, 0f);
            Light lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.36f, 0.88f, 1.0f);
            lt.intensity = 2.8f;
            lt.range = 8.5f;
            lt.shadows = LightShadows.None;
            lGo.AddComponent<UniversalAdditionalLightData>();
            return inter;
        }

        private static OverworldInteractable CreateTreasureChest(
            string envDir, Transform parent, Dictionary<string, Material> matMap,
            string id, string displayName, ChestTier tier, int gems, int tokens,
            Vector3 pos, float yaw, bool startsLocked, bool isVariantMat = false)
        {
            GameObject go = InstantiateEnvMesh($"{envDir}/Prop_TreasureChest.fbx", $"Chest_{id}", parent, pos, Vector3.one, matMap,
                Quaternion.Euler(0f, yaw, 0f), applyImporterRemap: !isVariantMat);
            if (go == null) go = new GameObject($"Chest_{id}");
            var inter = go.AddComponent<OverworldInteractable>();
            inter.InteractableId = id;
            inter.Kind = InteractableKind.TreasureChest;
            inter.ChestRarity = tier;
            inter.DisplayName = displayName;
            inter.ActionPrompt = $"Open {displayName}";
            inter.GemReward = gems;
            inter.TokenReward = tokens;
            inter.InteractRadius = 2.9f;
            inter.MarkerOffset = new Vector3(0f, 1.65f, 0f);
            inter.StartsLocked = startsLocked;
            inter.ChestLidPivot = FindChildDeep(go.transform, "Chest_Lid");
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.42f, 0f);
            col.size = new Vector3(1.25f, 0.85f, 0.85f);
            return inter;
        }

        private static OverworldInteractable CreateResonancePylon(
            string envDir, Transform parent, Dictionary<string, Material> matMap,
            string id, string displayName, int pylonIdx, Vector3 pos, ResonancePuzzleBridgeController puzzle)
        {
            GameObject go = InstantiateEnvMesh($"{envDir}/Prop_ResonancePylon.fbx", $"Pylon_{id}", parent, pos, Vector3.one, matMap);
            if (go == null) go = new GameObject($"Pylon_{id}");
            var inter = go.AddComponent<OverworldInteractable>();
            inter.InteractableId = id;
            inter.Kind = InteractableKind.ResonancePylon;
            inter.DisplayName = displayName;
            inter.ActionPrompt = $"Resonate {displayName}";
            inter.PylonIndex = pylonIdx;
            inter.PuzzleController = puzzle;
            inter.InteractRadius = 3.1f;
            inter.MarkerOffset = new Vector3(0f, 2.8f, 0f);
            Transform core = FindChildDeep(go.transform, "Pylon_Core");
            if (core != null)
            {
                AttachSpinner(core, new Vector3(0f, 40f, 0f), bobAmp: 0.08f, bobFreq: 2.0f);
                inter.GlowAccentRenderer = core.GetComponentInChildren<Renderer>();
            }
            var cc = go.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 1.1f, 0f);
            cc.radius = 0.62f;
            cc.height = 2.2f;
            return inter;
        }

        private static OverworldInteractable CreateBreakableProp(
            string envDir, string fbxName, Transform parent, Dictionary<string, Material> matMap,
            string id, string displayName, int gems, Vector3 pos, float yaw)
        {
            GameObject go = InstantiateEnvMesh($"{envDir}/{fbxName}", $"Breakable_{id}", parent, pos, Vector3.one, matMap, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) go = new GameObject($"Breakable_{id}");
            go.layer = 2; // Ignore Raycast so OverworldCamera SphereCast never snags on amphorae!
            var inter = go.AddComponent<OverworldInteractable>();
            inter.InteractableId = id;
            inter.Kind = InteractableKind.BreakableAmphora;
            inter.DisplayName = displayName;
            inter.ActionPrompt = $"Smash {displayName}";
            inter.GemReward = gems;
            inter.InteractRadius = 2.6f;
            inter.MarkerOffset = new Vector3(0f, 1.35f, 0f);
            inter.IntactVisualRoot = go;
            var cc = go.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 0.52f, 0f);
            cc.radius = 0.48f;
            cc.height = 1.15f;
            return inter;
        }

        private static OverworldInteractable CreateFriendlyNpc(
            Transform parent, string id, string displayName, string portraitCharId,
            GameObject visualPrefab, Vector3 pos, float yaw, Color accentColor, string[] lines)
        {
            var go = new GameObject($"NPC_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (visualPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab);
                rig.name = "NpcVisual";
                rig.transform.SetParent(go.transform, false);
                rig.transform.localPosition = Vector3.zero;
                rig.transform.localRotation = Quaternion.identity;
            }
            var inter = go.AddComponent<OverworldInteractable>();
            inter.InteractableId = id;
            inter.Kind = InteractableKind.NpcDialogue;
            inter.DisplayName = displayName;
            inter.ActionPrompt = $"Speak with {displayName}";
            inter.NpcSpeakerId = portraitCharId;
            inter.NpcTitle = displayName;
            inter.NpcAccentColor = accentColor;
            inter.DialogueLines = lines;
            inter.InteractRadius = 3.3f;
            inter.MarkerOffset = new Vector3(0f, 2.25f, 0f);
            return inter;
        }

        private static CharacterDefinitionSO CreateOverworldPatrolEnemyDef(
            CharacterDefinitionSO templateBoss, string assetName, string charId, string displayName, int maxHp, int atk, int guard)
        {
            CharacterDefinitionSO def = CreateCharacter(
                assetName, charId, displayName, "High-Blue Patrol",
                Rarity.FourStar, ElementType.Abyss, new Color(0.28f, 0.56f, 0.92f),
                maxHp: maxHp, atk: atk, def: 380, spd: 112, maxGuard: guard, isBoss: false,
                canEquipFruit: false, defaultFruit: null,
                basic: templateBoss != null ? templateBoss.BasicSkill : null,
                style: templateBoss != null ? templateBoss.StyleSkill : null,
                oath: null,
                burst: templateBoss != null ? templateBoss.PersonalBurst : null);
            def.Level = 76;
            def.Weaknesses = new[] { ElementType.Iron, ElementType.Gale, ElementType.Solar };
            if (templateBoss != null)
            {
                def.CharacterPrefab = templateBoss.CharacterPrefab;
                def.PortraitSprite = templateBoss.PortraitSprite;
            }
            EditorUtility.SetDirty(def);
            return def;
        }

        private static OverworldEnemyPatrol CreateOverworldPatrol(
            Transform parent, string id, string title, List<CharacterDefinitionSO> enemies,
            Vector3[] waypointPositions, GameObject modelPrefab, float modelScale,
            SkyHubController hub, OverworldExplorationController player, CombatVfxController vfx, CombatAudioService audio,
            int gemReward, int tokenReward)
        {
            var go = new GameObject($"OverworldEnemy_{id}");
            go.transform.SetParent(parent, false);
            go.transform.position = waypointPositions[0];
            go.layer = 2; // Ignore Raycast for clean camera SphereCast!

            var wpRoot = new GameObject($"{id}_Waypoints").transform;
            wpRoot.SetParent(parent, false);
            var wps = new Transform[waypointPositions.Length];
            for (int i = 0; i < waypointPositions.Length; i++)
            {
                var wp = new GameObject($"WP_{i}").transform;
                wp.SetParent(wpRoot, false);
                wp.position = waypointPositions[i];
                wps[i] = wp;
            }

            GameObject modelRoot = null;
            if (modelPrefab != null)
            {
                modelRoot = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
                modelRoot.name = "EnemyWorldModel";
                modelRoot.transform.SetParent(go.transform, false);
                modelRoot.transform.localPosition = Vector3.zero;
                modelRoot.transform.localScale = Vector3.one * modelScale;
            }

            var cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1.15f, 0f);
            cap.radius = 0.65f;
            cap.height = 2.3f;

            var pat = go.AddComponent<OverworldEnemyPatrol>();
            pat.Configure(id, title, enemies, wps, modelRoot, hub, player, vfx, audio, gemReward, tokenReward);
            return pat;
        }

        private static GameObject CreateOverworldBossChallenge(
            Transform parent, CharacterDefinitionSO bossVeyr, Vector3 pos, List<OverworldInteractable> list)
        {
            var go = new GameObject("OverworldBoss_WardenVeyr");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            if (bossVeyr != null && bossVeyr.CharacterPrefab != null)
            {
                GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(bossVeyr.CharacterPrefab);
                rig.name = "WardenVeyr_OverworldVisual";
                rig.transform.SetParent(go.transform, false);
                rig.transform.localPosition = Vector3.zero;
                rig.transform.localRotation = Quaternion.identity;
            }

            var inter = go.AddComponent<OverworldInteractable>();
            inter.InteractableId = "boss_warden_veyr";
            inter.Kind = InteractableKind.BossChallenge;
            inter.DisplayName = "Warden Veyr (Lv.80 Boss)";
            inter.ActionPrompt = "Challenge Warden Veyr";
            inter.BossDef = bossVeyr;
            inter.BossEncounterTier = 0;
            inter.InteractRadius = 5.2f;
            inter.MarkerOffset = new Vector3(0f, 4.4f, 0f);
            list.Add(inter);

            go.SetActive(false); // Shown cleanly on Play in Overworld mode so EditMode legacy captures stay 100% unchanged!
            return go;
        }

        // ==================== 7 Automated Unity 6 GPU Semi-Open-World Verification Captures ====================
        private static void CaptureOverworldVerificationScreenshots(Camera cam, SkyHubController hubCtrl, string outDir)
        {
            // Re-enable Overworld_CitadelActors FIRST (legacy capture hid it earlier, and GameObject.Find ignores inactive objects!)
            GameObject citadelGo = GameObject.Find("HighBlue_Citadel_Overworld");
            Transform actorsTr = citadelGo != null ? citadelGo.transform.Find("Overworld_CitadelActors") : null;
            GameObject actorsGo = actorsTr != null ? actorsTr.gameObject : null;
            if (actorsGo != null) actorsGo.SetActive(true);

            var explorer = UnityEngine.Object.FindAnyObjectByType<OverworldExplorationController>(FindObjectsInactive.Include);
            var owHud    = UnityEngine.Object.FindAnyObjectByType<OverworldHudController>(FindObjectsInactive.Include);
            var owCam    = cam.GetComponent<OverworldCameraController>();
            var puzzle   = UnityEngine.Object.FindAnyObjectByType<ResonancePuzzleBridgeController>(FindObjectsInactive.Include);
            var atmo     = UnityEngine.Object.FindAnyObjectByType<SkyArenaAtmosphereController>();
            var battle   = UnityEngine.Object.FindAnyObjectByType<CombatStateMachine>();
            var hud      = UnityEngine.Object.FindAnyObjectByType<Step0BattleHUD>();

            if (atmo != null)
            {
                atmo.SetDecreeDomainDim(0f);
                atmo.ResetKeystoneColor();
                atmo.ResetImpactPostProcess();
            }
            if (hubCtrl != null && hubCtrl.HubCanvas != null) hubCtrl.HubCanvas.gameObject.SetActive(false);
            if (hud != null) hud.SetAllGameplayHudVisible(false);
            if (battle != null) battle.EnterHubMode(null, showSquadRigs: false);

            // Show Overworld actors (NPCs, Patrols, Hovering Warden Veyr Boss) & reveal Golden Shortcut Sky-Bridge for scenic showcase!
            Transform bossTr = actorsGo != null ? actorsGo.transform.Find("OverworldBoss_WardenVeyr") : null;
            if (bossTr != null) bossTr.gameObject.SetActive(true);
            if (puzzle != null) puzzle.SetEditorPreviewSolved(true);

            // Simulate all Phase 2 Living-World ambient particle systems (3D sakura petals, fountain splash/mist, lantern fireflies, waterfall plumes!)
            var livingVfx = UnityEngine.Object.FindAnyObjectByType<OverworldLivingWorldVfx>();
            if (livingVfx != null) livingVfx.SimulateAllForCapture(3.5f);

            // Bake idle poses on NPCs, Patrols & Boss so ZERO Humanoids T-pose in EditMode batch renders!
            var bakedCleanups = new List<(SkinnedMeshRenderer smr, GameObject bakedGo, Mesh bakedMesh)>();
            if (actorsGo != null)
            {
                foreach (Animator an in actorsGo.GetComponentsInChildren<Animator>(false))
                {
                    if (an == null || an.runtimeAnimatorController == null) continue;
                    an.enabled = true;
                    an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    an.Rebind();
                    an.Play("Idle", 0, 0.25f);
                    an.Update(0f);
                    foreach (SkinnedMeshRenderer smr in an.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        if (smr == null || !smr.gameObject.activeInHierarchy) continue;
                        Mesh bm = new Mesh();
                        smr.BakeMesh(bm, true);
                        var bGo = new GameObject(smr.name + "_OWBake");
                        bGo.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                        bGo.AddComponent<MeshFilter>().sharedMesh = bm;
                        bGo.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                        smr.enabled = false;
                        bakedCleanups.Add((smr, bGo, bm));
                    }
                }
            }

            if (owHud != null) owHud.SetHudVisible(false);
            cam.farClipPlane = 480f;

            // 1. South Skiff Wharf Hero Arrival Vista (Docked High-Blue Sky-Skiff -> Waypoint -> Stairway A -> Fountain -> Triumphal Arch -> Meridian Gate!)
            cam.fieldOfView = 54f;
            cam.transform.position = new Vector3(-7.6f, -0.4f, -84.2f);
            cam.transform.LookAt(new Vector3(0.4f, -1.2f, -26.0f));
            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "overworld_01_wharf_vista.png"));

            // 2. Central Starlight Colonnade Plaza & Astrolabe Fountain + Concentric Colonnades + Archivist Lyra (clean interior amphitheater framing!)
            cam.fieldOfView = 52f;
            cam.transform.position = new Vector3(-6.4f, 1.45f, -43.0f);
            cam.transform.LookAt(new Vector3(0.6f, -0.45f, -26.5f));
            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "overworld_02_plaza_fountain.png"));

            // 3. West Whispering Blossom Garden (Pink Sakura Blossom Grove, Marble Gazebo, 3 Lit Gold Pylons, Luxurious Chest & Manifested Golden Sky-Bridge!)
            cam.fieldOfView = 54f;
            cam.transform.position = new Vector3(-24.5f, 4.4f, -46.8f);
            cam.transform.LookAt(new Vector3(-39.5f, -1.2f, -27.5f));
            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "overworld_03_blossom_garden.png"));

            // 4. East Astral Observatory Deck (East Bridge, Giant Brass Orrery, Star Telescopes, Crystal Nodes & Astral Vanguard Patrol!)
            cam.fieldOfView = 52f;
            cam.transform.position = new Vector3(26.5f, 2.2f, -41.5f);
            cam.transform.LookAt(new Vector3(44.0f, 1.8f, -33.5f));
            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "overworld_04_observatory_orrery.png"));

            // 5. Wide Aerial Semi-Open-World Citadel Overview (Full 114m x 94m 4-Island Panorama + Golden Shortcut Bridge + Sky-Skiff!)
            cam.fieldOfView = 48f;
            cam.transform.position = new Vector3(-46.0f, 42.0f, -96.0f);
            cam.transform.LookAt(new Vector3(0.5f, -2.0f, -34.0f));
            CaptureWorldOnly(cam, 1280, 720, Path.Combine(outDir, "overworld_05_aerial_overview.png"));

            // 6. Live 3rd-Person HSR Exploration HUD behind Soraia Kael in Starlight Plaza (with full 4-Hero [1-4] Swap Strip!)
            CharacterDefinitionSO kaelDef   = hubCtrl != null ? hubCtrl.ResolveStoryCharacterById("char_soraia_kael") : null;
            CharacterDefinitionSO renDef    = hubCtrl != null ? hubCtrl.ResolveStoryCharacterById("char_ren_vance")   : null;
            CharacterDefinitionSO caelumDef = hubCtrl != null ? hubCtrl.ResolveStoryCharacterById("char_caelum_orin") : null;
            CharacterDefinitionSO nyxDef    = hubCtrl != null ? hubCtrl.ResolveStoryCharacterById("char_nyx_valen")   : null;
            if (explorer != null && kaelDef != null && owHud != null)
            {
                var fullPreviewSquad = new List<CharacterDefinitionSO> { kaelDef };
                if (renDef != null) fullPreviewSquad.Add(renDef);
                if (caelumDef != null) fullPreviewSquad.Add(caelumDef);
                if (nyxDef != null) fullPreviewSquad.Add(nyxDef);

                // Preview-attune Wharf & Starlight Plaza beacons so Map demonstrates both cyan Fast-Travel & locked Upper Beacon!
                var previewWaypoints = new List<OverworldInteractable>();
                foreach (OverworldInteractable wi in UnityEngine.Object.FindObjectsByType<OverworldInteractable>())
                {
                    if (wi != null && wi.Kind == InteractableKind.WaypointBeacon &&
                        (wi.InteractableId == "wp_skiff_wharf" || wi.InteractableId == "wp_colonnade_plaza"))
                    {
                        wi.SetEditorPreviewActivated(true);
                        previewWaypoints.Add(wi);
                    }
                }

                GameObject previewLeader = explorer.SetupEditorPreviewLeader(kaelDef, new Vector3(0.0f, -2.40f, -43.2f), Quaternion.Euler(0f, 6f, 0f), fullPreviewSquad);
                if (previewLeader != null)
                {
                    var an = previewLeader.GetComponentInChildren<Animator>();
                    if (an != null && an.runtimeAnimatorController != null)
                    {
                        an.enabled = true;
                        an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        an.Rebind();
                        an.Play("Idle", 0, 0.25f);
                        an.Update(0f);
                        foreach (SkinnedMeshRenderer smr in previewLeader.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            if (smr == null) continue;
                            Mesh bm = new Mesh();
                            smr.BakeMesh(bm, true);
                            var bGo = new GameObject(smr.name + "_LeaderBake");
                            bGo.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                            bGo.AddComponent<MeshFilter>().sharedMesh = bm;
                            bGo.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                            smr.enabled = false;
                            bakedCleanups.Add((smr, bGo, bm));
                        }
                    }
                }
                if (owCam != null) owCam.SetPoseForPreview(new Vector3(0.0f, -0.95f, -43.2f), yawDeg: 10f, pitchDeg: 14f, dist: 5.2f);
                else
                {
                    cam.fieldOfView = 54f;
                    cam.transform.position = new Vector3(-1.1f, 0.0f, -48.2f);
                    cam.transform.LookAt(new Vector3(0.0f, -0.9f, -37.0f));
                }

                owHud.InitializeForPreviewCapture(showMap: false, showInteractPill: true, showToast: true);
                CaptureCanvasView(cam, owHud.HudCanvas, 1280, 720, Path.Combine(outDir, "overworld_06_exploration_hud.png"));

                // 7. Interactive [M] 1:1 Archipelago Fast-Travel World Map Overlay!
                owHud.InitializeForPreviewCapture(showMap: true, showInteractPill: false, showToast: false);
                CaptureCanvasView(cam, owHud.HudCanvas, 1280, 720, Path.Combine(outDir, "overworld_07_fast_travel_map.png"));
                owHud.SetHudVisible(false);

                foreach (OverworldInteractable wi in previewWaypoints)
                    wi.SetEditorPreviewActivated(false);
            }
            else
            {
                Debug.LogError($"[BeyondTheBlue] Skipped Overworld HUD capture! explorer={explorer != null}, kaelDef={kaelDef != null}, owHud={owHud != null}");
            }

            // Cleanup baked preview meshes
            foreach (var item in bakedCleanups)
            {
                if (item.smr != null) item.smr.enabled = true;
                if (item.bakedGo != null) UnityEngine.Object.DestroyImmediate(item.bakedGo);
                if (item.bakedMesh != null) UnityEngine.Object.DestroyImmediate(item.bakedMesh);
            }
            if (puzzle != null) puzzle.SetEditorPreviewSolved(false);
            if (bossTr != null) bossTr.gameObject.SetActive(false);

            Debug.Log("[BeyondTheBlue] 7 SEMI-OPEN-WORLD CITADEL GPU VERIFICATION SCREENSHOTS CAPTURED!");
        }
    }
}
