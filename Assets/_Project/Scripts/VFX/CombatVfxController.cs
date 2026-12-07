using System.Collections.Generic;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// Milestone 1B: Non-Ink Luminous Gacha VFX Controller.
    /// Spawns 3D curved Temper slash arcs, Phase Veil / Guard Break crystal shockwaves,
    /// Ultimate sky-pillar cut-in surges, and hit flares using HDR chromatic rims + white-hot cores.
    /// Zero allocations on shader lookup, deterministic lifecycle cleanup (no leaked meshes/materials).
    /// </summary>
    public class CombatVfxController : MonoBehaviour
    {
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropRimDarkColor = Shader.PropertyToID("_RimDarkColor");
        private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropSweepProgress = Shader.PropertyToID("_SweepProgress");
        private static readonly int PropSweepTail = Shader.PropertyToID("_SweepTail");
        private static readonly int PropUseSweep = Shader.PropertyToID("_UseSweep");

        [SerializeField] private Shader luminousVfxShader;

        private VfxTextureFactory _tex;
        private Shader _vfxShader;
        private Mesh _arcMesh;
        private Mesh _quadMesh;
        private Mesh _diamondShardMesh;
        private readonly List<ActiveVfxItem> _active = new List<ActiveVfxItem>();

        private class ActiveVfxItem
        {
            public GameObject Go;
            public Material Mat;
            public float Age;
            public float Duration;
            public bool IsSweep;
            public bool Billboard;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public Vector3 Velocity;
            public float Gravity;
            public Vector3 SpinDegPerSec;
        }

        public void ConfigureShader(Shader vfxShader)
        {
            if (vfxShader != null)
            {
                luminousVfxShader = vfxShader;
                _vfxShader = vfxShader;
            }
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            ClearAllActive();
            DestroySafe(_arcMesh); _arcMesh = null;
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

            _arcMesh = BuildCurvedSlashArcMesh(segments: 20, innerRadius: 1.05f, outerRadius: 2.35f, arcDegrees: 168f);
            _quadMesh = BuildQuadMesh();
            _diamondShardMesh = BuildDiamondShardMesh();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Camera cam = Camera.main;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ActiveVfxItem item = _active[i];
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
                    if (item.IsSweep)
                    {
                        // Fast razor slash sweep head (0 -> 1.45) followed by clean fade tail
                        float head = Mathf.Lerp(0.15f, 1.55f, Mathf.Clamp01(t * 2.2f));
                        float tail = Mathf.Lerp(-0.35f, 1.18f, Mathf.Pow(t, 1.45f));
                        item.Mat.SetFloat(PropSweepProgress, head);
                        item.Mat.SetFloat(PropSweepTail, tail);
                        item.Mat.SetFloat(PropAlpha, 1f - SmoothRange(0.55f, 1.0f, t));
                    }
                    else
                    {
                        float alpha = t < 0.12f ? (t / 0.12f) : (1f - SmoothRange(0.28f, 1.0f, t));
                        item.Mat.SetFloat(PropAlpha, Mathf.Clamp01(alpha));
                    }
                }
            }
        }

        public void ClearAllActive()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i].Go != null)
                {
                    if (Application.isPlaying) Destroy(_active[i].Go);
                    else DestroyImmediate(_active[i].Go);
                }
                if (_active[i].Mat != null)
                {
                    if (Application.isPlaying) Destroy(_active[i].Mat);
                    else DestroyImmediate(_active[i].Mat);
                }
            }
            _active.Clear();
        }

        /// <summary>
        /// Signature VFX #1: 3D curved Non-Ink Luminous Slash Arc (Sky-Steel -> Molten Gold -> Crimson-Gold Temper T2!).
        /// </summary>
        public void SpawnSlashArc(Vector3 casterPos, Vector3 targetPos, int temperTier, ElementType element, bool isHeavySweep)
        {
            EnsureInitialized();
            Vector3 dir = targetPos - casterPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 pivot = Vector3.Lerp(casterPos, targetPos, 0.52f) + Vector3.up * 1.15f;
            Quaternion baseRot = Quaternion.LookRotation(dir, Vector3.up);

            GetSlashColors(temperTier, element, out Color outerCol, out Color coreCol);

            // Primary curved halberd crescent ribbon
            float tiltZ = isHeavySweep ? -14f : -36f;
            Quaternion arcRot = baseRot * Quaternion.Euler(8f, 0f, tiltZ);
            float scale = isHeavySweep ? 1.28f : 0.98f;
            if (temperTier >= 2) scale *= 1.18f;

            SpawnVfxObject(
                "VFX_SlashArc",
                _arcMesh,
                _tex.SlashRibbon,
                pivot,
                arcRot,
                outerCol,
                coreCol,
                duration: isHeavySweep ? 0.36f : 0.28f,
                startScale: Vector3.one * (scale * 0.88f),
                endScale: Vector3.one * (scale * 1.14f),
                isSweep: true,
                billboard: false,
                spin: new Vector3(0f, isHeavySweep ? -90f : -55f, 0f));

            // Temper T2 or Heavy Sweep adds a crossed secondary crimson-gold crescent ribbon + ember sparks!
            if (temperTier >= 2 || isHeavySweep)
            {
                Color rim2 = temperTier >= 2 ? new Color(3.0f, 0.42f, 0.12f, 1f) : outerCol * 0.85f;
                SpawnVfxObject(
                    "VFX_SlashArc_Cross",
                    _arcMesh,
                    _tex.SlashRibbon,
                    pivot + Vector3.up * 0.08f,
                    baseRot * Quaternion.Euler(-12f, 10f, -tiltZ * 0.9f),
                    rim2,
                    coreCol,
                    duration: 0.38f,
                    startScale: Vector3.one * (scale * 0.78f),
                    endScale: Vector3.one * (scale * 1.10f),
                    isSweep: true,
                    billboard: false,
                    spin: new Vector3(0f, 80f, 0f));
            }
        }

        /// <summary>
        /// Crisp anime 4-point impact cross-star + micro sparks (or cool blue mist ripple when uncoated-phased).
        /// </summary>
        public void SpawnHitFlare(Vector3 targetPos, int temperTier, bool isCrit, bool wasPhased)
        {
            EnsureInitialized();
            Vector3 hitPos = targetPos + Vector3.up * 1.25f;

            if (wasPhased)
            {
                // Muted azure mist deflection ring — visually teaches "absorbed by Phase Veil!"
                SpawnVfxObject(
                    "VFX_PhasedRipple",
                    _quadMesh,
                    _tex.ShockRing,
                    hitPos,
                    Quaternion.identity,
                    new Color(0.35f, 1.35f, 2.5f, 1f),
                    new Color(1.4f, 2.2f, 3.0f, 1f),
                    duration: 0.34f,
                    startScale: Vector3.one * 0.45f,
                    endScale: Vector3.one * 1.85f,
                    isSweep: false,
                    billboard: true);
                return;
            }

            Color outer = temperTier >= 2
                ? new Color(3.2f, 0.72f, 0.12f, 1f)
                : (temperTier == 1 || isCrit ? new Color(2.8f, 1.55f, 0.22f, 1f) : new Color(0.45f, 1.95f, 3.0f, 1f));
            Color core = new Color(3.8f, 3.6f, 3.1f, 1f);
            float sz = (isCrit ? 2.45f : 1.85f) * (temperTier >= 2 ? 1.22f : 1.0f);

            SpawnVfxObject(
                "VFX_HitStar",
                _quadMesh,
                _tex.StarFlare,
                hitPos,
                Quaternion.identity,
                outer,
                core,
                duration: 0.28f,
                startScale: Vector3.one * (sz * 0.35f),
                endScale: Vector3.one * sz,
                isSweep: false,
                billboard: true,
                spin: new Vector3(0f, 0f, 95f));

            int sparks = temperTier >= 1 || isCrit ? 7 : 4;
            for (int i = 0; i < sparks; i++)
            {
                Vector3 vel = (UnityEngine.Random.onUnitSphere + Vector3.up * 0.45f).normalized * UnityEngine.Random.Range(3.2f, 6.4f);
                SpawnVfxObject(
                    "VFX_Spark",
                    _diamondShardMesh,
                    _tex.CrystalShard,
                    hitPos,
                    UnityEngine.Random.rotation,
                    outer,
                    core,
                    duration: UnityEngine.Random.Range(0.28f, 0.48f),
                    startScale: new Vector3(0.08f, 0.26f, 0.08f),
                    endScale: Vector3.zero,
                    isSweep: false,
                    billboard: false,
                    velocity: vel,
                    gravity: 9.5f,
                    spin: new Vector3(360f, 240f, 180f));
            }
        }

        /// <summary>
        /// Signature VFX #2a: Phase Veil Shatter -> Cyan-Gold luminous shockwave + 14 shattering crystal shards!
        /// </summary>
        public void SpawnVeilShatter(Vector3 targetPos)
        {
            EnsureInitialized();
            Vector3 center = targetPos + Vector3.up * 1.25f;
            Color cyanGold = new Color(0.55f, 2.3f, 3.4f, 1f);
            Color goldBurst = new Color(3.2f, 1.85f, 0.28f, 1f);
            Color whiteHot = new Color(4.0f, 3.8f, 3.4f, 1f);

            // Ground expanding ring
            SpawnVfxObject("VFX_VeilRingGround", _quadMesh, _tex.ShockRing, targetPos + Vector3.up * 0.14f,
                Quaternion.Euler(90f, 0f, 0f), cyanGold, whiteHot, 0.52f, Vector3.one * 0.6f, Vector3.one * 5.6f, false, false);

            // Vertical luminous ring facing camera
            SpawnVfxObject("VFX_VeilRingAir", _quadMesh, _tex.ShockRing, center,
                Quaternion.identity, goldBurst, whiteHot, 0.44f, Vector3.one * 0.5f, Vector3.one * 4.4f, false, true);

            // Bright central star flash
            SpawnVfxObject("VFX_VeilStar", _quadMesh, _tex.StarFlare, center,
                Quaternion.identity, goldBurst, whiteHot, 0.36f, Vector3.one * 0.8f, Vector3.one * 4.2f, false, true, spin: new Vector3(0, 0, 120f));

            // 14 explosive luminous crystal shards
            for (int i = 0; i < 14; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 14f + UnityEngine.Random.Range(-0.18f, 0.18f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.25f, 1.05f), Mathf.Sin(ang)).normalized;
                Color shardCol = (i % 3 == 0) ? goldBurst : cyanGold;
                SpawnVfxObject(
                    "VFX_VeilShard",
                    _diamondShardMesh,
                    _tex.CrystalShard,
                    center + dir * 0.55f,
                    Quaternion.LookRotation(dir),
                    shardCol,
                    whiteHot,
                    duration: UnityEngine.Random.Range(0.48f, 0.78f),
                    startScale: new Vector3(0.16f, 0.46f, 0.16f),
                    endScale: Vector3.zero,
                    isSweep: false,
                    billboard: false,
                    velocity: dir * UnityEngine.Random.Range(4.8f, 8.6f),
                    gravity: 11.5f,
                    spin: new Vector3(420f, 320f, 260f));
            }
        }

        /// <summary>
        /// Signature VFX #2b: Guard Break -> Molten crimson-amber shockwave + armor shatter shards!
        /// </summary>
        public void SpawnGuardBreak(Vector3 targetPos)
        {
            EnsureInitialized();
            Vector3 center = targetPos + Vector3.up * 1.15f;
            Color molten = new Color(3.4f, 0.65f, 0.14f, 1f);
            Color gold = new Color(3.2f, 2.0f, 0.32f, 1f);
            Color whiteHot = new Color(4.0f, 3.6f, 3.0f, 1f);

            SpawnVfxObject("VFX_BreakRingGround", _quadMesh, _tex.ShockRing, targetPos + Vector3.up * 0.16f,
                Quaternion.Euler(90f, 0f, 0f), molten, whiteHot, 0.56f, Vector3.one * 0.7f, Vector3.one * 6.4f, false, false);

            SpawnVfxObject("VFX_BreakStar", _quadMesh, _tex.StarFlare, center,
                Quaternion.identity, gold, whiteHot, 0.40f, Vector3.one * 1.0f, Vector3.one * 4.8f, false, true, spin: new Vector3(0, 0, -140f));

            for (int i = 0; i < 12; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 12f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.20f, 0.90f), Mathf.Sin(ang)).normalized;
                SpawnVfxObject("VFX_BreakShard", _diamondShardMesh, _tex.CrystalShard, center + dir * 0.45f,
                    Quaternion.LookRotation(dir), molten, whiteHot, UnityEngine.Random.Range(0.45f, 0.72f),
                    new Vector3(0.18f, 0.48f, 0.18f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.2f, 9.2f), gravity: 12f, spin: new Vector3(500f, 340f, 200f));
            }
        }

        /// <summary>
        /// Beat 1 Gacha Ultimate Halo: rotating golden Unbitten Decree ring framing the caster!
        /// </summary>
        public void SpawnDecreeHalo(Vector3 casterPos, Color accentColor, float duration = 0.90f)
        {
            EnsureInitialized();
            Color gold = new Color(3.2f, 1.85f, 0.25f, 1f);
            Color core = new Color(4.0f, 3.8f, 3.3f, 1f);
            SpawnVfxObject("VFX_DecreeGroundRing", _quadMesh, _tex.ShockRing, casterPos + Vector3.up * 0.12f,
                Quaternion.Euler(90f, 0f, 0f), gold, core, duration, Vector3.one * 0.8f, Vector3.one * 3.8f, false, false, spin: new Vector3(0, 0, 90f));
            SpawnVfxObject("VFX_DecreeBackHalo", _quadMesh, _tex.ShockRing, casterPos + Vector3.up * 1.35f,
                Quaternion.identity, gold, core, duration, Vector3.one * 0.5f, Vector3.one * 2.6f, false, true, spin: new Vector3(0, 0, -75f));
        }

        /// <summary>
        /// Beat 3 5-Star Ultimate Finisher: DECREE GATEBREAKER Sky-Cleaving Crescent Wave + Horizon Shatter!
        /// </summary>
        public void SpawnGatebreakerSkyCleave(Vector3 impactPos, Vector3 casterForward)
        {
            EnsureInitialized();
            Vector3 fwd = casterForward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Quaternion baseRot = Quaternion.LookRotation(fwd, Vector3.up);

            Color moltenCrimson = new Color(3.5f, 0.55f, 0.12f, 1f);
            Color moltenGold = new Color(3.6f, 1.90f, 0.22f, 1f);
            Color whiteHot = new Color(4.2f, 3.9f, 3.4f, 1f);

            // 1. GIANT Vertical Sky-Cleaving Golden Crescent Wave slicing straight through the boss!
            SpawnVfxObject("VFX_Gatebreaker_VertWave", _arcMesh, _tex.SlashRibbon, impactPos + Vector3.up * 1.35f - fwd * 0.85f,
                baseRot * Quaternion.Euler(0f, 0f, 84f), moltenGold, whiteHot, 0.52f,
                Vector3.one * 1.45f, Vector3.one * 2.15f, isSweep: true, billboard: false, spin: new Vector3(0f, -40f, 0f));

            // 2. Twin Crossed Blazing Horizontal Crimson-Gold Shock Arcs!
            SpawnVfxObject("VFX_Gatebreaker_ArcA", _arcMesh, _tex.SlashRibbon, impactPos + Vector3.up * 1.15f - fwd * 0.4f,
                baseRot * Quaternion.Euler(10f, 0f, -18f), moltenCrimson, whiteHot, 0.48f,
                Vector3.one * 1.25f, Vector3.one * 1.85f, isSweep: true, billboard: false, spin: new Vector3(0f, -85f, 0f));
            SpawnVfxObject("VFX_Gatebreaker_ArcB", _arcMesh, _tex.SlashRibbon, impactPos + Vector3.up * 1.25f - fwd * 0.4f,
                baseRot * Quaternion.Euler(-12f, 12f, 22f), moltenGold, whiteHot, 0.48f,
                Vector3.one * 1.15f, Vector3.one * 1.78f, isSweep: true, billboard: false, spin: new Vector3(0f, 85f, 0f));

            // 3. Towering Vertical Golden Sky-Pillar + Expanding Astrolabe Shockwave Ring!
            SpawnVfxObject("VFX_Gatebreaker_PillarA", _quadMesh, _tex.EnergyPillar, impactPos + Vector3.up * 3.8f,
                Quaternion.Euler(0f, 20f, 0f), moltenGold, whiteHot, 0.68f, new Vector3(1.6f, 8.0f, 1f), new Vector3(3.8f, 10.2f, 1f), false, false);
            SpawnVfxObject("VFX_Gatebreaker_PillarB", _quadMesh, _tex.EnergyPillar, impactPos + Vector3.up * 3.8f,
                Quaternion.Euler(0f, 110f, 0f), moltenCrimson, whiteHot, 0.68f, new Vector3(1.6f, 8.0f, 1f), new Vector3(3.8f, 10.2f, 1f), false, false);
            SpawnVfxObject("VFX_Gatebreaker_GroundRing", _quadMesh, _tex.ShockRing, impactPos + Vector3.up * 0.16f,
                Quaternion.Euler(90f, 0f, 0f), moltenGold, whiteHot, 0.64f, Vector3.one * 0.9f, Vector3.one * 8.4f, false, false);
            SpawnVfxObject("VFX_Gatebreaker_Star", _quadMesh, _tex.StarFlare, impactPos + Vector3.up * 1.35f,
                Quaternion.identity, moltenGold, whiteHot, 0.44f, Vector3.one * 1.2f, Vector3.one * 6.2f, false, true, spin: new Vector3(0f, 0f, 130f));

            // 4. 18 Spiraling Molten-Gold Diamond Shards
            for (int i = 0; i < 18; i++)
            {
                float ang = (Mathf.PI * 2f * i) / 18f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), UnityEngine.Random.Range(0.28f, 1.15f), Mathf.Sin(ang)).normalized;
                SpawnVfxObject("VFX_Gatebreaker_Shard", _diamondShardMesh, _tex.CrystalShard, impactPos + Vector3.up * 1.1f + dir * 0.6f,
                    Quaternion.LookRotation(dir), (i % 2 == 0) ? moltenGold : moltenCrimson, whiteHot, UnityEngine.Random.Range(0.45f, 0.82f),
                    new Vector3(0.20f, 0.56f, 0.20f), Vector3.zero, false, false,
                    velocity: dir * UnityEngine.Random.Range(5.5f, 10.5f), gravity: 11.0f, spin: new Vector3(480f, 360f, 260f));
            }
        }

        public void FreezeActiveAtPeakForPreview()
        {
            foreach (ActiveVfxItem item in _active)
            {
                if (item == null || item.Go == null) continue;
                item.Go.transform.localScale = Vector3.Lerp(item.StartScale, item.EndScale, 0.58f);
                if (item.Velocity.sqrMagnitude > 0.01f)
                    item.Go.transform.position += item.Velocity * 0.12f;
                if (item.Mat != null)
                {
                    item.Mat.SetFloat(PropAlpha, 0.96f);
                    if (item.IsSweep)
                    {
                        item.Mat.SetFloat(PropSweepProgress, 1.02f);
                        item.Mat.SetFloat(PropSweepTail, -0.05f);
                    }
                }
            }
        }

        /// <summary>
        /// Signature VFX #3: Ultimate Cut-In Sky Pillar + Golden Vortex Rings!
        /// </summary>
        public void SpawnUltimateCutIn(Vector3 casterPos, Color accentColor)
        {
            EnsureInitialized();
            Color outer = new Color(
                Mathf.Clamp(accentColor.r * 2.8f, 0.5f, 3.4f),
                Mathf.Clamp(accentColor.g * 2.4f, 0.4f, 3.0f),
                Mathf.Clamp(accentColor.b * 2.4f, 0.3f, 3.2f),
                1f);
            Color core = new Color(3.8f, 3.6f, 3.2f, 1f);

            // Twin crossed vertical energy pillars rising into the High Blue sky
            Vector3 pillarPos = casterPos + Vector3.up * 3.2f;
            SpawnVfxObject("VFX_UltPillarA", _quadMesh, _tex.EnergyPillar, pillarPos,
                Quaternion.Euler(0f, 25f, 0f), outer, core, 0.72f, new Vector3(1.1f, 6.8f, 1f), new Vector3(2.8f, 8.2f, 1f), false, false);
            SpawnVfxObject("VFX_UltPillarB", _quadMesh, _tex.EnergyPillar, pillarPos,
                Quaternion.Euler(0f, 115f, 0f), outer, core, 0.72f, new Vector3(1.1f, 6.8f, 1f), new Vector3(2.8f, 8.2f, 1f), false, false);

            // Ground radial Decree ring
            SpawnVfxObject("VFX_UltGroundRing", _quadMesh, _tex.ShockRing, casterPos + Vector3.up * 0.12f,
                Quaternion.Euler(90f, 0f, 0f), outer, core, 0.68f, Vector3.one * 0.6f, Vector3.one * 5.2f, false, false, spin: new Vector3(0, 0, 110f));
        }

        public void SpawnSupportPulse(Vector3 unitPos, Color accent)
        {
            EnsureInitialized();
            Color outer = new Color(accent.r * 2.4f, accent.g * 2.4f, accent.b * 2.4f, 1f);
            Color core = new Color(3.2f, 3.5f, 3.4f, 1f);
            SpawnVfxObject("VFX_SupportRing", _quadMesh, _tex.ShockRing, unitPos + Vector3.up * 0.15f,
                Quaternion.Euler(90f, 0f, 0f), outer, core, 0.48f, Vector3.one * 0.5f, Vector3.one * 2.8f, false, false);
            SpawnVfxObject("VFX_SupportPillar", _quadMesh, _tex.EnergyPillar, unitPos + Vector3.up * 1.4f,
                Quaternion.identity, outer, core, 0.46f, new Vector3(1.2f, 2.8f, 1f), new Vector3(1.8f, 3.5f, 1f), false, true);
        }

        /// <summary>
        /// Milestone 4 Pull Ritual Beat 1: Concentric astrolabe rings swirling around the Meridian Gate Keystone!
        /// </summary>
        public void SpawnPullGateCharge(Vector3 gateCenter, Color outerColor, float duration = 1.45f)
        {
            EnsureInitialized();
            Color core = new Color(3.9f, 3.8f, 3.5f, 1f);
            SpawnVfxObject("VFX_PullGateRingA", _quadMesh, _tex.ShockRing, gateCenter,
                Quaternion.identity, outerColor, core, duration, Vector3.one * 0.8f, Vector3.one * 5.8f, false, true, spin: new Vector3(0f, 0f, 95f));
            SpawnVfxObject("VFX_PullGateRingB", _quadMesh, _tex.ShockRing, gateCenter,
                Quaternion.Euler(82f, 0f, 0f), outerColor * 0.9f, core, duration, Vector3.one * 1.2f, Vector3.one * 6.8f, false, false, spin: new Vector3(0f, 0f, -110f));
            SpawnVfxObject("VFX_PullGateStar", _quadMesh, _tex.StarFlare, gateCenter,
                Quaternion.identity, outerColor, core, duration * 0.9f, Vector3.one * 0.9f, Vector3.one * 3.8f, false, true, spin: new Vector3(0f, 0f, 60f));
        }

        /// <summary>
        /// Milestone 4 Pull Ritual Beat 2: Monumental HDR vertical Horizon Beam plunging through the Meridian Gate!
        /// </summary>
        public void SpawnPullSkyBeam(Vector3 gateCenter, Color outerColor, float duration = 1.50f)
        {
            EnsureInitialized();
            Color core = new Color(4.2f, 4.0f, 3.6f, 1f);
            Vector3 beamMid = gateCenter + Vector3.up * 2.2f;
            SpawnVfxObject("VFX_PullBeamA", _quadMesh, _tex.EnergyPillar, beamMid,
                Quaternion.Euler(0f, 15f, 0f), outerColor, core, duration, new Vector3(1.5f, 14f, 1f), new Vector3(4.2f, 18f, 1f), false, false);
            SpawnVfxObject("VFX_PullBeamB", _quadMesh, _tex.EnergyPillar, beamMid,
                Quaternion.Euler(0f, 105f, 0f), outerColor, core, duration, new Vector3(1.5f, 14f, 1f), new Vector3(4.2f, 18f, 1f), false, false);
            SpawnVfxObject("VFX_PullDeckRing", _quadMesh, _tex.ShockRing, new Vector3(gateCenter.x, 0.16f, gateCenter.z),
                Quaternion.Euler(90f, 0f, 0f), outerColor, core, duration, Vector3.one * 1.0f, Vector3.one * 9.5f, false, false, spin: new Vector3(0f, 0f, 80f));
        }

        /// <summary>
        /// Milestone 4 Pull Ritual Beat 3: 5-Star UNBITTEN SLASH tearing diagonally across the Meridian Gate + 24 Starlight Shards!
        /// </summary>
        public void SpawnPullUnbittenSlash(Vector3 gateCenter, Color primaryColor, Color secondaryColor)
        {
            EnsureInitialized();
            Color whiteHot = new Color(4.3f, 4.1f, 3.6f, 1f);

            // Giant diagonal Gatebreaker Crescent ripping straight across the Meridian Gate archway!
            Quaternion slashRot = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(0f, 0f, -38f);
            SpawnVfxObject("VFX_PullUnbittenSlashA", _arcMesh, _tex.SlashRibbon, gateCenter - Vector3.forward * 1.1f,
                slashRot, primaryColor, whiteHot, 0.78f, Vector3.one * 2.15f, Vector3.one * 3.25f, isSweep: true, billboard: false, spin: new Vector3(0f, -35f, 0f));

            Quaternion slashRot2 = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(8f, 0f, 34f);
            SpawnVfxObject("VFX_PullUnbittenSlashB", _arcMesh, _tex.SlashRibbon, gateCenter - Vector3.forward * 1.0f,
                slashRot2, secondaryColor, whiteHot, 0.74f, Vector3.one * 1.85f, Vector3.one * 2.95f, isSweep: true, billboard: false, spin: new Vector3(0f, 42f, 0f));

            // Towering sovereign sky beam + explosive flare + expanding concentric rings
            SpawnPullSkyBeam(gateCenter, primaryColor, duration: 1.35f);
            SpawnVfxObject("VFX_PullMiracleStar", _quadMesh, _tex.StarFlare, gateCenter,
                Quaternion.identity, primaryColor, whiteHot, 0.85f, Vector3.one * 1.8f, Vector3.one * 8.6f, false, true, spin: new Vector3(0f, 0f, 125f));
            SpawnVfxObject("VFX_PullMiracleWave", _quadMesh, _tex.ShockRing, gateCenter,
                Quaternion.identity, secondaryColor, whiteHot, 0.75f, Vector3.one * 1.1f, Vector3.one * 9.8f, false, true);

            // 24 radiant starfall diamond shards bursting through the Meridian Gate!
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
        }

        /// <summary>
        /// Spawns a frozen mid-impact Temper T2 Slash + Veil Shatter showcase for Editor GPU screenshot verification!
        /// </summary>
        public void SpawnFrozenPreviewShowcase(Vector3 kaelPos, Vector3 bossPos)
        {
            EnsureInitialized();
            ClearAllActive();
            SpawnSlashArc(kaelPos, bossPos, temperTier: 2, element: ElementType.Iron, isHeavySweep: true);
            SpawnVeilShatter(bossPos);
            // Advance materials to peak visual clarity (progress ~0.85 on sweep, alpha ~0.95)
            foreach (ActiveVfxItem item in _active)
            {
                item.Go.transform.localScale = Vector3.Lerp(item.StartScale, item.EndScale, 0.62f);
                if (item.Velocity.sqrMagnitude > 0.01f)
                    item.Go.transform.position += item.Velocity * 0.14f;
                if (item.Mat != null)
                {
                    item.Mat.SetFloat(PropAlpha, 0.96f);
                    if (item.IsSweep)
                    {
                        item.Mat.SetFloat(PropSweepProgress, 0.98f);
                        item.Mat.SetFloat(PropSweepTail, -0.05f);
                    }
                }
            }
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
            Vector3 spin = default)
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
            // Derive deep high-saturation chromatic rim automatically from outerColor for crisp daylight contrast!
            Color deepRim = new Color(
                Mathf.Clamp01(outerColor.r * 0.36f),
                Mathf.Clamp01(outerColor.g * 0.24f),
                Mathf.Clamp01(outerColor.b * 0.36f),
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
                StartScale = startScale,
                EndScale = endScale,
                Velocity = velocity,
                Gravity = gravity,
                SpinDegPerSec = spin
            });
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static void GetSlashColors(int temperTier, ElementType elem, out Color outer, out Color core)
        {
            core = new Color(3.8f, 3.7f, 3.4f, 1f);
            if (temperTier >= 2)
            {
                outer = new Color(3.4f, 1.15f, 0.14f, 1f);
                return;
            }
            if (temperTier == 1)
            {
                outer = new Color(2.9f, 1.75f, 0.25f, 1f);
                return;
            }
            outer = elem switch
            {
                ElementType.Solar => new Color(3.0f, 1.95f, 0.35f, 1f),
                ElementType.Gale => new Color(0.32f, 2.55f, 1.75f, 1f),
                ElementType.Abyss => new Color(0.42f, 1.35f, 3.2f, 1f),
                _ => new Color(0.55f, 2.25f, 3.3f, 1f),
            };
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
                // Sweep from right (+halfRad) across front (0) to left (-halfRad)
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
                new Vector3(0f, 0.55f, 0f),   // 0 top
                new Vector3(0.32f, 0f, 0f),   // 1 right
                new Vector3(0f, 0f, 0.32f),   // 2 front
                new Vector3(-0.32f, 0f, 0f),  // 3 left
                new Vector3(0f, 0f, -0.32f),  // 4 back
                new Vector3(0f, -0.55f, 0f)   // 5 bottom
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
