using System.Threading;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Framerate-independent dynamic combat camera + dramatic Out-of-Turn Ultimate Cut-In camera.
    /// </summary>
    public class BattleCameraController : MonoBehaviour
    {
        [Header("Camera Positioning")]
        [SerializeField] private Vector3 overviewPosition = new Vector3(0.3f, 3.6f, -9.2f);
        [SerializeField] private Vector3 overviewLookAt = new Vector3(0f, 1.9f, 2.2f);
        [SerializeField] private float smoothSpeed = 6.5f;

        private Vector3 _targetPos;
        private Vector3 _targetLook;
        private float _shakeIntensity;
        private float _shakeTimer;

        private void Awake()
        {
            _targetPos = overviewPosition;
            _targetLook = overviewLookAt;
        }

        private void LateUpdate()
        {
            Vector3 desiredPos = _targetPos;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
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

            float lerpFactor = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos, lerpFactor);

            Vector3 lookDir = _targetLook - transform.position;
            if (lookDir.sqrMagnitude > 1e-6f)
            {
                Quaternion lookRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, lerpFactor);
            }
        }

        public void FocusOverview()
        {
            _targetPos = overviewPosition;
            _targetLook = overviewLookAt;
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
        }

        public async Awaitable PlayUltimateCutInAsync(CombatUnitRuntime caster, CombatUnitRuntime target, CancellationToken ct)
        {
            if (caster == null || caster.Visuals == null || caster.InstanceRoot == null) return;

            Transform head = caster.Visuals.GetSocket(SocketType.HeadAura);
            Vector3 headPos = head.position;
            Vector3 forward = caster.InstanceRoot.transform.forward;
            Vector3 right = caster.InstanceRoot.transform.right;

            // Beat 1: Dramatic anime hero close-up
            _targetPos = headPos + forward * 2.1f + right * 0.65f + Vector3.up * 0.12f;
            _targetLook = headPos;
            await Awaitable.WaitForSecondsAsync(0.60f, ct);

            // Beat 2: Wide sweeping impact framing
            Vector3 impactCenter = target != null && target.InstanceRoot != null
                ? target.InstanceRoot.transform.position + Vector3.up * 1.3f
                : overviewLookAt;
            _targetPos = impactCenter - forward * 5.2f + right * 2.8f + Vector3.up * 2.6f;
            _targetLook = impactCenter;
            await Awaitable.WaitForSecondsAsync(0.40f, ct);
        }

        public void TriggerShake(float intensity, float duration)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, duration);
        }
    }
}
