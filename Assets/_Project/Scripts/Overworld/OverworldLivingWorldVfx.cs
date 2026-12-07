using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Self-contained living-world ambient VFX builder & simulator for the High-Blue Citadel Overworld:
    ///   1. 3D Drifting Sakura Petals over Blossom Garden
    ///   2. Astrolabe Fountain Upper/Lower Splash Rings & Luminous Turquoise Mist Halo
    ///   3. Warm Honey-Gold Firefly / Aether Mote Pool around all Sky-Lantern Planter heads
    ///   4. Wide Citadel Sun-Mote Volumes (Wharf/Plaza + Observatory) & Orrery Starlight Motes
    ///   5. Waterfall Base Mist Plumes (Sanctum, Garden West + Top Spillway Spray, South Garden Cascade)
    ///
    /// Persists procedural textures & materials as serialized assets in Editor builds (and safely creates
    /// managed fallbacks at runtime) so zero null-material pink squares can ever occur.
    /// Dedicated file guarantees a permanent Unity MonoScript GUID across scene reloads and builds.
    /// </summary>
    public class OverworldLivingWorldVfx : MonoBehaviour
    {
        private const string VfxRootObjectName = "Citadel_LivingWorldVFX";
        private const string EnvAssetDir = "Assets/_Project/Art/Environment";
        private const string TexAssetDir = EnvAssetDir + "/Textures";

        private static readonly Vector3[] DefaultLanternPositions =
        {
            new Vector3(-4.9f, -4.80f, -57.8f),
            new Vector3( 4.9f, -4.80f, -57.8f),
            new Vector3(-6.5f, -2.40f, -45.5f),
            new Vector3( 6.5f, -2.40f, -45.5f),
            new Vector3(-6.5f, -2.40f, -22.5f),
            new Vector3( 6.5f, -2.40f, -22.5f),
            new Vector3(-15.2f, -2.40f, -38.2f),
            new Vector3(-15.2f, -2.40f, -29.8f),
            new Vector3( 15.2f, -2.40f, -38.2f),
            new Vector3( 15.2f, -2.40f, -29.8f),
            new Vector3(-30.5f, -2.40f, -37.2f),
            new Vector3(-30.5f, -2.40f, -30.8f),
            new Vector3(-42.5f, -2.40f, -28.6f),
            new Vector3(-42.5f, -2.40f, -39.4f),
        };

        [SerializeField] private List<ParticleSystem> registeredSystems = new List<ParticleSystem>();

        // Runtime-only fallback assets owned by this component (empty when serialized in Editor)
        private readonly List<UnityEngine.Object> _runtimeOwnedAssets = new List<UnityEngine.Object>();

        public int RegisteredSystemCount => registeredSystems != null ? registeredSystems.Count : 0;

        private void Awake()
        {
            if (registeredSystems == null || registeredSystems.Count == 0)
                registeredSystems = new List<ParticleSystem>(GetComponentsInChildren<ParticleSystem>(includeInactive: true));
        }

        private void Start()
        {
            if (registeredSystems == null) return;
            for (int i = 0; i < registeredSystems.Count; i++)
            {
                ParticleSystem ps = registeredSystems[i];
                if (ps == null) continue;
                if (!ps.isPlaying)
                    ps.Play(true);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeOwnedAssets.Count; i++)
            {
                UnityEngine.Object obj = _runtimeOwnedAssets[i];
                if (obj == null) continue;
                if (Application.isPlaying) Destroy(obj);
                else DestroyImmediate(obj);
            }
            _runtimeOwnedAssets.Clear();
        }

        /// <summary>
        /// Builds all 5 High-Blue Citadel living-world ambient VFX groups under parentRoot,
        /// registers every ParticleSystem on the returned OverworldLivingWorldVfx component,
        /// and pre-simulates them so EditMode previews immediately look alive.
        /// </summary>
        public static OverworldLivingWorldVfx BuildLivingWorldVfx(
            Transform parentRoot,
            Mesh sakuraPetalMesh,
            Shader vfxShader,
            Vector3[] lanternPositions)
        {
            if (parentRoot != null)
            {
                Transform existing = parentRoot.Find(VfxRootObjectName);
                if (existing != null)
                {
                    if (Application.isPlaying) Destroy(existing.gameObject);
                    else DestroyImmediate(existing.gameObject);
                }
            }

            var rootGo = new GameObject(VfxRootObjectName);
            if (parentRoot != null)
                rootGo.transform.SetParent(parentRoot, false);
            rootGo.transform.position = Vector3.zero;
            rootGo.transform.rotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;

            var controller = rootGo.AddComponent<OverworldLivingWorldVfx>();
            controller.registeredSystems.Clear();

            Shader resolvedShader = ResolveVfxShader(vfxShader);

            // Generate/load clean procedural soft glow, painterly mist, star sparkle, and sakura petal textures
            Texture2D radialGlowTex = EnsureProceduralTexture(
                $"{TexAssetDir}/VFX_Living_RadialGlow.png", 64, BuildRadialGlowPixels, controller._runtimeOwnedAssets);
            Texture2D mistPuffTex = EnsureProceduralTexture(
                $"{TexAssetDir}/VFX_Living_MistPuff.png", 128, BuildMistPuffPixels, controller._runtimeOwnedAssets);
            Texture2D starSparkleTex = EnsureProceduralTexture(
                $"{TexAssetDir}/VFX_Living_StarSparkle.png", 128, BuildStarSparklePixels, controller._runtimeOwnedAssets);
            Texture2D sakuraTex = sakuraPetalMesh != null
                ? EnsureProceduralTexture($"{TexAssetDir}/VFX_Living_SakuraMeshFill.png", 64, BuildSakuraMeshFillPixels, controller._runtimeOwnedAssets)
                : EnsureProceduralTexture($"{TexAssetDir}/VFX_Living_SakuraSprite.png", 64, BuildSakuraSpritePixels, controller._runtimeOwnedAssets);

            // Create/update serialized particle materials (zero pink squares!)
            // Keep Sakura material luminous white-blush so particle color gradient (#FFA6CC -> #FFE4F0) renders true pastel!
            Material sakuraMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_SakuraPetal.mat", resolvedShader, sakuraTex,
                rimDark: new Color(1.00f, 0.90f, 0.95f, 1f),
                outer: new Color(1.08f, 1.02f, 1.05f, 1f),
                core: new Color(1.18f, 1.14f, 1.16f, 1f),
                alpha: 0.95f, additive: false, softDepth: 0.0f, renderQueue: 3040,
                controller._runtimeOwnedAssets);

            Material fountainSplashMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_FountainSplash.mat", resolvedShader, radialGlowTex,
                rimDark: new Color(0.45f, 0.90f, 1.00f, 1f),
                outer: new Color(0.95f, 1.16f, 1.24f, 1f),
                core: new Color(1.38f, 1.45f, 1.50f, 1f),
                alpha: 0.88f, additive: false, softDepth: 0.35f, renderQueue: 3045,
                controller._runtimeOwnedAssets);

            Material turquoiseMistMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_TurquoiseMist.mat", resolvedShader, mistPuffTex,
                rimDark: new Color(0.24f, 0.78f, 0.94f, 1f),
                outer: new Color(0.62f, 1.04f, 1.14f, 1f),
                core: new Color(0.98f, 1.24f, 1.30f, 1f),
                alpha: 0.44f, additive: false, softDepth: 1.45f, renderQueue: 3030,
                controller._runtimeOwnedAssets);

            Material fireflyMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_LanternFirefly.mat", resolvedShader, starSparkleTex,
                rimDark: new Color(1.05f, 0.68f, 0.22f, 1f),
                outer: new Color(1.75f, 1.36f, 0.56f, 1f),
                core: new Color(2.38f, 2.08f, 1.40f, 1f),
                alpha: 0.88f, additive: true, softDepth: 0.25f, renderQueue: 3055,
                controller._runtimeOwnedAssets);

            Material sunMoteMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_SunMote.mat", resolvedShader, radialGlowTex,
                rimDark: new Color(0.95f, 0.78f, 0.36f, 1f),
                outer: new Color(1.55f, 1.38f, 0.80f, 1f),
                core: new Color(2.20f, 2.05f, 1.65f, 1f),
                alpha: 0.78f, additive: true, softDepth: 0.35f, renderQueue: 3050,
                controller._runtimeOwnedAssets);

            Material orreryStarMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_OrreryStarlight.mat", resolvedShader, starSparkleTex,
                rimDark: new Color(0.42f, 0.88f, 1.35f, 1f),
                outer: new Color(1.28f, 1.56f, 1.98f, 1f),
                core: new Color(2.38f, 2.28f, 1.88f, 1f),
                alpha: 0.90f, additive: true, softDepth: 0.30f, renderQueue: 3058,
                controller._runtimeOwnedAssets);

            Material waterfallMistMat = EnsureVfxMaterial(
                $"{EnvAssetDir}/Mat_LivingVfx_WaterfallMist.mat", resolvedShader, mistPuffTex,
                rimDark: new Color(0.54f, 0.84f, 0.98f, 1f),
                outer: new Color(0.92f, 1.04f, 1.12f, 1f),
                core: new Color(1.18f, 1.22f, 1.28f, 1f),
                alpha: 0.52f, additive: false, softDepth: 2.20f, renderQueue: 3025,
                controller._runtimeOwnedAssets);

            uint seedCounter = 2027u;

            // 1. 3D Drifting Sakura Petals over Blossom Garden
            Transform sakuraGroup = CreateGroup(rootGo.transform, "VFX_BlossomGarden_Sakura");
            controller.Register(CreateSakuraPetals(sakuraGroup, sakuraPetalMesh, sakuraMat, seedCounter += 41u));

            // 2. Astrolabe Fountain Splash Rings & Turquoise Mist Halo at (0, -2.40, -34.0)
            Transform fountainGroup = CreateGroup(rootGo.transform, "VFX_AstrolabeFountain");
            fountainGroup.position = new Vector3(0f, -2.40f, -34.0f);
            controller.Register(CreateFountainSplashRing(
                fountainGroup, "Fountain_UpperSplashRing", new Vector3(0f, -1.12f, -34.0f),
                ringRadius: 1.45f, tubeRadius: 0.12f, rate: 30f, maxParticles: 95,
                sizeMin: 0.11f, sizeMax: 0.24f, upVelMin: 0.75f, upVelMax: 1.50f,
                fountainSplashMat, seedCounter += 41u));
            controller.Register(CreateFountainSplashRing(
                fountainGroup, "Fountain_LowerSplashRing", new Vector3(0f, -1.82f, -34.0f),
                ringRadius: 2.95f, tubeRadius: 0.18f, rate: 44f, maxParticles: 145,
                sizeMin: 0.14f, sizeMax: 0.30f, upVelMin: 0.85f, upVelMax: 1.75f,
                fountainSplashMat, seedCounter += 41u));
            controller.Register(CreateFountainTurquoiseMist(
                fountainGroup, "Fountain_TurquoiseMistHalo", new Vector3(0f, -1.78f, -34.0f),
                ringRadius: 2.65f, tubeRadius: 0.85f, turquoiseMistMat, seedCounter += 41u));

            // 3. Lantern Warm Firefly / Aether Mote Pool around all 14 SkyLanternPlanter crystal heads
            Transform lanternsGroup = CreateGroup(rootGo.transform, "VFX_Lantern_Fireflies");
            Vector3[] resolvedLanterns = (lanternPositions != null && lanternPositions.Length > 0)
                ? lanternPositions
                : DefaultLanternPositions;
            for (int i = 0; i < resolvedLanterns.Length; i++)
            {
                Vector3 headPos = resolvedLanterns[i] + Vector3.up * 2.15f;
                controller.Register(CreateLanternFireflyEmitter(
                    lanternsGroup, $"LanternFireflies_{i:00}", headPos, fireflyMat, seedCounter += 37u));
            }

            // 4. Wide Citadel Sun-Mote Volumes + Observatory Orrery Starlight Motes
            Transform skyMotesGroup = CreateGroup(rootGo.transform, "VFX_Citadel_SunAndStarMotes");
            controller.Register(CreateSunMoteVolume(
                skyMotesGroup, "SunMotes_WharfPlaza",
                new Vector3(0f, 0.8f, -46f), new Vector3(42f, 8f, 46f),
                rate: 22f, maxParticles: 165, sunMoteMat, seedCounter += 41u));
            controller.Register(CreateSunMoteVolume(
                skyMotesGroup, "SunMotes_Observatory",
                new Vector3(43f, 1.5f, -34f), new Vector3(24f, 8f, 24f),
                rate: 14f, maxParticles: 95, sunMoteMat, seedCounter += 41u));
            controller.Register(CreateOrreryStarlightMotes(
                skyMotesGroup, "StarlightMotes_ObservatoryOrrery",
                new Vector3(43f, -0.2f, -34f), orreryStarMat, seedCounter += 41u));

            // 5. Waterfall Base Mist Plumes at all 3 Waterfalls (+ Garden West Top Spillway Spray)
            Transform waterfallsGroup = CreateGroup(rootGo.transform, "VFX_Waterfall_MistPlumes");
            controller.Register(CreateWaterfallBaseMist(
                waterfallsGroup, "WaterfallMist_SanctumBase",
                new Vector3(-7.4f, -9.8f, 7.1f), new Vector3(3.8f, 1.6f, 3.8f),
                waterfallMistMat, seedCounter += 41u));
            controller.Register(CreateWaterfallBaseMist(
                waterfallsGroup, "WaterfallMist_GardenWestBase",
                new Vector3(-55.2f, -10.4f, -23.6f), new Vector3(4.2f, 1.8f, 4.2f),
                waterfallMistMat, seedCounter += 41u));
            controller.Register(CreateWaterfallSpillwaySpray(
                waterfallsGroup, "WaterfallSpray_GardenWestSpillway",
                new Vector3(-53.6f, -2.35f, -24.9f), fountainSplashMat, seedCounter += 41u));
            controller.Register(CreateWaterfallBaseMist(
                waterfallsGroup, "WaterfallMist_SouthGardenCascadeBase",
                new Vector3(-45.5f, -10.2f, -48.6f), new Vector3(4.0f, 1.7f, 4.0f),
                waterfallMistMat, seedCounter += 41u));

            controller.SimulateAllForCapture(3.5f);
            return controller;
        }

        /// <summary>
        /// Deterministically clears and forward-simulates every registered living-world ParticleSystem
        /// so petals, splashes, mist plumes, fireflies, and sun-motes appear fully populated in
        /// automated EditMode GPU verification captures.
        /// </summary>
        [ContextMenu("Simulate All For Capture (3.5s)")]
        public void SimulateAllForCapture(float seconds = 3.5f)
        {
            if (registeredSystems == null || registeredSystems.Count == 0)
                registeredSystems = new List<ParticleSystem>(GetComponentsInChildren<ParticleSystem>(includeInactive: true));

            float simTime = Mathf.Max(0.1f, seconds);
            for (int i = 0; i < registeredSystems.Count; i++)
            {
                ParticleSystem ps = registeredSystems[i];
                if (ps == null) continue;
                ps.Clear(true);
                ps.Simulate(simTime, true, true, true);
            }
        }

        private void Register(ParticleSystem ps)
        {
            if (ps != null && !registeredSystems.Contains(ps))
                registeredSystems.Add(ps);
        }

        private static Transform CreateGroup(Transform parent, string groupName)
        {
            var go = new GameObject(groupName);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static ParticleSystem CreateBaseEmitter(
            Transform parent, string name, Vector3 worldPos, Quaternion worldRot, uint seed, out ParticleSystemRenderer psr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, worldRot);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = seed;

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            psr = go.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        // ==================== 1. 3D DRIFTING SAKURA PETALS ====================
        private static ParticleSystem CreateSakuraPetals(Transform parent, Mesh petalMesh, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, "SakuraPetals_BlossomGarden",
                new Vector3(-43f, 2.4f, -34f), Quaternion.identity, seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.52f);
            main.maxParticles = 220;

            // Auto-normalize petal mesh size so petals read cleanly (~18-30cm) regardless of FBX import units
            float sizeScale = 1f;
            if (petalMesh != null)
            {
                float meshExtent = Mathf.Max(0.02f, petalMesh.bounds.size.magnitude);
                sizeScale = Mathf.Clamp(0.24f / meshExtent, 0.08f, 2.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.75f * sizeScale, 1.30f * sizeScale);
            }
            else
            {
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            }

            // Full 3D initial rotation for tumbling blossom petals
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            // Soft rose-pink #FFA6CC -> #FFE4F0 driven cleanly once in colorOverLifetime (avoids double-tint darkening!)
            Color rosePink = new Color(1.00f, 0.651f, 0.800f, 1f);
            Color paleBlush = new Color(1.00f, 0.894f, 0.941f, 1f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.94f, 0.94f, 0.96f, 1f),
                Color.white);

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 6f, 28f);

            // Gentle diagonal sanctuary breeze carrying petals across the garden
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.56f, -0.22f);
            vel.z = new ParticleSystem.MinMaxCurve(0.28f, 0.78f);

            // 3D tumbling flutter spin
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-1.65f, 1.65f);
            rot.y = new ParticleSystem.MinMaxCurve(-2.20f, 2.20f);
            rot.z = new ParticleSystem.MinMaxCurve(-1.85f, 1.85f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.42f;
            noise.frequency = 0.36f;
            noise.scrollSpeed = 0.24f;
            noise.damping = true;
            noise.octaveCount = 2;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildColorAlphaGradient(rosePink, paleBlush, 0.96f, 0.10f, 0.84f);

            psr.sharedMaterial = mat;
            if (petalMesh != null)
            {
                psr.renderMode = ParticleSystemRenderMode.Mesh;
                psr.mesh = petalMesh;
                psr.enableGPUInstancing = true;
            }
            else
            {
                psr.renderMode = ParticleSystemRenderMode.Billboard;
            }

            return ps;
        }

        // ==================== 2. ASTROLABE FOUNTAIN SPLASH RINGS & TURQUOISE MIST ====================
        private static ParticleSystem CreateFountainSplashRing(
            Transform parent, string name, Vector3 worldPos,
            float ringRadius, float tubeRadius, float rate, int maxParticles,
            float sizeMin, float sizeMax, float upVelMin, float upVelMax,
            Material mat, uint seed)
        {
            // Donut shape lies in local XY; Euler(-90, 0, 0) aligns ring horizontally in world XZ
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, worldPos, Quaternion.Euler(-90f, 0f, 0f), seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.gravityModifier = 0.48f;
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 1.00f, 1.00f, 0.95f),
                new Color(0.50f, 0.94f, 1.00f, 0.85f));

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = ringRadius;
            shape.donutRadius = tubeRadius;
            shape.arc = 360f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(upVelMin, upVelMax);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f),
                new Keyframe(0.25f, 1.05f),
                new Keyframe(1f, 0.20f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.92f, 0.14f, 0.65f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static ParticleSystem CreateFountainTurquoiseMist(
            Transform parent, string name, Vector3 worldPos,
            float ringRadius, float tubeRadius, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, worldPos, Quaternion.Euler(-90f, 0f, 0f), seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.15f, 2.25f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 75;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.42f, 0.94f, 0.98f, 0.42f),
                new Color(0.78f, 0.98f, 1.00f, 0.32f));

            var emission = ps.emission;
            emission.rateOverTime = 15f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = ringRadius;
            shape.donutRadius = tubeRadius;
            shape.arc = 360f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.18f, 0.22f);
            vel.y = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.22f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.60f),
                new Keyframe(0.55f, 1.15f),
                new Keyframe(1f, 1.45f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.85f, 0.22f, 0.72f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // ==================== 3. LANTERN WARM FIREFLY / AETHER MOTES ====================
        private static ParticleSystem CreateLanternFireflyEmitter(
            Transform parent, string name, Vector3 headWorldPos, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, headWorldPos, Quaternion.identity, seed, out ParticleSystemRenderer psr);

            // Warm honey-gold #FFD978
            Color honeyGold = new Color(1.00f, 0.851f, 0.471f, 0.92f);
            Color paleAmber = new Color(1.00f, 0.935f, 0.720f, 0.82f);

            var main = ps.main;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.maxParticles = 14;
            main.startColor = new ParticleSystem.MinMaxGradient(honeyGold, paleAmber);

            var emission = ps.emission;
            emission.rateOverTime = 2.6f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.68f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);
            vel.y = new ParticleSystem.MinMaxCurve(0.18f, 0.46f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.16f, 0.16f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.26f;
            noise.frequency = 0.75f;
            noise.scrollSpeed = 0.45f;
            noise.damping = true;

            // Subtle twinkling firefly shimmer curve
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.20f),
                new Keyframe(0.22f, 1.05f),
                new Keyframe(0.45f, 0.55f),
                new Keyframe(0.70f, 1.10f),
                new Keyframe(1.00f, 0.10f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.95f, 0.18f, 0.78f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // ==================== 4. CITADEL SUN-MOTE VOLUMES & ORRERY STARLIGHT ====================
        private static ParticleSystem CreateSunMoteVolume(
            Transform parent, string name, Vector3 centerPos, Vector3 boxScale,
            float rate, int maxParticles, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, centerPos, Quaternion.identity, seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 9f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.19f);
            main.maxParticles = maxParticles;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.94f, 0.72f, 0.85f),
                new Color(0.80f, 0.96f, 1.00f, 0.72f));

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.14f, 0.42f);
            vel.y = new ParticleSystem.MinMaxCurve(0.06f, 0.24f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.10f, 0.18f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.20f;
            noise.frequency = 0.30f;
            noise.scrollSpeed = 0.18f;
            noise.damping = true;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.88f, 0.22f, 0.76f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static ParticleSystem CreateOrreryStarlightMotes(
            Transform parent, string name, Vector3 worldPos, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, worldPos, Quaternion.identity, seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 7f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.6f, 6.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.maxParticles = 115;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.90f, 0.56f, 0.92f),
                new Color(0.52f, 0.90f, 1.00f, 0.88f));

            var emission = ps.emission;
            emission.rateOverTime = 18f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 3.1f;

            // Gentle celestial swirl ascending inside the rotating brass Orrery
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.y = new ParticleSystem.MinMaxCurve(0.32f, 0.82f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.0f, 0.25f),
                new Keyframe(0.28f, 1.05f),
                new Keyframe(0.62f, 0.72f),
                new Keyframe(0.84f, 1.00f),
                new Keyframe(1.0f, 0.05f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.95f, 0.16f, 0.80f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // ==================== 5. WATERFALL BASE MIST PLUMES & SPILLWAY SPRAY ====================
        private static ParticleSystem CreateWaterfallBaseMist(
            Transform parent, string name, Vector3 worldPos, Vector3 boxScale, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, worldPos, Quaternion.identity, seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.6f, 4.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 85;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.90f, 0.98f, 1.00f, 0.54f),
                new Color(0.68f, 0.92f, 1.00f, 0.42f));

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
            vel.y = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.62f),
                new Keyframe(0.50f, 1.20f),
                new Keyframe(1f, 1.62f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.90f, 0.22f, 0.70f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private static ParticleSystem CreateWaterfallSpillwaySpray(
            Transform parent, string name, Vector3 worldPos, Material mat, uint seed)
        {
            ParticleSystem ps = CreateBaseEmitter(
                parent, name, worldPos, Quaternion.identity, seed, out ParticleSystemRenderer psr);

            var main = ps.main;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
            main.gravityModifier = 0.32f;
            main.maxParticles = 64;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 1.00f, 1.00f, 0.88f),
                new Color(0.62f, 0.94f, 1.00f, 0.76f));

            var emission = ps.emission;
            emission.rateOverTime = 26f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.1f, 0.45f, 1.3f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.65f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.65f);

            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1f, 0.35f)));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            colLife.color = BuildFadeAlphaGradient(0.90f, 0.16f, 0.68f);

            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        // ==================== GRADIENTS, PROCEDURAL TEXTURES & MATERIALS ====================
        private static Gradient BuildFadeAlphaGradient(float peakAlpha, float fadeInTime, float fadeOutTime)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(peakAlpha, fadeInTime),
                    new GradientAlphaKey(peakAlpha, fadeOutTime),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        private static Gradient BuildColorAlphaGradient(
            Color startCol, Color endCol, float peakAlpha, float fadeInTime, float fadeOutTime)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(peakAlpha, fadeInTime),
                    new GradientAlphaKey(peakAlpha, fadeOutTime),
                    new GradientAlphaKey(0f, 1f)
                });
            return g;
        }

        private static Shader ResolveVfxShader(Shader requested)
        {
            if (requested != null) return requested;
            return Shader.Find("BeyondTheBlue/LuminousVFX")
                ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
        }

        private static Material EnsureVfxMaterial(
            string assetPath, Shader shader, Texture2D mainTex,
            Color rimDark, Color outer, Color core,
            float alpha, bool additive, float softDepth, int renderQueue,
            List<UnityEngine.Object> runtimeOwned)
        {
            Material mat = null;
#if UNITY_EDITOR
            mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (!Application.isPlaying)
            {
                if (mat == null)
                {
                    string dir = Path.GetDirectoryName(assetPath);
                    if (!string.IsNullOrEmpty(dir))
                        Directory.CreateDirectory(dir);
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, assetPath);
                }
                else if (shader != null && mat.shader != shader)
                {
                    mat.shader = shader;
                }
            }
            else if (mat == null)
            {
                mat = new Material(shader);
                runtimeOwned?.Add(mat);
            }
#else
            mat = new Material(shader);
            runtimeOwned?.Add(mat);
#endif

            ConfigureVfxMaterialProperties(mat, mainTex, rimDark, outer, core, alpha, additive, softDepth, renderQueue);

#if UNITY_EDITOR
            if (!Application.isPlaying)
                EditorUtility.SetDirty(mat);
#endif
            return mat;
        }

        private static void ConfigureVfxMaterialProperties(
            Material mat, Texture2D mainTex,
            Color rimDark, Color outer, Color core,
            float alpha, bool additive, float softDepth, int renderQueue)
        {
            if (mat == null) return;

            if (mainTex != null)
            {
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            }

            // Native BeyondTheBlue/LuminousVFX 3-stop luminous ramp + soft depth + configurable blend
            if (mat.HasProperty("_RimDarkColor")) mat.SetColor("_RimDarkColor", rimDark);
            if (mat.HasProperty("_OuterColor")) mat.SetColor("_OuterColor", outer);
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", core);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            if (mat.HasProperty("_UseSweep")) mat.SetFloat("_UseSweep", 0f);
            if (mat.HasProperty("_SoftDepth")) mat.SetFloat("_SoftDepth", softDepth);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);

            // Graceful fallback if caller supplies URP/Particles/Unlit
            if (mat.HasProperty("_BaseColor"))
            {
                Color baseCol = outer;
                baseCol.a = alpha;
                mat.SetColor("_BaseColor", baseCol);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_SoftParticlesEnabled") && softDepth > 0.01f)
            {
                mat.SetFloat("_SoftParticlesEnabled", 1f);
                mat.EnableKeyword("_SOFTPARTICLES_ON");
            }

            mat.renderQueue = renderQueue;
        }

        private static Texture2D EnsureProceduralTexture(
            string assetPath, int size, Func<int, Color[]> pixelBuilder, List<UnityEngine.Object> runtimeOwned)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (!File.Exists(assetPath))
                {
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                    tex.SetPixels(pixelBuilder(size));
                    tex.Apply();

                    string dir = Path.GetDirectoryName(assetPath);
                    if (!string.IsNullOrEmpty(dir))
                        Directory.CreateDirectory(dir);
                    File.WriteAllBytes(assetPath, tex.EncodeToPNG());
                    DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                }

                if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
                {
                    bool dirty = false;
                    if (importer.sRGBTexture) { importer.sRGBTexture = false; dirty = true; }
                    if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
                    if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                    if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (importer.maxTextureSize != size) { importer.maxTextureSize = size; dirty = true; }
                    if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        dirty = true;
                    }
                    if (dirty) importer.SaveAndReimport();
                }
            }

            Texture2D loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (loaded != null) return loaded;
#endif
            var runtimeTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            runtimeTex.SetPixels(pixelBuilder(size));
            runtimeTex.Apply();
            runtimeOwned?.Add(runtimeTex);
            return runtimeTex;
        }

        private static Color[] BuildRadialGlowPixels(int size)
        {
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float body = Mathf.Clamp01(1f - Mathf.SmoothStep(0.12f, 0.96f, d));
                    float core = Mathf.Clamp01(1f - Mathf.SmoothStep(0.0f, 0.42f, d));
                    cols[y * size + x] = new Color(body, core, body, body);
                }
            }
            return cols;
        }

        private static Color[] BuildMistPuffPixels(int size)
        {
            // Organic 5-lobe painterly billowy cloud puff for fountain & waterfall mist
            Vector2[] lobes =
            {
                new Vector2( 0.00f,  0.00f),
                new Vector2( 0.30f,  0.12f),
                new Vector2(-0.28f,  0.16f),
                new Vector2( 0.14f, -0.26f),
                new Vector2(-0.22f, -0.22f),
            };
            float[] radii = { 0.62f, 0.46f, 0.44f, 0.42f, 0.40f };

            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerMask = Mathf.Clamp01(1f - Mathf.SmoothStep(0.68f, 0.98f, r));

                    float density = 0f;
                    for (int k = 0; k < lobes.Length; k++)
                    {
                        float ldx = dx - lobes[k].x;
                        float ldy = dy - lobes[k].y;
                        float ld = Mathf.Sqrt(ldx * ldx + ldy * ldy) / radii[k];
                        float puff = Mathf.Clamp01(1f - Mathf.SmoothStep(0.10f, 1.0f, ld));
                        density = Mathf.Max(density, puff);
                    }

                    // Soft painterly modulation so mist clouds read wispy rather than flat circles
                    float swirl = 0.88f + 0.12f * Mathf.Sin(dx * 5.2f + dy * 3.8f) * Mathf.Cos(dy * 4.6f - dx * 3.1f);
                    float body = Mathf.Clamp01(density * outerMask * swirl);
                    float core = Mathf.Clamp01(Mathf.Pow(body, 2.2f) * (0.72f + 0.28f * Mathf.Clamp01(dy * 0.5f + 0.5f)));
                    cols[y * size + x] = new Color(body, core, body, body);
                }
            }
            return cols;
        }

        private static Color[] BuildStarSparklePixels(int size)
        {
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ax = Mathf.Abs(dx);
                    float ay = Mathf.Abs(dy);

                    float horizSpike = Mathf.Exp(-ay * 14f) * Mathf.Exp(-ax * 2.4f);
                    float vertSpike = Mathf.Exp(-ax * 14f) * Mathf.Exp(-ay * 2.4f);
                    float radial = Mathf.Exp(-r * r * 5.8f);
                    float edgeFade = Mathf.Clamp01(1f - Mathf.SmoothStep(0.72f, 0.98f, r));

                    float body = Mathf.Clamp01((radial * 0.92f + (horizSpike + vertSpike) * 0.85f) * edgeFade);
                    float core = Mathf.Clamp01((Mathf.Exp(-r * r * 22f) + (horizSpike + vertSpike) * 0.40f) * edgeFade);
                    cols[y * size + x] = new Color(body, core, body, body);
                }
            }
            return cols;
        }

        private static Color[] BuildSakuraMeshFillPixels(int size)
        {
            // Full-coverage alpha for 3D sculpted petal meshes with delicate inner rose-white sheen
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float centerDist = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
                    float sheen = Mathf.Clamp01(0.62f - centerDist * 0.85f);
                    cols[y * size + x] = new Color(1.0f, sheen, 1.0f, 1.0f);
                }
            }
            return cols;
        }

        private static Color[] BuildSakuraSpritePixels(int size)
        {
            // Soft notched cherry blossom petal silhouette (used only if sakuraPetalMesh is null)
            var cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float px = dx * 1.45f;
                    float py = dy * 1.05f;
                    float tipNotch = (py > 0.35f) ? Mathf.Exp(-Mathf.Abs(px) * 7.5f) * 0.24f : 0f;
                    float dist = Mathf.Sqrt(px * px + py * py) + tipNotch;
                    float body = Mathf.Clamp01(1f - Mathf.SmoothStep(0.62f, 0.86f, dist));
                    float core = Mathf.Clamp01((1f - Mathf.SmoothStep(0.0f, 0.55f, dist)) * 0.65f);
                    cols[y * size + x] = new Color(body, core, body, body);
                }
            }
            return cols;
        }
    }
}
