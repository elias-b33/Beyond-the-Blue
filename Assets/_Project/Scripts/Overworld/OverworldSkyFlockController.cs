using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Drives a flock of celestial Sky-Dove transforms along smooth elliptical / gentle figure-8
    /// banking spline orbits high above the High-Blue Citadel.
    /// Computes deterministic mid-flight poses immediately inside ConfigureFlock() so both
    /// EditMode GPU captures and PlayMode live exploration showcase soaring banked birds seamlessly.
    /// Dedicated file guarantees a permanent Unity MonoScript GUID across scene reloads and builds.
    /// </summary>
    public class OverworldSkyFlockController : MonoBehaviour
    {
        [Serializable]
        private struct BirdOrbitSlot
        {
            public float phaseOffset;
            public float radiusScale;
            public float speedScale;
            public float altitudeOffset;
            public float altitudeFreq;
            public float altitudePhase;
            public float lateralOffset;
            public float lateralAngle;
        }

        [Header("Orbit Spline Shape")]
        public Vector3 center = new Vector3(0f, 11.5f, -34f);
        public float radiusX = 28f;
        public float radiusZ = 22f;
        public float altitudeWave = 2.4f;
        public float orbitSpeed = 0.24f;
        public float bankStrength = 34f;
        [Range(0f, 1f)]
        public float figureEightBlend = 0.35f;

        [Header("Deterministic Preview & Flock Members")]
        public float previewTime = 0.75f;
        [SerializeField] private List<Transform> birds = new List<Transform>();
        [SerializeField] private List<BirdOrbitSlot> slots = new List<BirdOrbitSlot>();

        private float _elapsedTime;
        private bool _initialized;

        public int BirdCount => birds != null ? birds.Count : 0;

        /// <summary>
        /// Configures the sky-flock orbit parameters and member transforms, then immediately
        /// places and banks every bird deterministically (works identically in EditMode and PlayMode).
        /// </summary>
        public void ConfigureFlock(
            Vector3 center,
            float radiusX,
            float radiusZ,
            float speed,
            List<Transform> birds)
        {
            this.center = center;
            this.radiusX = Mathf.Max(2f, radiusX);
            this.radiusZ = Mathf.Max(2f, radiusZ);
            this.orbitSpeed = speed;

            this.birds = new List<Transform>();
            if (birds != null)
            {
                for (int i = 0; i < birds.Count; i++)
                {
                    if (birds[i] != null)
                        this.birds.Add(birds[i]);
                }
            }

            RebuildDeterministicSlots();
            _elapsedTime = previewTime;
            _initialized = true;
            ApplyFlockPose(_elapsedTime);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (!_initialized)
                EnsureInitialized();

            if (birds == null || birds.Count == 0)
                return;

            _elapsedTime += Time.deltaTime;
            ApplyFlockPose(_elapsedTime);
        }

        [ContextMenu("Apply Deterministic Preview Pose")]
        public void ApplyPreviewPose()
        {
            EnsureInitialized();
            ApplyFlockPose(previewTime);
        }

        /// <summary>
        /// Evaluates smooth spline positions, forward flight tangents, and physically banked
        /// wing-roll orientations for every bird at the supplied simulation time.
        /// </summary>
        public void ApplyFlockPose(float time)
        {
            if (birds == null || birds.Count == 0)
                return;

            if (slots == null || slots.Count != birds.Count)
                RebuildDeterministicSlots();

            float avgRadius = Mathf.Max(2f, (radiusX + radiusZ) * 0.5f);
            float dTheta = 0.045f * (orbitSpeed >= 0f ? 1f : -1f);
            float absDTheta = Mathf.Abs(dTheta);

            for (int i = 0; i < birds.Count; i++)
            {
                Transform bird = birds[i];
                if (bird == null) continue;

                BirdOrbitSlot slot = slots[i];
                float theta = slot.phaseOffset + time * orbitSpeed * slot.speedScale;

                Vector3 pos = EvaluateOrbitPosition(theta, slot);
                Vector3 posPrev = EvaluateOrbitPosition(theta - dTheta, slot);
                Vector3 posNext = EvaluateOrbitPosition(theta + dTheta, slot);

                Vector3 vel = (posNext - posPrev) / (2f * absDTheta);
                Vector3 forward = vel.sqrMagnitude > 1e-6f ? vel.normalized : Vector3.forward;

                // Horizontal curvature drives natural inward wing-bank into every turn
                Vector3 acc = (posNext - 2f * pos + posPrev) / (absDTheta * absDTheta);
                Vector3 velHoriz = new Vector3(vel.x, 0f, vel.z);
                Vector3 accHoriz = new Vector3(acc.x, 0f, acc.z);
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                if (right.sqrMagnitude < 1e-6f)
                    right = Vector3.right;
                else
                    right.Normalize();

                float velHorizSq = Mathf.Max(0.25f, velHoriz.sqrMagnitude);
                float signedCurvature = Vector3.Dot(accHoriz, right) / velHorizSq;
                float normalizedTurn = Mathf.Clamp(signedCurvature * avgRadius, -1.55f, 1.55f);

                // Positive signedCurvature = right turn -> lean local +Up right so right wing dips down into turn
                float bankRad = Mathf.Clamp(normalizedTurn * bankStrength, -52f, 52f) * Mathf.Deg2Rad;
                Vector3 bankedUp = (Vector3.up * Mathf.Cos(bankRad) + right * Mathf.Sin(bankRad)).normalized;

                Quaternion rot = Quaternion.LookRotation(forward, bankedUp);
                bird.SetPositionAndRotation(pos, rot);
            }
        }

        private void EnsureInitialized()
        {
            if (birds == null)
                birds = new List<Transform>();

            if (birds.Count == 0 && transform.childCount > 0)
            {
                for (int i = 0; i < transform.childCount; i++)
                    birds.Add(transform.GetChild(i));
            }

            if (slots == null || slots.Count != birds.Count)
                RebuildDeterministicSlots();

            _elapsedTime = previewTime;
            _initialized = true;
        }

        private void RebuildDeterministicSlots()
        {
            int count = birds != null ? birds.Count : 0;
            if (slots == null)
                slots = new List<BirdOrbitSlot>(count);
            else
                slots.Clear();

            if (count == 0)
                return;

            // Deterministic loose soaring echelons distributed cleanly around the full 360° sky
            float step = (Mathf.PI * 2f) / count;
            for (int i = 0; i < count; i++)
            {
                float h1 = Hash01(i * 17 + 3);
                float h2 = Hash01(i * 31 + 11);
                float h3 = Hash01(i * 47 + 23);
                float h4 = Hash01(i * 61 + 7);
                float h5 = Hash01(i * 79 + 19);

                // Subtle organic pairing/stagger around evenly distributed orbit sectors
                float phaseJitter = (h1 - 0.5f) * Mathf.Min(0.45f, step * 0.55f);
                var slot = new BirdOrbitSlot
                {
                    phaseOffset = i * step + phaseJitter,
                    radiusScale = Mathf.Lerp(0.84f, 1.16f, h2),
                    speedScale = Mathf.Lerp(0.92f, 1.08f, h3),
                    altitudeOffset = Mathf.Lerp(-1.8f, 2.2f, h4),
                    altitudeFreq = Mathf.Lerp(1.6f, 2.6f, h5),
                    altitudePhase = h2 * Mathf.PI * 2f,
                    lateralOffset = Mathf.Lerp(-2.2f, 2.2f, h3),
                    lateralAngle = h4 * Mathf.PI * 2f
                };
                slots.Add(slot);
            }
        }

        private Vector3 EvaluateOrbitPosition(float theta, in BirdOrbitSlot slot)
        {
            float rx = Mathf.Max(1.5f, radiusX * slot.radiusScale);
            float rz = Mathf.Max(1.5f, radiusZ * slot.radiusScale);
            float blend = Mathf.Clamp01(figureEightBlend);

            float x = Mathf.Cos(theta) * rx;
            float zEllipse = Mathf.Sin(theta) * rz;
            float zFigureEight = Mathf.Sin(2f * theta) * (rz * 0.64f);
            float z = Mathf.Lerp(zEllipse, zFigureEight, blend);

            // Organic soaring formation stagger + gentle thermal altitude undulation
            x += Mathf.Cos(slot.lateralAngle) * slot.lateralOffset;
            z += Mathf.Sin(slot.lateralAngle) * slot.lateralOffset;

            float y = slot.altitudeOffset
                    + Mathf.Sin(theta * slot.altitudeFreq + slot.altitudePhase) * altitudeWave;

            return center + new Vector3(x, y, z);
        }

        private static float Hash01(int seed)
        {
            uint x = (uint)(seed * 747796405 + 2891336453);
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0x00FFFFFFu) / 16777215f;
        }
    }
}
