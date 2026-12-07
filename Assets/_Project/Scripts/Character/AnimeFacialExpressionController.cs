using System;
using UnityEngine;

namespace BeyondTheBlue.Character
{
    public enum FacialMood
    {
        Neutral = 0,
        CombatFocus = 1,
        UltDecree = 2,
        HitWince = 3,
        VictorySmile = 4
    }

    /// <summary>
    /// Living anime facial expression, blink, eye-bone gaze/micro-saccade, and 0.28Hz breathing controller.
    /// Supports both pre-baked serialized blendshape indices (baked at prefab creation via BakeBlendShapeIndicesInEditor)
    /// and runtime classification for named VRM/Boss morphs + VRoid stripped target_0..40 morphs.
    /// Works seamlessly across all 4 heroes (including Soraia Kael's Left_Eye/Right_Eye bones with 0 morphs) and Boss rigs.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(75)]
    public class AnimeFacialExpressionController : MonoBehaviour
    {
        private static readonly int HashIsDead = Animator.StringToHash("IsDead");

        [Header("Face Mesh & Pre-Baked BlendShape Indices")]
        [SerializeField] private SkinnedMeshRenderer _faceRenderer;
        [SerializeField] private int _idxBlink = -1;
        [SerializeField] private int _idxBlinkLeft = -1;
        [SerializeField] private int _idxBlinkRight = -1;
        [SerializeField] private int _idxFierce = -1;
        [SerializeField] private int _idxShout = -1;
        [SerializeField] private int _idxSmile = -1;
        [SerializeField] private int _idxWince = -1;
        [SerializeField] private bool _indicesBaked;

        [Header("Eye Gaze & Breathing Tuning")]
        [SerializeField] private float _maxEyeYawDeg = 10.5f;
        [SerializeField] private float _maxEyePitchDeg = 6.5f;
        [SerializeField] private float _breathFrequencyHz = 0.28f;
        [SerializeField] private float _breathChestDegrees = 1.15f;

        private Animator _animator;
        private bool _hasIsDeadParam;
        private Transform _headBone;
        private Transform _chestBone;
        private Transform _leftEyeBone;
        private Transform _rightEyeBone;
        private Transform _gazeTarget;

        private FacialMood _currentMood = FacialMood.Neutral;
        private float _moodTimer;

        // Smooth morph weights [0..100]
        private float _wFierce;
        private float _wShout;
        private float _wSmile;
        private float _wWince;
        private float _wMoodBlinkFloor;
        private float _currentChinPitchDeg;

        // Natural randomized blink state
        private float _nextBlinkCountdown;
        private float _blinkElapsed = -1f;
        private bool _doubleBlinkPending;
        private float _currentBlinkWeight;

        // Micro-saccade & smooth gaze state
        private float _saccadeTimer;
        private float _saccadeTargetYaw;
        private float _saccadeTargetPitch;
        private float _saccadeYaw;
        private float _saccadePitch;
        private float _gazeYaw;
        private float _gazePitch;

        // Deterministic per-instance PRNG & phase offset (zero GC!)
        private uint _rngState;
        private float _breathTime;
        private float _breathPhaseOffset;

        // Cached hitstop-freeze additive offsets
        private float _lastChestPitch;
        private float _lastHeadPitch;
        private float _lastHeadRoll;

        public FacialMood CurrentMood => _currentMood;
        public int IdxBlink => _idxBlink;
        public int IdxFierce => _idxFierce;
        public int IdxShout => _idxShout;
        public int IdxSmile => _idxSmile;

        private void Awake()
        {
            ResolveBonesAndRenderer();

            uint seed = (uint)(GetHashCode() ^ name.GetHashCode() ^ 0x5A3C9E17);
            _rngState = seed != 0u ? seed : 0x9E3779B9u;
            _breathPhaseOffset = NextRandom01() * Mathf.PI * 2f;
            _nextBlinkCountdown = NextRandomRange(1.4f, 4.2f);
            _saccadeTimer = NextRandomRange(0.7f, 2.0f);

            if (!_indicesBaked && _faceRenderer != null && _faceRenderer.sharedMesh != null
                && _faceRenderer.sharedMesh.blendShapeCount > 0)
            {
                ClassifyBlendShapes(_faceRenderer, _animator);
            }
        }

        /// <summary>
        /// Called by BeyondTheBlueSetupTool at prefab creation time (or context menu in Editor)
        /// to geometrically classify both named VRM morphs and VRoid stripped target_0..40 morphs
        /// and serialize the discovered indices cleanly into the prefab asset.
        /// </summary>
        [ContextMenu("Bake BlendShape Indices In Editor")]
        public void BakeBlendShapeIndicesInEditor()
        {
            ResolveBonesAndRenderer();
            if (_faceRenderer != null && _faceRenderer.sharedMesh != null
                && _faceRenderer.sharedMesh.blendShapeCount > 0)
            {
                ClassifyBlendShapes(_faceRenderer, _animator);
                _indicesBaked = true;
            }
            else
            {
                _idxBlink = -1;
                _idxBlinkLeft = -1;
                _idxBlinkRight = -1;
                _idxFierce = -1;
                _idxShout = -1;
                _idxSmile = -1;
                _idxWince = -1;
                _indicesBaked = true;
            }

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        /// <summary>
        /// Classifies Blink, Fierce, Shout, Smile (and optional Wince/L-R Blink) morph indices
        /// via Pass 1 (named VRM/Boss morph tokens) + Pass 2 (bone-referenced geometric vertex delta analysis).
        /// </summary>
        public void ClassifyBlendShapes(SkinnedMeshRenderer smr, Animator anim)
        {
            _faceRenderer = smr;
            _idxBlink = -1;
            _idxBlinkLeft = -1;
            _idxBlinkRight = -1;
            _idxFierce = -1;
            _idxShout = -1;
            _idxSmile = -1;
            _idxWince = -1;

            if (smr == null || smr.sharedMesh == null) return;
            Mesh mesh = smr.sharedMesh;
            int count = mesh.blendShapeCount;
            if (count <= 0) return;

            // ===== PASS 1: Named VRM / Standard / Boss BlendShapes =====
            for (int i = 0; i < count; i++)
            {
                string raw = mesh.GetBlendShapeName(i);
                if (string.IsNullOrEmpty(raw)) continue;
                string n = raw.ToLowerInvariant();

                // Blink / Eye close
                if (n.Contains("blink") || (n.Contains("eye") && n.Contains("close")))
                {
                    bool isLeft = n.EndsWith("_l") || n.EndsWith(".l") || n.Contains("left");
                    bool isRight = n.EndsWith("_r") || n.EndsWith(".r") || n.Contains("right");
                    if (isLeft && _idxBlinkLeft < 0) _idxBlinkLeft = i;
                    else if (isRight && _idxBlinkRight < 0) _idxBlinkRight = i;
                    else if (!isLeft && !isRight && _idxBlink < 0) _idxBlink = i;
                }

                // Fierce / Angry
                if (_idxFierce < 0 && (n.Contains("angry") || n.Contains("fierce") || n.Contains("furrow")))
                {
                    _idxFierce = i;
                }

                // Smile / Joy / Happy
                if (_idxSmile < 0 && (n.Contains("joy") || n.Contains("happy") || n.Contains("smile") || n.Contains("fun")))
                {
                    _idxSmile = i;
                }

                // Wince / Sorrow
                if (_idxWince < 0 && (n.Contains("sorrow") || n.Contains("wince") || n.Contains("pain")))
                {
                    _idxWince = i;
                }

                // Shout / Open mouth 'A'
                if (_idxShout < 0 && (n.Contains("shout") || n.Contains("mth_a") || n.Contains("mouth_a")
                    || n.EndsWith(".a") || n.EndsWith("_a") || n == "a"))
                {
                    _idxShout = i;
                }
            }

            bool hasBlink = _idxBlink >= 0 || (_idxBlinkLeft >= 0 && _idxBlinkRight >= 0);
            if (hasBlink && _idxFierce >= 0 && _idxShout >= 0 && _idxSmile >= 0)
            {
                _indicesBaked = true;
                return;
            }

            // ===== PASS 2: Geometric Classification (VRoid stripped target_0..40 morphs) =====
            bool canReadGeometry = mesh.isReadable;
#if UNITY_EDITOR
            canReadGeometry = true;
#endif
            if (!canReadGeometry) return;

            try
            {
                Vector3[] baseVerts = mesh.vertices;
                if (baseVerts == null || baseVerts.Length == 0) return;

                Transform smrTr = smr.transform;
                Vector3 upAxis = smrTr.InverseTransformDirection(transform.up).normalized;
                Vector3 rightAxis = smrTr.InverseTransformDirection(transform.right).normalized;
                if (upAxis.sqrMagnitude < 0.5f) upAxis = Vector3.up;
                if (rightAxis.sqrMagnitude < 0.5f) rightAxis = Vector3.right;

                // Locate eye height & horizontal center in mesh-local space via LeftEye/RightEye/Head bones
                Transform le = ResolveEyeBone(anim, isLeft: true);
                Transform re = ResolveEyeBone(anim, isLeft: false);
                Transform hd = ResolveHeadBone(anim);

                float eyeHeight;
                float midRight;
                if (le != null && re != null)
                {
                    Vector3 midWS = (le.position + re.position) * 0.5f;
                    Vector3 midLS = smrTr.InverseTransformPoint(midWS);
                    eyeHeight = Vector3.Dot(midLS, upAxis);
                    midRight = Vector3.Dot(midLS, rightAxis);
                }
                else if (hd != null)
                {
                    Vector3 headLS = smrTr.InverseTransformPoint(hd.position);
                    eyeHeight = Vector3.Dot(headLS, upAxis) + 0.065f;
                    midRight = Vector3.Dot(headLS, rightAxis);
                }
                else
                {
                    float minU = float.MaxValue;
                    float maxU = float.MinValue;
                    for (int v = 0; v < baseVerts.Length; v++)
                    {
                        float u = Vector3.Dot(baseVerts[v], upAxis);
                        if (u < minU) minU = u;
                        if (u > maxU) maxU = u;
                    }
                    eyeHeight = Mathf.Lerp(minU, maxU, 0.54f);
                    midRight = 0f;
                }

                Vector3[] deltaVerts = new Vector3[baseVerts.Length];
                float bestBlinkScore = 0f;
                float bestFierceScore = 0f;
                float bestShoutScore = 0f;
                float bestSmileScore = 0f;

                int candBlink = -1;
                int candFierce = -1;
                int candShout = -1;
                int candSmile = -1;

                const float moveThreshSq = 0.0005f * 0.0005f;

                for (int i = 0; i < count; i++)
                {
                    int frameCount = mesh.GetBlendShapeFrameCount(i);
                    if (frameCount <= 0) continue;
                    mesh.GetBlendShapeFrameVertices(i, frameCount - 1, deltaVerts, null, null);

                    int moved = 0;
                    int innerMoved = 0;
                    float sumU = 0f;
                    float sumR = 0f;
                    float minR = float.MaxValue;
                    float maxR = float.MinValue;
                    float sumDeltaU = 0f;
                    float sumInnerDeltaU = 0f;
                    float maxLen = 0f;

                    for (int v = 0; v < deltaVerts.Length; v++)
                    {
                        Vector3 d = deltaVerts[v];
                        float lenSq = d.sqrMagnitude;
                        if (lenSq <= moveThreshSq) continue;

                        float len = Mathf.Sqrt(lenSq);
                        if (len > maxLen) maxLen = len;

                        Vector3 p = baseVerts[v];
                        float pu = Vector3.Dot(p, upAxis);
                        float pr = Vector3.Dot(p, rightAxis);
                        float du = Vector3.Dot(d, upAxis);

                        moved++;
                        sumU += pu;
                        sumR += pr;
                        sumDeltaU += du;
                        if (pr < minR) minR = pr;
                        if (pr > maxR) maxR = pr;

                        if (Mathf.Abs(pr - midRight) < 0.035f)
                        {
                            innerMoved++;
                            sumInnerDeltaU += du;
                        }
                    }

                    if (moved < 30) continue;

                    float avgU = sumU / moved;
                    float avgR = sumR / moved;
                    float avgDeltaU = sumDeltaU / moved;
                    float relY = avgU - eyeHeight;

                    // Reject single-sided wink/asymmetrical morphs
                    bool symmetric = (minR < midRight - 0.015f) && (maxR > midRight + 0.015f)
                        && (Mathf.Abs(avgR - midRight) < 0.014f);
                    if (!symmetric) continue;

                    // 1. Symmetric Eye Blink (right at eye height, strong downward upper-lid sweep)
                    if (!hasBlink && Mathf.Abs(relY) <= 0.018f && moved >= 180 && moved <= 980 && avgDeltaU < -0.004f)
                    {
                        float score = (-avgDeltaU) * (1f + maxLen * 12f);
                        if (score > bestBlinkScore)
                        {
                            bestBlinkScore = score;
                            candBlink = i;
                        }
                    }

                    // 2. Fierce / Angry Brows (above eyes, focused brow vertex count, downward furrow)
                    if (_idxFierce < 0 && relY >= 0.015f && relY <= 0.062f && moved >= 35 && moved <= 340 && avgDeltaU < -0.002f)
                    {
                        float innerAvg = innerMoved > 0 ? (sumInnerDeltaU / innerMoved) : avgDeltaU;
                        float score = (-avgDeltaU) + Mathf.Max(0f, -innerAvg) * 0.65f;
                        if (score > bestFierceScore)
                        {
                            bestFierceScore = score;
                            candFierce = i;
                        }
                    }

                    // 3. Mouth Zone (below eyes, focused mouth count excluding full-face presets > 980 verts)
                    if (relY <= -0.030f && relY >= -0.105f && moved >= 140 && moved <= 980)
                    {
                        if (_idxShout < 0 && avgDeltaU < -0.003f)
                        {
                            float score = (-avgDeltaU) * (0.65f + maxLen * 24f);
                            if (score > bestShoutScore)
                            {
                                bestShoutScore = score;
                                candShout = i;
                            }
                        }

                        if (_idxSmile < 0 && avgDeltaU > 0.0025f)
                        {
                            float score = avgDeltaU * (0.75f + maxLen * 16f);
                            if (score > bestSmileScore)
                            {
                                bestSmileScore = score;
                                candSmile = i;
                            }
                        }
                    }
                }

                if (!hasBlink && candBlink >= 0) _idxBlink = candBlink;
                if (_idxFierce < 0 && candFierce >= 0) _idxFierce = candFierce;
                if (_idxShout < 0 && candShout >= 0) _idxShout = candShout;
                if (_idxSmile < 0 && candSmile >= 0) _idxSmile = candSmile;
                _indicesBaked = true;
            }
            catch (Exception)
            {
                // Non-readable mesh at runtime when not pre-baked: gracefully keep name-matched or bone-only expressions
            }
        }

        public void SetExpression(FacialMood mood, float duration = 0f)
        {
            _currentMood = mood;
            _moodTimer = duration > 0f ? duration : 0f;

            // Suppress an active blink immediately when entering UltDecree so eyes lock fierce & wide!
            if (mood == FacialMood.UltDecree)
            {
                _blinkElapsed = -1f;
                _doubleBlinkPending = false;
                _currentBlinkWeight = 0f;
            }
        }

        public void SetGazeTarget(Transform target)
        {
            _gazeTarget = target;
        }

        private void LateUpdate()
        {
            float rawDt = Time.deltaTime;
            bool isDead = _hasIsDeadParam && _animator != null && _animator.GetBool(HashIsDead);

            if (rawDt <= 1e-5f)
            {
                // Hitstop / pause: re-apply frozen chest/head/eye additives so Animator does not pop facial pose!
                if (!isDead)
                {
                    ApplyBreathingAndMoodTilt(_lastChestPitch, _lastHeadPitch, _lastHeadRoll);
                    ApplyEyeGaze(_gazeYaw + _saccadeYaw, _gazePitch + _saccadePitch);
                }
                return;
            }

            float dt = Mathf.Min(rawDt, 0.033f);
            _breathTime += dt;

            if (isDead)
            {
                // Close eyes gently on KO
                _currentBlinkWeight = Mathf.MoveTowards(_currentBlinkWeight, 100f, dt * 360f);
                _wFierce = Mathf.MoveTowards(_wFierce, 0f, dt * 300f);
                _wShout = Mathf.MoveTowards(_wShout, 0f, dt * 300f);
                _wSmile = Mathf.MoveTowards(_wSmile, 0f, dt * 300f);
                _wWince = Mathf.MoveTowards(_wWince, 0f, dt * 300f);
                PushBlendShapeWeights();
                return;
            }

            // 1. Update timed mood auto-return
            if (_moodTimer > 0f)
            {
                _moodTimer -= dt;
                if (_moodTimer <= 0f)
                {
                    _moodTimer = 0f;
                    _currentMood = FacialMood.Neutral;
                }
            }

            // 2. Update randomized anime eye-blink (suppressed during UltDecree!)
            UpdateBlink(dt);

            // 3. Smoothly blend expression weights & mood chin tilt
            UpdateMoodBlend(dt);
            PushBlendShapeWeights();

            // 4. Subtle 0.28Hz additive breathing + counter-tilt + mood chin pitch
            float omega = Mathf.PI * 2f * _breathFrequencyHz;
            float breath = Mathf.Sin(_breathTime * omega + _breathPhaseOffset);
            float slowSway = Mathf.Sin(_breathTime * (omega * 0.5f) + _breathPhaseOffset * 1.37f);

            _lastChestPitch = -breath * _breathChestDegrees;
            _lastHeadPitch = breath * (_breathChestDegrees * 0.44f) + _currentChinPitchDeg;
            _lastHeadRoll = slowSway * 0.45f;
            ApplyBreathingAndMoodTilt(_lastChestPitch, _lastHeadPitch, _lastHeadRoll);

            // 5. Left_Eye & Right_Eye bone micro-saccades + gaze tracking (ALL 4 heroes including Kael!)
            UpdateEyeSaccadeAndGaze(dt);
            ApplyEyeGaze(_gazeYaw + _saccadeYaw, _gazePitch + _saccadePitch);
        }

        private void UpdateBlink(float dt)
        {
            if (_currentMood == FacialMood.UltDecree)
            {
                _blinkElapsed = -1f;
                _doubleBlinkPending = false;
                _currentBlinkWeight = Mathf.MoveTowards(_currentBlinkWeight, 0f, dt * 800f);
                return;
            }

            if (_blinkElapsed >= 0f)
            {
                _blinkElapsed += dt;
                const float closeDur = 0.052f;
                const float holdDur = 0.036f;
                const float openDur = 0.112f;
                const float totalDur = closeDur + holdDur + openDur;

                if (_blinkElapsed < closeDur)
                {
                    float t = _blinkElapsed / closeDur;
                    _currentBlinkWeight = Mathf.SmoothStep(0f, 100f, t);
                }
                else if (_blinkElapsed < closeDur + holdDur)
                {
                    _currentBlinkWeight = 100f;
                }
                else if (_blinkElapsed < totalDur)
                {
                    float t = (_blinkElapsed - closeDur - holdDur) / openDur;
                    _currentBlinkWeight = Mathf.SmoothStep(100f, 0f, t);
                }
                else
                {
                    _currentBlinkWeight = 0f;
                    _blinkElapsed = -1f;
                    if (_doubleBlinkPending)
                    {
                        _doubleBlinkPending = false;
                        _nextBlinkCountdown = 0.105f;
                    }
                    else
                    {
                        _nextBlinkCountdown = NextRandomRange(2.6f, 5.4f);
                    }
                }
            }
            else
            {
                _currentBlinkWeight = 0f;
                _nextBlinkCountdown -= dt;
                if (_nextBlinkCountdown <= 0f)
                {
                    _blinkElapsed = 0f;
                    _doubleBlinkPending = NextRandom01() < 0.18f;
                }
            }
        }

        private void UpdateMoodBlend(float dt)
        {
            float targetFierce = 0f;
            float targetShout = 0f;
            float targetSmile = 0f;
            float targetWince = 0f;
            float targetBlinkFloor = 0f;
            float targetChinDeg = 0f;

            switch (_currentMood)
            {
                case FacialMood.CombatFocus:
                    targetFierce = 68f;
                    targetShout = 10f;
                    targetChinDeg = 3.2f; // subtle resolved chin-down anime glare (+pitch around right nods down)
                    break;
                case FacialMood.UltDecree:
                    targetFierce = 92f;
                    targetShout = 56f;
                    targetChinDeg = 4.2f;
                    break;
                case FacialMood.HitWince:
                    targetFierce = 62f;
                    targetShout = 26f;
                    targetWince = 84f;
                    targetBlinkFloor = _idxWince >= 0 ? 48f : 82f;
                    targetChinDeg = -5.2f; // slight upward recoil wince
                    break;
                case FacialMood.VictorySmile:
                    targetSmile = 84f;
                    targetBlinkFloor = 14f;
                    targetChinDeg = -1.6f;
                    break;
                case FacialMood.Neutral:
                default:
                    break;
            }

            float blend = 1f - Mathf.Exp(-12f * dt);
            _wFierce = Mathf.Lerp(_wFierce, targetFierce, blend);
            _wShout = Mathf.Lerp(_wShout, targetShout, blend);
            _wSmile = Mathf.Lerp(_wSmile, targetSmile, blend);
            _wWince = Mathf.Lerp(_wWince, targetWince, blend);
            _wMoodBlinkFloor = Mathf.Lerp(_wMoodBlinkFloor, targetBlinkFloor, blend);
            _currentChinPitchDeg = Mathf.Lerp(_currentChinPitchDeg, targetChinDeg, 1f - Mathf.Exp(-9f * dt));
        }

        private void PushBlendShapeWeights()
        {
            if (_faceRenderer == null || _faceRenderer.sharedMesh == null) return;
            int count = _faceRenderer.sharedMesh.blendShapeCount;
            if (count <= 0) return;

            float finalBlink = Mathf.Clamp(Mathf.Max(_currentBlinkWeight, _wMoodBlinkFloor), 0f, 100f);

            if (_idxBlink >= 0 && _idxBlink < count)
                _faceRenderer.SetBlendShapeWeight(_idxBlink, finalBlink);
            if (_idxBlinkLeft >= 0 && _idxBlinkLeft < count && _idxBlinkLeft != _idxBlink)
                _faceRenderer.SetBlendShapeWeight(_idxBlinkLeft, finalBlink);
            if (_idxBlinkRight >= 0 && _idxBlinkRight < count && _idxBlinkRight != _idxBlink)
                _faceRenderer.SetBlendShapeWeight(_idxBlinkRight, finalBlink);

            if (_idxFierce >= 0 && _idxFierce < count)
                _faceRenderer.SetBlendShapeWeight(_idxFierce, Mathf.Clamp(_wFierce, 0f, 100f));
            if (_idxShout >= 0 && _idxShout < count)
                _faceRenderer.SetBlendShapeWeight(_idxShout, Mathf.Clamp(_wShout, 0f, 100f));
            if (_idxSmile >= 0 && _idxSmile < count)
                _faceRenderer.SetBlendShapeWeight(_idxSmile, Mathf.Clamp(_wSmile, 0f, 100f));
            if (_idxWince >= 0 && _idxWince < count && _idxWince != _idxBlink && _idxWince != _idxFierce)
                _faceRenderer.SetBlendShapeWeight(_idxWince, Mathf.Clamp(_wWince, 0f, 100f));
        }

        private void ApplyBreathingAndMoodTilt(float chestPitchDeg, float headPitchDeg, float headRollDeg)
        {
            Vector3 rootRight = transform.right;
            Vector3 rootFwd = transform.forward;

            if (_chestBone != null && Mathf.Abs(chestPitchDeg) > 0.001f)
            {
                _chestBone.rotation = Quaternion.AngleAxis(chestPitchDeg, rootRight) * _chestBone.rotation;
            }

            if (_headBone != null && (Mathf.Abs(headPitchDeg) > 0.001f || Mathf.Abs(headRollDeg) > 0.001f))
            {
                Quaternion delta = Quaternion.AngleAxis(headPitchDeg, rootRight)
                    * Quaternion.AngleAxis(headRollDeg, rootFwd);
                _headBone.rotation = delta * _headBone.rotation;
            }
        }

        private void UpdateEyeSaccadeAndGaze(float dt)
        {
            // Micro-saccades (suppressed during locked UltDecree stare for intense focus)
            _saccadeTimer -= dt;
            if (_saccadeTimer <= 0f)
            {
                if (_currentMood == FacialMood.UltDecree)
                {
                    _saccadeTargetYaw = 0f;
                    _saccadeTargetPitch = 0f;
                    _saccadeTimer = 0.5f;
                }
                else
                {
                    _saccadeTargetYaw = NextRandomRange(-2.2f, 2.2f);
                    _saccadeTargetPitch = NextRandomRange(-1.2f, 1.2f);
                    _saccadeTimer = NextRandomRange(0.95f, 2.65f);
                }
            }

            float sacEase = 1f - Mathf.Exp(-18f * dt);
            _saccadeYaw = Mathf.Lerp(_saccadeYaw, _saccadeTargetYaw, sacEase);
            _saccadePitch = Mathf.Lerp(_saccadePitch, _saccadeTargetPitch, sacEase);

            float targetYaw = 0f;
            float targetPitch = 0f;

            if (_headBone != null)
            {
                Vector3 eyeOrigin = _leftEyeBone != null && _rightEyeBone != null
                    ? (_leftEyeBone.position + _rightEyeBone.position) * 0.5f
                    : _headBone.position + transform.up * 0.07f;

                Vector3 lookTargetPos = Vector3.zero;
                bool hasTarget = false;

                if (_gazeTarget != null)
                {
                    lookTargetPos = _gazeTarget.position + Vector3.up * 1.32f;
                    hasTarget = true;
                }
                else
                {
                    Camera mainCam = Camera.main;
                    if (mainCam != null)
                    {
                        Vector3 camPos = mainCam.transform.position;
                        if ((camPos - eyeOrigin).sqrMagnitude < 196f) // within 14m (Hub / Ult close-ups)
                        {
                            lookTargetPos = camPos;
                            hasTarget = true;
                        }
                    }
                }

                if (hasTarget)
                {
                    Vector3 toTarget = lookTargetPos - eyeOrigin;
                    if (toTarget.sqrMagnitude > 0.04f)
                    {
                        toTarget.Normalize();
                        // Evaluate in character-oriented head basis so bone local roll never flips gaze!
                        Vector3 fwd = transform.forward;
                        Vector3 right = transform.right;
                        Vector3 up = transform.up;

                        float forwardDot = Vector3.Dot(toTarget, fwd);
                        if (forwardDot > 0.22f)
                        {
                            float rightDot = Vector3.Dot(toTarget, right);
                            float upDot = Vector3.Dot(toTarget, up);

                            float rawYaw = Mathf.Atan2(rightDot, forwardDot) * Mathf.Rad2Deg;
                            float rawPitch = -Mathf.Asin(Mathf.Clamp(upDot, -0.95f, 0.95f)) * Mathf.Rad2Deg;

                            targetYaw = Mathf.Clamp(rawYaw * 0.65f, -_maxEyeYawDeg, _maxEyeYawDeg);
                            targetPitch = Mathf.Clamp(rawPitch * 0.60f, -_maxEyePitchDeg, _maxEyePitchDeg);
                        }
                    }
                }
            }

            float gazeEase = 1f - Mathf.Exp(-7.5f * dt);
            _gazeYaw = Mathf.Lerp(_gazeYaw, targetYaw, gazeEase);
            _gazePitch = Mathf.Lerp(_gazePitch, targetPitch, gazeEase);
        }

        private void ApplyEyeGaze(float totalYawDeg, float totalPitchDeg)
        {
            if (_leftEyeBone == null && _rightEyeBone == null) return;

            float clampedYaw = Mathf.Clamp(totalYawDeg, -_maxEyeYawDeg, _maxEyeYawDeg);
            float clampedPitch = Mathf.Clamp(totalPitchDeg, -_maxEyePitchDeg, _maxEyePitchDeg);
            if (Mathf.Abs(clampedYaw) < 0.01f && Mathf.Abs(clampedPitch) < 0.01f) return;

            Quaternion gazeWorldDelta = Quaternion.AngleAxis(clampedYaw, transform.up)
                * Quaternion.AngleAxis(clampedPitch, transform.right);

            if (_leftEyeBone != null)
                _leftEyeBone.rotation = gazeWorldDelta * _leftEyeBone.rotation;
            if (_rightEyeBone != null)
                _rightEyeBone.rotation = gazeWorldDelta * _rightEyeBone.rotation;
        }

        private void ResolveBonesAndRenderer()
        {
            _animator = GetComponentInChildren<Animator>();
            _hasIsDeadParam = false;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                AnimatorControllerParameter[] pars = _animator.parameters;
                for (int i = 0; i < pars.Length; i++)
                {
                    if (pars[i].nameHash == HashIsDead)
                    {
                        _hasIsDeadParam = true;
                        break;
                    }
                }
            }

            _headBone = ResolveHeadBone(_animator);
            if (_animator != null && _animator.isHuman)
            {
                _chestBone = _animator.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? _animator.GetBoneTransform(HumanBodyBones.Chest);
            }
            _leftEyeBone = ResolveEyeBone(_animator, isLeft: true);
            _rightEyeBone = ResolveEyeBone(_animator, isLeft: false);

            if (_faceRenderer == null)
            {
                SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                SkinnedMeshRenderer fallback = null;
                for (int i = 0; i < smrs.Length; i++)
                {
                    SkinnedMeshRenderer s = smrs[i];
                    if (s == null || s.sharedMesh == null || s.sharedMesh.blendShapeCount <= 0) continue;
                    if (s.name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _faceRenderer = s;
                        break;
                    }
                    if (fallback == null) fallback = s;
                }
                if (_faceRenderer == null) _faceRenderer = fallback;
            }
        }

        private Transform ResolveHeadBone(Animator anim)
        {
            if (anim != null && anim.isHuman)
            {
                Transform h = anim.GetBoneTransform(HumanBodyBones.Head);
                if (h != null) return h;
            }
            return FindChildRecursive(transform, "Head");
        }

        private Transform ResolveEyeBone(Animator anim, bool isLeft)
        {
            if (anim != null && anim.isHuman)
            {
                Transform eye = anim.GetBoneTransform(isLeft ? HumanBodyBones.LeftEye : HumanBodyBones.RightEye);
                if (eye != null) return eye;
            }

            if (isLeft)
            {
                return FindChildRecursive(transform, "Left_Eye")
                    ?? FindChildRecursive(transform, "J_Adj_L_FaceEye")
                    ?? FindChildRecursive(transform, "Eye_L");
            }

            return FindChildRecursive(transform, "Right_Eye")
                ?? FindChildRecursive(transform, "J_Adj_R_FaceEye")
                ?? FindChildRecursive(transform, "Eye_R");
        }

        private static Transform FindChildRecursive(Transform parent, string targetName)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (string.Equals(c.name, targetName, StringComparison.OrdinalIgnoreCase))
                    return c;
                Transform nested = FindChildRecursive(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }

        private float NextRandom01()
        {
            // Zero-GC xorshift32
            uint x = _rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _rngState = x;
            return (x & 0x00FFFFFFu) / 16777216f;
        }

        private float NextRandomRange(float min, float max)
        {
            return min + (max - min) * NextRandom01();
        }
    }
}
