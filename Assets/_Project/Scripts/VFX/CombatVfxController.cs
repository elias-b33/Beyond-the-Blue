using System.Collections.Generic;
using BeyondTheBlue.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// Phase 3 Sakuga Anime Gacha VFX Controller.
    /// Enforces empirical Sakuga Visual Laws across all combat, Ultimate, overworld &amp; 5-Star Pull VFX:
    /// 1. Pure incandescent white core (&lt;=15% area via _CoreThreshold / _CoreScale) wrapped in smooth 4-stop
    ///    hue-walked saturated chroma (Ruby-Crimson (3.6, 0.22, 0.02) -&gt; Tangerine (3.8, 0.85, 0.08) -&gt; Lemon-Gold -&gt; White).
    /// 2. ZERO muddy black/charcoal outer halos on luminous effects; volumetric _CylinderFresnel edge fade on all beams/rings.
    /// 3. Opposite-color micro-accents (10-20% electric-cyan / sapphire-violet arcs &amp; sparks on crimson-gold strikes).
    /// 4. Camera-backed Decree Astrolabe Halo + Forward+ dynamic fiery key/rim point light so heroes stay crisp &amp; readable.
    /// 5. URP _CameraOpaqueTexture Slash Distortion, seared volcanic Ground Cracks (elevated queue), 8-point starburst needles,
    ///    65-particle curl-turbulence Lingering Embers, and Footstep/Landing Dust + Blossom Petals.
    /// </summary>
    public class CombatVfxController : MonoBehaviour
    {
        // ErosionSlashVFX / LuminousVFX Shader Properties
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropRimDarkColor = Shader.PropertyToID("_RimDarkColor");
        private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropBurnEdgeColor = Shader.PropertyToID("_BurnEdgeColor");
        private static readonly int PropCoreThreshold = Shader.PropertyToID("_CoreThreshold");
        private static readonly int PropCoreScale = Shader.PropertyToID("_CoreScale");
        private static readonly int PropCylinderFresnel = Shader.PropertyToID("_CylinderFresnel");
        private static readonly int PropIridescentStrength = Shader.PropertyToID("_IridescentStrength");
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

        // Ground Crack Decal Shader Properties
        private static readonly int PropScorchColor = Shader.PropertyToID("_ScorchColor");
        private static readonly int PropFissureCrimsonColor = Shader.PropertyToID("_FissureCrimsonColor");
        private static readonly int PropCrackGlowColor = Shader.PropertyToID("_CrackGlowColor");
        private static readonly int PropExpandProgress = Shader.PropertyToID("_ExpandProgress");
        private static readonly int PropGlowIntensity = Shader.PropertyToID("_GlowIntensity");

        // Empirical Sakuga Gatebreaker & Opposite-Hue Accent Palette Constants
        private static readonly Color ColRubyWineEdge   = new Color(1.55f, 0.10f, 0.03f, 1f);
        private static readonly Color ColRubyCrimson    = new Color(3.60f, 0.22f, 0.02f, 1f); // Low G prevents ACES banana wash!
        private static readonly Color ColTangerineMid   = new Color(3.85f, 0.85f, 0.08f, 1f);
        private static readonly Color ColMoltenAmber    = new Color(4.10f, 1.42f, 0.12f, 1f);
        private static readonly Color ColWhiteHotCore   = new Color(4.65f, 4.40f, 3.90f, 1f);

        private static readonly Color ColDeepSapphire   = new Color(0.14f, 0.42f, 1.85f, 1f);
        private static readonly Color ColElectricCyan   = new Color(0.22f, 2.55f, 4.10f, 1f);
        private static readonly Color ColSapphireViolet = new Color(0.55f, 0.78f, 3.95f, 1f);
        private static readonly Color ColFieryKeyLight  = new Color(1.00f, 0.549f, 0.180f, 1f); // #FF8C2E

        [Header("Phase 3 Sakuga Shaders")]
        [SerializeField] private Shader luminousVfxShader;
        [SerializeField] private Shader erosionSlashShader;
        [SerializeField] private Shader groundCrackShader;
        [SerializeField] private Shader slashDistortionShader;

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
        private Shader _distortionShader;
        private Mesh _fallbackArcMesh;
        private Mesh _quadMesh;
        private Mesh _diamondShardMesh;
        private readonly List<ActiveVfxItem> _active = new List<ActiveVfxItem>();
        private readonly List<ActiveSparkBurst> _activeSparks = new List<ActiveSparkBurst>();

        // Forward+ Dynamic Fiery Rim/Key Point Light managed cleanly across Ultimates & Previews
        private GameObject _dynamicLightGo;
        private Light _dynamicLight;
        private float _dynamicLightAge;
        private float _dynamicLightAutoExpire;

        public Texture2D SlashBrushTexture => texSlashBrush != null ? texSlashBrush : (_tex != null ? _tex.SlashRibbon : null);
        public Texture2D VoronoiErosionTexture => texVoronoiErosion;

        private class ActiveVfxItem
        {
            public GameObject Go;
            public Material Mat;
            public float Age;
            public float Duration;
            public bool IsSweep;
            public bool IsErosion;
            public bool IsGroundCrack;
            public bool IsDistortion;
            public bool Billboard;
            public bool RespectTimeScale;
            public bool CameraBackedHalo;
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
            public bool IsLingeringEmber;
        }

        /// <summary>
        /// Keeps Back Astrolabe Halo &amp; optional Camera-Side Fiery Key Light locked relative to the active rendering camera
        /// (works seamlessly during both runtime camera orbits AND EditMode cam.Render() captures!).
        /// </summary>
        private sealed class CameraRelativeVfxAnchor : MonoBehaviour
        {
            public Vector3 AnchorPos;
            public float AlongLookOffset;  // >0 = behind caster along camera look, <0 = in front toward camera
            public float RightOffset;
            public float HeightOffset;
            public bool FaceCamera;
            public float SpinSpeedDeg;
            private float _spinAngle;

            private void OnEnable()
            {
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
                if (Camera.main != null) UpdateForCamera(Camera.main);
            }

            private void OnDisable()
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            }

            private void LateUpdate()
            {
                if (SpinSpeedDeg != 0f)
                    _spinAngle += SpinSpeedDeg * Time.unscaledDeltaTime;
                if (Camera.main != null)
                    UpdateForCamera(Camera.main);
            }

            private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
            {
                if (cam == null || cam.orthographic || cam.cullingMask == (1 << 5))
                    return;
                UpdateForCamera(cam);
            }

            public void UpdateForCamera(Camera cam)
            {
                if (cam == null) return;
                Vector3 center = AnchorPos + Vector3.up * HeightOffset;
                Vector3 toCaster = center - cam.transform.position;
                Vector3 flatLook = new Vector3(toCaster.x, 0f, toCaster.z);
                if (flatLook.sqrMagnitude < 1e-4f)
                {
                    flatLook = cam.transform.forward;
                    flatLook.y = 0f;
                }
                if (flatLook.sqrMagnitude < 1e-4f) flatLook = Vector3.forward;
                flatLook.Normalize();

                Vector3 camRight = Vector3.Cross(Vector3.up, flatLook);
                if (camRight.sqrMagnitude < 1e-4f) camRight = Vector3.right;
                else camRight.Normalize();

                transform.position = AnchorPos + flatLook * AlongLookOffset + camRight * RightOffset + Vector3.up * HeightOffset;

                if (FaceCamera)
                {
                    Vector3 lookVec = transform.position - cam.transform.position;
                    if (lookVec.sqrMagnitude < 1e-4f) lookVec = flatLook;
                    transform.rotation = Quaternion.LookRotation(lookVec.normalized, cam.transform.up)
                                       * Quaternion.Euler(0f, 0f, _spinAngle);
                }
            }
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
            Texture2D energyStreaksTex = null,
            Shader distortionShader = null)
        {
            if (erosionShader != null) { erosionSlashShader = erosionShader; _erosionShader = erosionShader; }
            if (crackShader != null) { groundCrackShader = crackShader; _crackShader = crackShader; }
            if (distortionShader != null) { slashDistortionShader = distortionShader; _distortionShader = distortionShader; }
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
            DestroySafe(_dynamicLightGo); _dynamicLightGo = null; _dynamicLight = null;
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

            _distortionShader = slashDistortionShader != null ? slashDistortionShader : Shader.Find("BeyondTheBlue/SlashDistortion");

            _fallbackArcMesh = BuildCurvedSlashArcMesh(segments: 20, innerRadius: 1.05f, outerRadius: 2.35f, arcDegrees: 168f);
            _quadMesh = BuildQuadMesh();
            _diamondShardMesh = BuildDiamondShardMesh();
        }

        /// <summary>
        /// Drives a Forward+ Dynamic Fiery Rim/Key Point Light (shadows off for ultra-fast Forward+ hero lighting during DecreeDomainDim).
        /// Pass autoExpireSeconds &gt; 0 for fire-and-forget timed pulses, or 0 when driven continuously by UltimateDirector.
        /// </summary>
        public void SetDynamicVfxLight(Vector3 worldPos, Color color, float intensity = 6.5f, float range = 7.5f, float autoExpireSeconds = 0f)
        {
            if (intensity <= 0.01f)
            {
                ClearDynamicVfxLight();
                return;
            }

            EnsureDynamicLightExists();
            if (_dynamicLight == null) return;

            var anchor = _dynamicLightGo.GetComponent<CameraRelativeVfxAnchor>();
            if (anchor != null) anchor.enabled = false;

            _dynamicLightGo.transform.position = worldPos;
            _dynamicLight.color = color;
            _dynamicLight.intensity = intensity;
            _dynamicLight.range = range;
            _dynamicLight.enabled = true;
            _dynamicLightAge = 0f;
            _dynamicLightAutoExpire = Mathf.Max(0f, autoExpireSeconds);
        }

        /// <summary>
        /// Anchors the Forward+ fiery rim/key light on the camera-facing 3/4 side of a caster so both live orbits and EditMode previews light Kael dramatically.
        /// </summary>
        private void SetCameraAnchoredHeroKeyLight(Vector3 casterPos, Color color, float intensity, float range, float autoExpireSeconds)
        {
            EnsureDynamicLightExists();
            if (_dynamicLight == null) return;

            var anchor = _dynamicLightGo.GetComponent<CameraRelativeVfxAnchor>();
            if (anchor == null) anchor = _dynamicLightGo.AddComponent<CameraRelativeVfxAnchor>();
            anchor.AnchorPos = casterPos;
            anchor.AlongLookOffset = -1.05f; // 1.05m toward camera from caster -> illuminates face, hair & armor!
            anchor.RightOffset = 0.68f;
            anchor.HeightOffset = 1.72f;
            anchor.FaceCamera = false;
            anchor.SpinSpeedDeg = 0f;
            anchor.enabled = true;
            if (Camera.main != null) anchor.UpdateForCamera(Camera.main);

            _dynamicLight.color = color;
            _dynamicLight.intensity = intensity;
            _dynamicLight.range = range;
            _dynamicLight.enabled = true;
            _dynamicLightAge = 0f;
            _dynamicLightAutoExpire = Mathf.Max(0f, autoExpireSeconds);
        }

        public void ClearDynamicVfxLight()
        {
            if (_dynamicLight != null)
                _dynamicLight.enabled = false;
            if (_dynamicLightGo != null)
            {
                var anchor = _dynamicLightGo.GetComponent<CameraRelativeVfxAnchor>();
                if (anchor != null) anchor.enabled = false;
            }
            _dynamicLightAge = 0f;
            _dynamicLightAutoExpire = 0f;
        }

        private void EnsureDynamicLightExists()
        {
            if (_dynamicLightGo != null && _dynamicLight != null) return;
            _dynamicLightGo = new GameObject("VFX_DynamicFieryKeyLight");
            _dynamicLightGo.hideFlags = HideFlags.DontSave;
            _dynamicLight = _dynamicLightGo.AddComponent<Light>();
            _dynamicLight.type = LightType.Point;
            _dynamicLight.shadows = LightShadows.None;
            _dynamicLight.renderMode = LightRenderMode.ForcePixel;
            _dynamicLight.color = ColFieryKeyLight;
            _dynamicLight.intensity = 6.5f;
            _dynamicLight.range = 7.5f;
            _dynamicLight.enabled = false;
        }

        private void Update()
        {
            float scaledDt = Time.deltaTime;
            float unscaledDt = Time.unscaledDeltaTime;
            Camera cam = Camera.main;

            if (_dynamicLight != null && _dynamicLight.enabled && _dynamicLightAutoExpire > 0f)
            {
                _dynamicLightAge += unscaledDt;
                if (_dynamicLightAge >= _dynamicLightAutoExpire)
                    ClearDynamicVfxLight();
            }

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

                if (!item.CameraBackedHalo)
                {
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
                }

                if (item.Mat != null)
                {
                    if (item.IsGroundCrack)
                    {
                        float expand = Mathf.Lerp(0.18f, 1.20f, Mathf.Pow(Mathf.Clamp01(t * 5.2f), 0.52f));
                        float glow = Mathf.Lerp(1.95f, 0.42f, SmoothRange(0.22f, 0.94f, t));
                        float alpha = 1f - SmoothRange(0.68f, 1.0f, t);
                        item.Mat.SetFloat(PropExpandProgress, expand);
                        item.Mat.SetFloat(PropGlowIntensity, glow);
                        item.Mat.SetFloat(PropAlpha, Mathf.Clamp01(alpha));
                    }
                    else if (item.IsDistortion)
                    {
                        float head = Mathf.Lerp(0.20f, 1.55f, Mathf.Clamp01(t * 2.6f));
                        float tail = Mathf.Lerp(-0.32f, 1.15f, Mathf.Pow(t, 1.35f));
                        float alpha = (t < 0.12f ? (t / 0.12f) : (1f - SmoothRange(0.42f, 1.0f, t)));
                        item.Mat.SetFloat(PropSweepProgress, head);
                        item.Mat.SetFloat(PropSweepTail, tail);
                        item.Mat.SetFloat(PropErosionAmount, Mathf.Lerp(item.ErosionStart, item.ErosionEnd, t));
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

            // Lifecycle cleanup for GPU Particle Bursts (respects hitstop timeScale!)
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
            ClearDynamicVfxLight();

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
        /// Phase 3 Sakuga Signature VFX #1: Multi-tone 4-stop Voronoi-Eroded 3D Slash Crescent + Screen Distortion + Opposite-Hue Sparks!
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

            GetSlashColors(temperTier, element, out Color rimEdge, out Color outerCol, out Color midCol, out Color coreCol);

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
                rimEdge,
                outerCol,
                coreCol,
                burnEdgeColor: midCol * 1.08f,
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
                spin: new Vector3(0f, isHeavySweep ? -95f : -62f, 0f),
                midColor: midCol,
                coreThreshold: 0.80f,
                coreScale: 0.65f,
                renderQueueOverride: 3066);

            // Temper T2 or Heavy Sweep adds counter-angled molten blade + heat distortion + opposite-hue electric-cyan counter sparks!
            if (temperTier >= 2 || isHeavySweep)
            {
                Color rim2 = temperTier >= 2 ? ColRubyWineEdge : rimEdge;
                Color out2 = temperTier >= 2 ? ColRubyCrimson : outerCol * 0.94f;
                Color mid2 = temperTier >= 2 ? ColTangerineMid : midCol;

                SpawnErosionVfxObject(
                    "VFX_SlashCrescent_Counter",
                    meshSlash180 != null ? meshSlash180 : _fallbackArcMesh,
                    slashTex,
                    pivot + Vector3.up * 0.10f,
                    baseRot * Quaternion.Euler(-12f, 14f, -tiltZ * 0.92f),
                    rim2,
                    out2,
                    coreCol,
                    burnEdgeColor: ColMoltenAmber,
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
                    spin: new Vector3(0f, 88f, 0f),
                    midColor: mid2,
                    coreThreshold: 0.81f,
                    coreScale: 0.64f,
                    renderQueueOverride: 3067);

                SpawnSlashDistortion(pivot, arcRot, scale * 1.08f);

                SpawnGpuSparkBurst("VFX_SlashSparks", targetPos + Vector3.up * 1.25f, midCol, coreCol,
                    count: temperTier >= 2 ? 42 : 24, speedMin: 5.5f, speedMax: 12.5f, lifetime: 0.46f, size: 0.11f);

                // Opposite-color micro-accent (15% share) on Temper T2 crimson-gold strikes!
                if (temperTier >= 2)
                {
                    SpawnGpuSparkBurst("VFX_SlashSparks_CyanAccent", targetPos + Vector3.up * 1.25f, ColElectricCyan, ColWhiteHotCore,
                        count: 14, speedMin: 6.5f, speedMax: 14.0f, lifetime: 0.40f, size: 0.10f);
                }
            }
        }

        /// <summary>
        /// Phase 3 Crisp 3D Impact Starburst + 8-Point Flare Needles + Velocity-Stretched GPU Sparks!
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
                    ColElectricCyan,
                    ColWhiteHotCore,
                    duration: 0.34f,
                    startScale: Vector3.one * 0.55f,
                    endScale: Vector3.one * 2.15f,
                    isSweep: false,
                    billboard: true,
                    spin: new Vector3(0f, 0f, 85f));
                return;
            }

            Color rimEdge = temperTier >= 2
                ? ColRubyWineEdge
                : (temperTier == 1 || isCrit ? new Color(1.45f, 0.32f, 0.04f, 1f) : ColDeepSapphire);
            Color outer = temperTier >= 2
                ? ColRubyCrimson
                : (temperTier == 1 || isCrit ? new Color(3.55f, 0.65f, 0.06f, 1f) : new Color(0.24f, 1.65f, 3.85f, 1f));
            Color mid = temperTier >= 2
                ? ColTangerineMid
                : (temperTier == 1 || isCrit ? ColMoltenAmber : ColElectricCyan);
            float sz = (isCrit ? 1.15f : 0.85f) * (temperTier >= 2 ? 1.24f : 1.0f);

            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject(
                    "VFX_HitStarburst3D",
                    meshStarburst3D,
                    texSlashBrush != null ? texSlashBrush : _tex.StarFlare,
                    hitPos,
                    UnityEngine.Random.rotation,
                    rimEdge,
                    outer,
                    ColWhiteHotCore,
                    burnEdgeColor: mid,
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
                    spin: new Vector3(40f, 160f, 90f),
                    midColor: mid,
                    coreThreshold: 0.79f,
                    coreScale: 0.66f,
                    additive: true,
                    renderQueueOverride: 3068);
            }

            // Crisp 8-point starburst needle billboard accent
            SpawnErosionVfxObject(
                "VFX_HitStarburst8Pt",
                _quadMesh,
                _tex.Starburst8Point,
                hitPos,
                Quaternion.identity,
                rimEdge,
                outer,
                ColWhiteHotCore,
                burnEdgeColor: mid,
                duration: 0.24f,
                startScale: Vector3.one * (sz * 0.55f),
                endScale: Vector3.one * (sz * 1.95f),
                isSweep: false,
                billboard: true,
                erosionStart: 0.02f,
                erosionEnd: 0.86f,
                scrollSpeed: new Vector4(0.4f, -0.4f, 0f, 0f),
                noiseTiling: new Vector2(1.4f, 1.4f),
                softDepth: 0.12f,
                spin: new Vector3(0f, 0f, 75f),
                distortOverride: 0.008f,
                midColor: mid,
                coreThreshold: 0.78f,
                coreScale: 0.68f,
                additive: true,
                renderQueueOverride: 3069);

            SpawnGpuSparkBurst("VFX_HitSparks", hitPos, mid, ColWhiteHotCore,
                count: (temperTier >= 1 || isCrit) ? 48 : 26,
                speedMin: 4.5f, speedMax: 11.0f, lifetime: 0.42f, size: isCrit ? 0.12f : 0.09f);
        }

        /// <summary>
        /// Phase 3 Signature VFX #2a: Phase Veil Shatter -> Fresnel-Faded 3D Blast Collar + Astrolabe Sigil + 8-Point Starburst + Shards + Sparks!
        /// </summary>
        public void SpawnVeilShatter(Vector3 targetPos)
        {
            EnsureInitialized();
            Vector3 center = targetPos + Vector3.up * 1.25f;
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            if (meshShockwaveCyl != null)
            {
                SpawnErosionVfxObject(
                    "VFX_VeilShockCyl",
                    meshShockwaveCyl,
                    streakTex,
                    targetPos + Vector3.up * 0.05f,
                    Quaternion.identity,
                    ColDeepSapphire,
                    ColSapphireViolet,
                    ColWhiteHotCore,
                    burnEdgeColor: ColElectricCyan,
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
                    spin: new Vector3(0f, 110f, 0f),
                    midColor: ColElectricCyan,
                    coreThreshold: 0.82f,
                    coreScale: 0.60f,
                    cylinderFresnel: 1.65f,
                    additive: true,
                    renderQueueOverride: 3055);
            }

            SpawnErosionVfxObject("VFX_VeilAstrolabeGround", _quadMesh, ringTex, targetPos + Vector3.up * 0.07f,
                Quaternion.Euler(90f, 0f, 0f), ColDeepSapphire, ColElectricCyan, ColWhiteHotCore, ColMoltenAmber, 0.56f,
                Vector3.one * 1.2f, Vector3.one * 6.2f, false, false, 0.02f, 0.88f,
                new Vector4(0.3f, 0.2f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 95f),
                distortOverride: 0.008f, midColor: ColElectricCyan, coreThreshold: 0.82f, coreScale: 0.62f,
                additive: true, renderQueueOverride: 3054);

            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_VeilStar3D", meshStarburst3D, texSlashBrush != null ? texSlashBrush : _tex.StarFlare, center,
                    Quaternion.Euler(18f, 35f, -12f), ColRubyWineEdge, ColMoltenAmber, ColWhiteHotCore, ColElectricCyan, 0.38f,
                    Vector3.one * 0.35f, Vector3.one * 0.98f, false, false, 0.05f, 0.90f,
                    new Vector4(0f, -2.0f, 0f, 0f), new Vector2(1.5f, 1.5f), 0.15f, spin: new Vector3(30f, 140f, 65f),
                    midColor: ColElectricCyan, coreThreshold: 0.80f, coreScale: 0.65f, additive: true, renderQueueOverride: 3068);
            }

            for (int i = 0; i < 16; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 16f + UnityEngine.Random.Range(-0.14f, 0.14f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.25f, 1.08f), Mathf.Sin(ang)).normalized;
                Color shardCol = (i % 3 == 0) ? ColMoltenAmber : ColElectricCyan;
                SpawnVfxObject("VFX_VeilShard", _diamondShardMesh, _tex.CrystalShard, center + dir * 0.55f,
                    Quaternion.LookRotation(dir), shardCol, ColWhiteHotCore, UnityEngine.Random.Range(0.48f, 0.78f),
                    new Vector3(0.18f, 0.52f, 0.18f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.2f, 9.2f), gravity: 11.5f, spin: new Vector3(440f, 340f, 280f));
            }
            SpawnGpuSparkBurst("VFX_VeilSparks", center, ColElectricCyan, ColWhiteHotCore, count: 65, speedMin: 5.5f, speedMax: 13.5f, lifetime: 0.62f, size: 0.12f);
            SpawnGpuSparkBurst("VFX_VeilSparks_GoldAccent", center, ColMoltenAmber, ColWhiteHotCore, count: 16, speedMin: 5.0f, speedMax: 11.5f, lifetime: 0.54f, size: 0.11f);
        }

        /// <summary>
        /// Phase 3 Signature VFX #2b: Guard Break -> Seared Molten Ground Cracks + Fresnel Shockwave Collar + 8-Point Starburst + Opposite-Hue Sparks!
        /// </summary>
        public void SpawnGuardBreak(Vector3 targetPos)
        {
            EnsureInitialized();
            Vector3 center = targetPos + Vector3.up * 1.15f;

            SpawnGroundCrackImpact(targetPos, ColTangerineMid, radiusScale: 1.35f, duration: 2.8f);

            if (meshShockwaveCyl != null)
            {
                SpawnErosionVfxObject("VFX_BreakShockCyl", meshShockwaveCyl,
                    texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar,
                    targetPos + Vector3.up * 0.05f, Quaternion.identity,
                    ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.58f,
                    new Vector3(0.65f, 0.78f, 0.65f), new Vector3(2.80f, 1.15f, 2.80f),
                    false, false, 0.14f, 0.95f, new Vector4(-1.6f, -2.0f, 0f, 0f), new Vector2(3f, 1.5f), 0.65f,
                    spin: new Vector3(0f, -120f, 0f), midColor: ColTangerineMid, coreThreshold: 0.82f, coreScale: 0.60f,
                    cylinderFresnel: 1.70f, additive: true, renderQueueOverride: 3055);
            }

            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_BreakStar3D", meshStarburst3D, texSlashBrush != null ? texSlashBrush : _tex.StarFlare, center,
                    Quaternion.Euler(-15f, 25f, 18f), ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.42f,
                    Vector3.one * 0.40f, Vector3.one * 1.15f, false, false, 0.04f, 0.90f,
                    new Vector4(0f, -2.2f, 0f, 0f), new Vector2(1.5f, 1.5f), 0.15f, spin: new Vector3(-45f, -150f, 80f),
                    midColor: ColTangerineMid, coreThreshold: 0.79f, coreScale: 0.66f, additive: true, renderQueueOverride: 3068);
            }

            for (int i = 0; i < 14; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 14f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.22f, 0.95f), Mathf.Sin(ang)).normalized;
                Color col = (i % 5 == 0) ? ColElectricCyan : ((i % 2 == 0) ? ColTangerineMid : ColRubyCrimson);
                SpawnVfxObject("VFX_BreakShard", _diamondShardMesh, _tex.CrystalShard, center + dir * 0.45f,
                    Quaternion.LookRotation(dir), col, ColWhiteHotCore, UnityEngine.Random.Range(0.45f, 0.72f),
                    new Vector3(0.20f, 0.54f, 0.20f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.5f, 9.8f), gravity: 12f, spin: new Vector3(500f, 340f, 200f));
            }
            SpawnGpuSparkBurst("VFX_BreakSparks", center, ColTangerineMid, ColWhiteHotCore, count: 68, speedMin: 6.0f, speedMax: 14.0f, lifetime: 0.65f, size: 0.13f);
            SpawnGpuSparkBurst("VFX_BreakSparks_CyanAccent", center, ColElectricCyan, ColWhiteHotCore, count: 18, speedMin: 6.5f, speedMax: 15.0f, lifetime: 0.56f, size: 0.11f);
        }

        /// <summary>
        /// Phase 3 SovereignBeam_v2 Seared Molten Radial Ground Fracture Decal (elevated queue 3062 so shockwave rings never bury it!).
        /// </summary>
        public void SpawnGroundCrackImpact(Vector3 groundPos, Color moltenGlowColor, float radiusScale = 1.65f, float duration = 3.2f)
        {
            EnsureInitialized();
            if (_crackShader == null) return;

            Mesh crackMesh = meshGroundCrackDisc != null ? meshGroundCrackDisc : _quadMesh;
            Quaternion rot = meshGroundCrackDisc != null
                ? Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f)
                : Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            float baseScale = meshGroundCrackDisc != null ? radiusScale : radiusScale * 6.4f;

            var go = new GameObject("VFX_GroundCracks_Molten", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = new Vector3(groundPos.x, groundPos.y + 0.032f, groundPos.z);
            go.transform.rotation = rot;
            go.transform.localScale = Vector3.one * baseScale;

            go.GetComponent<MeshFilter>().sharedMesh = crackMesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(_crackShader);
            if (texGroundCracks != null) mat.SetTexture(PropMainTex, texGroundCracks);
            mat.SetColor(PropScorchColor, new Color(0.04f, 0.018f, 0.025f, 1f));
            if (mat.HasProperty(PropFissureCrimsonColor))
                mat.SetColor(PropFissureCrimsonColor, ColRubyCrimson);
            mat.SetColor(PropCrackGlowColor, moltenGlowColor);
            mat.SetColor(PropCoreColor, new Color(4.8f, 4.4f, 3.6f, 1f));
            mat.SetFloat(PropExpandProgress, 0.25f);
            mat.SetFloat(PropGlowIntensity, 1.90f);
            mat.SetFloat(PropAlpha, 1f);
            // Explicitly above floor shockwave rings (3054-3055) so seared cracks stay crisply readable!
            mat.renderQueue = 3062;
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
                EndScale = Vector3.one * (baseScale * 1.05f)
            });
        }

        /// <summary>
        /// Beat 1 Gacha Ultimate Halo:
        /// - VFX_DecreeBackAstrolabe positioned STRICTLY BEHIND caster along camera look (casterPos + flatCamLook * 1.15m + up * 1.35m)
        ///   so it NEVER slices across Kael's face from any camera angle!
        /// - Rich molten-gold -&gt; ruby-crimson core + electric-cyan outer rune accent ring!
        /// - Forward+ Dynamic Fiery Key/Rim Point Light (#FF8C2E, intensity 6.5, range 7.5m) keeping Kael blazing crisp during DecreeDomainDim!
        /// </summary>
        public void SpawnDecreeHalo(Vector3 casterPos, Color accentColor, float duration = 0.90f)
        {
            EnsureInitialized();
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.SlashRibbon;

            // Activate Forward+ Dynamic Fiery Rim/Key Point Light lighting Kael's face/armor cleanly in DecreeDomainDim!
            SetCameraAnchoredHeroKeyLight(casterPos, ColFieryKeyLight, intensity: 6.5f, range: 7.5f, autoExpireSeconds: duration + 0.15f);

            // 1. Ground rotating Celestial Meridian Astrolabe Sigil (molten ruby -> tangerine -> white-gold, NO muddy black rim!)
            SpawnErosionVfxObject("VFX_DecreeAstrolabeGround", _quadMesh, ringTex, casterPos + Vector3.up * 0.06f,
                Quaternion.Euler(90f, 0f, 0f), ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, duration,
                Vector3.one * 1.65f, Vector3.one * 4.35f, false, false, 0.015f, 0.82f,
                new Vector4(0.2f, 0.15f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 75f),
                respectTimeScale: false, distortOverride: 0.005f, midColor: ColTangerineMid,
                coreThreshold: 0.81f, coreScale: 0.64f, additive: true, renderQueueOverride: 3054);

            // 2. Back Astrolabe Halo STRICTLY BEHIND Kael along active camera sightline (never slices through her face!)
            ActiveVfxItem backHalo = SpawnErosionVfxObject("VFX_DecreeBackAstrolabe", _quadMesh, ringTex,
                casterPos + Vector3.up * 1.35f, Quaternion.identity,
                ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, duration,
                Vector3.one * 1.25f, Vector3.one * 3.05f, false, false, 0.015f, 0.82f,
                new Vector4(-0.18f, 0.12f, 0f, 0f), new Vector2(2f, 2f), 0.1f,
                spin: Vector3.zero, respectTimeScale: false, distortOverride: 0.005f,
                midColor: ColTangerineMid, coreThreshold: 0.81f, coreScale: 0.64f,
                additive: true, renderQueueOverride: 3058);

            if (backHalo != null && backHalo.Go != null)
            {
                backHalo.CameraBackedHalo = true;
                var anchor = backHalo.Go.AddComponent<CameraRelativeVfxAnchor>();
                anchor.AnchorPos = casterPos;
                anchor.AlongLookOffset = 1.15f; // +1.15m behind Kael along camera look direction!
                anchor.HeightOffset = 1.35f;
                anchor.FaceCamera = true;
                anchor.SpinSpeedDeg = -62f;
                if (Camera.main != null) anchor.UpdateForCamera(Camera.main);
            }

            // 3. Opposite-Hue Electric-Cyan Outer Rune Accent Ring framing behind the golden-crimson halo (15% visual share!)
            ActiveVfxItem cyanOuter = SpawnErosionVfxObject("VFX_DecreeCyanOuterRing", _quadMesh, ringTex,
                casterPos + Vector3.up * 1.35f, Quaternion.identity,
                ColDeepSapphire, ColSapphireViolet, ColWhiteHotCore, ColElectricCyan, duration,
                Vector3.one * 1.55f, Vector3.one * 3.65f, false, false, 0.06f, 0.86f,
                new Vector4(0.22f, -0.14f, 0f, 0f), new Vector2(2f, 2f), 0.1f,
                spin: Vector3.zero, respectTimeScale: false, distortOverride: 0.004f,
                midColor: ColElectricCyan, coreThreshold: 0.84f, coreScale: 0.56f,
                additive: true, renderQueueOverride: 3057);

            if (cyanOuter != null && cyanOuter.Go != null)
            {
                cyanOuter.CameraBackedHalo = true;
                var anchor = cyanOuter.Go.AddComponent<CameraRelativeVfxAnchor>();
                anchor.AnchorPos = casterPos;
                anchor.AlongLookOffset = 1.32f; // Just behind primary back halo
                anchor.HeightOffset = 1.35f;
                anchor.FaceCamera = true;
                anchor.SpinSpeedDeg = 48f;
                if (Camera.main != null) anchor.UpdateForCamera(Camera.main);
            }

            // 4. Ascending 3D Helical Fire Ribbons coiling around caster (wide enough to never obscure Kael's face!)
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_DecreeHelix", meshHelixVortex, streakTex,
                    casterPos + Vector3.up * 0.05f, Quaternion.identity,
                    ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, duration,
                    new Vector3(0.84f, 0.72f, 0.84f), new Vector3(1.30f, 1.08f, 1.30f),
                    false, false, 0.18f, 0.92f, new Vector4(-2.2f, 0.2f, 0f, 0f), new Vector2(2.4f, 1.2f), 0.45f,
                    spin: new Vector3(0f, 190f, 0f), respectTimeScale: false,
                    midColor: ColTangerineMid, coreThreshold: 0.82f, coreScale: 0.60f,
                    cylinderFresnel: 1.25f, additive: true, renderQueueOverride: 3060);
            }
        }

        /// <summary>
        /// Beat 2 Ultimate Cut-In &amp; Airborne Valkyrie Apex Vortex:
        /// Replaces opaque yellow beam tubes with Fresnel-faded (_CylinderFresnel=1.8) ruby-crimson -&gt; tangerine -&gt; white-core
        /// vortex pillar + tight spiraling fire ribbons + opposite-hue electric-cyan spark arcs!
        /// </summary>
        public void SpawnUltimateCutIn(Vector3 casterPos, Color accentColor)
        {
            EnsureInitialized();
            bool isWarmFire = accentColor.r > 0.72f && accentColor.b < 0.55f;

            Color rimEdge = isWarmFire
                ? ColRubyWineEdge
                : new Color(Mathf.Clamp(accentColor.r * 0.9f, 0.1f, 1.4f), Mathf.Clamp(accentColor.g * 0.9f, 0.1f, 1.4f), Mathf.Clamp(accentColor.b * 1.1f, 0.2f, 1.6f), 1f);
            Color outer = isWarmFire
                ? ColRubyCrimson
                : new Color(Mathf.Clamp(accentColor.r * 3.1f, 0.25f, 3.6f), Mathf.Clamp(accentColor.g * 2.5f, 0.25f, 3.3f), Mathf.Clamp(accentColor.b * 3.4f, 0.35f, 3.9f), 1f);
            Color mid = isWarmFire
                ? ColTangerineMid
                : new Color(Mathf.Clamp(accentColor.r * 3.5f, 0.45f, 3.9f), Mathf.Clamp(accentColor.g * 3.2f, 0.45f, 3.8f), Mathf.Clamp(accentColor.b * 3.8f, 0.55f, 4.1f), 1f);
            Color oppOuter = isWarmFire ? ColSapphireViolet : ColRubyCrimson;
            Color oppMid = isWarmFire ? ColElectricCyan : ColMoltenAmber;

            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            // Keep Kael warmly rim-lit at Beat 2 apex during DecreeDomainDim!
            if (isWarmFire)
                SetCameraAnchoredHeroKeyLight(casterPos + Vector3.up * 1.1f, ColFieryKeyLight, intensity: 6.5f, range: 7.5f, autoExpireSeconds: 0.85f);

            // 1. Fresnel-faded Volumetric Vortex Pillar (_CylinderFresnel = 1.8 kills cardboard-tube edges!)
            if (meshSkyBeamCyl != null)
            {
                SpawnErosionVfxObject("VFX_UltSkyBeam3D", meshSkyBeamCyl, streakTex, casterPos + Vector3.up * 0.04f,
                    Quaternion.identity, rimEdge, outer, ColWhiteHotCore, mid * 1.08f, 0.78f,
                    new Vector3(0.58f, 0.74f, 0.58f), new Vector3(1.12f, 1.04f, 1.12f),
                    false, false, 0.22f, 0.95f, new Vector4(0.6f, -3.2f, 0f, 0f), new Vector2(2.6f, 2.2f), 0.65f,
                    spin: new Vector3(0f, 105f, 0f), respectTimeScale: false,
                    midColor: mid, coreThreshold: 0.82f, coreScale: 0.58f,
                    cylinderFresnel: 1.80f, additive: true, renderQueueOverride: 3060);
            }

            // 2. Tight Spiraling Fire Ribbons (primary + tight inner counter-helix!)
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_UltHelix3D", meshHelixVortex, streakTex, casterPos + Vector3.up * 0.04f,
                    Quaternion.identity, rimEdge, outer, ColWhiteHotCore, ColMoltenAmber, 0.74f,
                    new Vector3(0.66f, 0.88f, 0.66f), new Vector3(1.24f, 1.24f, 1.24f),
                    false, false, 0.14f, 0.94f, new Vector4(-2.8f, 0.25f, 0f, 0f), new Vector2(2.6f, 1.3f), 0.45f,
                    spin: new Vector3(0f, 210f, 0f), respectTimeScale: false,
                    midColor: mid, coreThreshold: 0.80f, coreScale: 0.62f,
                    cylinderFresnel: 1.10f, additive: true, renderQueueOverride: 3063);

                // Opposite-hue electric-cyan / sapphire-violet spark arc ribbon weaving tightly through the flame vortex!
                SpawnErosionVfxObject("VFX_UltCyanArcHelix", meshHelixVortex, streakTex, casterPos + Vector3.up * 0.10f,
                    Quaternion.Euler(0f, 65f, 0f), ColDeepSapphire, oppOuter, ColWhiteHotCore, oppMid, 0.70f,
                    new Vector3(0.74f, 0.86f, 0.74f), new Vector3(1.36f, 1.28f, 1.36f),
                    false, false, 0.34f, 0.96f, new Vector4(3.2f, -0.35f, 0f, 0f), new Vector2(3.2f, 1.4f), 0.45f,
                    spin: new Vector3(0f, -255f, 0f), respectTimeScale: false,
                    midColor: oppMid, coreThreshold: 0.83f, coreScale: 0.58f,
                    cylinderFresnel: 1.20f, additive: true, renderQueueOverride: 3064);
            }

            // 3. Base Astrolabe Ring (low queue 3054)
            SpawnErosionVfxObject("VFX_UltGroundAstrolabe", _quadMesh, ringTex, casterPos + Vector3.up * 0.08f,
                Quaternion.Euler(90f, 0f, 0f), rimEdge, outer, ColWhiteHotCore, mid, 0.70f,
                Vector3.one * 0.95f, Vector3.one * 5.2f, false, false, 0.04f, 0.90f,
                new Vector4(0.4f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 110f),
                respectTimeScale: false, distortOverride: 0.006f, midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f,
                additive: true, renderQueueOverride: 3054);

            // 4. Fire + Opposite-Hue Electric-Cyan Spark Arcs erupting around airborne caster!
            SpawnGpuSparkBurst("VFX_UltCutInSparks_Fire", casterPos + Vector3.up * 1.45f, mid, ColWhiteHotCore,
                count: 52, speedMin: 4.5f, speedMax: 11.5f, lifetime: 0.62f, size: 0.12f, respectTimeScale: false);
            SpawnGpuSparkBurst("VFX_UltCutInSparks_Cyan", casterPos + Vector3.up * 1.45f, oppMid, ColWhiteHotCore,
                count: 28, speedMin: 5.5f, speedMax: 13.5f, lifetime: 0.56f, size: 0.11f, respectTimeScale: false);
        }

        /// <summary>
        /// Phase 3 Beat 3 5-Star Ultimate Finisher: DECREE GATEBREAKER!
        /// - Seared volcanic Molten Ground Cracks (radiusScale=1.65, duration=3.2s, queue=3062 above shockwave rings!)
        /// - Multi-tone Ruby-Crimson -&gt; Tangerine -&gt; Lemon-Gold -&gt; Pure-White Sky Cleave + Twin Crossed Blades + Slash Distortion!
        /// - Fresnel-faded Vortex Sky Beam &amp; Shockwave Ring (zero cardboard tube!)
        /// - 8-Point Starburst Needles (VFX_ImpactStarburst3D + crisp 8-point additive needle cross!)
        /// - Opposite-Hue Electric-Cyan Counter-Sparks (15-20% visual share)
        /// - 65-Particle Curl-Turbulence Lingering Embers (SpawnLingeringEmbers)
        /// </summary>
        public void SpawnGatebreakerSkyCleave(Vector3 impactPos, Vector3 casterForward)
        {
            EnsureInitialized();
            Vector3 fwd = casterForward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);

            Texture2D slashTex = texSlashBrush != null ? texSlashBrush : _tex.SlashRibbon;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;

            // Warm Forward+ fiery rim/key light illuminating Kael & Warden Veyr across the blast site!
            SetCameraAnchoredHeroKeyLight(impactPos, ColFieryKeyLight, intensity: 7.2f, range: 8.5f, autoExpireSeconds: 0.95f);

            // 1. Seared SovereignBeam_v2 Molten Ground Cracks (radiusScale = 1.65, duration = 3.2s, queue = 3062!)
            SpawnGroundCrackImpact(impactPos, ColTangerineMid, radiusScale: 1.65f, duration: 3.2f);

            // 2. GIANT Vertical 3D 270° Sky-Cleaving Multi-Tone Crescent Blade (<=15% white core, rich crimson->tangerine!)
            Quaternion vertCleaveRot = baseRot * Quaternion.Euler(0f, 0f, 84f);
            Vector3 vertCleavePos = impactPos + Vector3.up * 1.45f - fwd * 0.72f;
            SpawnErosionVfxObject("VFX_Gatebreaker_VertCleave", meshSlash270 != null ? meshSlash270 : _fallbackArcMesh, slashTex,
                vertCleavePos, vertCleaveRot,
                ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.56f,
                Vector3.one * 1.42f, Vector3.one * 2.22f, isSweep: true, billboard: false,
                erosionStart: 0.05f, erosionEnd: 0.92f, scrollSpeed: new Vector4(-2.4f, 0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.35f, spin: new Vector3(0f, -38f, 0f),
                midColor: ColTangerineMid, coreThreshold: 0.80f, coreScale: 0.65f, renderQueueOverride: 3066);

            // Heat-shock refraction warp cleanly trailing the sky-cleaving crescent!
            SpawnSlashDistortion(vertCleavePos + fwd * 0.25f, vertCleaveRot, scale: 2.05f);

            // 3. Twin Crossed Blazing Horizontal Crimson-Tangerine-Gold 3D Slash Crescents!
            SpawnErosionVfxObject("VFX_Gatebreaker_ArcA", meshSlash180 != null ? meshSlash180 : _fallbackArcMesh, slashTex,
                impactPos + Vector3.up * 1.18f - fwd * 0.35f, baseRot * Quaternion.Euler(10f, 0f, -20f),
                ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.50f,
                Vector3.one * 1.25f, Vector3.one * 1.95f, isSweep: true, billboard: false,
                erosionStart: 0.07f, erosionEnd: 0.92f, scrollSpeed: new Vector4(-2.6f, 0.25f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.30f, spin: new Vector3(0f, -88f, 0f),
                midColor: ColTangerineMid, coreThreshold: 0.80f, coreScale: 0.64f, renderQueueOverride: 3066);

            SpawnErosionVfxObject("VFX_Gatebreaker_ArcB", meshSlash180 != null ? meshSlash180 : _fallbackArcMesh, slashTex,
                impactPos + Vector3.up * 1.30f - fwd * 0.35f, baseRot * Quaternion.Euler(-12f, 14f, 24f),
                ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.50f,
                Vector3.one * 1.18f, Vector3.one * 1.88f, isSweep: true, billboard: false,
                erosionStart: 0.08f, erosionEnd: 0.92f, scrollSpeed: new Vector4(2.6f, -0.25f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.30f, spin: new Vector3(0f, 88f, 0f),
                midColor: ColMoltenAmber, coreThreshold: 0.81f, coreScale: 0.63f, renderQueueOverride: 3067);

            // 4. Fresnel-Faded Slim Sky Beam Vortex + Intertwined Fire Helix + Electric-Cyan Accent Arc!
            if (meshSkyBeamCyl != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_SkyBeam3D", meshSkyBeamCyl, streakTex,
                    impactPos + Vector3.up * 0.05f, Quaternion.identity,
                    ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.72f,
                    new Vector3(0.52f, 0.88f, 0.52f), new Vector3(0.98f, 1.18f, 0.98f),
                    false, false, 0.26f, 0.96f, new Vector4(0.6f, -3.2f, 0f, 0f), new Vector2(2.6f, 2.2f), 0.75f,
                    spin: new Vector3(0f, 110f, 0f), midColor: ColTangerineMid, coreThreshold: 0.83f, coreScale: 0.56f,
                    cylinderFresnel: 1.90f, additive: true, renderQueueOverride: 3060);
            }
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_Helix3D", meshHelixVortex, streakTex,
                    impactPos + Vector3.up * 0.05f, Quaternion.identity,
                    ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.68f,
                    new Vector3(0.95f, 1.05f, 0.95f), new Vector3(1.85f, 1.55f, 1.85f),
                    false, false, 0.16f, 0.94f, new Vector4(-2.8f, 0.3f, 0f, 0f), new Vector2(2.4f, 1.2f), 0.55f,
                    spin: new Vector3(0f, -220f, 0f), midColor: ColTangerineMid, coreThreshold: 0.81f, coreScale: 0.62f,
                    cylinderFresnel: 1.15f, additive: true, renderQueueOverride: 3063);

                // Opposite-hue electric-cyan counter-helix lightning accent (15% visual share!)
                SpawnErosionVfxObject("VFX_Gatebreaker_CyanArcHelix", meshHelixVortex, streakTex,
                    impactPos + Vector3.up * 0.08f, Quaternion.Euler(0f, 90f, 0f),
                    ColDeepSapphire, ColSapphireViolet, ColWhiteHotCore, ColElectricCyan, 0.58f,
                    new Vector3(1.08f, 0.95f, 1.08f), new Vector3(2.05f, 1.48f, 2.05f),
                    false, false, 0.36f, 0.96f, new Vector4(3.2f, -0.3f, 0f, 0f), new Vector2(3.2f, 1.4f), 0.55f,
                    spin: new Vector3(0f, 260f, 0f), midColor: ColElectricCyan, coreThreshold: 0.84f, coreScale: 0.56f,
                    cylinderFresnel: 1.25f, additive: true, renderQueueOverride: 3064);
            }

            // 5. Fresnel-Faded Low-Profile Shockwave Ring & Astrolabe Floor Sigil (queue 3054-3055 -> NEVER buries 3062 Ground Cracks!)
            if (meshShockwaveCyl != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_ShockCyl", meshShockwaveCyl, streakTex,
                    impactPos + Vector3.up * 0.04f, Quaternion.identity,
                    ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.62f,
                    new Vector3(0.70f, 0.30f, 0.70f), new Vector3(2.55f, 0.54f, 2.55f),
                    false, false, 0.24f, 0.96f, new Vector4(1.8f, -2.0f, 0f, 0f), new Vector2(3.0f, 1.5f), 0.65f,
                    spin: new Vector3(0f, 95f, 0f), midColor: ColTangerineMid, coreThreshold: 0.83f, coreScale: 0.58f,
                    cylinderFresnel: 1.75f, additive: true, renderQueueOverride: 3055);
            }
            SpawnErosionVfxObject("VFX_Gatebreaker_AstrolabeRing", _quadMesh, ringTex, impactPos + Vector3.up * 0.05f,
                Quaternion.Euler(90f, 0f, 0f), ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.66f,
                Vector3.one * 1.6f, Vector3.one * 8.4f, false, false, 0.02f, 0.88f,
                new Vector4(0.25f, 0.2f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 80f),
                distortOverride: 0.005f, midColor: ColTangerineMid, coreThreshold: 0.82f, coreScale: 0.60f,
                additive: true, renderQueueOverride: 3054);

            // 6. 8-Point Starburst Needles (Sculpted 3D VFX_ImpactStarburst3D + Razor 8-Point Needle Flare!)
            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_Gatebreaker_Star3D", meshStarburst3D, slashTex,
                    impactPos + Vector3.up * 1.30f, Quaternion.Euler(12f, 24f, -18f),
                    ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.46f,
                    Vector3.one * 0.48f, Vector3.one * 1.38f, false, false, 0.04f, 0.92f,
                    new Vector4(0f, -2.5f, 0f, 0f), new Vector2(1.6f, 1.6f), 0.15f, spin: new Vector3(35f, 165f, 85f),
                    midColor: ColTangerineMid, coreThreshold: 0.78f, coreScale: 0.68f, additive: true, renderQueueOverride: 3068);
            }
            SpawnErosionVfxObject("VFX_Gatebreaker_Star8PtNeedles", _quadMesh, _tex.Starburst8Point,
                impactPos + Vector3.up * 1.32f, Quaternion.identity,
                ColRubyWineEdge, ColRubyCrimson, ColWhiteHotCore, ColMoltenAmber, 0.42f,
                Vector3.one * 1.45f, Vector3.one * 4.40f, false, true, 0.02f, 0.88f,
                new Vector4(0.3f, -0.3f, 0f, 0f), new Vector2(1.4f, 1.4f), 0.12f, spin: new Vector3(0f, 0f, 45f),
                distortOverride: 0.006f, midColor: ColTangerineMid, coreThreshold: 0.78f, coreScale: 0.68f,
                additive: true, renderQueueOverride: 3069);

            // 7. 18 Spiraling Molten + Electric-Cyan Accent Diamond Shards + Dual-Hue GPU Spark Showers!
            for (int i = 0; i < 18; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 18f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.28f, 1.15f), Mathf.Sin(ang)).normalized;
                Color shardCol = (i % 5 == 0) ? ColElectricCyan : ((i % 2 == 0) ? ColTangerineMid : ColRubyCrimson);
                SpawnVfxObject("VFX_Gatebreaker_Shard", _diamondShardMesh, _tex.CrystalShard, impactPos + Vector3.up * 1.1f + dir * 0.6f,
                    Quaternion.LookRotation(dir), shardCol, ColWhiteHotCore, UnityEngine.Random.Range(0.45f, 0.82f),
                    new Vector3(0.22f, 0.60f, 0.22f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.5f, 10.5f), gravity: 11.0f, spin: new Vector3(480f, 360f, 260f));
            }
            SpawnGpuSparkBurst("VFX_Gatebreaker_Embers", impactPos + Vector3.up * 1.15f, ColTangerineMid, ColWhiteHotCore,
                count: 88, speedMin: 6.5f, speedMax: 16.0f, lifetime: 0.78f, size: 0.14f);
            SpawnGpuSparkBurst("VFX_Gatebreaker_CyanSparks", impactPos + Vector3.up * 1.25f, ColElectricCyan, ColWhiteHotCore,
                count: 34, speedMin: 7.5f, speedMax: 17.5f, lifetime: 0.68f, size: 0.12f);

            // 8. 65 Rising Curl-Turbulence Lingering Ember Sparks (framing the seared crater while keeping Boss Veyr crisp!)
            SpawnLingeringEmbers(impactPos);
        }

        /// <summary>
        /// Phase 3 Rising Curl-Turbulence Ember Sparks (65 particles, white-gold -&gt; blazing orange -&gt; ruby -&gt; clean fadeout).
        /// Emits from a ring around the blast site so target silhouettes (e.g. Warden Veyr) stay razor-readable!
        /// </summary>
        public void SpawnLingeringEmbers(Vector3 pos)
        {
            EnsureInitialized();
            Shader psShader = _vfxShader != null ? _vfxShader : Shader.Find("Universal Render Pipeline/Unlit");
            if (psShader == null) return;

            var go = new GameObject("VFX_LingeringEmbers_Curl");
            go.transform.position = pos + Vector3.up * 0.12f;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 2.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.45f, 2.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.15f, 3.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.145f);
            main.gravityModifier = -0.18f; // Gentle thermal buoyancy lift
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            // 65 total embers (45 instant updraft + 20 staggered rising cinders from the seared crater!)
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.0f, 45),
                new ParticleSystem.Burst(0.28f, 20)
            });

            // Wide donut radius keeps embers framing Boss Veyr cleanly instead of occluding his face/chest!
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = 1.65f;
            shape.donutRadius = 0.72f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.y = new ParticleSystem.MinMaxCurve(1.25f, 2.85f);

            // Organic Sakuga curl-turbulence swirling ascent
            var noise = ps.noise;
            noise.enabled = true;
            noise.separateAxes = false;
            noise.strength = 1.15f;
            noise.frequency = 0.78f;
            noise.scrollSpeed = 0.65f;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            noise.damping = true;

            // Color walk: Incandescent White-Gold -> Vibrant Orange -> Deep Ruby -> Clean Alpha 0
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.80f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.50f, 0.06f), 0.36f),
                    new GradientColorKey(new Color(0.90f, 0.09f, 0.03f), 0.78f),
                    new GradientColorKey(new Color(0.55f, 0.03f, 0.02f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(1.00f, 0.10f),
                    new GradientAlphaKey(0.90f, 0.62f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f),
                new Keyframe(0.18f, 1.0f),
                new Keyframe(1f, 0.12f)));

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.1f;
            psr.velocityScale = 0.06f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            var mat = new Material(psShader);
            if (_tex != null && _tex.StarFlare != null && mat.HasProperty(PropMainTex))
                mat.SetTexture(PropMainTex, _tex.StarFlare);
            if (mat.HasProperty(PropRimDarkColor)) mat.SetColor(PropRimDarkColor, ColRubyCrimson);
            if (mat.HasProperty(PropOuterColor)) mat.SetColor(PropOuterColor, ColTangerineMid);
            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, ColWhiteHotCore);
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, 1f);
            if (mat.HasProperty(PropUseSweep)) mat.SetFloat(PropUseSweep, 0f);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)BlendMode.One);
            mat.renderQueue = 3070;
            psr.sharedMaterial = mat;

            ps.Play();

            _activeSparks.Add(new ActiveSparkBurst
            {
                Go = go,
                Ps = ps,
                Mat = mat,
                Age = 0f,
                Lifetime = 2.85f,
                RespectTimeScale = true,
                IsLingeringEmber = true
            });
        }

        /// <summary>
        /// Phase 3 Overworld &amp; Combat Footstep / Landing Dust Puff (+ fluttering Sakura petals in the Blossom Garden!).
        /// </summary>
        public void SpawnFootstepDust(Vector3 pos, bool isBlossomGarden, bool isLanding)
        {
            EnsureInitialized();
            Shader psShader = _vfxShader != null ? _vfxShader : Shader.Find("Universal Render Pipeline/Unlit");
            if (psShader == null) return;

            var go = new GameObject(isLanding ? "VFX_LandingDust" : "VFX_FootstepDust");
            go.transform.position = pos + Vector3.up * 0.05f;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            float life = isLanding ? 0.62f : 0.40f;
            main.duration = life;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.65f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isLanding ? 1.4f : 0.55f, isLanding ? 3.2f : 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(isLanding ? 0.24f : 0.14f, isLanding ? 0.44f : 0.26f);
            main.gravityModifier = isBlossomGarden ? 0.14f : 0.08f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            short count = (short)(isLanding ? 18 : 7);
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = isLanding ? 0.38f : 0.16f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, isLanding ? 0.85f : 0.45f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.15f),
                new Keyframe(1f, 0.15f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            Color startTint = isBlossomGarden
                ? new Color(1.00f, 0.86f, 0.92f)
                : new Color(0.96f, 0.93f, 0.86f);
            Color endTint = isBlossomGarden
                ? new Color(0.98f, 0.64f, 0.78f)
                : new Color(0.84f, 0.82f, 0.78f);
            grad.SetKeys(
                new[] { new GradientColorKey(startTint, 0f), new GradientColorKey(endTint, 1f) },
                new[] { new GradientAlphaKey(0.72f, 0f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            var mat = new Material(psShader);
            if (_tex != null && _tex.DustPuff != null && mat.HasProperty(PropMainTex))
                mat.SetTexture(PropMainTex, _tex.DustPuff);
            if (mat.HasProperty(PropRimDarkColor))
                mat.SetColor(PropRimDarkColor, isBlossomGarden ? new Color(0.85f, 0.48f, 0.64f, 1f) : new Color(0.68f, 0.64f, 0.58f, 1f));
            if (mat.HasProperty(PropOuterColor))
                mat.SetColor(PropOuterColor, isBlossomGarden ? new Color(1.05f, 0.76f, 0.86f, 1f) : new Color(0.96f, 0.93f, 0.88f, 1f));
            if (mat.HasProperty(PropCoreColor))
                mat.SetColor(PropCoreColor, new Color(1.05f, 1.02f, 0.98f, 1f));
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, 0.75f);
            if (mat.HasProperty(PropUseSweep)) mat.SetFloat(PropUseSweep, 0f);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)BlendMode.OneMinusSrcAlpha);
            psr.sharedMaterial = mat;

            ps.Play();

            _activeSparks.Add(new ActiveSparkBurst
            {
                Go = go,
                Ps = ps,
                Mat = mat,
                Age = 0f,
                Lifetime = life + 0.15f,
                RespectTimeScale = true
            });

            // Blossom Garden kicks up swirling Sakura petals with curl turbulence!
            if (isBlossomGarden)
            {
                var petalGo = new GameObject("VFX_BlossomFootstepPetals");
                petalGo.transform.position = pos + Vector3.up * 0.10f;
                var pps = petalGo.AddComponent<ParticleSystem>();
                var pm = pps.main;
                pm.loop = false;
                pm.playOnAwake = false;
                float pLife = isLanding ? 1.35f : 0.95f;
                pm.duration = pLife;
                pm.startLifetime = new ParticleSystem.MinMaxCurve(pLife * 0.7f, pLife);
                pm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, isLanding ? 2.6f : 1.5f);
                pm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
                pm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                pm.gravityModifier = 0.18f;
                pm.simulationSpace = ParticleSystemSimulationSpace.World;
                pm.maxParticles = 24;

                var pe = pps.emission;
                pe.enabled = true;
                pe.rateOverTime = 0f;
                pe.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(isLanding ? 16 : 6)) });

                var psh = pps.shape;
                psh.enabled = true;
                psh.shapeType = ParticleSystemShapeType.Hemisphere;
                psh.radius = isLanding ? 0.45f : 0.22f;

                var pNoise = pps.noise;
                pNoise.enabled = true;
                pNoise.strength = 0.95f;
                pNoise.frequency = 0.9f;
                pNoise.scrollSpeed = 0.5f;

                var pCol = pps.colorOverLifetime;
                pCol.enabled = true;
                var pGrad = new Gradient();
                pGrad.SetKeys(
                    new[] { new GradientColorKey(new Color(1.0f, 0.88f, 0.94f), 0f), new GradientColorKey(new Color(1.0f, 0.54f, 0.74f), 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
                pCol.color = new ParticleSystem.MinMaxGradient(pGrad);

                var ppsr = petalGo.GetComponent<ParticleSystemRenderer>();
                ppsr.renderMode = ParticleSystemRenderMode.Billboard;
                ppsr.shadowCastingMode = ShadowCastingMode.Off;
                ppsr.receiveShadows = false;

                var pMat = new Material(psShader);
                if (_tex != null && _tex.CrystalShard != null && pMat.HasProperty(PropMainTex))
                    pMat.SetTexture(PropMainTex, _tex.CrystalShard);
                if (pMat.HasProperty(PropRimDarkColor)) pMat.SetColor(PropRimDarkColor, new Color(0.95f, 0.36f, 0.62f, 1f));
                if (pMat.HasProperty(PropOuterColor)) pMat.SetColor(PropOuterColor, new Color(1.45f, 0.68f, 0.88f, 1f));
                if (pMat.HasProperty(PropCoreColor)) pMat.SetColor(PropCoreColor, new Color(1.85f, 1.55f, 1.65f, 1f));
                if (pMat.HasProperty(PropAlpha)) pMat.SetFloat(PropAlpha, 0.92f);
                if (pMat.HasProperty(PropUseSweep)) pMat.SetFloat(PropUseSweep, 0f);
                if (pMat.HasProperty(PropSrcBlend)) pMat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
                if (pMat.HasProperty(PropDstBlend)) pMat.SetFloat(PropDstBlend, (float)BlendMode.OneMinusSrcAlpha);
                ppsr.sharedMaterial = pMat;

                pps.Play();

                _activeSparks.Add(new ActiveSparkBurst
                {
                    Go = petalGo,
                    Ps = pps,
                    Mat = pMat,
                    Age = 0f,
                    Lifetime = pLife + 0.15f,
                    RespectTimeScale = true
                });
            }

            // Crisp air-ring shockwave puff on jump landings!
            if (isLanding)
            {
                Color ringTint = isBlossomGarden
                    ? new Color(1.35f, 0.75f, 0.92f, 1f)
                    : new Color(0.98f, 0.94f, 0.86f, 1f);
                SpawnVfxObject("VFX_LandDustRing", _quadMesh, _tex.ShockRing, pos + Vector3.up * 0.04f,
                    Quaternion.Euler(90f, 0f, 0f), ringTint, new Color(1.1f, 1.05f, 0.98f, 1f),
                    duration: 0.32f, startScale: Vector3.one * 0.45f, endScale: Vector3.one * 1.95f,
                    isSweep: false, billboard: false, spin: new Vector3(0f, 0f, 45f));
            }
        }

        /// <summary>
        /// Phase 3 URP _CameraOpaqueTexture Slash Refraction Warp (BTB_SlashDistortion.shader — warps marble &amp; sky cleanly with zero dark seams!).
        /// </summary>
        public void SpawnSlashDistortion(Vector3 pos, Quaternion rot, float scale)
        {
            EnsureInitialized();
            if (_distortionShader == null) return;

            Mesh mesh = meshSlash180 != null ? meshSlash180 : _fallbackArcMesh;
            Texture2D maskTex = texSlashBrush != null ? texSlashBrush : _tex.SlashRibbon;

            var go = new GameObject("VFX_SlashDistortion", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = pos;
            go.transform.rotation = rot;
            float s = Mathf.Max(0.25f, scale);
            go.transform.localScale = Vector3.one * (s * 0.92f);

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(_distortionShader);
            if (maskTex != null) mat.SetTexture(PropMainTex, maskTex);
            if (texVoronoiErosion != null && mat.HasProperty(PropNoiseTex))
                mat.SetTexture(PropNoiseTex, texVoronoiErosion);
            mat.SetFloat(PropDistortStrength, 0.024f);
            mat.SetFloat(PropErosionAmount, 0.10f);
            mat.SetFloat(PropUseSweep, 1f);
            mat.SetFloat(PropSweepProgress, 0.25f);
            mat.SetFloat(PropSweepTail, -0.30f);
            mat.SetFloat(PropAlpha, 0.92f);
            mat.renderQueue = 3072;
            mr.sharedMaterial = mat;

            _active.Add(new ActiveVfxItem
            {
                Go = go,
                Mat = mat,
                Age = 0f,
                Duration = 0.28f,
                IsDistortion = true,
                IsSweep = true,
                RespectTimeScale = true,
                ErosionStart = 0.10f,
                ErosionEnd = 0.92f,
                StartScale = Vector3.one * (s * 0.92f),
                EndScale = Vector3.one * (s * 1.22f)
            });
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
                        item.Mat.SetFloat(PropExpandProgress, 1.15f);
                        item.Mat.SetFloat(PropGlowIntensity, 1.85f);
                        item.Mat.SetFloat(PropAlpha, 0.98f);
                    }
                    else if (item.IsDistortion)
                    {
                        item.Mat.SetFloat(PropSweepProgress, 1.04f);
                        item.Mat.SetFloat(PropSweepTail, -0.08f);
                        item.Mat.SetFloat(PropErosionAmount, 0.14f);
                        item.Mat.SetFloat(PropAlpha, 0.85f);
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
                    sb.Ps.Simulate(sb.IsLingeringEmber ? 0.48f : 0.15f, true, true);
                    sb.Ps.Pause();
                }
            }
        }

        public void SpawnSupportPulse(Vector3 unitPos, Color accent)
        {
            EnsureInitialized();
            Color rimEdge = new Color(Mathf.Clamp(accent.r * 0.8f, 0.08f, 1.2f), Mathf.Clamp(accent.g * 0.9f, 0.12f, 1.4f), Mathf.Clamp(accent.b * 0.9f, 0.12f, 1.4f), 1f);
            Color outer = new Color(accent.r * 2.4f, accent.g * 2.5f, accent.b * 2.6f, 1f);
            Color mid = new Color(accent.r * 3.0f, accent.g * 3.1f, accent.b * 3.1f, 1f);
            Color core = new Color(3.9f, 4.1f, 4.0f, 1f);
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            SpawnErosionVfxObject("VFX_SupportAstrolabe", _quadMesh, ringTex, unitPos + Vector3.up * 0.08f,
                Quaternion.Euler(90f, 0f, 0f), rimEdge, outer, core, mid, 0.54f,
                Vector3.one * 0.7f, Vector3.one * 3.2f, false, false, 0.04f, 0.88f,
                new Vector4(0.4f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 75f),
                midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f, additive: true, renderQueueOverride: 3055);

            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_SupportHelix", meshHelixVortex,
                    texEnergyStreaks != null ? texEnergyStreaks : _tex.SlashRibbon,
                    unitPos + Vector3.up * 0.05f, Quaternion.identity,
                    rimEdge, outer, core, mid, 0.52f,
                    new Vector3(0.52f, 0.45f, 0.52f), new Vector3(0.88f, 0.65f, 0.88f),
                    false, false, 0.12f, 0.92f, new Vector4(-2.0f, 0.2f, 0f, 0f), new Vector2(2.0f, 1.2f), 0.4f,
                    spin: new Vector3(0f, 150f, 0f), midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f,
                    cylinderFresnel: 1.25f, additive: true, renderQueueOverride: 3060);
            }
        }

        /// <summary>
        /// Pull Ritual Beat 1: Fresnel-Faded 3D Hyperbolic Meridian Warp Funnel + Twin Spinning Astrolabe Sigils!
        /// </summary>
        public void SpawnPullGateCharge(Vector3 gateCenter, Color outerColor, float duration = 1.45f)
        {
            EnsureInitialized();
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            Color mid = new Color(Mathf.Min(4.1f, outerColor.r * 1.15f + 0.18f), Mathf.Min(4.0f, outerColor.g * 1.25f + 0.22f), Mathf.Min(4.2f, outerColor.b * 1.12f + 0.25f), 1f);

            if (meshPullTunnel != null)
            {
                SpawnErosionVfxObject("VFX_PullWarpTunnel", meshPullTunnel, streakTex, gateCenter,
                    Quaternion.identity, ColDeepSapphire, outerColor, ColWhiteHotCore, mid, duration,
                    new Vector3(0.65f, 0.65f, 0.72f), new Vector3(1.18f, 1.18f, 1.15f),
                    false, false, 0.20f, 0.92f, new Vector4(1.4f, -3.4f, 0f, 0f), new Vector2(3.2f, 2.0f), 0.75f,
                    spin: new Vector3(0f, 0f, 70f), respectTimeScale: false,
                    midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f, cylinderFresnel: 1.45f, additive: true);
            }

            SpawnErosionVfxObject("VFX_PullAstrolabeA", _quadMesh, ringTex, gateCenter,
                Quaternion.identity, ColDeepSapphire, outerColor, ColWhiteHotCore, mid, duration,
                Vector3.one * 1.2f, Vector3.one * 6.4f, false, true, 0.04f, 0.88f,
                new Vector4(0.5f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.15f, spin: new Vector3(0f, 0f, 95f),
                respectTimeScale: false, distortOverride: 0.006f, midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f, additive: true);

            SpawnErosionVfxObject("VFX_PullAstrolabeB", _quadMesh, ringTex, gateCenter,
                Quaternion.Euler(82f, 0f, 0f), ColDeepSapphire, outerColor * 0.92f, ColWhiteHotCore, mid, duration,
                Vector3.one * 1.5f, Vector3.one * 7.2f, false, false, 0.04f, 0.88f,
                new Vector4(-0.5f, 0.3f, 0f, 0f), new Vector2(2f, 2f), 0.15f, spin: new Vector3(0f, 0f, -110f),
                respectTimeScale: false, distortOverride: 0.006f, midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f, additive: true);
        }

        /// <summary>
        /// Pull Ritual Beat 2: Fresnel-Faded Towering 3D Fluted Sky Beam Cylinder + Intertwined Helical Ribbons!
        /// </summary>
        public void SpawnPullSkyBeam(Vector3 gateCenter, Color outerColor, float duration = 1.50f, float iridescentStrength = 0f)
        {
            EnsureInitialized();
            Color rimEdge = new Color(Mathf.Clamp(outerColor.r * 0.42f, 0.12f, 1.5f), Mathf.Clamp(outerColor.g * 0.28f, 0.08f, 1.3f), Mathf.Clamp(outerColor.b * 0.46f, 0.12f, 1.6f), 1f);
            Color mid = new Color(Mathf.Min(4.1f, outerColor.r * 1.15f + 0.22f), Mathf.Min(3.8f, outerColor.g * 1.25f + 0.16f), Mathf.Min(4.1f, outerColor.b * 1.15f + 0.18f), 1f);
            Texture2D streakTex = texEnergyStreaks != null ? texEnergyStreaks : _tex.EnergyPillar;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            Vector3 beamBase = new Vector3(gateCenter.x, 0.05f, gateCenter.z);
            if (meshSkyBeamCyl != null)
            {
                SpawnErosionVfxObject("VFX_PullSkyBeam3D", meshSkyBeamCyl, streakTex, beamBase,
                    Quaternion.identity, rimEdge, outerColor, ColWhiteHotCore, mid, duration,
                    new Vector3(0.85f, 1.05f, 0.85f), new Vector3(1.85f, 1.35f, 1.85f),
                    false, false, 0.18f, 0.94f, new Vector4(0.8f, -3.5f, 0f, 0f), new Vector2(2.8f, 2.4f), 0.75f,
                    spin: new Vector3(0f, 105f, 0f), respectTimeScale: false,
                    midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f,
                    cylinderFresnel: 1.50f, iridescentStrength: iridescentStrength, additive: true, renderQueueOverride: 3060);
            }
            if (meshHelixVortex != null)
            {
                SpawnErosionVfxObject("VFX_PullHelix3D", meshHelixVortex, streakTex, beamBase,
                    Quaternion.identity, rimEdge, outerColor, ColWhiteHotCore, mid, duration,
                    new Vector3(1.15f, 1.85f, 1.15f), new Vector3(2.25f, 2.45f, 2.25f),
                    false, false, 0.12f, 0.92f, new Vector4(-2.8f, 0.3f, 0f, 0f), new Vector2(2.6f, 1.4f), 0.55f,
                    spin: new Vector3(0f, -195f, 0f), respectTimeScale: false,
                    midColor: mid, coreThreshold: 0.82f, coreScale: 0.62f,
                    cylinderFresnel: 1.30f, iridescentStrength: iridescentStrength, additive: true, renderQueueOverride: 3063);
            }

            SpawnErosionVfxObject("VFX_PullDeckAstrolabe", _quadMesh, ringTex, new Vector3(gateCenter.x, 0.08f, gateCenter.z),
                Quaternion.Euler(90f, 0f, 0f), rimEdge, outerColor, ColWhiteHotCore, mid, duration,
                Vector3.one * 1.5f, Vector3.one * 9.8f, false, false, 0.04f, 0.90f,
                new Vector4(0.5f, 0.4f, 0f, 0f), new Vector2(2f, 2f), 0.1f, spin: new Vector3(0f, 0f, 80f),
                respectTimeScale: false, distortOverride: 0.006f, midColor: mid, coreThreshold: 0.82f, coreScale: 0.60f,
                iridescentStrength: iridescentStrength * 0.70f, additive: true, renderQueueOverride: 3054);
        }

        /// <summary>
        /// Alias for 5-Star Pull Breakthrough VFX (routes to upgraded SpawnPullUnbittenSlash with full prismatic iridescence!).
        /// </summary>
        public void SpawnPullBreakthroughVfx(Vector3 gateCenter, Color primaryColor, Color secondaryColor)
        {
            SpawnPullUnbittenSlash(gateCenter, primaryColor, secondaryColor);
        }

        /// <summary>
        /// Phase 3 Pull Ritual Beat 3: 5-Star Prismatic UNBITTEN SLASH Breakthrough!
        /// _IridescentStrength = 0.85 + _CoreThreshold = 0.82 + _CylinderFresnel = 1.5:
        /// Blazes with pure incandescent white core + iridescent gold / rose-magenta / electric-cyan ribbons &amp; 8-point celestial starburst needles!
        /// </summary>
        public void SpawnPullUnbittenSlash(Vector3 gateCenter, Color primaryColor, Color secondaryColor)
        {
            EnsureInitialized();
            Color roseMagenta = new Color(3.65f, 0.24f, 2.35f, 1f);
            Texture2D slashTex = texSlashBrush != null ? texSlashBrush : _tex.SlashRibbon;
            Texture2D ringTex = texAstrolabeRing != null ? texAstrolabeRing : _tex.ShockRing;

            // Giant Twin Crossed 3D 270° Prismatic Iridescent Breakthrough Blades (Alpha-Blended so Gold / Rose-Magenta / Cyan never sum to flat white!)
            Quaternion slashRotA = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(86f, 0f, -38f);
            SpawnErosionVfxObject("VFX_PullUnbittenSlashA", meshSlash270 != null ? meshSlash270 : _fallbackArcMesh, slashTex,
                gateCenter - Vector3.forward * 1.15f, slashRotA, ColRubyWineEdge, primaryColor, ColWhiteHotCore, roseMagenta, 0.84f,
                Vector3.one * 1.95f, Vector3.one * 3.15f, isSweep: true, billboard: false,
                erosionStart: 0.04f, erosionEnd: 0.92f, scrollSpeed: new Vector4(-2.5f, 0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.35f, spin: new Vector3(0f, -34f, 0f),
                respectTimeScale: false, midColor: ColTangerineMid, coreThreshold: 0.84f, coreScale: 0.58f,
                iridescentStrength: 0.92f, additive: false, renderQueueOverride: 3066);

            Quaternion slashRotB = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(82f, 0f, 36f);
            SpawnErosionVfxObject("VFX_PullUnbittenSlashB", meshSlash270 != null ? meshSlash270 : _fallbackArcMesh, slashTex,
                gateCenter - Vector3.forward * 1.05f, slashRotB, ColDeepSapphire, secondaryColor, ColWhiteHotCore, primaryColor, 0.80f,
                Vector3.one * 1.72f, Vector3.one * 2.88f, isSweep: true, billboard: false,
                erosionStart: 0.06f, erosionEnd: 0.92f, scrollSpeed: new Vector4(2.5f, -0.2f, 0f, 0f),
                noiseTiling: new Vector2(2.8f, 1.4f), softDepth: 0.35f, spin: new Vector3(0f, 40f, 0f),
                respectTimeScale: false, midColor: ColElectricCyan, coreThreshold: 0.84f, coreScale: 0.58f,
                iridescentStrength: 0.92f, additive: false, renderQueueOverride: 3067);

            // Air-shatter distortion wave across the Meridian Gate
            SpawnSlashDistortion(gateCenter - Vector3.forward * 0.95f, slashRotA, scale: 2.65f);

            // Towering Fresnel-Faded Prismatic Sky Beam + Helical Ribbons (_CylinderFresnel=1.5, _IridescentStrength=0.85)!
            SpawnPullSkyBeam(gateCenter, primaryColor, duration: 1.38f, iridescentStrength: 0.85f);

            // Celestial Iridescent Astrolabe Breakthrough Halo
            SpawnErosionVfxObject("VFX_PullMiracleAstrolabe", _quadMesh, ringTex, gateCenter,
                Quaternion.identity, ColDeepSapphire, secondaryColor, ColWhiteHotCore, primaryColor, 0.82f,
                Vector3.one * 2.0f, Vector3.one * 8.6f, false, true, 0.015f, 0.86f,
                new Vector4(0.25f, 0.2f, 0f, 0f), new Vector2(2f, 2f), 0.15f, spin: new Vector3(0f, 0f, 95f),
                respectTimeScale: false, distortOverride: 0.005f, midColor: roseMagenta,
                coreThreshold: 0.82f, coreScale: 0.62f, iridescentStrength: 0.78f, additive: true, renderQueueOverride: 3064);

            // 8-Point Celestial Starburst Needles (Sculpted 3D Starburst + Giant Razor 8-Point Celestial Needles!)
            if (meshStarburst3D != null)
            {
                SpawnErosionVfxObject("VFX_PullMiracleStar3D", meshStarburst3D, slashTex, gateCenter,
                    Quaternion.Euler(14f, 28f, -15f), ColRubyWineEdge, primaryColor, ColWhiteHotCore, roseMagenta, 0.72f,
                    Vector3.one * 0.65f, Vector3.one * 1.95f, false, false, 0.04f, 0.92f,
                    new Vector4(0f, -2.4f, 0f, 0f), new Vector2(1.5f, 1.5f), 0.15f, spin: new Vector3(25f, 130f, 75f),
                    respectTimeScale: false, midColor: ColElectricCyan, coreThreshold: 0.80f, coreScale: 0.66f,
                    iridescentStrength: 0.85f, additive: true, renderQueueOverride: 3068);
            }
            SpawnErosionVfxObject("VFX_PullMiracleStar8PtNeedles", _quadMesh, _tex.Starburst8Point, gateCenter - Vector3.forward * 0.45f,
                Quaternion.identity, ColRubyWineEdge, primaryColor, ColWhiteHotCore, roseMagenta, 0.78f,
                Vector3.one * 2.2f, Vector3.one * 7.6f, false, true, 0.015f, 0.88f,
                new Vector4(0.35f, -0.25f, 0f, 0f), new Vector2(1.4f, 1.4f), 0.12f, spin: new Vector3(0f, 0f, 32f),
                respectTimeScale: false, distortOverride: 0.005f, midColor: ColElectricCyan,
                coreThreshold: 0.80f, coreScale: 0.68f, iridescentStrength: 0.85f, additive: true, renderQueueOverride: 3069);

            // 24 iridescent starfall diamond shards (Gold / Rose-Magenta / Electric-Cyan) + dual-hue GPU starlight sparks!
            for (int i = 0; i < 24; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 24f;
                Vector3 dir = new Vector3(Mathf.Cos(ang) * 0.85f, Mathf.Sin(ang) * 0.72f + 0.15f, -UnityEngine.Random.Range(0.45f, 1.15f)).normalized;
                Color shardCol = (i % 3 == 0) ? ColElectricCyan : ((i % 3 == 1) ? roseMagenta : primaryColor);
                SpawnVfxObject("VFX_PullStarShard", _diamondShardMesh, _tex.CrystalShard, gateCenter + dir * 0.75f,
                    Quaternion.LookRotation(dir), shardCol, ColWhiteHotCore, UnityEngine.Random.Range(0.65f, 1.15f),
                    new Vector3(0.24f, 0.68f, 0.24f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.8f, 11.5f), gravity: 3.5f, spin: new Vector3(420f, 320f, 260f),
                    respectTimeScale: false);
            }
            SpawnGpuSparkBurst("VFX_PullMiracleSparks_Gold", gateCenter, primaryColor, ColWhiteHotCore,
                count: 90, speedMin: 7.0f, speedMax: 18.0f, lifetime: 0.95f, size: 0.16f, respectTimeScale: false);
            SpawnGpuSparkBurst("VFX_PullMiracleSparks_PrismCyan", gateCenter, ColElectricCyan, ColWhiteHotCore,
                count: 48, speedMin: 7.5f, speedMax: 19.0f, lifetime: 0.88f, size: 0.14f, respectTimeScale: false);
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
            SpawnGroundCrackImpact(bossPos, ColTangerineMid, radiusScale: 1.40f, duration: 2.8f);
            FreezeActiveAtPeakForPreview();
        }

        private ActiveVfxItem SpawnErosionVfxObject(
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
            float distortOverride = -1f,
            Color? midColor = null,
            float coreThreshold = 0.80f,
            float coreScale = 0.65f,
            float cylinderFresnel = 0f,
            float iridescentStrength = 0f,
            bool additive = false,
            int renderQueueOverride = -1)
        {
            Shader sh = _erosionShader != null ? _erosionShader : _vfxShader;
            if (sh == null) return null;

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = startScale;

            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(sh);
            if (mainTex != null) mat.SetTexture(PropMainTex, mainTex);
            if (texVoronoiErosion != null && mat.HasProperty(PropNoiseTex))
                mat.SetTexture(PropNoiseTex, texVoronoiErosion);

            Color resolvedMid = midColor ?? Color.Lerp(outerColor, burnEdgeColor, 0.55f);

            mat.SetColor(PropRimDarkColor, rimDarkColor);
            mat.SetColor(PropOuterColor, outerColor);
            if (mat.HasProperty(PropMidColor)) mat.SetColor(PropMidColor, resolvedMid);
            mat.SetColor(PropCoreColor, coreColor);
            if (mat.HasProperty(PropBurnEdgeColor)) mat.SetColor(PropBurnEdgeColor, burnEdgeColor);
            if (mat.HasProperty(PropCoreThreshold)) mat.SetFloat(PropCoreThreshold, coreThreshold);
            if (mat.HasProperty(PropCoreScale)) mat.SetFloat(PropCoreScale, coreScale);
            if (mat.HasProperty(PropCylinderFresnel)) mat.SetFloat(PropCylinderFresnel, cylinderFresnel);
            if (mat.HasProperty(PropIridescentStrength)) mat.SetFloat(PropIridescentStrength, iridescentStrength);
            if (mat.HasProperty(PropScrollSpeed)) mat.SetVector(PropScrollSpeed, scrollSpeed);
            if (mat.HasProperty(PropNoiseTiling)) mat.SetVector(PropNoiseTiling, new Vector4(noiseTiling.x, noiseTiling.y, 0f, 0f));
            if (mat.HasProperty(PropDistortStrength))
                mat.SetFloat(PropDistortStrength, distortOverride >= 0f ? distortOverride : (isSweep ? 0.045f : 0.050f));
            if (mat.HasProperty(PropErosionAmount)) mat.SetFloat(PropErosionAmount, erosionStart);
            if (mat.HasProperty(PropErosionSharpness)) mat.SetFloat(PropErosionSharpness, 0.055f);
            if (mat.HasProperty(PropBurnWidth)) mat.SetFloat(PropBurnWidth, 0.14f);
            if (mat.HasProperty(PropSoftDepth)) mat.SetFloat(PropSoftDepth, softDepth);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (renderQueueOverride > 0) mat.renderQueue = renderQueueOverride;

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

            var item = new ActiveVfxItem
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
            };
            _active.Add(item);
            return item;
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
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(_vfxShader);
            mat.SetTexture(PropMainTex, tex);
            // Rich chromatic outer edge (never muddy charcoal black!)
            Color deepRim = new Color(
                Mathf.Clamp(outerColor.r * 0.45f, 0.08f, 1.6f),
                Mathf.Clamp(outerColor.g * 0.28f, 0.05f, 1.3f),
                Mathf.Clamp(outerColor.b * 0.48f, 0.06f, 1.6f),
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
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 8, 220)) });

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
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            var mat = new Material(psShader);
            if (_tex != null && _tex.StarFlare != null && mat.HasProperty(PropMainTex))
                mat.SetTexture(PropMainTex, _tex.StarFlare);
            if (mat.HasProperty(PropRimDarkColor))
                mat.SetColor(PropRimDarkColor, new Color(Mathf.Clamp(outerColor.r * 0.48f, 0.08f, 1.5f), Mathf.Clamp(outerColor.g * 0.30f, 0.05f, 1.2f), Mathf.Clamp(outerColor.b * 0.48f, 0.08f, 1.6f), 1f));
            if (mat.HasProperty(PropOuterColor)) mat.SetColor(PropOuterColor, outerColor);
            if (mat.HasProperty(PropCoreColor)) mat.SetColor(PropCoreColor, coreColor);
            if (mat.HasProperty(PropAlpha)) mat.SetFloat(PropAlpha, 1f);
            if (mat.HasProperty(PropUseSweep)) mat.SetFloat(PropUseSweep, 0f);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)BlendMode.One);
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

        private static void GetSlashColors(int temperTier, ElementType elem, out Color rimEdge, out Color outer, out Color mid, out Color core)
        {
            core = ColWhiteHotCore;
            if (temperTier >= 2)
            {
                rimEdge = ColRubyWineEdge;
                outer = ColRubyCrimson;
                mid = ColTangerineMid;
                return;
            }
            if (temperTier == 1)
            {
                rimEdge = new Color(1.45f, 0.28f, 0.04f, 1f);
                outer = new Color(3.55f, 0.52f, 0.05f, 1f);
                mid = ColMoltenAmber;
                return;
            }
            switch (elem)
            {
                case ElementType.Solar:
                    rimEdge = new Color(1.50f, 0.24f, 0.03f, 1f);
                    outer = new Color(3.60f, 0.42f, 0.04f, 1f);
                    mid = ColMoltenAmber;
                    break;
                case ElementType.Gale:
                    rimEdge = new Color(0.06f, 1.15f, 0.78f, 1f);
                    outer = new Color(0.14f, 2.55f, 1.55f, 1f);
                    mid = new Color(0.45f, 3.45f, 2.45f, 1f);
                    break;
                case ElementType.Abyss:
                    rimEdge = new Color(0.32f, 0.12f, 1.65f, 1f);
                    outer = new Color(0.92f, 0.26f, 3.65f, 1f);
                    mid = new Color(1.85f, 0.58f, 3.95f, 1f);
                    break;
                default:
                    rimEdge = ColDeepSapphire;
                    outer = new Color(0.20f, 1.48f, 3.85f, 1f);
                    mid = ColElectricCyan;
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
