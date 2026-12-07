using System.Threading;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Framerate-independent dynamic combat camera + 4-shot gacha Ultimate cinematic rig (FOV + Dutch roll + shake).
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
        private float _shakeIntensity;
        private float _shakeTimer;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _targetPos = overviewPosition;
            _targetLook = overviewLookAt;
            _targetFov = overviewFov;
            _activeSpeed = smoothSpeed;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 desiredPos = _targetPos;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= dt;
                if (_shakeTimer <= 0f)
                {
                    _shakeTimer = 0f;
                    _shakeIntensity = 0f;
                }
                else
                {
                    desiredPos += Random.insideUnitSphere * _shakeIntensity;
                }
            }

            float lerpFactor = 1f - Mathf.Exp(-Mathf.Max(1f, _activeSpeed) * dt);
            transform.position = Vector3.Lerp(transform.position, desiredPos, lerpFactor);

            _currentRollDeg = Mathf.Lerp(_currentRollDeg, _targetRollDeg, lerpFactor);
            Vector3 lookDir = _targetLook - transform.position;
            if (lookDir.sqrMagnitude > 1e-6f)
            {
                Quaternion lookRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, _currentRollDeg);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, lerpFactor);
            }

            if (_cam != null)
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, _targetFov, lerpFactor);
        }

        public void FocusOverview()
        {
            _targetPos = overviewPosition;
            _targetLook = overviewLookAt;
            _targetFov = overviewFov;
            _targetRollDeg = 0f;
            _activeSpeed = smoothSpeed;
        }

        public void SetCinematicPose(Vector3 pos, Vector3 lookAt, float fov, float rollDeg, float speed = 9.5f, bool snapImmediate = false)
        {
            _targetPos = pos;
            _targetLook = lookAt;
            _targetFov = Mathf.Clamp(fov, 24f, 75f);
            _targetRollDeg = rollDeg;
            _activeSpeed = speed;

            if (snapImmediate)
            {
                transform.position = _targetPos;
                _currentRollDeg = _targetRollDeg;
                Vector3 dir = _targetLook - transform.position;
                if (dir.sqrMagnitude > 1e-6f)
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, _currentRollDeg);
                if (_cam == null) _cam = GetComponent<Camera>();
                if (_cam != null) _cam.fieldOfView = _targetFov;
            }
        }

        public void FocusOverShoulder(CombatUnitRuntime actor, CombatUnitRuntime enemyFocus)
        {
            if (actor == null || actor.InstanceRoot == null)
            {
                FocusOverview();
                return;
            }

            Vector3 actorPos = actor.InstanceRoot.transform.position;
            Vector3 focusPos = enemyFocus != null && enemyFocus.InstanceRoot != null
                ? enemyFocus.InstanceRoot.transform.position + Vector3.up * 1.4f
                : overviewLookAt;

            Vector3 diff = focusPos - actorPos;
            Vector3 dir = diff.sqrMagnitude > 1e-4f ? diff.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            else right.Normalize();

            _targetPos = actorPos - dir * 4.4f + right * 1.9f + Vector3.up * 2.1f;
            _targetLook = Vector3.Lerp(actorPos + Vector3.up * 1.3f, focusPos, 0.72f);
            _targetFov = overviewFov;
            _targetRollDeg = 0f;
            _activeSpeed = smoothSpeed;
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

        public void TriggerShake(float intensity, float duration)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }
    }
}
