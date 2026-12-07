using UnityEngine;

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Lightweight ambient world-life motion for rotating fountain rings, celestial orrery rings,
    /// floating waypoint anchor crystals, and gently bobbing docked Sky-Skiffs.
    /// Dedicated file guarantees a permanent Unity MonoScript GUID across scene reloads and standalone builds.
    /// </summary>
    public class OverworldAmbientSpinner : MonoBehaviour
    {
        public Vector3 spinDegreesPerSecond = new Vector3(0f, 24f, 0f);
        public float bobAmplitude;
        public float bobFrequency = 0.45f;
        public float bobPhaseOffset;

        private Vector3 _baseLocalPosition;
        private bool _hasBasePosition;

        private void Awake()
        {
            _baseLocalPosition = transform.localPosition;
            _hasBasePosition = true;
        }

        private void Update()
        {
            if (spinDegreesPerSecond.sqrMagnitude > 0.0001f)
                transform.Rotate(spinDegreesPerSecond * Time.deltaTime, Space.Self);

            if (Mathf.Abs(bobAmplitude) > 0.0001f)
            {
                if (!_hasBasePosition)
                {
                    _baseLocalPosition = transform.localPosition;
                    _hasBasePosition = true;
                }

                float phase = (Time.time * bobFrequency + bobPhaseOffset) * Mathf.PI * 2f;
                float yOffset = Mathf.Sin(phase) * bobAmplitude;
                transform.localPosition = _baseLocalPosition + new Vector3(0f, yOffset, 0f);
            }
        }
    }
}
