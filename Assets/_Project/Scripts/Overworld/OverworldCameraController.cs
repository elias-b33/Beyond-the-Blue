using BeyondTheBlue.Combat;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Genshin / Wuthering Waves style third-person overworld orbit camera.
    /// Supports New Input System RMB/MMB drag orbit, Q/E key orbit (suppressible when interacting),
    /// mouse scroll zoom, SphereCastAll collision avoidance (skipping target hierarchy, Ignore Raycast layer,
    /// and triggers), and clean handoff with sibling BattleCameraController.
    /// </summary>
    public class OverworldCameraController : MonoBehaviour
    {
        [Header("Target & Framing")]
        [SerializeField] private Transform followTarget;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.52f, 0f);
        [SerializeField] private float defaultDistance = 5.4f;
        [SerializeField] private float minDistance = 2.6f;
        [SerializeField] private float maxDistance = 9.5f;
        [SerializeField] private float overworldFov = 56f;

        [Header("Orbit Controls")]
        [SerializeField] private float mouseSensitivityX = 0.22f;
        [SerializeField] private float mouseSensitivityY = 0.16f;
        [SerializeField] private float keyOrbitSpeedDeg = 105f;
        [SerializeField] private float defaultPitchDeg = 16f;
        [SerializeField] private float minPitchDeg = -14f;
        [SerializeField] private float maxPitchDeg = 62f;
        [SerializeField] private float zoomStep = 0.85f;
        [SerializeField] private float rotationSmoothSpeed = 14f;
        [SerializeField] private float positionSmoothSpeed = 12f;
        [SerializeField] private float distanceSmoothSpeed = 12f;

        [Header("Collision Avoidance")]
        [SerializeField] private float collisionRadius = 0.28f;
        [SerializeField] private float collisionBuffer = 0.18f;
        [SerializeField] private float minCollisionDistance = 0.85f;
        [SerializeField] private LayerMask collisionMask = ~0;

        [Header("Movement Kinesthetics")]
        [SerializeField] private float sprintFov = 62.5f;
        [SerializeField] private float sprintPullBack = 0.42f;
        [SerializeField] private float sprintTurnLookAhead = 0.38f;
        [SerializeField] private float movementFeelSmoothSpeed = 7.5f;

        private const int IgnoreRaycastLayer = 2;

        private Camera _cam;
        private BattleCameraController _battleCamera;

        private float _targetYaw;
        private float _targetPitch = 16f;
        private float _currentYaw;
        private float _currentPitch = 16f;
        private float _targetDistance = 5.4f;
        private float _desiredDistance = 5.4f;
        private float _currentDistance = 5.4f;
        private Vector3 _smoothedPivot;
        private bool _hasInitializedPivot;
        private bool _isOrbitDragging;

        // Smooth sprint FOV, pull-back, and turn shoulder look-ahead state
        private float _feelSpeed01;
        private bool _feelIsSprinting;
        private float _feelTurnRateDegPerSec;
        private float _currentFov = 56f;
        private float _currentSprintPullBack;
        private float _currentShoulderLookAhead;

        public float Yaw => _currentYaw;
        public float Pitch => _currentPitch;
        public Vector3 PlanarForward => Quaternion.Euler(0f, _currentYaw, 0f) * Vector3.forward;
        public Vector3 PlanarRight => Quaternion.Euler(0f, _currentYaw, 0f) * Vector3.right;
        public bool SuppressKeyOrbitE { get; set; }

        private void Awake()
        {
            CacheSiblings();
            _targetPitch = Mathf.Clamp(defaultPitchDeg, minPitchDeg, maxPitchDeg);
            _currentPitch = _targetPitch;
            _targetDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            _desiredDistance = _targetDistance;
            _currentDistance = _targetDistance;
            _currentFov = overworldFov;

            if (followTarget != null)
            {
                _targetYaw = followTarget.eulerAngles.y;
                _currentYaw = _targetYaw;
                _smoothedPivot = followTarget.position + pivotOffset;
                _hasInitializedPivot = true;
            }
        }

        private void CacheSiblings()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            if (_battleCamera == null) _battleCamera = GetComponent<BattleCameraController>();
        }

        public void Configure(Transform target)
        {
            CacheSiblings();
            followTarget = target;
            if (followTarget != null)
            {
                if (!_hasInitializedPivot)
                {
                    _targetYaw = followTarget.eulerAngles.y;
                    _currentYaw = _targetYaw;
                }
                _smoothedPivot = followTarget.position + pivotOffset;
                _hasInitializedPivot = true;
            }
        }

        public void SetMovementFeel(float speed01, bool isSprinting, float turnRateDegPerSec)
        {
            _feelSpeed01 = Mathf.Clamp01(speed01);
            _feelIsSprinting = isSprinting;
            _feelTurnRateDegPerSec = Mathf.Clamp(turnRateDegPerSec, -540f, 540f);
        }

        private void ResetMovementFeel()
        {
            _feelSpeed01 = 0f;
            _feelIsSprinting = false;
            _feelTurnRateDegPerSec = 0f;
            _currentFov = overworldFov;
            _currentSprintPullBack = 0f;
            _currentShoulderLookAhead = 0f;
        }

        public void SetActive(bool active, bool snapImmediate = false, float? yawOverride = null, float? pitchOverride = null)
        {
            CacheSiblings();

            if (yawOverride.HasValue)
            {
                _targetYaw = yawOverride.Value;
                if (snapImmediate) _currentYaw = _targetYaw;
            }

            if (pitchOverride.HasValue)
            {
                _targetPitch = Mathf.Clamp(pitchOverride.Value, minPitchDeg, maxPitchDeg);
                if (snapImmediate) _currentPitch = _targetPitch;
            }

            if (active)
            {
                if (_battleCamera != null)
                    _battleCamera.enabled = false;

                enabled = true;

                if (followTarget != null && (!_hasInitializedPivot || snapImmediate))
                {
                    _smoothedPivot = followTarget.position + pivotOffset;
                    _hasInitializedPivot = true;
                }

                if (snapImmediate)
                {
                    ResetMovementFeel();
                    _currentYaw = _targetYaw;
                    _currentPitch = Mathf.Clamp(_targetPitch, minPitchDeg, maxPitchDeg);
                    _desiredDistance = Mathf.Clamp(_targetDistance, minDistance, maxDistance);
                    ApplyCameraTransform(immediateCollision: true);
                    if (_cam != null)
                        _cam.fieldOfView = overworldFov;
                }
            }
            else
            {
                _isOrbitDragging = false;
                ResetMovementFeel();
                enabled = false;

                if (_battleCamera != null)
                    _battleCamera.enabled = true;
            }
        }

        public void SnapBehindTarget()
        {
            CacheSiblings();
            if (followTarget == null) return;

            ResetMovementFeel();
            _targetYaw = followTarget.eulerAngles.y;
            _currentYaw = _targetYaw;
            _targetPitch = Mathf.Clamp(defaultPitchDeg, minPitchDeg, maxPitchDeg);
            _currentPitch = _targetPitch;
            _targetDistance = Mathf.Clamp(_targetDistance, minDistance, maxDistance);
            _desiredDistance = _targetDistance;
            _smoothedPivot = followTarget.position + pivotOffset;
            _hasInitializedPivot = true;

            ApplyCameraTransform(immediateCollision: true);
            if (_cam != null)
                _cam.fieldOfView = overworldFov;
        }

        public void SetPoseForPreview(Vector3 pivotPos, float yawDeg, float pitchDeg, float dist)
        {
            CacheSiblings();
            ResetMovementFeel();
            _smoothedPivot = pivotPos;
            _hasInitializedPivot = true;
            _targetYaw = yawDeg;
            _currentYaw = yawDeg;
            _targetPitch = Mathf.Clamp(pitchDeg, -80f, 80f);
            _currentPitch = _targetPitch;
            float clampedDist = Mathf.Max(0.5f, dist);
            _targetDistance = clampedDist;
            _desiredDistance = clampedDist;
            _currentDistance = clampedDist;

            Quaternion orbitRot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            Vector3 backDir = orbitRot * Vector3.back;
            transform.position = _smoothedPivot + backDir * _currentDistance;
            Vector3 lookDir = _smoothedPivot - transform.position;
            if (lookDir.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

            if (_cam != null)
                _cam.fieldOfView = overworldFov;
        }

        private void LateUpdate()
        {
            if (followTarget == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            ReadOrbitInput(dt);

            float rotLerp = 1f - Mathf.Exp(-Mathf.Max(1f, rotationSmoothSpeed) * dt);
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, rotLerp);
            _currentPitch = Mathf.Lerp(_currentPitch, _targetPitch, rotLerp);

            // Smooth movement feel: 56 -> 62.5 deg sprint FOV, +0.42m sprint pull-back, gentle shoulder look-ahead on sprint turns
            float feelLerp = 1f - Mathf.Exp(-Mathf.Max(1f, movementFeelSmoothSpeed) * dt);
            float sprintWeight = _feelIsSprinting ? _feelSpeed01 : 0f;
            float targetFov = Mathf.Lerp(overworldFov, sprintFov, sprintWeight);
            _currentFov = Mathf.Lerp(_currentFov, targetFov, feelLerp);

            float targetPullBack = sprintPullBack * sprintWeight;
            _currentSprintPullBack = Mathf.Lerp(_currentSprintPullBack, targetPullBack, feelLerp);

            float turnNorm = Mathf.Clamp(_feelTurnRateDegPerSec / 160f, -1f, 1f);
            float targetShoulderOffset = turnNorm * sprintTurnLookAhead * (0.20f + 0.80f * sprintWeight) * _feelSpeed01;
            float shoulderLerp = 1f - Mathf.Exp(-6.0f * dt);
            _currentShoulderLookAhead = Mathf.Lerp(_currentShoulderLookAhead, targetShoulderOffset, shoulderLerp);

            Vector3 targetPivot = followTarget.position + pivotOffset + PlanarRight * _currentShoulderLookAhead;
            if (!_hasInitializedPivot)
            {
                _smoothedPivot = targetPivot;
                _hasInitializedPivot = true;
            }
            else
            {
                float posLerp = 1f - Mathf.Exp(-Mathf.Max(1f, positionSmoothSpeed) * dt);
                _smoothedPivot = Vector3.Lerp(_smoothedPivot, targetPivot, posLerp);
            }

            float distLerp = 1f - Mathf.Exp(-Mathf.Max(1f, distanceSmoothSpeed) * dt);
            _desiredDistance = Mathf.Lerp(_desiredDistance, _targetDistance, distLerp);

            ApplyCameraTransform(immediateCollision: false, dt: dt);

            if (_cam != null)
                _cam.fieldOfView = _currentFov;
        }

        private void ReadOrbitInput(float dt)
        {
#if ENABLE_INPUT_SYSTEM
            bool pointerOverUi = IsPointerOverUi();
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if ((mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame) && !pointerOverUi)
                    _isOrbitDragging = true;

                if (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed)
                    _isOrbitDragging = false;

                if (_isOrbitDragging || Cursor.lockState == CursorLockMode.Locked)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _targetYaw += delta.x * mouseSensitivityX;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * mouseSensitivityY, minPitchDeg, maxPitchDeg);
                }

                if (!pointerOverUi)
                {
                    float scrollNotches = mouse.scroll.ReadValue().y / 120f;
                    if (Mathf.Abs(scrollNotches) > 0.001f)
                    {
                        _targetDistance = Mathf.Clamp(_targetDistance - scrollNotches * zoomStep, minDistance, maxDistance);
                    }
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                float keyYawInput = 0f;
                if (kb.qKey.isPressed) keyYawInput -= 1f;
                if (kb.eKey.isPressed && !SuppressKeyOrbitE) keyYawInput += 1f;

                if (Mathf.Abs(keyYawInput) > 0.01f)
                    _targetYaw += keyYawInput * keyOrbitSpeedDeg * dt;
            }
#endif
        }

        private void ApplyCameraTransform(bool immediateCollision, float dt = 0.016f)
        {
            Quaternion orbitRot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            Vector3 backDir = orbitRot * Vector3.back;

            float requestedDist = Mathf.Clamp(_desiredDistance + _currentSprintPullBack, minDistance, maxDistance + sprintPullBack);
            float safeDist = ResolveCollisionDistance(_smoothedPivot, backDir, requestedDist);
            if (immediateCollision)
            {
                _currentDistance = safeDist;
            }
            else
            {
                float speed = safeDist < _currentDistance ? distanceSmoothSpeed * 2.4f : distanceSmoothSpeed;
                float t = 1f - Mathf.Exp(-Mathf.Max(1f, speed) * dt);
                _currentDistance = Mathf.Lerp(_currentDistance, safeDist, t);
            }

            Vector3 finalPos = _smoothedPivot + backDir * _currentDistance;
            transform.position = finalPos;

            Vector3 lookDir = _smoothedPivot - finalPos;
            if (lookDir.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        }

        private float ResolveCollisionDistance(Vector3 pivot, Vector3 backDir, float requestedDist)
        {
            float bestDist = requestedDist;
            RaycastHit[] hits = Physics.SphereCastAll(
                pivot,
                collisionRadius,
                backDir,
                requestedDist,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            if (hits == null || hits.Length == 0)
                return bestDist;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                Collider col = hit.collider;
                if (col == null || col.isTrigger)
                    continue;
                if (col.gameObject.layer == IgnoreRaycastLayer)
                    continue;
                if (followTarget != null && IsDescendantOf(col.transform, followTarget))
                    continue;

                float candidate = Mathf.Max(minCollisionDistance, hit.distance - collisionBuffer);
                if (candidate < bestDist)
                    bestDist = candidate;
            }

            return Mathf.Clamp(bestDist, minCollisionDistance, requestedDist);
        }

        private static bool IsDescendantOf(Transform candidate, Transform root)
        {
            if (candidate == null || root == null) return false;
            Transform t = candidate;
            while (t != null)
            {
                if (t == root) return true;
                t = t.parent;
            }
            return false;
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
