using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Character
{
    /// <summary>
    /// Zero-GC Verlet secondary-motion spring-bone solver + hybrid virtual 2-node hem/hair lag driver.
    /// Runs in LateUpdate after Animator & HeroIdentityController ([DefaultExecutionOrder(100)]):
    ///  - Auto-discovers VRM/Boss chains (HairJoint-*, J_Sec_*Skirt*, J_Sec_*Hood*, J_Sec_*Sleeve*, J_Sec_*String*, bn_*wings*).
    ///  - Auto-generates virtual Head/Chest/UpperChest/UpperLeg/LowerLeg sphere colliders so hair & skirts never clip body/thighs.
    ///  - Respects Time.deltaTime (clamped <= 0.033s) and freezes cleanly in-place during combat hitstop without snapping.
    ///  - Auto-resets cleanly on teleport (sqrDisplacement > 4f).
    ///  - Always updates a lightweight 2-node virtual inertial lag spring (even when chains.Count == 0, e.g. Soraia Kael)
    ///    and pushes _SpringLagWS via MaterialPropertyBlock onto SkinnedMeshRenderers supporting _SpringLagWS.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public class AnimeSpringBone : MonoBehaviour
    {
        public enum SpringGroupType
        {
            Hair,
            Skirt,
            Hood,
            Sleeve,
            String,
            Wing
        }

        private const int ColliderMaskHead  = 1 << 0;
        private const int ColliderMaskTorso = 1 << 1;
        private const int ColliderMaskLegs  = 1 << 2;

        private static readonly int PropSpringLagWS = Shader.PropertyToID("_SpringLagWS");

        private struct SpringNode
        {
            public Transform bone;
            public Quaternion initialLocalRotation;
            public Quaternion solvedLocalRotation;
            public Vector3 localTip;
            public Vector3 currTipWS;
            public Vector3 prevTipWS;
            public SpringGroupType group;
            public int colliderMask;
            public float stiffness;
            public float drag;
            public float gravity;
            public float wind;
            public float maxAngleDeg;
            public float radius;
            public float phaseSeed;
        }

        private struct VirtualSphereCollider
        {
            public Transform bone;
            public Vector3 localOffset;
            public float radius;
            public int groupMask;
        }

        [Header("Ambient Wind Settings")]
        [SerializeField] private Vector3 _windDirection = new Vector3(0.42f, 0.06f, -0.90f);
        [SerializeField, Range(0f, 3f)] private float _windStrengthMultiplier = 1.0f;

        private Animator _animator;
        private Transform _hipsTransform;
        private Transform _chestAnchor;

        private SpringNode[] _nodes = Array.Empty<SpringNode>();
        private VirtualSphereCollider[] _colliders = Array.Empty<VirtualSphereCollider>();
        private Vector3[] _colliderCentersWS = Array.Empty<Vector3>();
        private float[] _colliderRadiiWS = Array.Empty<float>();

        private SkinnedMeshRenderer[] _hemSpringRenderers = Array.Empty<SkinnedMeshRenderer>();
        private MaterialPropertyBlock _mpb;

        private Vector3 _lastRootPosition;
        private Vector3 _burstVelocityWS;
        private float _windTime;
        private bool _initialized;

        // Lightweight 2-node virtual inertial lag spring (always active, critical for Kael's coat & hair shader spring)
        private Vector3 _virtNode0Curr;
        private Vector3 _virtNode0Prev;
        private Vector3 _virtNode1Curr;
        private Vector3 _virtNode1Prev;
        private Vector4 _lastSpringLagWS;

        public int ChainNodeCount => _nodes != null ? _nodes.Length : 0;
        public float WindStrengthMultiplier => _windStrengthMultiplier;
        public Vector4 LastSpringLagWS => _lastSpringLagWS;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _animator = GetComponentInChildren<Animator>();

            if (_animator != null && _animator.isHuman)
            {
                _hipsTransform = _animator.GetBoneTransform(HumanBodyBones.Hips);
                _chestAnchor = _animator.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? _animator.GetBoneTransform(HumanBodyBones.Chest)
                    ?? _hipsTransform;
            }

            DiscoverSpringChains();
            DiscoverVirtualColliders();
            DiscoverHemSpringRenderers();
            ResetSpringState();
        }

        private void OnEnable()
        {
            if (_initialized)
                ResetSpringState();
        }

        public void AddBurstImpulse(Vector3 worldForce)
        {
            if (float.IsNaN(worldForce.x) || float.IsNaN(worldForce.y) || float.IsNaN(worldForce.z))
                return;
            _burstVelocityWS += worldForce;
            float maxBurst = 14f;
            if (_burstVelocityWS.sqrMagnitude > maxBurst * maxBurst)
                _burstVelocityWS = _burstVelocityWS.normalized * maxBurst;
        }

        public void SetWindStrength(float mult)
        {
            _windStrengthMultiplier = Mathf.Clamp(mult, 0f, 4f);
        }

        public void ResetSpringState()
        {
            _lastRootPosition = GetTrackingRootPosition();
            _burstVelocityWS = Vector3.zero;

            for (int i = 0; i < _nodes.Length; i++)
            {
                ref SpringNode node = ref _nodes[i];
                if (node.bone == null) continue;
                node.bone.localRotation = node.initialLocalRotation;
                node.solvedLocalRotation = node.initialLocalRotation;
                Vector3 tipWS = node.bone.TransformPoint(node.localTip);
                node.currTipWS = tipWS;
                node.prevTipWS = tipWS;
            }

            GetVirtualRestPositions(out Vector3 rest0, out Vector3 rest1);
            _virtNode0Curr = rest0;
            _virtNode0Prev = rest0;
            _virtNode1Curr = rest1;
            _virtNode1Prev = rest1;
            _lastSpringLagWS = new Vector4(0f, 0f, 0f, 0.35f * _windStrengthMultiplier);
            PushSpringLagToRenderers(_lastSpringLagWS);

            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!_initialized)
                ResetSpringState();

            float rawDt = Time.deltaTime;
            if (rawDt <= 1e-5f)
            {
                // Combat hitstop / pause: re-apply frozen secondary bone poses so Animator does not pop hair back to bind pose!
                for (int i = 0; i < _nodes.Length; i++)
                {
                    if (_nodes[i].bone != null)
                        _nodes[i].bone.localRotation = _nodes[i].solvedLocalRotation;
                }
                return;
            }

            Vector3 currentRootPos = GetTrackingRootPosition();
            if ((currentRootPos - _lastRootPosition).sqrMagnitude > 4f)
            {
                ResetSpringState();
                return;
            }
            _lastRootPosition = currentRootPos;

            float dt = Mathf.Min(rawDt, 0.033f);
            float dtScale = dt / 0.01666667f;
            _windTime += dt;

            Vector3 windDirWS = _windDirection.sqrMagnitude > 1e-4f
                ? _windDirection.normalized
                : Vector3.back;
            Vector3 windCrossWS = Vector3.Cross(Vector3.up, windDirWS);
            if (windCrossWS.sqrMagnitude < 1e-4f) windCrossWS = Vector3.right;
            else windCrossWS.Normalize();

            if (_nodes.Length > 0)
            {
                UpdateVirtualColliderWorldCache();
                SolveSpringNodes(dt, dtScale, windDirWS, windCrossWS);
            }

            SolveVirtualHemSpring(dt, dtScale, windDirWS, windCrossWS);

            // Smooth exponential decay of burst impulse
            float decay = 1f - Mathf.Exp(-9.5f * dt);
            _burstVelocityWS = Vector3.Lerp(_burstVelocityWS, Vector3.zero, decay);
            if (_burstVelocityWS.sqrMagnitude < 1e-5f)
                _burstVelocityWS = Vector3.zero;
        }

        private Vector3 GetTrackingRootPosition()
        {
            return _hipsTransform != null ? _hipsTransform.position : transform.position;
        }

        private void GetVirtualRestPositions(out Vector3 rest0, out Vector3 rest1)
        {
            float scale = Mathf.Max(0.25f, Mathf.Abs(transform.lossyScale.y));
            Vector3 anchor = _chestAnchor != null
                ? _chestAnchor.position
                : transform.position + Vector3.up * (1.05f * scale);
            Vector3 back = -transform.forward;
            Vector3 down = -transform.up;
            rest0 = anchor + back * (0.14f * scale) + down * (0.22f * scale);
            rest1 = rest0 + back * (0.11f * scale) + down * (0.36f * scale);
        }

        private void SolveVirtualHemSpring(float dt, float dtScale, Vector3 windDirWS, Vector3 windCrossWS)
        {
            float scale = Mathf.Max(0.25f, Mathf.Abs(transform.lossyScale.y));
            GetVirtualRestPositions(out Vector3 rest0, out Vector3 rest1);

            float drag0 = Mathf.Clamp01(1f - 0.24f * dtScale);
            float drag1 = Mathf.Clamp01(1f - 0.20f * dtScale);
            float stiff0 = Mathf.Clamp01(0.32f * dtScale);
            float stiff1 = Mathf.Clamp01(0.24f * dtScale);

            float windWave = 0.55f + 0.45f * Mathf.Sin(_windTime * 1.85f + (transform.GetHashCode() & 0xFF) * 0.13f);
            float crossWave = 0.30f * Mathf.Cos(_windTime * 2.95f + 0.8f);
            Vector3 breeze = (windDirWS * windWave + windCrossWS * crossWave) * (_windStrengthMultiplier * 0.26f * scale);
            Vector3 extForce = (breeze + _burstVelocityWS * 0.52f) * (dt * dt * 16f);

            // Node 0: mid-back trailing coat/hair mass
            Vector3 vel0 = (_virtNode0Curr - _virtNode0Prev) * drag0;
            _virtNode0Prev = _virtNode0Curr;
            _virtNode0Curr = _virtNode0Curr + vel0 + (rest0 - _virtNode0Curr) * stiff0 + extForce * 0.55f;

            Vector3 d0 = _virtNode0Curr - rest0;
            float max0 = 0.11f * scale;
            if (d0.sqrMagnitude > max0 * max0)
                _virtNode0Curr = rest0 + d0.normalized * max0;

            // Node 1: trailing hem/hair tip coupled to Node 0
            Vector3 coupledRest1 = rest1 + (_virtNode0Curr - rest0) * 0.65f;
            Vector3 vel1 = (_virtNode1Curr - _virtNode1Prev) * drag1;
            _virtNode1Prev = _virtNode1Curr;
            _virtNode1Curr = _virtNode1Curr + vel1 + (coupledRest1 - _virtNode1Curr) * stiff1 + extForce;

            Vector3 lagWS = _virtNode1Curr - rest1;
            float maxLag = 0.13f * scale;
            if (lagWS.sqrMagnitude > maxLag * maxLag)
            {
                lagWS = lagWS.normalized * maxLag;
                _virtNode1Curr = rest1 + lagWS;
            }

            float speedMetric = vel1.magnitude / Mathf.Max(dt, 0.004f);
            float flutter = Mathf.Clamp(
                0.38f * _windStrengthMultiplier + speedMetric * 0.42f + _burstVelocityWS.magnitude * 0.18f,
                0.15f,
                1.90f);

            _lastSpringLagWS = new Vector4(lagWS.x, lagWS.y, lagWS.z, flutter);
            PushSpringLagToRenderers(_lastSpringLagWS);
        }

        private void PushSpringLagToRenderers(Vector4 lagWS)
        {
            if (_hemSpringRenderers == null || _hemSpringRenderers.Length == 0)
                return;

            for (int i = 0; i < _hemSpringRenderers.Length; i++)
            {
                SkinnedMeshRenderer smr = _hemSpringRenderers[i];
                if (smr == null) continue;
                smr.GetPropertyBlock(_mpb);
                _mpb.SetVector(PropSpringLagWS, lagWS);
                smr.SetPropertyBlock(_mpb);
            }
        }

        private void UpdateVirtualColliderWorldCache()
        {
            for (int i = 0; i < _colliders.Length; i++)
            {
                VirtualSphereCollider col = _colliders[i];
                if (col.bone == null)
                {
                    _colliderRadiiWS[i] = 0f;
                    continue;
                }
                _colliderCentersWS[i] = col.bone.TransformPoint(col.localOffset);
                float boneScale = Mathf.Max(0.25f, Mathf.Abs(col.bone.lossyScale.y));
                _colliderRadiiWS[i] = col.radius * boneScale;
            }
        }

        private void SolveSpringNodes(float dt, float dtScale, Vector3 windDirWS, Vector3 windCrossWS)
        {
            float rootScale = Mathf.Max(0.25f, Mathf.Abs(transform.lossyScale.y));
            float forceDtSq = dt * dt * 18.0f;

            for (int i = 0; i < _nodes.Length; i++)
            {
                ref SpringNode node = ref _nodes[i];
                Transform bone = node.bone;
                if (bone == null) continue;

                // Restore bind local rotation so restTipWS follows Animator + HeroIdentityController cleanly
                bone.localRotation = node.initialLocalRotation;

                Vector3 basePos = bone.position;
                Vector3 restTipWS = bone.TransformPoint(node.localTip);
                Vector3 restVec = restTipWS - basePos;
                float boneLenWS = restVec.magnitude;
                if (boneLenWS < 1e-4f) continue;

                Vector3 restDirWS = restVec / boneLenWS;

                // Verlet integration
                float keepVel = Mathf.Clamp01(1f - node.drag * dtScale);
                Vector3 vel = (node.currTipWS - node.prevTipWS) * keepVel;
                node.prevTipWS = node.currTipWS;

                float phase = _windTime * 2.15f + node.phaseSeed;
                float gust = 0.55f + 0.45f * Mathf.Sin(phase);
                float ripple = 0.30f * Mathf.Cos(phase * 1.63f + 0.9f);
                Vector3 windAcc = (windDirWS * gust + windCrossWS * ripple) * (node.wind * _windStrengthMultiplier * 0.48f * rootScale);
                Vector3 gravAcc = Vector3.down * (node.gravity * 0.92f * rootScale);
                Vector3 burstAcc = _burstVelocityWS * 0.80f;

                Vector3 stiffnessPull = (restTipWS - node.currTipWS) * Mathf.Clamp01(node.stiffness * dtScale);
                Vector3 nextTip = node.currTipWS + vel + stiffnessPull + (gravAcc + windAcc + burstAcc) * forceDtSq;

                // Enforce inextensible bone length
                Vector3 toNext = nextTip - basePos;
                float nextLenSq = toNext.sqrMagnitude;
                if (nextLenSq < 1e-8f)
                    nextTip = restTipWS;
                else
                    nextTip = basePos + toNext * (boneLenWS / Mathf.Sqrt(nextLenSq));

                // Virtual body/thigh/head sphere collision push-out
                float nodeRadWS = node.radius * rootScale;
                for (int c = 0; c < _colliders.Length; c++)
                {
                    if ((_colliders[c].groupMask & node.colliderMask) == 0)
                        continue;
                    float r = _colliderRadiiWS[c] + nodeRadWS;
                    if (r <= 1e-4f) continue;

                    Vector3 diff = nextTip - _colliderCentersWS[c];
                    float distSq = diff.sqrMagnitude;
                    if (distSq < r * r)
                    {
                        Vector3 pushDir = distSq > 1e-8f ? (diff / Mathf.Sqrt(distSq)) : restDirWS;
                        nextTip = _colliderCentersWS[c] + pushDir * r;
                        Vector3 proj = nextTip - basePos;
                        float projLenSq = proj.sqrMagnitude;
                        if (projLenSq > 1e-8f)
                            nextTip = basePos + proj * (boneLenWS / Mathf.Sqrt(projLenSq));
                    }
                }

                // Clamp angular excursion cleanly within cone of maxAngleDeg around restDirWS
                Vector3 solvedDir = (nextTip - basePos).normalized;
                float maxRad = node.maxAngleDeg * Mathf.Deg2Rad;
                float dot = Mathf.Clamp(Vector3.Dot(restDirWS, solvedDir), -1f, 1f);
                if (Mathf.Acos(dot) > maxRad)
                {
                    solvedDir = Vector3.RotateTowards(restDirWS, solvedDir, maxRad, 0f).normalized;
                    nextTip = basePos + solvedDir * boneLenWS;
                }

                // Apply minimal rotation delta in world space and cache solved localRotation for hitstop freeze
                Quaternion aimDelta = Quaternion.FromToRotation(restDirWS, solvedDir);
                bone.rotation = aimDelta * bone.rotation;
                node.solvedLocalRotation = bone.localRotation;
                node.currTipWS = nextTip;
            }
        }

        private void DiscoverSpringChains()
        {
            var discovered = new List<(Transform tr, int depth, SpringGroupType group)>(48);
            CollectMatchingTransforms(transform, 0, discovered);

            if (discovered.Count == 0)
            {
                _nodes = Array.Empty<SpringNode>();
                return;
            }

            // Parent-before-child topological ordering guarantees jitter-free multi-segment chains
            discovered.Sort((a, b) => a.depth.CompareTo(b.depth));

            var nodesList = new List<SpringNode>(discovered.Count);
            for (int i = 0; i < discovered.Count; i++)
            {
                Transform tr = discovered[i].tr;
                SpringGroupType group = discovered[i].group;
                Vector3 localTip = ComputeLocalBoneTip(tr, group);
                if (localTip.sqrMagnitude < 1e-6f) continue;

                GetGroupPreset(group,
                    out float stiffness, out float drag, out float gravity,
                    out float wind, out float maxAngle, out float radius, out int colliderMask);

                // Slightly increase fluidity further down a chain so tips whip organically
                int chainSubDepth = CountSpringAncestors(tr);
                float tipBonus = Mathf.Min(chainSubDepth, 4) * 0.08f;

                Vector3 tipWS = tr.TransformPoint(localTip);
                int nameHash = tr.name.GetHashCode();
                float phaseSeed = ((nameHash & 0xFF) / 255f) * (Mathf.PI * 2f);

                nodesList.Add(new SpringNode
                {
                    bone = tr,
                    initialLocalRotation = tr.localRotation,
                    solvedLocalRotation = tr.localRotation,
                    localTip = localTip,
                    currTipWS = tipWS,
                    prevTipWS = tipWS,
                    group = group,
                    colliderMask = colliderMask,
                    stiffness = Mathf.Max(0.14f, stiffness * (1f - tipBonus * 0.55f)),
                    drag = drag,
                    gravity = gravity * (1f + tipBonus * 0.35f),
                    wind = wind * (1f + tipBonus * 0.60f),
                    maxAngleDeg = Mathf.Min(65f, maxAngle + chainSubDepth * 3.5f),
                    radius = radius,
                    phaseSeed = phaseSeed
                });
            }

            _nodes = nodesList.ToArray();
        }

        private static void CollectMatchingTransforms(
            Transform current,
            int depth,
            List<(Transform tr, int depth, SpringGroupType group)> results)
        {
            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                if (TryClassifySpringBone(child.name, out SpringGroupType group))
                {
                    results.Add((child, depth + 1, group));
                }
                CollectMatchingTransforms(child, depth + 1, results);
            }
        }

        private static bool TryClassifySpringBone(string boneName, out SpringGroupType group)
        {
            group = SpringGroupType.Hair;
            if (string.IsNullOrEmpty(boneName)) return false;

            // Terminal "_end" bones serve solely as tip endpoints for their parent spring bone
            if (boneName.EndsWith("_end", StringComparison.OrdinalIgnoreCase))
                return false;

            if (boneName.IndexOf("HairJoint-", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                group = SpringGroupType.Hair;
                return true;
            }

            if (boneName.IndexOf("J_Sec_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Check String BEFORE Hood so J_Sec_L_HoodString1 gets lively cord physics!
                if (boneName.IndexOf("String", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    group = SpringGroupType.String;
                    return true;
                }
                if (boneName.IndexOf("Skirt", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    group = SpringGroupType.Skirt;
                    return true;
                }
                if (boneName.IndexOf("Hood", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    group = SpringGroupType.Hood;
                    return true;
                }
                if (boneName.IndexOf("Sleeve", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    group = SpringGroupType.Sleeve;
                    return true;
                }
            }

            if (boneName.StartsWith("bn_", StringComparison.OrdinalIgnoreCase)
                && boneName.IndexOf("wings", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                group = SpringGroupType.Wing;
                return true;
            }

            return false;
        }

        private static int CountSpringAncestors(Transform tr)
        {
            int count = 0;
            Transform p = tr.parent;
            while (p != null && count < 8)
            {
                if (!TryClassifySpringBone(p.name, out _)) break;
                count++;
                p = p.parent;
            }
            return count;
        }

        private static Vector3 ComputeLocalBoneTip(Transform bone, SpringGroupType group)
        {
            for (int i = 0; i < bone.childCount; i++)
            {
                Vector3 lp = bone.GetChild(i).localPosition;
                if (lp.sqrMagnitude > 0.000025f)
                    return lp;
            }

            // Leaf joint without explicit _end child: extrapolate along parent->bone direction or world down
            float fallbackLen = group == SpringGroupType.Wing ? 0.14f : 0.075f;
            if (bone.parent != null)
            {
                Vector3 worldDir = bone.position - bone.parent.position;
                if (worldDir.sqrMagnitude > 0.0001f)
                {
                    Vector3 localDir = bone.InverseTransformDirection(worldDir.normalized);
                    if (localDir.sqrMagnitude > 1e-4f)
                        return localDir.normalized * fallbackLen;
                }
            }

            Vector3 localDown = bone.InverseTransformDirection(Vector3.down);
            return (localDown.sqrMagnitude > 1e-4f ? localDown.normalized : Vector3.down) * fallbackLen;
        }

        private static void GetGroupPreset(
            SpringGroupType group,
            out float stiffness,
            out float drag,
            out float gravity,
            out float wind,
            out float maxAngleDeg,
            out float radius,
            out int colliderMask)
        {
            switch (group)
            {
                case SpringGroupType.Hair:
                    stiffness = 0.36f; drag = 0.24f; gravity = 0.48f; wind = 0.68f;
                    maxAngleDeg = 42f; radius = 0.024f;
                    colliderMask = ColliderMaskHead | ColliderMaskTorso;
                    break;
                case SpringGroupType.Skirt:
                    stiffness = 0.42f; drag = 0.26f; gravity = 0.72f; wind = 0.52f;
                    maxAngleDeg = 38f; radius = 0.032f;
                    colliderMask = ColliderMaskTorso | ColliderMaskLegs;
                    break;
                case SpringGroupType.Hood:
                    stiffness = 0.54f; drag = 0.32f; gravity = 0.34f; wind = 0.36f;
                    maxAngleDeg = 24f; radius = 0.035f;
                    colliderMask = ColliderMaskHead | ColliderMaskTorso;
                    break;
                case SpringGroupType.Sleeve:
                    stiffness = 0.46f; drag = 0.28f; gravity = 0.55f; wind = 0.46f;
                    maxAngleDeg = 32f; radius = 0.028f;
                    colliderMask = ColliderMaskTorso | ColliderMaskLegs;
                    break;
                case SpringGroupType.String:
                    stiffness = 0.24f; drag = 0.20f; gravity = 0.92f; wind = 0.88f;
                    maxAngleDeg = 55f; radius = 0.014f;
                    colliderMask = ColliderMaskHead | ColliderMaskTorso;
                    break;
                case SpringGroupType.Wing:
                default:
                    stiffness = 0.48f; drag = 0.22f; gravity = 0.14f; wind = 0.82f;
                    maxAngleDeg = 28f; radius = 0.042f;
                    colliderMask = ColliderMaskTorso;
                    break;
            }
        }

        private void DiscoverVirtualColliders()
        {
            if (_animator == null || !_animator.isHuman)
            {
                _colliders = Array.Empty<VirtualSphereCollider>();
                _colliderCentersWS = Array.Empty<Vector3>();
                _colliderRadiiWS = Array.Empty<float>();
                return;
            }

            var list = new List<VirtualSphereCollider>(12);

            Transform head = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                list.Add(new VirtualSphereCollider
                {
                    bone = head,
                    localOffset = head.InverseTransformDirection(transform.up) * 0.075f
                        + head.InverseTransformDirection(transform.forward) * 0.012f,
                    radius = 0.108f,
                    groupMask = ColliderMaskHead
                });
                list.Add(new VirtualSphereCollider
                {
                    bone = head,
                    localOffset = head.InverseTransformDirection(transform.up) * 0.025f
                        + head.InverseTransformDirection(transform.forward) * 0.020f,
                    radius = 0.088f,
                    groupMask = ColliderMaskHead
                });
            }

            Transform upperChest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (upperChest != null)
            {
                list.Add(new VirtualSphereCollider
                {
                    bone = upperChest,
                    localOffset = upperChest.InverseTransformDirection(transform.up) * 0.02f,
                    radius = 0.122f,
                    groupMask = ColliderMaskTorso
                });
            }

            Transform chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            if (chest != null)
            {
                list.Add(new VirtualSphereCollider
                {
                    bone = chest,
                    localOffset = Vector3.zero,
                    radius = 0.118f,
                    groupMask = ColliderMaskTorso
                });
            }

            AddLimbColliders(list,
                _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                0.088f, 0.078f, ColliderMaskLegs);
            AddLimbColliders(list,
                _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                0.088f, 0.078f, ColliderMaskLegs);
            AddLimbColliders(list,
                _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                _animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                0.068f, 0.060f, ColliderMaskLegs);
            AddLimbColliders(list,
                _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                _animator.GetBoneTransform(HumanBodyBones.RightFoot),
                0.068f, 0.060f, ColliderMaskLegs);

            _colliders = list.ToArray();
            _colliderCentersWS = new Vector3[_colliders.Length];
            _colliderRadiiWS = new float[_colliders.Length];
        }

        private static void AddLimbColliders(
            List<VirtualSphereCollider> list,
            Transform upper,
            Transform lower,
            float upperRadius,
            float lowerRadius,
            int mask)
        {
            if (upper == null) return;

            Vector3 localAlong = lower != null
                ? upper.InverseTransformPoint(lower.position)
                : upper.InverseTransformDirection(Vector3.down) * 0.36f;

            list.Add(new VirtualSphereCollider
            {
                bone = upper,
                localOffset = localAlong * 0.28f,
                radius = upperRadius,
                groupMask = mask
            });
            list.Add(new VirtualSphereCollider
            {
                bone = upper,
                localOffset = localAlong * 0.68f,
                radius = lowerRadius,
                groupMask = mask
            });
        }

        private void DiscoverHemSpringRenderers()
        {
            SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (all == null || all.Length == 0)
            {
                _hemSpringRenderers = Array.Empty<SkinnedMeshRenderer>();
                return;
            }

            var matching = new List<SkinnedMeshRenderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                SkinnedMeshRenderer smr = all[i];
                if (smr == null) continue;
                Material[] mats = smr.sharedMaterials;
                if (mats == null) continue;

                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && mats[m].HasProperty(PropSpringLagWS))
                    {
                        matching.Add(smr);
                        break;
                    }
                }
            }

            _hemSpringRenderers = matching.ToArray();
        }
    }
}
