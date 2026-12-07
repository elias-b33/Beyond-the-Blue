using System.Collections.Generic;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// Track 3 AAA Anime Gacha VFX Controller.
    /// - Fixed Hitstop Desync: combat slashes, starbursts, shockwaves, shards, ground cracks & GPU sparks
    ///   strictly respect Time.deltaTime so every VFX freezes in lockstep with attacking heroes on 55ms impact frames!
    /// - Sculpted 3D Blender VFX Mesh Kit (180/270 tapered crescents, 3-strand helical ribbons, fluted shockwave
    ///   cylinders, 3D sky beam column, 14-ray 3D starburst spikes, hyperbolic warp tunnel & molten ground-crack crater).
    /// - Custom URP 17.6 BTB_ErosionSlashVFX (dual Voronoi cel dissolve + molten burn edge + deep daylight ink rim)
    ///   & BTB_GroundCrackDecal + GPU velocity-stretched spark particle bursts!
    /// </summary>
    public class CombatVfxController : MonoBehaviour
    {
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropRimDarkColor = Shader.PropertyToID("_RimDarkColor");
        private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropBurnEdgeColor = Shader.PropertyToID("_BurnEdgeColor");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropNoiseTiling = Shader.PropertyToID("_NoiseTiling");
        private static readonly int PropDistortStrength = Shader.PropertyToID("_DistortStrength");
        private static readonly int PropErosionAmount = Shader.PropertyToID("_ErosionAmount");
        private static readonly int PropErosionSharpness = Shader.PropertyToID("_ErosionSharpness");
        private static readonly int PropBurnWidth = Shader.PropertyToID("_BurnWidth");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropSweepProgress = Shader.PropertyToID("_SweepProgress");
        private static readonly int PropSweepTail = Shader.PropertyToID("_SweepTail");
        private static readonly int PropUseSweep = Shader.PropertyToID("_UseSweep");
        private static readonly int PropSoftDepth = Shader.PropertyToID("_SoftDepth");
        private static readonly int PropSrcBlend = Shader.PropertyToID("_SrcBlend");
        private static readonly int PropDstBlend = Shader.PropertyToID("_DstBlend");

        // Ground Crack Decal properties
        private static readonly int PropScorchColor = Shader.PropertyToID("_ScorchColor");
        private static readonly int PropCrackGlowColor = Shader.PropertyToID("_CrackGlowColor");
        private static readonly int PropExpandProgress = Shader.PropertyToID("_ExpandProgress");
        private static readonly int PropGlowIntensity = Shader.PropertyToID("_GlowIntensity");

        [Header("Track 3 AAA Shaders")]
        [SerializeField] private Shader luminousVfxShader;
        [SerializeField] private Shader erosionSlashShader;
        [SerializeField] private Shader groundCrackShader;

        [Header("Track 3 Sculpted 3D VFX Mesh Kit")]
        [SerializeField] private Mesh meshSlash180;
        [SerializeField] private Mesh meshSlash270;
        [SerializeField] private Mesh meshHelixVortex;
        [SerializeField] private Mesh meshShockwaveCyl;
        [SerializeField] private Mesh meshSkyBeamCyl;
        [SerializeField] private Mesh meshStarburst3D;
        [SerializeField] private Mesh meshPullTunnel;
        [SerializeField] private Mesh meshGroundCrackDisc;

        [Header("Track 3 Procedural Erosion & Mask Textures")]
        [SerializeField] private Texture2D texVoronoiErosion;
        [SerializeField] private Texture2D texSlashBrush;
        [SerializeField] private Texture2D texGroundCracks;
        [SerializeField] private Texture2D texAstrolabeRing;
        [SerializeField] private Texture2D texEnergyStreaks;

        private VfxTextureFactory _tex;
        private Shader _vfxShader;
        private Shader _erosionShader;
        private Shader _crackShader;
        private Mesh _fallbackArcMesh;
        private Mesh _quadMesh;
        private Mesh _diamondShardMesh;
        private readonly List<ActiveVfxItem> _active = new List<ActiveVfxItem>();
        private readonly List<ActiveSparkBurst> _activeSparks = new List<ActiveSparkBurst>();

        private class ActiveVfxItem
        {
            public GameObject Go;
            public Material Mat;
            public float Age;
            public float Duration;
            public bool IsSweep;
            public bool IsErosion;
            public bool IsGroundCrack;
            public bool Billboard;
            public bool RespectTimeScale;
            public float ErosionStart;
            public float ErosionEnd;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Vector3 Velocity;
            public float Gravity;
            public Vector3 SpinDegPerSec;
        }

        private class ActiveSparkBurst
        {
            public GameObject Go;
            public ParticleSystem Ps;
            public Material Mat;
            public float Age;
            public float Lifetime;
            public bool RespectTimeScale;
        }

        public void ConfigureShader(Shader vfxShader)
        {
            if (vfxShader != null)
            {
                luminousVfxShader = vfxShader;
                _vfxShader = vfxShader;
            }
        }

        public void ConfigureTrack3Assets(
            Shader erosionShader,
            Shader crackShader,
            Mesh slash180,
            Mesh slash270,
            Mesh helixVortex,
            Mesh shockwaveCyl,
            Mesh skyBeamCyl,
            Mesh starburst3D,
            Mesh pullTunnel,
            Mesh groundCrackDisc,
            Texture2D voronoiTex,
            Texture2D slashBrushTex,
            Texture2D groundCracksTex,
            Texture2D astrolabeRingTex,
            Texture2D energyStreaksTex = null)
        {
            if (erosionShader != null) { erosionSlashShader = erosionShader; _erosionShader = erosionShader; }
            if (crackShader != null) { groundCrackShader = crackShader; _crackShader = crackShader; }
            if (slash180 != null) meshSlash180 = slash180;
            if (slash270 != null) meshSlash270 = slash270;
            if (helixVortex != null) meshHelixVortex = helixVortex;
            if (shockwaveCyl != null) meshShockwaveCyl = shockwaveCyl;
            if (skyBeamCyl != null) meshSkyBeamCyl = skyBeamCyl;
            if (starburst3D != null) meshStarburst3D = starburst3D;
            if (pullTunnel != null) meshPullTunnel = pullTunnel;
            if (groundCrackDisc != null) meshGroundCrackDisc = groundCrackDisc;
            if (voronoiTex != null) texVoronoiErosion = voronoiTex;
            if (slashBrushTex != null) texSlashBrush = slashBrushTex;
            if (groundCracksTex != null) texGroundCracks = groundCracksTex;
            if (astrolabeRingTex != null) texAstrolabeRing = astrolabeRingTex;
            if (energyStreaksTex != null) texEnergyStreaks = energyStreaksTex;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            ClearAllActive();
            DestroySafe(_fallbackArcMesh); _fallbackArcMesh = null;
            DestroySafe(_quadMesh); _quadMesh = null;
            DestroySafe(_diamondShardMesh); _diamondShardMesh = null;
            _tex?.Dispose();
            _tex = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void EnsureInitialized()
        {
            if (_tex != null) return;
            _tex = new VfxTextureFactory();
            _vfxShader = luminousVfxShader != null ? luminousVfxShader : Shader.Find("BeyondTheBlue/LuminousVFX");
            if (_vfxShader == null)
                _vfxShader = Shader.Find("Universal Render Pipeline/Unlit");

            _erosionShader = erosionSlashShader != null ? erosionSlashShader : Shader.Find("BeyondTheBlue/ErosionSlashVFX");
            if (_erosionShader == null) _erosionShader = _vfxShader;

            _crackShader = groundCrackShader != null ? groundCrackShader : Shader.Find("BeyondTheBlue/GroundCrackDecal");
            if (_crackShader == null) _crackShader = _vfxShader;

            _fallbackArcMesh = BuildCurvedSlashArcMesh(segments: 20, innerRadius: 1.05f, outerRadius: 2.35f, arcDegrees: 168f);
            _quadMesh = BuildQuadMesh();
            _diamondShardMesh = BuildDiamondShardMesh();
        }

        private void Update()
        {
            float scaledDt = Time.deltaTime;
            float unscaledDt = Time.unscaledDeltaTime;
            Camera cam = Camera.main;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveVfxItem item = _active[i];
                float dt = item.RespectTimeScale ? scaledDt : unscaledDt;
                item.Age += dt;

                if (item.Age >= item.Duration || item.Go == null)
                {
                    if (item.Go != null) Destroy(item.Go);
                    if (item.Mat != null) Destroy(item.Mat);
                    _active.RemoveAt(i);
                    continue;
                }

                float t = Mathf.Clamp01(item.Age / item.Duration);
                float easeOut = 1f - Mathf.Pow(1f - t, 3f);

                Transform tr = item.Go.transform;
                tr.localScale = Vector3.LerpUnclamped(item.StartScale, item.EndScale, easeOut);

                if (item.Velocity.sqrMagnitude > 0.0001f || item.Gravity != 0f)
                {
                    item.Velocity += Vector3.down * (item.Gravity * dt);
                    tr.position += item.Velocity * dt;
                }

                if (item.Billboard && cam != null)
                {
                    tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position, Vector3.up);
                    if (item.SpinDegPerSec.z != 0f)
                        tr.Rotate(0f, 0f, item.SpinDegPerSec.z * item.Age, Space.Self);
                }
                else if (item.SpinDegPerSec.sqrMagnitude > 0.01f)
                {
                    tr.Rotate(item.SpinDegPerSec * dt, Space.Self);
                }

                if (item.Mat != null)
                {
                    if (item.IsGroundCrack)
                    {
                        float expand = Mathf.Lerp(0.18f, 1.18f, Mathf.Pow(Mathf.Clamp01(t * 5.0f), 0.55f));
                        float glow = Mathf.Lerp(1.65f, 0.35f, SmoothRange(0.20f, 0.92f, t));
                        float alpha = 1f - SmoothRange(0.62f, 1.0f, t);
                        item.Mat.SetFloat(PropExpandProgress, expand);
                        item.Mat.SetFloat(PropGlowIntensity, glow);
                        item.Mat.SetFloat(PropAlpha, Mathf.Clamp01(alpha));
                    }
                    else if (item.IsSweep)
                    {
                        float head = Mathf.Lerp(0.18f, 1.55f, Mathf.Clamp01(t * 2.5f));
                        float tail = Mathf.Lerp(-0.32f, 1.18f, Mathf.Pow(t, 1.40f));
                        item.Mat.SetFloat(PropSweepProgress, head);
                        item.Mat.SetFloat(PropSweepTail, tail);
                        item.Mat.SetFloat(PropAlpha, 1f - SmoothRange(0.62f, 1.0f, t));
                        if (item.IsErosion)
                        {
                            float er = Mathf.Lerp(item.ErosionStart, item.ErosionEnd, Mathf.Pow(t, 1.35f));
                            item.Mat.SetFloat(PropErosionAmount, er);
                        }
                    }
                    else
                    {
                        float alpha = t < 0.10f ? (t / 0.10f) : (1f - SmoothRange(0.38f, 1.0f, t));
                        item.Mat.SetFloat(PropAlpha, Mathf.Clamp01(alpha));
                        if (item.IsErosion)
                        {
                            float er = Mathf.Lerp(item.ErosionStart, item.ErosionEnd, SmoothRange(0.18f, 1.0f, t));
                            item.Mat.SetFloat(PropErosionAmount, er);
                        }
                    }
                }
            }

            // Lifecycle cleanup for GPU Particle Spark Bursts (respects hitstop timeScale!)
            for (int i = _activeSparks.Count - 1; i >= 0; i--)
            {
                ActiveSparkBurst sb = _activeSparks[i];
                sb.Age += sb.RespectTimeScale ? scaledDt : unscaledDt;
                if (sb.Age >= sb.Lifetime || sb.Go == null)
                {
                    if (sb.Go != null) Destroy(sb.Go);
                    if (sb.Mat != null) Destroy(sb.Mat);
                    _activeSparks.RemoveAt(i);
                }
            }
        }

        public void ClearAllActive()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                DestroySafe(_active[i].Go);
                DestroySafe(_active[i].Mat);
            }
            _active.Clear();

            for (int i = _activeSparks.Count - 1; i >= 0; i--)
            {
                DestroySafe(_activeSparks[i].Go);
                DestroySafe(_activeSparks[i].Mat);
            }
            _activeSparks.Clear();
        }

        /// <summary>
        /// Track 3 Signature VFX #1: Sculpted 3D Voronoi-Eroded Anime Slash Crescent + Razor Ink Rim + GPU Sparks!
        /// </summary>
        public void SpawnSlashArc(Vector3 casterPos, Vector3 targetPos, int temperTier, ElementType element, bool isHeavySweep)
        {
            EnsureInitialized();
            Vector3 dir = targetPos - casterPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 pivot = Vector3.Lerp(casterPos, targetPos, 0.56f) + Vector3.up * 1.18f;
            Quaternion baseRot = Quaternion.LookRotation(dir, Vector3.up);

            GetSlashColors(temperTier, element, out Color rimDark, out Color outerCol, out Color coreCol);

            Mesh slashMesh = (isHeavySweep || temperTier >= 2)
                ? (meshSlash270 != null ? meshSlash270 : _fallbackArcMesh)
                : (meshSlash180 != null ? meshSlash180 : _fallbackArcMesh);
            Texture2D slashTex = texSlashBrush != null ? texSlashBrush : _tex.SlashRibbon;

            float tiltZ = isHeavySweep ? -16f : -34f;
            Quaternion arcRot = baseRot * Quaternion.Euler(10f, 0f, tiltZ);
            float scale = isHeavySweep ? 1.24f : 0.98f;
            if (temperTier >= 2) scale *= 1.16f;

            SpawnErosionVfxObject(
                "VFX_SlashCrescent_Primary",
                slashMesh,
                slashTex,
                pivot,
                arcRot,
                rimDark,
                outerCol,
                coreCol,
                burnEdgeColor: outerCol * 1.15f,
                duration: isHeavySweep ? 0.38f : 0.30f,
                startScale: Vector3.one * (scale * 0.85f),
                endScale: Vector3.one * (scale * 1.16f),
                isSweep: true,
                billboard: false,
                erosionStart: 0.06f,
                erosionEnd: 0.88f,
                scrollSpeed: new Vector4(-2.2f, 0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.6f, 1.4f),
                softDepth: 0.25f,
                spin: new Vector3(0f, isHeavySweep ? -95f : -62f, 0f));

            // Temper T2 or Heavy Sweep layers a sharp counter-angled crimson/gold plasma crescent + stretched spark shower!
            if (temperTier >= 2 || isHeavySweep)
            {
                Color rim2 = temperTier >= 2 ? new Color(0.28f, 0.02f, 0.03f, 1f) : rimDark;
                Color out2 = temperTier >= 2 ? new Color(3.4f, 0.42f, 0.10f, 1f) : outerCol * 0.92f;
                SpawnErosionVfxObject(
                    "VFX_SlashCrescent_Counter",
                    meshSlash180 != null ? meshSlash180 : _fallbackArcMesh,
                    slashTex,
                    pivot + Vector3.up * 0.10f,
                    baseRot * Quaternion.Euler(-12f, 14f, -tiltZ * 0.92f),
                    rim2,
                    out2,
                    coreCol,
                    burnEdgeColor: new Color(3.8f, 1.45f, 0.18f, 1f),
                    duration: 0.40f,
                    startScale: Vector3.one * (scale * 0.78f),
                    endScale: Vector3.one * (scale * 1.12f),
                    isSweep: true,
                    billboard: false,
                    erosionStart: 0.10f,
                    erosionEnd: 0.92f,
                    scrollSpeed: new Vector4(2.4f, -0.25f, 0f, 0f),
                    noiseTiling: new Vector2(3.0f, 1.5f),
                    softDepth: 0.25f,
                    spin: new Vector3(0f, 88f, 0f));

                SpawnGpuSparkBurst("VFX_SlashSparks", targetPos + Vector3.up * 1.25f, outerCol, coreCol,
                    count: temperTier >= 2 ? 48 : 28, speedMin: 5.5f, speedMax: 12.5f, lifetime: 0.46f, size: 0.11f);
            }
        }

        /// <summary>
        /// Track 3 Crisp 3D Crystalline Impact Starburst + Velocity-Stretched GPU Spark Shower!
        /// </summary>
        public void SpawnHitFlare(Vector3 targetPos, int temperTier, bool isCrit, bool wasPhased)
        {
            EnsureInitialized();
            Vector3 hitPos = targetPos + Vector3.up * 1.25f;

            if (wasPhased)
            {
                SpawnVfxObject(
                    "VFX_PhasedRipple",
                    _quadMesh,
                    texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing,
                    hitPos,
                    Quaternion.identity,
                    new Color(0.35f, 1.35f, 2.5f, 1f),
                    new Color(1.4f, 2.2f, 3.0f, 1f),
                    duration: 0.34f,
                    startScale: Vector3.one * 0.55f,
                    endScale: Vector3.one * 2.15f,
                    isSweep: false,
                    billboard: true,
                    spin: new Vector3(0f, 0f, 85f));
                return;
            }

            Color rimDark = temperTier >= 2
                ? new Color(0.34f, 0.03f, 0.02f, 1f)
                : (temperTier == 1 || isCrit ? new Color(0.34f, 0.14f, 0.02f, 1f) : new Color(0.03f, 0.14f, 0.36f, 1f));
            Color outer = temperTier >= 2
                ? new Color(3.4f, 0.72f, 0.12f, 1f)
                : (temperTier == 1 || isCrit ? new Color(3.0f, 1.65f, 0.22f, 1f) : new Color(0.45f, 2.05f, 3.2f, 1f));
            Color core = new Color(4.0f, 3.8f, 3.3f, 1f);
            float sz = (isCrit ? 1.15f : 0.85f) * (temperTier >= 2 ? 1.24f : 1.0f);

            // Sculpted 3D 14-Ray Impact Starburst Spikes (colored flame gradient via texSlashBrush - never flat white!)
            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject(
                    "VFX_HitStarburst3D",
                    meshStarburst3D,
                    texSlashBrush != null ? texSlashBrush : _tex.StarFlare,
                    hitPos,
                    UnityEngine.Random.rotation,
                    rimDark,
                    outer,
                    core,
                    burnEdgeColor: outer,
                    duration: 0.28f,
                    startScale: Vector3.one * (sz * 0.28f),
                    endScale: Vector3.one * (sz * 0.78f),
                    isSweep: false,
                    billboard: false,
                    erosionStart: 0.04f,
                    erosionEnd: 0.85f,
                    scrollSpeed: new Vector4(0f, -2.2f, 0f, 0f),
                    noiseTiling: new Vector2(1.5f, 2.0f),
                    softDepth: 0.15f,
                    spin: new Vector3(40f, 160f, 90f));
            }
            else
            {
                SpawnVfxObject("VFX_HitStar", _quadMesh, _tex.StarFlare, hitPos, Quaternion.identity,
                    outer, core, 0.28f, Vector3.one * (sz * 0.6f), Vector3.one * (sz * 1.9f), false, true, spin: new Vector3(0f, 0f, 95f));
            }

            // Velocity-stretched GPU spark explosion (freezes cleanly on hitstop!)
            SpawnGpuSparkBurst("VFX_HitSparks", hitPos, outer, core,
                count: (temperTier >= 1 || isCrit) ? 55 : 28,
                speedMin: 4.5f, speedMax: 11.0f, lifetime: 0.42f, size: isCrit ? 0.12f : 0.09f);
        }

        /// <summary>
        /// Track 3 Signature VFX #2a: Phase Veil Shatter -> 3D Fluted Blast Wall + Astrolabe Sigil + 3D Starburst + Crystal Shards + 75 GPU Sparks!
        /// </summary>
        public void SpawnVeilShatter(Vector3 targetPos)
        {
            EnsureInitialized();
            Vector3 center = targetPos + Vector3.up * 1.25f;
            Color rimCyan = new Color(0.03f, 0.16f, 0.38f, 1f);
            Color cyanGold = new Color(0.45f, 2.35f, 3.6f, 1f);
            Color goldBurst = new Color(3.4f, 1.90f, 0.24f, 1f);
            Color whiteHot = new Color(4.2f, 4.0f, 3.5f, 1f);

            // 1. Fluted 3D Shockwave Cylinder Blast Collar expanding from Boss feet (sleek height keeps Boss torso readable!)
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            if (meshShockwaveCyl != null)
            {
                SpawnErosionVfxObject(
                    "VFX_VeilShockCyl",
                    meshShockwaveCyl,
                    streakTex,
                    targetPos + Vector3.up * 0.05f,
                    Quaternion.identity,
                    rimCyan,
                    cyanGold,
                    whiteHot,
                    burnEdgeColor: goldBurst,
                    duration: 0.54f,
                    startScale: new Vector3(0.55f, 0.42f, 0.55f),
                    endScale: new Vector3(2.15f, 0.72f, 2.15f),
                    isSweep: false,
                    billboard: false,
                    erosionStart: 0.22f,
                    erosionEnd: 0.96f,
                    scrollSpeed: new Vector4(1.4f, -1.8f, 0f, 0f),
                    noiseTiling: new Vector2(3.0f, 1.5f),
                    softDepth: 0.65f,
                    spin: new Vector3(0f, 110f, 0f));
            }

            // 2. Crisp Celestial Astrolabe Sigil Ring on Arena Deck (low distort so compass ticks stay razor-crisp!)
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;
            SpawnErosionVfxObject("VFX_VeilAstrolabeGround", _quadMesh, ringTex, targetPos + Vector3.up * 0.08f,
                Quaternion.Euler(90f, 0f, 0f), rimCyan, cyanGold, whiteHot, goldBurst, 0.56f,
                Vector3.one * 1.2f, Vector3.one * 6.2f, false, false, 0.02f, 0.88f,
                new Vector4(0.3f, 0.2f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 95f), distortOverride: 0.008f);

            // 3. Sculpted 3D 14-Ray Impact Starburst (colored gold-cyan energy gradient!)
            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_VeilStar3D", meshStarburst3D, texSlashBrush != null ? texSlashBrush : _tex.StarFlare, center,
                    Quaternion.Euler(18f, 35f, -12f), new Color(0.28f, 0.12f, 0.02f, 1f), goldBurst, whiteHot, cyanGold, 0.38f,
                    Vector3.one * 0.35f, Vector3.one * 0.98f, false, false, 0.05f, 0.90f,
                    new Vector4(0f, -2.0f, 0f, 0f), new Vector2(1.5f, 1.5f), 0.15f, spin: new Vector3(30f, 140f, 65f));
            }

            // 4. 16 Razor Shattering Crystal Shards + 75 GPU Stretched Sparks!
            for (int i = 0; i < 16; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 16f + UnityEngine.Random.Range(-0.14f, 0.14f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.25f, 1.08f), Mathf.Sin(ang)).normalized;
                Color shardCol = (i % 3 == 0) ? goldBurst : cyanGold;
                SpawnVfxObject("VFX_VeilShard", _diamondShardMesh, _tex.CrystalShard, center + dir * 0.55f,
                    Quaternion.LookRotation(dir), shardCol, whiteHot, UnityEngine.Random.Range(0.48f, 0.78f),
                    new Vector3(0.18f, 0.52f, 0.18f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.2f, 9.2f), gravity: 11.5f, spin: new Vector3(440f, 340f, 280f));
            }
            SpawnGpuSparkBurst("VFX_VeilSparks", center, cyanGold, whiteHot, count: 75, speedMin: 5.5f, speedMax: 13.5f, lifetime: 0.62f, size: 0.12f);
        }

        /// <summary>
        /// Track 3 Signature VFX #2b: Guard Break -> Molten Ground Cracks + 3D Shockwave Cylinder + 3D Starburst + 80 Molten Sparks!
        /// </summary>
        public void SpawnGuardBreak(Vector3 targetPos)
        {
            EnsureInitialized();
            Vector3 center = targetPos + Vector3.up * 1.15f;
            Color rimCrimson = new Color(0.35f, 0.03f, 0.02f, 1f);
            Color molten = new Color(3.6f, 0.65f, 0.12f, 1f);
            Color gold = new Color(3.4f, 2.05f, 0.28f, 1f);
            Color whiteHot = new Color(4.2f, 3.8f, 3.2f, 1f);

            // Molten radial arena floor fracture decal!
            SpawnGroundCrackImpact(targetPos, molten, radiusScale: 1.05f, duration: 2.2f);

            if (meshShockwaveCyl != null)
            {
                SpawnErosionVfxObject("VFX_BreakShockCyl", meshShockwaveCyl,
                    texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar,
                    targetPos + Vector3.up * 0.05f, Quaternion.identity,
                    rimCrimson, molten, whiteHot, gold, 0.58f,
                    new Vector3(0.65f, 0.95f, 0.65f), new Vector3(2.85f, 1.45f, 2.85f),
                    false, false, 0.08f, 0.95f, new Vector4(-1.6f, -2.0f, 0f, 0f), new Vector2(3f, 1.5f), 0.65f,
                    spin: new Vector3(0f, -120f, 0f));
            }

            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_BreakStar3D", meshStarburst3D, texSlashBrush != null ? texSlashBrush : _tex.StarFlare, center,
                    Quaternion.Euler(-15f, 25f, 18f), rimCrimson, gold, whiteHot, molten, 0.42f,
                    Vector3.one * 0.40f, Vector3.one * 1.15f, false, false, 0.04f, 0.90f,
                    new Vector4(0f, -2.2f, 0f, 0f), new Vector2(1.5f, 1.5f), 0.15f, spin: new Vector3(-45f, -150f, 80f));
            }

            for (int i = 0; i < 14; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 14f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.22f, 0.95f), Mathf.Sin(ang)).normalized;
                SpawnVfxObject("VFX_BreakShard", _diamondShardMesh, _tex.CrystalShard, center + dir * 0.45f,
                    Quaternion.LookRotation(dir), molten, whiteHot, UnityEngine.Random.Range(0.45f, 0.72f),
                    new Vector3(0.20f, 0.54f, 0.20f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.5f, 9.8f), gravity: 12f, spin: new Vector3(500f, 340f, 200f));
            }
            SpawnGpuSparkBurst("VFX_BreakSparks", center, molten, whiteHot, count: 80, speedMin: 6.0f, speedMax: 14.0f, lifetime: 0.65f, size: 0.13f);
        }

        /// <summary>
        /// Track 3 Molten Radial Ground Fracture Decal projecting onto the sunlit arena flagstones!
        /// </summary>
        public void SpawnGroundCrackImpact(Vector3 groundPos, Color moltenGlowColor, float radiusScale = 1.25f, float duration = 2.6f)
        {
            EnsureInitialized();
            if (_crackShader == null) return;

            Mesh crackMesh = meshGroundCrackDisc != null ? meshGroundCrackDisc : _quadMesh;
            Quaternion rot = meshGroundCrackDisc != null
                ? Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f)
                : Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            float baseScale = meshGroundCrackDisc != null ? radiusScale : radiusScale * 6.4f;

            var go = new GameObject("VFX_GroundCracks_Molten", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = new Vector3(groundPos.x, groundPos.y + 0.028f, groundPos.z);
            go.transform.rotation = rot;
            go.transform.localScale = Vector3.one * baseScale;

            go.GetComponent<MeshFilter>().sharedMesh = crackMesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(_crackShader);
            if (texGroundCracks != null) mat.SetTexture(PropMainTex, texGroundCracks);
            mat.SetColor(PropScorchColor, new Color(0.05f, 0.04f, 0.09f, 1f));
            mat.SetColor(PropCrackGlowColor, moltenGlowColor);
            mat.SetColor(PropCoreColor, new Color(4.3f, 3.8f, 2.8f, 1f));
            mat.SetFloat(PropExpandProgress, 0.25f);
            mat.SetFloat(PropGlowIntensity, 1.65f);
            mat.SetFloat(PropAlpha, 1f);
            mr.sharedMaterial = mat;

            _active.Add(new ActiveVfxItem
            {
                Go = go,
                Mat = mat,
                Age = 0f,
                Duration = Mathf.Max(0.4f, duration),
                IsGroundCrack = true,
                RespectTimeScale = true,
                StartScale = Vector3.one * (baseScale * 0.94f),
                EndScale = Vector3.one * (baseScale * 1.04f)
            });
        }

        /// <summary>
        /// Beat 1 Gacha Ultimate Halo: Crisp Celestial Astrolabe Sigil Ring + Ascending 3D Helical Energy Vortex!
        /// </summary>
        public void SpawnDecreeHalo(Vector3 casterPos, Color accentColor, float duration = 0.90f)
        {
            EnsureInitialized();
            Color rimDark = new Color(0.32f, 0.08f, 0.02f, 1f);
            Color gold = new Color(3.4f, 1.90f, 0.24f, 1f);
            Color crimson = new Color(3.2f, 0.55f, 0.14f, 1f);
            Color core = new Color(4.2f, 3.9f, 3.3f, 1f);
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            // Ground rotating Celestial Meridian Astrolabe Sigil (razor-crisp sacred geometry!)
            SpawnErosionVfxObject("VFX_DecreeAstrolabeGround", _quadMesh, ringTex, casterPos + Vector3.up * 0.06f,
                Quaternion.Euler(90f, 0f, 0f), rimDark, gold, core, crimson, duration,
                Vector3.one * 1.6f, Vector3.one * 4.2f, false, false, 0.015f, 0.82f,
                new Vector4(0.2f, 0.15f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 75f), respectTimeScale: false, distortOverride: 0.006f);

            // Back Halo framing hero silhouette during Dutch-angle close-up!
            SpawnErosionVfxObject("VFX_DecreeBackAstrolabe", _quadMesh, ringTex, casterPos + Vector3.up * 1.32f,
                Quaternion.identity, rimDark, gold, core, crimson, duration,
                Vector3.one * 1.1f, Vector3.one * 2.9f, false, true, 0.015f, 0.82f,
                new Vector4(-0.2f, 0.15f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, -65f), respectTimeScale: false, distortOverride: 0.006f);

            // Ascending 3D Helical Ribbons coiling around caster!
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_DecreeHelix", meshHelixVortex,
                    texEnergyStreaks != null ? texEnergyStreaks : _tex.SlashRibbon,
                    casterPos + Vector3.up * 0.05f, Quaternion.identity,
                    rimDark, gold, core, crimson, duration,
                    new Vector3(0.68f, 0.72f, 0.68f), new Vector3(1.18f, 1.05f, 1.18f),
                    false, false, 0.08f, 0.90f, new Vector4(-2.2f, 0.2f, 0f, 0f), new Vector2(2.4f, 1.2f), 0.45f,
                    spin: new Vector3(0f, 190f, 0f), respectTimeScale: false);
            }
        }

        /// <summary>
        /// Track 3 Beat 3 5-Star Ultimate Finisher: DECREE GATEBREAKER!
        /// 3D Sky-Cleaving 270° Crescent + Twin Crossed Blades + Sculpted 3D Sky Beam & Helix + Fluted Shockwave Wall
        /// + Molten Arena Ground Cracks + 3D Starburst + 115 Velocity-Stretched GPU Ember Sparks!
        /// </summary>
        public void SpawnGatebreakerSkyCleave(Vector3 impactPos, Vector3 casterForward)
        {
            EnsureInitialized();
            Vector3 fwd = casterForward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);

            Color rimCrimson = new Color(0.36f, 0.02f, 0.02f, 1f);
            Color rimGold = new Color(0.32f, 0.10f, 0.01f, 1f);
            Color moltenCrimson = new Color(3.6f, 0.52f, 0.10f, 1f);
            Color moltenGold = new Color(3.8f, 1.95f, 0.20f, 1f);
            Color whiteHot = new Color(4.4f, 4.1f, 3.5f, 1f);

            Texture2D slashTex = texSlashBrush != null ? texSlashBrush : _tex.SlashRibbon;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            // 1. Molten Radial Arena Floor Fractures radiating straight out from the Gatebreaker Plunge!
            SpawnGroundCrackImpact(impactPos, moltenGold, radiusScale: 1.42f, duration: 2.8f);

            // 2. GIANT Vertical 3D 270° Sky-Cleaving Golden Crescent Blade slicing straight through Warden Veyr!
            SpawnErosionVfxObject("VFX_Gatebreaker_VertCleave", meshSlash270 != null ? meshSlash270 : _fallbackArcMesh, slashTex,
                impactPos + Vector3.up * 1.45f - fwd * 0.72f, baseRot * Quaternion.Euler(0f, 0f, 84f),
                rimGold, moltenGold, whiteHot, moltenCrimson, 0.56f,
                Vector3.one * 1.40f, Vector3.one * 2.18f, isSweep: true, billboard: false,
                erosionStart: 0.05f, erosionEnd: 0.92f, scrollSpeed: new Vector4(-2.4f, 0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.35f, spin: new Vector3(0f, -38f, 0f));

            // 3. Twin Crossed Blazing Horizontal Crimson-Gold 3D Slash Crescents!
            SpawnErosionVfxObject("VFX_Gatebreaker_ArcA", meshSlash180 != null ? meshSlash180 : _fallbackArcMesh, slashTex,
                impactPos + Vector3.up * 1.18f - fwd * 0.35f, baseRot * Quaternion.Euler(10f, 0f, -20f),
                rimCrimson, moltenCrimson, whiteHot, moltenGold, 0.50f,
                Vector3.one * 1.25f, Vector3.one * 1.95f, isSweep: true, billboard: false,
                erosionStart: 0.07f, erosionEnd: 0.92f, scrollSpeed: new Vector4(-2.6f, 0.25f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.30f, spin: new Vector3(0f, -88f, 0f));

            SpawnErosionVfxObject("VFX_Gatebreaker_ArcB", meshSlash180 != null ? meshSlash180 : _fallbackArcMesh, slashTex,
                impactPos + Vector3.up * 1.30f - fwd * 0.35f, baseRot * Quaternion.Euler(-12f, 14f, 24f),
                rimGold, moltenGold, whiteHot, moltenCrimson, 0.50f,
                Vector3.one * 1.18f, Vector3.one * 1.88f, isSweep: true, billboard: false,
                erosionStart: 0.08f, erosionEnd: 0.92f, scrollSpeed: new Vector4(2.6f, -0.25f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.30f, spin: new Vector3(0f, 88f, 0f));

            // 4. Sculpted 3D Waist-Pinched Sky Beam Cylinder + Intertwined 3D Helical Energy Vortex (slim core keeps Boss readable!)
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            if (meshSkyBeamCyl != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_SkyBeam3D", meshSkyBeamCyl,
                    streakTex,
                    impactPos + Vector3.up * 0.05f, Quaternion.identity,
                    rimGold, moltenGold, whiteHot, moltenCrimson, 0.72f,
                    new Vector3(0.56f, 0.88f, 0.56f), new Vector3(1.06f, 1.18f, 1.06f),
                    false, false, 0.24f, 0.96f, new Vector4(0.6f, -3.2f, 0f, 0f), new Vector2(2.6f, 2.2f), 0.75f,
                    spin: new Vector3(0f, 110f, 0f));
            }
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_Helix3D", meshHelixVortex, streakTex,
                    impactPos + Vector3.up * 0.05f, Quaternion.identity,
                    rimCrimson, moltenCrimson, whiteHot, moltenGold, 0.68f,
                    new Vector3(0.95f, 1.05f, 0.95f), new Vector3(1.85f, 1.55f, 1.85f),
                    false, false, 0.14f, 0.94f, new Vector4(-2.8f, 0.3f, 0f, 0f), new Vector2(2.4f, 1.2f), 0.55f,
                    spin: new Vector3(0f, -220f, 0f));
            }

            // 5. Sleek Low-Profile Fluted 3D Shockwave Blast Collar (frames Kael, Boss & Molten Cracks cleanly!)
            if (meshShockwaveCyl != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_ShockCyl", meshShockwaveCyl, streakTex,
                    impactPos + Vector3.up * 0.04f, Quaternion.identity,
                    rimCrimson, moltenGold, whiteHot, moltenCrimson, 0.62f,
                    new Vector3(0.68f, 0.32f, 0.68f), new Vector3(2.45f, 0.58f, 2.45f),
                    false, false, 0.24f, 0.96f, new Vector4(1.8f, -2.0f, 0f, 0f), new Vector2(3.0f, 1.5f), 0.65f,
                    spin: new Vector3(0f, 95f, 0f));
            }
            SpawnErosionVfxObject("VFX_Gatebreaker_AstrolabeRing", _quadMesh, ringTex, impactPos + Vector3.up * 0.08f,
                Quaternion.Euler(90f, 0f, 0f), rimGold, moltenGold, whiteHot, moltenCrimson, 0.66f,
                Vector3.one * 1.6f, Vector3.one * 8.4f, false, false, 0.015f, 0.88f,
                new Vector4(0.25f, 0.2f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 80f), distortOverride: 0.006f);

            // 6. Sculpted 3D 14-Ray Impact Starburst (fiery gold-crimson tips framing Warden Veyr cleanly!)
            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_Star3D", meshStarburst3D, slashTex,
                    impactPos + Vector3.up * 1.30f, Quaternion.Euler(12f, 24f, -18f),
                    rimCrimson, moltenGold, whiteHot, moltenCrimson, 0.46f,
                    Vector3.one * 0.48f, Vector3.one * 1.38f, false, false, 0.04f, 0.92f,
                    new Vector4(0f, -2.5f, 0f, 0f), new Vector2(1.6f, 1.6f), 0.15f, spin: new Vector3(35f, 165f, 85f));
            }

            // 7. 18 Spiraling Molten Diamond Shards + 115 GPU Stretched Ember Sparks!
            for (int i = 0; i < 18; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 18f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.28f, 1.15f), Mathf.Sin(ang)).normalized;
                SpawnVfxObject("VFX_Gatebreaker_Shard", _diamondShardMesh, _tex.CrystalShard, impactPos + Vector3.up * 1.1f + dir * 0.6f,
                    Quaternion.LookRotation(dir), (i % 2 == 0) ? moltenGold : moltenCrimson, whiteHot, UnityEngine.Random.Range(0.45f, 0.82f),
                    new Vector3(0.22f, 0.60f, 0.22f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.5f, 10.5f), gravity: 11.0f, spin: new Vector3(480f, 360f, 260f));
            }
            SpawnGpuSparkBurst("VFX_Gatebreaker_Embers", impactPos + Vector3.up * 1.15f, moltenGold, whiteHot,
                count: 115, speedMin: 6.5f, speedMax: 16.0f, lifetime: 0.78f, size: 0.14f);
        }

        public void FreezeActiveAtPeakForPreview()
        {
            foreach (ActiveVfxItem item in _active)
            {
                if (item == null || item.Go == null) continue;
                item.Go.transform.localScale = Vector3.Lerp(item.StartScale, item.EndScale, 0.56f);
                if (item.Velocity.sqrMagnitude > 0.01f)
                    item.Go.transform.position += item.Velocity * 0.12f;
                if (item.Mat != null)
                {
                    if (item.IsGroundCrack)
                    {
                        item.Mat.SetFloat(PropExpandProgress, 1.12f);
                        item.Mat.SetFloat(PropGlowIntensity, 1.55f);
                        item.Mat.SetFloat(PropAlpha, 0.96f);
                    }
                    else
                    {
                        item.Mat.SetFloat(PropAlpha, 0.96f);
                        if (item.IsErosion)
                            item.Mat.SetFloat(PropErosionAmount, Mathf.Lerp(item.ErosionStart, item.ErosionEnd, item.IsSweep ? 0.16f : 0.08f));
                        if (item.IsSweep)
                        {
                            item.Mat.SetFloat(PropSweepProgress, 1.04f);
                            item.Mat.SetFloat(PropSweepTail, -0.06f);
                        }
                    }
                }
            }

            foreach (ActiveSparkBurst sb in _activeSparks)
            {
                if (sb != null && sb.Ps != null)
                {
                    sb.Ps.Simulate(0.14f, true, true);
                    sb.Ps.Pause();
                }
            }
        }

        /// <summary>
        /// Track 3 Signature VFX #3: Ultimate Cut-In 3D Sky Beam + Ascending Helical Ribbons + Astrolabe Sigil!
        /// </summary>
        public void SpawnUltimateCutIn(Vector3 casterPos, Color accentColor)
        {
            EnsureInitialized();
            Color rimDark = new Color(Mathf.Clamp01(accentColor.r * 0.30f), Mathf.Clamp01(accentColor.g * 0.18f), Mathf.Clamp01(accentColor.b * 0.25f), 1f);
            Color outer = new Color(
                Mathf.Clamp(accentColor.r * 2.9f, 0.5f, 3.6f),
                Mathf.Clamp(accentColor.g * 2.4f, 0.4f, 3.1f),
                Mathf.Clamp(accentColor.b * 2.4f, 0.3f, 3.2f),
                1f);
            Color core = new Color(4.0f, 3.8f, 3.3f, 1f);
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            if (meshSkyBeamCyl != null)
            {
                SpawnErosionVfxObject("VFX_UltSkyBeam3D", meshSkyBeamCyl, streakTex, casterPos + Vector3.up * 0.04f,
                    Quaternion.identity, rimDark, outer, core, outer * 1.1f, 0.76f,
                    new Vector3(0.65f, 0.70f, 0.65f), new Vector3(1.25f, 0.95f, 1.25f),
                    false, false, 0.12f, 0.94f, new Vector4(0.5f, -2.8f, 0f, 0f), new Vector2(2.4f, 2.0f), 0.65f,
                    spin: new Vector3(0f, 95f, 0f), respectTimeScale: false);
            }
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_UltHelix3D", meshHelixVortex, streakTex, casterPos + Vector3.up * 0.04f,
                    Quaternion.identity, rimDark, outer, core, outer, 0.72f,
                    new Vector3(0.75f, 0.85f, 0.75f), new Vector3(1.38f, 1.20f, 1.38f),
                    false, false, 0.08f, 0.92f, new Vector4(-2.4f, 0.2f, 0f, 0f), new Vector2(2.4f, 1.2f), 0.45f,
                    spin: new Vector3(0f, 185f, 0f), respectTimeScale: false);
            }

            SpawnErosionVfxObject("VFX_UltGroundAstrolabe", _quadMesh, ringTex, casterPos + Vector3.up * 0.08f,
                Quaternion.Euler(90f, 0f, 0f), rimDark, outer, core, outer, 0.70f,
                Vector3.one * 0.9f, Vector3.one * 5.6f, false, false, 0.04f, 0.90f,
                new Vector4(0.5f, 0.4f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 110f), respectTimeScale: false);
        }

        public void SpawnSupportPulse(Vector3 unitPos, Color accent)
        {
            EnsureInitialized();
            Color rimDark = new Color(accent.r * 0.25f, accent.g * 0.30f, accent.b * 0.30f, 1f);
            Color outer = new Color(accent.r * 2.5f, accent.g * 2.5f, accent.b * 2.5f, 1f);
            Color core = new Color(3.4f, 3.7f, 3.6f, 1f);
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            SpawnErosionVfxObject("VFX_SupportAstrolabe", _quadMesh, ringTex, unitPos + Vector3.up * 0.08f,
                Quaternion.Euler(90f, 0f, 0f), rimDark, outer, core, outer, 0.54f,
                Vector3.one * 0.7f, Vector3.one * 3.2f, false, false, 0.04f, 0.88f,
                new Vector4(0.4f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 75f));

            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_SupportHelix", meshHelixVortex,
                    texEnergyStreaks != null ? texEnergyStreaks : _tex.SlashRibbon,
                    unitPos + Vector3.up * 0.05f, Quaternion.identity,
                    rimDark, outer, core, outer, 0.52f,
                    new Vector3(0.52f, 0.45f, 0.52f), new Vector3(0.88f, 0.65f, 0.88f),
                    false, false, 0.10f, 0.92f, new Vector4(-2.0f, 0.2f, 0f, 0f), new Vector2(2.0f, 1.2f), 0.4f,
                    spin: new Vector3(0f, 150f, 0f));
            }
        }

        /// <summary>
        /// Track 3 Pull Ritual Beat 1: Sweeping 3D Hyperbolic Meridian Warp Funnel + Twin Spinning Astrolabe Sigils!
        /// </summary>
        public void SpawnPullGateCharge(Vector3 gateCenter, Color outerColor, float duration = 1.45f)
        {
            EnsureInitialized();
            Color rimDark = new Color(0.03f, 0.12f, 0.34f, 1f);
            Color core = new Color(4.0f, 3.9f, 3.5f, 1f);
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;

            if (meshPullTunnel != null)
            {
                SpawnErosionVfxObject("VFX_PullWarpTunnel", meshPullTunnel, streakTex, gateCenter,
                    Quaternion.identity, rimDark, outerColor, core, outerColor * 1.1f, duration,
                    new Vector3(0.65f, 0.65f, 0.72f), new Vector3(1.18f, 1.18f, 1.15f),
                    false, false, 0.18f, 0.92f, new Vector4(1.4f, -3.4f, 0f, 0f), new Vector2(3.2f, 2.0f), 0.75f,
                    spin: new Vector3(0f, 0f, 70f), respectTimeScale: false);
            }

            SpawnErosionVfxObject("VFX_PullAstrolabeA", _quadMesh, ringTex, gateCenter,
                Quaternion.identity, rimDark, outerColor, core, outerColor, duration,
                Vector3.one * 1.2f, Vector3.one * 6.4f, false, true, 0.04f, 0.88f,
                new Vector4(0.5f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.15f, spin: new Vector3(0f, 0f, 95f), respectTimeScale: false);

            SpawnErosionVfxObject("VFX_PullAstrolabeB", _quadMesh, ringTex, gateCenter,
                Quaternion.Euler(82f, 0f, 0f), rimDark, outerColor * 0.92f, core, outerColor, duration,
                Vector3.one * 1.5f, Vector3.one * 7.2f, false, false, 0.04f, 0.88f,
                new Vector4(-0.5f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.15f, spin: new Vector3(0f, 0f, -110f), respectTimeScale: false);
        }

        /// <summary>
        /// Track 3 Pull Ritual Beat 2: Towering 3D Fluted Sky Beam Cylinder + Intertwined Helical Ribbons!
        /// </summary>
        public void SpawnPullSkyBeam(Vector3 gateCenter, Color outerColor, float duration = 1.50f)
        {
            EnsureInitialized();
            Color rimDark = new Color(Mathf.Clamp01(outerColor.r * 0.22f), Mathf.Clamp01(outerColor.g * 0.16f), Mathf.Clamp01(outerColor.b * 0.28f), 1f);
            Color core = new Color(4.3f, 4.1f, 3.6f, 1f);
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            Vector3 beamBase = new Vector3(gateCenter.x, 0.05f, gateCenter.z);
            if (meshSkyBeamCyl != null)
            {
                SpawnErosionVfxObject("VFX_PullSkyBeam3D", meshSkyBeamCyl, streakTex, beamBase,
                    Quaternion.identity, rimDark, outerColor, core, outerColor * 1.2f, duration,
                    new Vector3(0.85f, 1.05f, 0.85f), new Vector3(1.85f, 1.35f, 1.85f),
                    false, false, 0.12f, 0.94f, new Vector4(0.8f, -3.5f, 0f, 0f), new Vector2(2.8f, 2.4f), 0.75f,
                    spin: new Vector3(0f, 105f, 0f), respectTimeScale: false);
            }
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_PullHelix3D", meshHelixVortex, streakTex, beamBase,
                    Quaternion.identity, rimDark, outerColor, core, outerColor, duration,
                    new Vector3(1.15f, 1.85f, 1.15f), new Vector3(2.25f, 2.45f, 2.25f),
                    false, false, 0.08f, 0.92f, new Vector4(-2.8f, 0.3f, 0f, 0f), new Vector2(2.6f, 1.4f), 0.55f,
                    spin: new Vector3(0f, -195f, 0f), respectTimeScale: false);
            }

            SpawnErosionVfxObject("VFX_PullDeckAstrolabe", _quadMesh, ringTex, new Vector3(gateCenter.x, 0.08f, gateCenter.z),
                Quaternion.Euler(90f, 0f, 0f), rimDark, outerColor, core, outerColor, duration,
                Vector3.one * 1.5f, Vector3.one * 9.8f, false, false, 0.04f, 0.90f,
                new Vector4(0.5f, 0.4f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 80f), respectTimeScale: false);
        }

        /// <summary>
        /// Track 3 Pull Ritual Beat 3: 5-Star UNBITTEN SLASH Breakthrough!
        /// Twin giant Voronoi-eroded 3D 270° Gold & Cyan blades ripping across the Meridian Gate + 3D Sky Beam + Helix
        /// + 3D Starburst + Celestial Astrolabe Halo + 135 GPU Starfall Sparks + 24 Starlight Diamond Shards!
        /// </summary>
        public void SpawnPullUnbittenSlash(Vector3 gateCenter, Color primaryColor, Color secondaryColor)
        {
            EnsureInitialized();
            Color rimGold = new Color(0.35f, 0.10f, 0.01f, 1f);
            Color rimCyan = new Color(0.02f, 0.16f, 0.38f, 1f);
            Color whiteHot = new Color(4.4f, 4.2f, 3.6f, 1f);
            Texture2D slashTex = texSlashBrush != null ? texSlashBrush : _tex.SlashRibbon;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            // Giant Twin Crossed 3D 270° Voronoi-Eroded Sovereign Blades pitched face-on to tear across the Meridian Gate!
            Quaternion slashRot = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(86f, 0f, -38f);
            SpawnErosionVfxObject("VFX_PullUnbittenSlashA", meshSlash270 != null ? meshSlash270 : _fallbackArcMesh, slashTex,
                gateCenter - Vector3.forward * 1.15f, slashRot, rimGold, primaryColor, whiteHot, secondaryColor, 0.84f,
                Vector3.one * 1.95f, Vector3.one * 3.15f, isSweep: true, billboard: false,
                erosionStart: 0.04f, erosionEnd: 0.92f, scrollSpeed: new Vector4(-2.5f, 0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.35f, spin: new Vector3(0f, -34f, 0f));

            Quaternion slashRot2 = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(82f, 0f, 36f);
            SpawnErosionVfxObject("VFX_PullUnbittenSlashB", meshSlash270 != null ? meshSlash270 : _fallbackArcMesh, slashTex,
                gateCenter - Vector3.forward * 1.05f, slashRot2, rimCyan, secondaryColor, whiteHot, primaryColor, 0.80f,
                Vector3.one * 1.72f, Vector3.one * 2.88f, isSweep: true, billboard: false,
                erosionStart: 0.06f, erosionEnd: 0.92f, scrollSpeed: new Vector4(2.5f, -0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.35f, spin: new Vector3(0f, 40f, 0f));

            // Towering 3D Sovereign Sky Beam + Helical Ribbons + Crisp Astrolabe Breakthrough Halo + 3D Starburst!
            SpawnPullSkyBeam(gateCenter, primaryColor, duration: 1.38f);

            SpawnErosionVfxObject("VFX_PullMiracleAstrolabe", _quadMesh, ringTex, gateCenter,
                Quaternion.identity, rimCyan, secondaryColor, whiteHot, primaryColor, 0.82f,
                Vector3.one * 2.0f, Vector3.one * 8.6f, false, true, 0.015f, 0.86f,
                new Vector4(0.25f, 0.2f, 0f, 0f), new Vector2(2f, 2f), 0.15f, spin: new Vector3(0f, 0f, 95f), distortOverride: 0.006f);

            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_PullMiracleStar3D", meshStarburst3D, slashTex, gateCenter,
                    Quaternion.Euler(14f, 28f, -15f), rimGold, primaryColor, whiteHot, secondaryColor, 0.72f,
                    Vector3.one * 0.65f, Vector3.one * 1.95f, false, false, 0.04f, 0.92f,
                    new Vector4(0f, -2.4f, 0f, 0f), new Vector2(1.5f, 1.5f), 0.15f, spin: new Vector3(25f, 130f, 75f));
            }

            // 24 radiant starfall diamond shards + 135 velocity-stretched GPU starlight sparks!
            for (int i = 0; i < 24; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 24f;
                Vector3 dir = new Vector3(Mathf.Cos(ang) * 0.85f, Mathf.Sin(ang) * 0.72f + 0.15f, -UnityEngine.Random.Range(0.45f, 1.15f)).normalized;
                Color shardCol = (i % 3 == 0) ? secondaryColor : primaryColor;
                SpawnVfxObject("VFX_PullStarShard", _diamondShardMesh, _tex.CrystalShard, gateCenter + dir * 0.75f,
                    Quaternion.LookRotation(dir), shardCol, whiteHot, UnityEngine.Random.Range(0.65f, 1.15f),
                    new Vector3(0.24f, 0.68f, 0.24f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.8f, 11.5f), gravity: 3.5f, spin: new Vector3(420f, 320f, 260f));
            }
            SpawnGpuSparkBurst("VFX_PullMiracleSparks", gateCenter, primaryColor, whiteHot,
                count: 135, speedMin: 7.0f, speedMax: 18.0f, lifetime: 0.95f, size: 0.16f);
        }

        /// <summary>
        /// Spawns a frozen mid-impact Temper T2 Slash + Veil Shatter + Molten Ground Cracks + GPU Sparks for Editor GPU verification!
        /// </summary>
        public void SpawnFrozenPreviewShowcase(Vector3 kaelPos, Vector3 bossPos)
        {
            EnsureInitialized();
            ClearAllActive();
            SpawnSlashArc(kaelPos, bossPos, temperTier: 2, element: ElementType.Iron, isHeavySweep: true);
            SpawnVeilShatter(bossPos);
            SpawnGroundCrackImpact(bossPos, new Color(3.6f, 1.65f, 0.22f, 1f), radiusScale: 1.08f, duration: 2.4f);
            FreezeActiveAtPeakForPreview();
        }

        private void SpawnErosionVfxObject(
            string name,
            Mesh mesh,
            Texture2D mainTex,
            Vector3 pos,
            Quaternion rot,
            Color rimDarkColor,
            Color outerColor,
            Color coreColor,
            Color burnEdgeColor,
            float duration,
            Vector3 startScale,
            Vector3 endScale,
            bool isSweep,
            bool billboard,
            float erosionStart,
            float erosionEnd,
            Vector4 scrollSpeed,
            Vector2 noiseTiling,
            float softDepth,
            Vector3 velocity = default,
            float gravity = 0f,
            Vector3 spin = default,
            bool respectTimeScale = true,
            float distortOverride = -1f)
        {
            Shader sh = _erosionShader != null ? _erosionShader : _vfxShader;
            if (sh == null) return;

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = startScale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(sh);
            if (mainTex != null) mat.SetTexture(PropMainTex, mainTex);
            if (texVoronoiErosion != null && mat.HasProperty(PropNoiseTex))
                mat.SetTexture(PropNoiseTex, texVoronoiErosion);

            mat.SetColor(PropRimDarkColor, rimDarkColor);
            mat.SetColor(PropOuterColor, outerColor);
            mat.SetColor(PropCoreColor, coreColor);
            if (mat.HasProperty(PropBurnEdgeColor)) mat.SetColor(PropBurnEdgeColor, burnEdgeColor);
            if (mat.HasProperty(PropScrollSpeed)) mat.SetVector(PropScrollSpeed, scrollSpeed);
            if (mat.HasProperty(PropNoiseTiling)) mat.SetVector(PropNoiseTiling, new Vector4(noiseTiling.x, noiseTiling.y, 0f, 0f));
            if (mat.HasProperty(PropDistortStrength))
                mat.SetFloat(PropDistortStrength, distortOverride >= 0f ? distortOverride : (isSweep ? 0.045f : 0.052f));
            if (mat.HasProperty(PropErosionAmount)) mat.SetFloat(PropErosionAmount, erosionStart);
            if (mat.HasProperty(PropErosionSharpness)) mat.SetFloat(PropErosionSharpness, 0.055f);
            if (mat.HasProperty(PropBurnWidth)) mat.SetFloat(PropBurnWidth, 0.14f);
            if (mat.HasProperty(PropSoftDepth)) mat.SetFloat(PropSoftDepth, softDepth);

            mat.SetFloat(PropAlpha, 1f);
            mat.SetFloat(PropUseSweep, isSweep ? 1f : 0f);
            if (isSweep)
            {
                mat.SetFloat(PropSweepProgress, 0.22f);
                mat.SetFloat(PropSweepTail, -0.32f);
            }
            mr.sharedMaterial = mat;

            if (billboard && Camera.main != null)
                go.transform.rotation = Quaternion.LookRotation(pos - Camera.main.transform.position, Vector3.up);

            _active.Add(new ActiveVfxItem
            {
                Go = go,
                Mat = mat,
                Age = 0f,
                Duration = Mathf.Max(0.08f, duration),
                IsSweep = isSweep,
                IsErosion = sh == _erosionShader,
                Billboard = billboard,
                RespectTimeScale = respectTimeScale,
                ErosionStart = erosionStart,
                ErosionEnd = erosionEnd,
                StartScale = startScale,
                EndScale = endScale,
                Velocity = velocity,
                Gravity = gravity,
                SpinDegPerSec = spin
            });
        }

        private void SpawnVfxObject(
            string name,
            Mesh mesh,
            Texture2D tex,
            Vector3 pos,
            Quaternion rot,
            Color outerColor,
            Color coreColor,
            float duration,
            Vector3 startScale,
            Vector3 endScale,
            bool isSweep,
            bool billboard,
            Vector3 velocity = default,
            float gravity = 0f,
            Vector3 spin = default,
            bool respectTimeScale = true)
        {
            if (_vfxShader == null) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = startScale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(_vfxShader);
            mat.SetTexture(PropMainTex, tex);
            Color deepRim = new Color(
                Mathf.Clamp01(outerColor.r * 0.32f),
                Mathf.Clamp01(outerColor.g * 0.20f),
                Mathf.Clamp01(outerColor.b * 0.34f),
                1f);
            mat.SetColor(PropRimDarkColor, deepRim);
            mat.SetColor(PropOuterColor, outerColor);
            mat.SetColor(PropCoreColor, coreColor);
            mat.SetFloat(PropAlpha, 1f);
            mat.SetFloat(PropUseSweep, isSweep ? 1f : 0f);
            if (isSweep)
            {
                mat.SetFloat(PropSweepProgress, 0.2f);
                mat.SetFloat(PropSweepTail, -0.35f);
            }
            mr.sharedMaterial = mat;

            if (billboard && Camera.main != null)
                go.transform.rotation = Quaternion.LookRotation(pos - Camera.main.transform.position, Vector3.up);

            _active.Add(new ActiveVfxItem
            {
                Go = go,
                Mat = mat,
                Age = 0f,
                Duration = Mathf.Max(0.08f, duration),
                IsSweep = isSweep,
                Billboard = billboard,
                RespectTimeScale = respectTimeScale,
                StartScale = startScale,
                EndScale = endScale,
                Velocity = velocity,
                Gravity = gravity,
                SpinDegPerSec = spin
            });
        }

        /// <summary>
        /// High-impact GPU Velocity-Stretched Anime Spark Burst (freezes cleanly on Hitstop!).
        /// </summary>
        private void SpawnGpuSparkBurst(
            string name,
            Vector3 origin,
            Color outerColor,
            Color coreColor,
            int count,
            float speedMin,
            float speedMax,
            float lifetime,
            float size,
            bool respectTimeScale = true)
        {
            Shader psShader = _vfxShader != null ? _vfxShader : Shader.Find("Universal Render Pipeline/Unlit");
            if (psShader == null) return;

            var go = new GameObject(name);
            go.transform.position = origin;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.55f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.45f);
            main.gravityModifier = 0.72f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = !respectTimeScale;
            main.maxParticles = Mathf.Max(32, count + 16);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 10, 220)) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 3.4f;
            psr.velocityScale = 0.085f;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;

            var mat = new Material(psShader);
            if (_tex != null && _tex.StarFlare != null && mat.HasProperty(PropMainTex))
                mat.SetTexture(PropMainTex, _tex.StarFlare);
            if (mat.HasProperty(PropRimDarkColor))
                mat.SetColor(PropRimDarkColor, new Color(Mathf.Clamp01(outerColor.r * 0.30f), Mathf.Clamp01(outerColor.g * 0.20f), Mathf.Clamp01(outerColor.b * 0.30f), 1f));
            if (mat.HasProperty(PropOuterColor)) mat.SetColor(PropOuterColor, outerColor);
            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, coreColor);
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, 1f);
            if (mat.HasProperty(PropUseSweep)) mat.SetFloat(PropUseSweep, 0f);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)UnityEngine.Rendering.BlendMode.One);
            psr.sharedMaterial = mat;

            ps.Play();

            _activeSparks.Add(new ActiveSparkBurst
            {
                Go = go,
                Ps = ps,
                Mat = mat,
                Age = 0f,
                Lifetime = lifetime + 0.15f,
                RespectTimeScale = respectTimeScale
            });
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static void GetSlashColors(int temperTier, ElementType elem, out Color rimDark, out Color outer, out Color core)
        {
            core = new Color(4.2f, 4.0f, 3.5f, 1f);
            if (temperTier >= 2)
            {
                rimDark = new Color(0.36f, 0.03f, 0.02f, 1f);
                outer = new Color(3.6f, 1.15f, 0.12f, 1f);
                return;
            }
            if (temperTier == 1)
            {
                rimDark = new Color(0.34f, 0.12f, 0.02f, 1f);
                outer = new Color(3.1f, 1.80f, 0.22f, 1f);
                return;
            }
            switch (elem)
            {
                case ElementType.Solar:
                    rimDark = new Color(0.34f, 0.14f, 0.02f, 1f);
                    outer = new Color(3.2f, 2.05f, 0.32f, 1f);
                    break;
                case ElementType.Gale:
                    rimDark = new Color(0.02f, 0.24f, 0.18f, 1f);
                    outer = new Color(0.32f, 2.65f, 1.80f, 1f);
                    break;
                case ElementType.Abyss:
                    rimDark = new Color(0.05f, 0.08f, 0.34f, 1f);
                    outer = new Color(0.45f, 1.40f, 3.4f, 1f);
                    break;
                default:
                    rimDark = new Color(0.04f, 0.16f, 0.38f, 1f);
                    outer = new Color(0.55f, 2.35f, 3.5f, 1f);
                    break;
            }
        }

        private static Mesh BuildCurvedSlashArcMesh(int segments, float innerRadius, float outerRadius, float arcDegrees)
        {
            var mesh = new Mesh { name = "BTB_SlashArcMesh" };
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 6];

            float halfRad = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float ang = Mathf.Lerp(halfRad, -halfRad, u);
                float sin = Mathf.Sin(ang);
                float cos = Mathf.Cos(ang);
                float archY = Mathf.Sin(u * Mathf.PI) * 0.18f;

                verts[i * 2] = new Vector3(sin * innerRadius, archY * 0.4f, cos * innerRadius);
                verts[i * 2 + 1] = new Vector3(sin * outerRadius, archY, cos * outerRadius);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);

                if (i < segments)
                {
                    int t = i * 6;
                    int b = i * 2;
                    tris[t] = b;
                    tris[t + 1] = b + 1;
                    tris[t + 2] = b + 3;
                    tris[t + 3] = b;
                    tris[t + 4] = b + 3;
                    tris[t + 5] = b + 2;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildQuadMesh()
        {
            var m = new Mesh { name = "BTB_VfxQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            m.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildDiamondShardMesh()
        {
            var m = new Mesh { name = "BTB_VfxShard" };
            m.vertices = new[]
            {
                new Vector3(0f, 0.55f, 0f),
                new Vector3(0.32f, 0f, 0f),
                new Vector3(0f, 0f, 0.32f),
                new Vector3(-0.32f, 0f, 0f),
                new Vector3(0f, 0f, -0.32f),
                new Vector3(0f, -0.55f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f)
            };
            m.triangles = new[]
            {
                0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1,
                5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4
            };
            m.RecalculateNormals();
            return m;
        }
    }
}
