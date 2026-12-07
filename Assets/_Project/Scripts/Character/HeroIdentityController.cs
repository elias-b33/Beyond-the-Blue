using System;
using UnityEngine;

namespace BeyondTheBlue.Character
{
    /// <summary>
    /// Per-hero idle phase desynchronization, asymmetrical signature idle stance posing, and floating celestial
    /// weapon orbit/counter-rotation (Caelum Orin's Abyss Astrolabe & Nyx Valen's Meridian Star-Compass).
    /// Runs at [DefaultExecutionOrder(50)] — right after Animator and BEFORE AnimeFacialExpressionController (75)
    /// and AnimeSpringBone (100) so hair, skirts, eyes, and breathing layer organically over each hero's silhouette.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)]
    public class HeroIdentityController : MonoBehaviour
    {
        private static readonly int HashIdle = Animator.StringToHash("Idle");
        private static readonly int HashIsDashing = Animator.StringToHash("IsDashing");
        private static readonly int HashIsDead = Animator.StringToHash("IsDead");

        [Header("Hero Identity & Signature Floating Focus")]
        [SerializeField] private string _heroId;
        [SerializeField] private Transform _floatingFocusOrbitPivot;

        [Header("Floating Focus Motion Tuning")]
        [SerializeField] private float _bobAmplitude = 0.046f;
        [SerializeField] private float _bobFrequency = 1.45f;
        [SerializeField] private float _outerRingSpinDegPerSec = 22f;
        [SerializeField] private float _innerRingCounterSpinDegPerSec = -48f;
        [SerializeField] private float _coreSpinDegPerSec = 68f;

        private Animator _animator;
        private bool _hasIsDashingParam;
        private bool _hasIsDeadParam;

        private float _idleStanceWeight = 1f;
        private float _focusTime;

        private bool _focusCached;
        private Vector3 _focusBaseLocalPos;
        private Quaternion _focusBaseLocalRot;
        private Transform _outerRingPart;
        private Transform _innerRingPart;
        private Transform _corePart;
        private Quaternion _outerBaseRot = Quaternion.identity;
        private Quaternion _innerBaseRot = Quaternion.identity;
        private Quaternion _coreBaseRot = Quaternion.identity;
        private Vector3 _coreBaseScale = Vector3.one;

        public string HeroId => ResolveHeroId();
        public Transform FloatingFocusOrbitPivot => _floatingFocusOrbitPivot;

        public void Configure(string heroId, Transform floatingFocusPivot = null)
        {
            _heroId = heroId;
            if (floatingFocusPivot != null)
            {
                _floatingFocusOrbitPivot = floatingFocusPivot;
                _focusCached = false;
                CacheFloatingFocusParts();
            }
        }

        public float GetDeterministicIdlePhase()
        {
            string id = ResolveHeroId();
            if (string.Equals(id, "char_soraia_kael", StringComparison.OrdinalIgnoreCase)) return 0.00f;
            if (string.Equals(id, "char_ren_vance", StringComparison.OrdinalIgnoreCase)) return 0.27f;
            if (string.Equals(id, "char_caelum_orin", StringComparison.OrdinalIgnoreCase)) return 0.53f;
            if (string.Equals(id, "char_nyx_valen", StringComparison.OrdinalIgnoreCase)) return 0.79f;

            unchecked
            {
                uint h = (uint)(!string.IsNullOrEmpty(id) ? id.GetHashCode() : name.GetHashCode());
                return (h % 97u) / 100f;
            }
        }

        private void Awake()
        {
            ResolveAnimator();
            CacheFloatingFocusParts();
        }

        private void Start()
        {
            ResolveAnimator();
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                float phase = GetDeterministicIdlePhase();
                if (_animator.HasState(0, HashIdle))
                {
                    _animator.Play(HashIdle, 0, phase);
                    _animator.Update(0f);
                }
                else
                {
                    AnimatorStateInfo cur = _animator.GetCurrentAnimatorStateInfo(0);
                    _animator.Play(cur.fullPathHash, 0, phase);
                    _animator.Update(0f);
                }
            }

            // Deterministic initial orbit phase so Caelum & Nyx foci never bob in lockstep
            _focusTime = GetDeterministicIdlePhase() * 6.2831853f;
        }

        private void Update()
        {
            if (_floatingFocusOrbitPivot == null) return;
            if (!_focusCached) CacheFloatingFocusParts();

            float rawDt = Time.deltaTime;
            if (rawDt <= 1e-5f) return; // Freeze celestial focus cleanly during combat hitstop!

            float dt = Mathf.Min(rawDt, 0.033f);
            _focusTime += dt;

            // Graceful hover bob + subtle horizontal figure-8 celestial drift
            float bobY = Mathf.Sin(_focusTime * _bobFrequency) * _bobAmplitude;
            float driftX = Mathf.Cos(_focusTime * (_bobFrequency * 0.5f)) * 0.012f;
            float driftZ = Mathf.Sin(_focusTime * (_bobFrequency * 0.75f)) * 0.010f;
            _floatingFocusOrbitPivot.localPosition = _focusBaseLocalPos + new Vector3(driftX, bobY, driftZ);

            // Subtle majestic pivot sway so the silhouette continuously catches specular/MatCap light
            float swayYaw = Mathf.Sin(_focusTime * 0.65f) * 14f;
            float swayTilt = Mathf.Cos(_focusTime * 0.90f) * 6f;
            _floatingFocusOrbitPivot.localRotation = _focusBaseLocalRot * Quaternion.Euler(swayTilt, swayYaw, 0f);

            // Counter-rotate outer ring, inner gimbal/bezel, and faceted star/abyss crystal core
            if (_outerRingPart != null)
            {
                float a = _focusTime * _outerRingSpinDegPerSec;
                _outerRingPart.localRotation = _outerBaseRot * Quaternion.Euler(0f, a, a * 0.25f);
            }

            if (_innerRingPart != null)
            {
                float a = _focusTime * _innerRingCounterSpinDegPerSec;
                _innerRingPart.localRotation = _innerBaseRot * Quaternion.Euler(a * 0.45f, a, -a * 0.35f);
            }

            if (_corePart != null)
            {
                float a = _focusTime * _coreSpinDegPerSec;
                _corePart.localRotation = _coreBaseRot * Quaternion.Euler(0f, a, 0f);
                float pulse = 1f + Mathf.Sin(_focusTime * 2.8f) * 0.035f;
                _corePart.localScale = _coreBaseScale * pulse;
            }
        }

        private void LateUpdate()
        {
            if (_animator == null) ResolveAnimator();
            if (_animator == null || !_animator.isHuman) return;

            float rawDt = Time.deltaTime;
            if (rawDt > 1e-5f)
            {
                float dt = Mathf.Min(rawDt, 0.033f);
                bool wantsIdlePose = IsInIdlePoseState();
                float target = wantsIdlePose ? 1f : 0f;
                float speed = wantsIdlePose ? 5.5f : 15f; // Crisp snap-out into attacks/dashes, silky blend back into idle
                _idleStanceWeight = Mathf.Lerp(_idleStanceWeight, target, 1f - Mathf.Exp(-speed * dt));
                if (_idleStanceWeight < 0.002f && target <= 0f) _idleStanceWeight = 0f;
                else if (_idleStanceWeight > 0.998f && target >= 1f) _idleStanceWeight = 1f;
            }

            if (_idleStanceWeight > 0.001f)
            {
                ApplyHeroStanceOffsets(_animator, _idleStanceWeight);
            }
        }

        /// <summary>
        /// EditMode & deterministic screenshot hook (e.g. hub_m5_nyx_in_squad.png) so static Hub/Battle renders
        /// capture each hero's exact asymmetrical signature stance right after Animator.Play("Idle") + Update(0f).
        /// </summary>
        public void ApplyPreviewStancePose(Animator anim)
        {
            Animator targetAnim = anim != null ? anim : (_animator != null ? _animator : GetComponentInChildren<Animator>());
            if (targetAnim == null || !targetAnim.isHuman) return;
            ApplyHeroStanceOffsets(targetAnim, 1.0f);
        }

        private bool IsInIdlePoseState()
        {
            if (_animator.runtimeAnimatorController == null) return true;
            if (_hasIsDeadParam && _animator.GetBool(HashIsDead)) return false;
            if (_hasIsDashingParam && _animator.GetBool(HashIsDashing)) return false;

            AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
            bool currentIsIdle = current.shortNameHash == HashIdle || current.IsName("Idle");
            if (!currentIsIdle) return false;

            if (_animator.IsInTransition(0))
            {
                AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
                bool nextIsIdle = next.shortNameHash == HashIdle || next.IsName("Idle");
                if (!nextIsIdle) return false;
            }

            return true;
        }

        /// <summary>
        /// Applies clean per-hero asymmetrical additive bone offsets in character-root space
        /// (pitch around root.right, yaw around root.up, roll around root.forward) so VRoid & custom rigs
        /// produce identical crisp silhouettes with zero foot sliding or backward elbow twists.
        /// </summary>
        private void ApplyHeroStanceOffsets(Animator anim, float w)
        {
            string id = ResolveHeroId();
            if (string.IsNullOrEmpty(id)) return;

            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            Transform upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest)
                ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform leftUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform leftLowerArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rightUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform rightLowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);

            if (string.Equals(id, "char_soraia_kael", StringComparison.OrdinalIgnoreCase))
            {
                // Grounded heroic Valkyrie stance: proud square chest, subtle resolved chin, grounded halberd poise
                AddBonePose(spine,         -2.5f * w,   5.0f * w,   0.0f);
                AddBonePose(upperChest,    -3.0f * w,   6.0f * w,   1.5f * w);
                AddBonePose(head,           2.0f * w,  -9.0f * w,  -2.0f * w);
                AddBonePose(leftUpperArm,   6.0f * w,   0.0f,      -8.0f * w);
                AddBonePose(leftLowerArm, -18.0f * w,   0.0f,       6.0f * w);
                AddBonePose(rightUpperArm,  0.0f,       0.0f,       4.0f * w);
            }
            else if (string.Equals(id, "char_ren_vance", StringComparison.OrdinalIgnoreCase))
            {
                // Alert side-profile duelist stance: sleek quarter-turn blade profile, guard forearm lifted, sharp gaze
                AddBonePose(spine,          4.0f * w,  13.0f * w,   0.0f);
                AddBonePose(upperChest,     2.0f * w,  11.0f * w,  -2.0f * w);
                AddBonePose(head,           3.5f * w, -21.0f * w,   2.5f * w);
                AddBonePose(leftUpperArm, -14.0f * w,   0.0f,      -7.0f * w);
                AddBonePose(leftLowerArm, -32.0f * w,  12.0f * w,   4.0f * w);
                AddBonePose(rightUpperArm, 10.0f * w,   0.0f,       8.0f * w);
                AddBonePose(rightLowerArm,-14.0f * w,   0.0f,       0.0f);
            }
            else if (string.Equals(id, "char_caelum_orin", StringComparison.OrdinalIgnoreCase))
            {
                // Serene mystic with gracefully raised left forearm beneath his hovering Abyssal Astrolabe
                AddBonePose(spine,         -2.0f * w,  -8.0f * w,  -2.0f * w);
                AddBonePose(upperChest,    -2.5f * w,  -7.0f * w,   2.5f * w);
                AddBonePose(head,           1.0f * w,  13.0f * w,  -3.5f * w);
                AddBonePose(leftUpperArm, -34.0f * w,   0.0f,     -14.0f * w);
                AddBonePose(leftLowerArm, -38.0f * w,  10.0f * w,   8.0f * w);
                AddBonePose(leftHand,      16.0f * w,   0.0f,     -10.0f * w);
                AddBonePose(rightUpperArm,  5.0f * w,   0.0f,       6.0f * w);
                AddBonePose(rightLowerArm,-12.0f * w,   0.0f,       0.0f);
            }
            else if (string.Equals(id, "char_nyx_valen", StringComparison.OrdinalIgnoreCase))
            {
                // Charismatic hip-cant cartographer S-curve (zero foot slide!) holding up her Star-Compass
                AddBonePose(spine,         -3.0f * w, -10.0f * w,  -5.5f * w);
                AddBonePose(upperChest,    -2.0f * w,   4.0f * w,   7.5f * w);
                AddBonePose(head,          -1.5f * w,   7.0f * w,  -6.0f * w);
                AddBonePose(rightUpperArm,-42.0f * w,   0.0f,      18.0f * w);
                AddBonePose(rightLowerArm,-36.0f * w, -12.0f * w,  -8.0f * w);
                AddBonePose(rightHand,     14.0f * w,   0.0f,       8.0f * w);
                AddBonePose(leftUpperArm,   8.0f * w,   0.0f,     -14.0f * w);
                AddBonePose(leftLowerArm, -42.0f * w,   0.0f,      24.0f * w);
            }
        }

        private void AddBonePose(Transform bone, float pitchDeg, float yawDeg, float rollDeg)
        {
            if (bone == null) return;
            if (Mathf.Abs(pitchDeg) < 0.005f && Mathf.Abs(yawDeg) < 0.005f && Mathf.Abs(rollDeg) < 0.005f)
                return;

            Quaternion deltaWS = Quaternion.AngleAxis(yawDeg, transform.up)
                * Quaternion.AngleAxis(pitchDeg, transform.right)
                * Quaternion.AngleAxis(rollDeg, transform.forward);
            bone.rotation = deltaWS * bone.rotation;
        }

        private void ResolveAnimator()
        {
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();

            _hasIsDashingParam = false;
            _hasIsDeadParam = false;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                AnimatorControllerParameter[] pars = _animator.parameters;
                for (int i = 0; i < pars.Length; i++)
                {
                    int h = pars[i].nameHash;
                    if (h == HashIsDashing) _hasIsDashingParam = true;
                    else if (h == HashIsDead) _hasIsDeadParam = true;
                }
            }
        }

        private string ResolveHeroId()
        {
            if (!string.IsNullOrEmpty(_heroId)) return _heroId;

            string n = name;
            if (n.IndexOf("Kael", StringComparison.OrdinalIgnoreCase) >= 0) return "char_soraia_kael";
            if (n.IndexOf("Ren", StringComparison.OrdinalIgnoreCase) >= 0) return "char_ren_vance";
            if (n.IndexOf("Caelum", StringComparison.OrdinalIgnoreCase) >= 0) return "char_caelum_orin";
            if (n.IndexOf("Nyx", StringComparison.OrdinalIgnoreCase) >= 0) return "char_nyx_valen";
            return string.Empty;
        }

        private void CacheFloatingFocusParts()
        {
            if (_floatingFocusOrbitPivot == null) return;

            _focusBaseLocalPos = _floatingFocusOrbitPivot.localPosition;
            _focusBaseLocalRot = _floatingFocusOrbitPivot.localRotation;
            _outerRingPart = null;
            _innerRingPart = null;
            _corePart = null;

            FindFocusSubPartsRecursive(_floatingFocusOrbitPivot);

            if (_outerRingPart != null) _outerBaseRot = _outerRingPart.localRotation;
            if (_innerRingPart != null) _innerBaseRot = _innerRingPart.localRotation;
            if (_corePart != null)
            {
                _coreBaseRot = _corePart.localRotation;
                _coreBaseScale = _corePart.localScale;
            }
            _focusCached = true;
        }

        private void FindFocusSubPartsRecursive(Transform parent)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                string n = c.name;

                if (_outerRingPart == null && (n.IndexOf("Outer", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    _outerRingPart = c;
                }
                else if (_innerRingPart == null && (n.IndexOf("Inner", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Bezel", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    _innerRingPart = c;
                }
                else if (_corePart == null && n.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _corePart = c;
                }

                FindFocusSubPartsRecursive(c);
            }
        }
    }
}
