using System.Threading;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Framerate-independent HSR-grade dynamic combat camera + 4-shot gacha Ultimate cinematic rig
    /// with skill-aim framing, low side-flank strike tracking, and damped harmonic directional recoil.
    /// </summary>
    public class BattleCameraController : MonoBehaviour
    {
        [Header("Camera Positioning")]
        [SerializeField] private Vector3 overviewPosition = new Vector3(0.3f, 3.6f, -9.2f);
        [SerializeField] private Vector3 overviewLookAt = new Vector3(0f, 1.9f, 2.2f);
        [SerializeField] private float overviewFov = 52f;
        [SerializeField] private float smoothSpeed = 6.5f;

        private Camera _cam;
        private Vector3 _targetPos;
        private Vector3 _targetLook;
        private float _targetFov = 52f;
        private float _targetRollDeg;
        private float _activeSpeed = 6.5f;
        private float _currentRollDeg;

        // Smoothed base pose kept separate from spring recoil so impulses never smear into base tracking
        private Vector3 _basePos;
        private Quaternion _baseRot = Quaternion.identity;
        private float _baseFov = 52f;
        private bool _baseInitialized;

        // Damped harmonic spring directional recoil + pitch kick + crisp contact FOV punch
        private Vector3 _recoilOffset;
        private Vector3 _recoilVel;
        private float _recoilOmega = 40f;
        private float _recoilZeta = 0.44f;
        private float _pitchKickDeg;
        private float _pitchKickVel;
        private float _fovPunchDeg;
        private bool _strikeModeActive;
        private float _shakePolarity = 1f;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _targetPos = overviewPosition;
            _targetLook = overviewLookAt;
            _targetFov = overviewFov;
            _activeSpeed = smoothSpeed;

            _basePos = transform.position;
            _baseRot = transform.rotation;
            _baseFov = _cam != null ? _cam.fieldOfView : overviewFov;
            _baseInitialized = true;
        }

        private void OnEnable()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            _basePos = transform.position;
            _baseRot = transform.rotation;
            _baseFov = _cam != null ? _cam.fieldOfView : _targetFov;
            _baseInitialized = true;
            ResetSpringState();
        }

        private void LateUpdate()
        {
            float rawDt = Time.unscaledDeltaTime;
            if (rawDt <= 0f) return;
            float dt = Mathf.Min(rawDt, 0.05f);

            if (!_baseInitialized)
            {
                _basePos = transform.position;
                _baseRot = transform.rotation;
                _baseFov = _cam != null ? _cam.fieldOfView : _targetFov;
                _baseInitialized = true;
            }

            float lerpFactor = 1f - Mathf.Exp(-Mathf.Max(1f, _activeSpeed) * dt);
            _basePos = Vector3.Lerp(_basePos, _targetPos, lerpFactor);

            _currentRollDeg = Mathf.Lerp(_currentRollDeg, _targetRollDeg, lerpFactor);
            Vector3 lookDir = _targetLook - _basePos;
            if (lookDir.sqrMagnitude > 1e-6f)
            {
                Quaternion lookRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, _currentRollDeg);
                _baseRot = Quaternion.Slerp(_baseRot, lookRot, lerpFactor);
            }

            StepRecoilSpring(dt);

            if (_fovPunchDeg > 0.001f || _fovPunchDeg < -0.001f)
            {
                float punchDecay = 1f - Mathf.Exp(-10.5f * dt);
                _fovPunchDeg = Mathf.Lerp(_fovPunchDeg, 0f, punchDecay);
                if (Mathf.Abs(_fovPunchDeg) < 0.01f) _fovPunchDeg = 0f;
            }

            transform.position = _basePos + _recoilOffset;
            transform.rotation = _baseRot * Quaternion.Euler(_pitchKickDeg, 0f, 0f);

            if (_cam != null)
            {
                _baseFov = Mathf.Lerp(_baseFov, _targetFov, lerpFactor);
                _cam.fieldOfView = Mathf.Clamp(_baseFov + _fovPunchDeg, 22f, 78f);
            }
        }

        private void StepRecoilSpring(float dt)
        {
            bool hasLinear = _recoilOffset.sqrMagnitude > 1e-8f || _recoilVel.sqrMagnitude > 1e-8f;
            bool hasPitch = Mathf.Abs(_pitchKickDeg) > 1e-4f || Mathf.Abs(_pitchKickVel) > 1e-4f;
            if (!hasLinear && !hasPitch)
            {
                _recoilOffset = Vector3.zero;
                _recoilVel = Vector3.zero;
                _pitchKickDeg = 0f;
                _pitchKickVel = 0f;
                return;
            }

            int subSteps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.004f), 1, 12);
            float h = dt / subSteps;
            float k = _recoilOmega * _recoilOmega;
            float c = 2f * _recoilZeta * _recoilOmega;

            for (int i = 0; i < subSteps; i++)
            {
                Vector3 acc = -k * _recoilOffset - c * _recoilVel;
                _recoilVel += acc * h;
                _recoilOffset += _recoilVel * h;

                float pitchAcc = -k * _pitchKickDeg - c * _pitchKickVel;
                _pitchKickVel += pitchAcc * h;
                _pitchKickDeg += _pitchKickVel * h;
            }

            if (_recoilOffset.sqrMagnitude > 0.65f * 0.65f)
                _recoilOffset = _recoilOffset.normalized * 0.65f;
            _pitchKickDeg = Mathf.Clamp(_pitchKickDeg, -6.5f, 6.5f);
        }

        private void ResetSpringState()
        {
            _recoilOffset = Vector3.zero;
            _recoilVel = Vector3.zero;
            _pitchKickDeg = 0f;
            _pitchKickVel = 0f;
            _fovPunchDeg = 0f;
        }

        public void FocusOverview()
        {
            _strikeModeActive = false;
            _targetPos = overviewPosition;
            _targetLook = overviewLookAt;
            _targetFov = overviewFov;
            _targetRollDeg = 0f;
            _activeSpeed = smoothSpeed;
        }

        public void SetCinematicPose(Vector3 pos, Vector3 lookAt, float fov, float rollDeg, float speed = 9.5f, bool snapImmediate = false)
        {
            _strikeModeActive = false;
            _targetPos = pos;
            _targetLook = lookAt;
            _targetFov = Mathf.Clamp(fov, 24f, 75f);
            _targetRollDeg = rollDeg;
            _activeSpeed = speed;

            if (snapImmediate)
            {
                ResetSpringState();
                _basePos = _targetPos;
                _baseFov = _targetFov;
                _currentRollDeg = _targetRollDeg;
                Vector3 dir = _targetLook - _basePos;
                if (dir.sqrMagnitude > 1e-6f)
                    _baseRot = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, _currentRollDeg);
                _baseInitialized = true;

                transform.position = _basePos;
                transform.rotation = _baseRot;
                if (_cam == null) _cam = GetComponent<Camera>();
                if (_cam != null) _cam.fieldOfView = _baseFov;
            }
        }

        /// <summary>
        /// HSR-grade dynamic skill aim framing reacting to target archetype and Temper charge state.
        /// </summary>
        public void FocusSkillAim(CombatUnitRuntime actor, CombatUnitRuntime target, SkillTargetType targetType, bool isTemperCharged)
        {
            if (actor == null || actor.InstanceRoot == null)
            {
                FocusOverview();
                return;
            }

            _strikeModeActive = false;
            Vector3 actorPos = actor.InstanceRoot.transform.position;

            if (targetType == SkillTargetType.Self || targetType == SkillTargetType.SingleAlly || targetType == SkillTargetType.AllAllies)
            {
                // Heroic front-3/4 HSR Harmony/Abundance portrait framing
                Vector3 fwd = actor.InstanceRoot.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                else fwd.Normalize();

                Vector3 heroRight = Vector3.Cross(Vector3.up, fwd);
                if (heroRight.sqrMagnitude < 1e-4f) heroRight = Vector3.right;
                else heroRight.Normalize();

                _targetPos = actorPos + fwd * 2.85f + heroRight * 1.05f + Vector3.up * 1.52f;
                Vector3 portraitCenter = actorPos + Vector3.up * 1.34f;
                if (targetType == SkillTargetType.SingleAlly && target != null && target != actor && target.InstanceRoot != null)
                {
                    portraitCenter = Vector3.Lerp(portraitCenter, target.InstanceRoot.transform.position + Vector3.up * 1.25f, 0.24f);
                }
                _targetLook = portraitCenter;
                _targetFov = 40f;
                _targetRollDeg = 0.8f;
                _activeSpeed = 8.4f;
                return;
            }

            Vector3 focusPos = target != null && target.InstanceRoot != null
                ? target.InstanceRoot.transform.position + Vector3.up * 1.42f
                : overviewLookAt;

            Vector3 planarDiff = focusPos - actorPos;
            planarDiff.y = 0f;
            Vector3 dir = planarDiff.sqrMagnitude > 1e-4f ? planarDiff.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            if (targetType == SkillTargetType.AllEnemies)
            {
                // Elevated sweeping hero flank framing the entire enemy formation
                _targetPos = actorPos - dir * 4.2f + right * 1.65f + Vector3.up * 1.85f;
                _targetLook = Vector3.Lerp(actorPos + Vector3.up * 1.32f, focusPos, 0.76f);
                _targetFov = isTemperCharged ? 48.5f : 50f;
                _targetRollDeg = isTemperCharged ? -2.2f : -1.5f;
                _activeSpeed = 8.0f;
            }
            else
            {
                // SingleEnemy: Dramatic HSR low-angle over-the-shoulder past hero's shoulder & weapon toward Boss
                _targetPos = actorPos - dir * 3.1f + right * 1.15f + Vector3.up * 1.48f;
                _targetLook = Vector3.Lerp(actorPos + right * 0.22f + Vector3.up * 1.38f, focusPos, 0.78f);
                _targetFov = isTemperCharged ? 40f : 43f;
                _targetRollDeg = isTemperCharged ? -3.5f : -2.2f;
                _activeSpeed = isTemperCharged ? 9.5f : 8.2f;
            }
        }

        /// <summary>
        /// Low dynamic side-flank strike camera tracking the clash midpoint and arming crisp 44->52 deg contact FOV punch.
        /// </summary>
        public void FocusAttackStrike(Vector3 casterPos, Vector3 targetPos, bool isHeavyOrTemper)
        {
            Vector3 planarDiff = targetPos - casterPos;
            planarDiff.y = 0f;
            Vector3 dir = planarDiff.sqrMagnitude > 1e-4f ? planarDiff.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            Vector3 strikeMid = Vector3.Lerp(casterPos, targetPos, 0.56f);
            float flankOffset = isHeavyOrTemper ? 2.85f : 3.15f;
            float backOffset = isHeavyOrTemper ? 1.35f : 1.55f;
            float camHeight = isHeavyOrTemper ? 1.18f : 1.34f;

            _targetPos = strikeMid - dir * backOffset + right * flankOffset + Vector3.up * camHeight;
            _targetLook = strikeMid + Vector3.up * 1.28f;
            _targetFov = 44f;
            _targetRollDeg = isHeavyOrTemper ? -3.2f : -1.8f;
            _activeSpeed = isHeavyOrTemper ? 12.0f : 10.5f;
            _strikeModeActive = true;
        }

        public void FocusOverShoulder(CombatUnitRuntime actor, CombatUnitRuntime enemyFocus)
        {
            FocusSkillAim(actor, enemyFocus, SkillTargetType.SingleEnemy, isTemperCharged: false);
        }

        public async Awaitable PlayUltimateCutInAsync(CombatUnitRuntime caster, CombatUnitRuntime target, CancellationToken ct)
        {
            if (caster == null || caster.Visuals == null || caster.InstanceRoot == null) return;

            Transform head = caster.Visuals.GetSocket(SocketType.HeadAura);
            Vector3 headPos = head.position;
            Vector3 forward = caster.InstanceRoot.transform.forward;
            Vector3 right = caster.InstanceRoot.transform.right;

            SetCinematicPose(headPos + forward * 2.2f + right * 0.72f + Vector3.up * 0.12f, headPos, 38f, -5f, 11f);
            await Awaitable.WaitForSecondsAsync(0.60f, ct);

            Vector3 impactCenter = target != null && target.InstanceRoot != null
                ? target.InstanceRoot.transform.position + Vector3.up * 1.3f
                : overviewLookAt;
            SetCinematicPose(impactCenter - forward * 5.2f + right * 2.8f + Vector3.up * 2.6f, impactCenter, 54f, 0f, 9f);
            await Awaitable.WaitForSecondsAsync(0.40f, ct);
        }

        /// <summary>
        /// Damped harmonic spring recoil along impactWorldDir with subtle pitch kick and contact FOV punch.
        /// </summary>
        public void TriggerDirectionalRecoil(Vector3 impactWorldDir, float amplitude = 0.24f, float duration = 0.22f)
        {
            float clampedAmp = Mathf.Clamp(amplitude, 0.02f, 0.60f);
            float clampedDur = Mathf.Clamp(duration, 0.08f, 0.55f);

            Vector3 dir = impactWorldDir.sqrMagnitude > 1e-4f
                ? impactWorldDir.normalized
                : -transform.forward;

            // Tune natural angular frequency so ~1.5 damped spring cycles settle cleanly within duration
            _recoilOmega = Mathf.Clamp(9.2f / clampedDur, 22f, 65f);
            _recoilZeta = 0.44f;

            // Velocity impulse sized so underdamped peak excursion matches amplitude cleanly
            _recoilVel += dir * (clampedAmp * _recoilOmega * 1.72f);

            // Subtle upward/nod pitch kick proportionate to hit weight
            _pitchKickVel += -clampedAmp * 11.5f * _recoilOmega * 0.55f;

            // Crisp contact FOV punch: 44->52 deg (+8 deg) in active strike mode, scaled cleanly otherwise
            float desiredPunch = _strikeModeActive
                ? Mathf.Lerp(5.5f, 8.0f, Mathf.Clamp01(clampedAmp / 0.22f))
                : Mathf.Clamp(clampedAmp * 14f, 0f, 6.0f);
            _fovPunchDeg = Mathf.Max(_fovPunchDeg, desiredPunch);
        }

        /// <summary>
        /// Backwards-compatible shake entry point routed through the damped harmonic spring recoil rig.
        /// </summary>
        public void TriggerShake(float intensity, float duration)
        {
            _shakePolarity = -_shakePolarity;
            Vector3 dir = (-transform.forward * 0.65f + transform.right * (0.55f * _shakePolarity) - transform.up * 0.22f);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
            TriggerDirectionalRecoil(dir.normalized, Mathf.Clamp(intensity, 0.03f, 0.55f), Mathf.Clamp(duration, 0.10f, 0.50f));
        }
    }
}
