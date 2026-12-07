using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Milestone 3A + Ultimate/Pull Ritual Environment Controller.
    /// Gently animates floating High-Blue crystal braziers & distant sky-islets,
    /// drives temporary Ultimate "Decree Domain" sky/light dimming, and pulses the Meridian Gate keystone.
    /// </summary>
    public class SkyArenaAtmosphereController : MonoBehaviour
    {
        private static readonly int PropDomainDim = Shader.PropertyToID("_DomainDim");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Light mainSunLight;
        [SerializeField] private Material skyboxMaterial;
        [SerializeField] private Material cloudSeaMaterial;
        [SerializeField] private Renderer gateKeystoneRenderer;
        [SerializeField] private List<Transform> floatingObjects = new List<Transform>();

        private readonly List<Vector3> _basePositions = new List<Vector3>();
        private float _baseSunIntensity = 1.35f;
        private Color _baseSunColor = new Color(1.0f, 0.96f, 0.88f);
        private float _currentDim;
        private Material _keystoneMatInstance;
        private Color _defaultKeystoneColor = new Color(0.28f, 1.85f, 2.55f, 1f);

        public void Configure(
            Light sun,
            Material skyMat,
            Material cloudMat,
            Renderer keystoneRenderer,
            List<Transform> floaters)
        {
            if (gateKeystoneRenderer != keystoneRenderer && _keystoneMatInstance != null)
            {
                if (Application.isPlaying) Destroy(_keystoneMatInstance);
                else DestroyImmediate(_keystoneMatInstance);
                _keystoneMatInstance = null;
            }
            mainSunLight = sun;
            skyboxMaterial = skyMat;
            cloudSeaMaterial = cloudMat;
            gateKeystoneRenderer = keystoneRenderer;
            floatingObjects = floaters ?? new List<Transform>();
            CacheBaseState();
        }

        private void Awake()
        {
            CacheBaseState();
            SetDecreeDomainDim(0f);
            ResetKeystoneColor();
        }

        private void OnDestroy()
        {
            // Always restore shared skybox/cloud/keystone materials to clean daylight on exit!
            SetDecreeDomainDim(0f);
            if (_keystoneMatInstance != null)
            {
                if (Application.isPlaying) Destroy(_keystoneMatInstance);
                else DestroyImmediate(_keystoneMatInstance);
                _keystoneMatInstance = null;
            }
            else
            {
                ResetKeystoneColor();
            }
        }

        private void CacheBaseState()
        {
            if (mainSunLight != null)
            {
                _baseSunIntensity = mainSunLight.intensity > 0.05f ? mainSunLight.intensity : 1.35f;
                _baseSunColor = mainSunLight.color;
            }

            _basePositions.Clear();
            if (floatingObjects != null)
            {
                foreach (Transform t in floatingObjects)
                    _basePositions.Add(t != null ? t.localPosition : Vector3.zero);
            }

            if (Application.isPlaying && gateKeystoneRenderer != null && _keystoneMatInstance == null)
                _keystoneMatInstance = gateKeystoneRenderer.material;
        }

        private void Update()
        {
            if (floatingObjects == null) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < floatingObjects.Count && i < _basePositions.Count; i++)
            {
                Transform tr = floatingObjects[i];
                if (tr == null) continue;
                float bob = Mathf.Sin(t * (1.15f + (i % 3) * 0.25f) + i * 1.4f) * 0.18f;
                tr.localPosition = _basePositions[i] + Vector3.up * bob;
                tr.Rotate(0f, (i % 2 == 0 ? 12f : -10f) * Time.unscaledDeltaTime, 0f, Space.Self);
            }
        }

        /// <summary>
        /// Smoothly transitions the High-Blue Sky Sanctuary into a dramatic midnight-indigo "Decree Domain"
        /// during Kael's 5-Star Ultimate (or the Meridian Gate Pull Ritual), then restores clean daylight!
        /// </summary>
        public void SetDecreeDomainDim(float dim01)
        {
            _currentDim = Mathf.Clamp01(dim01);

            if (skyboxMaterial != null && skyboxMaterial.HasProperty(PropDomainDim))
                skyboxMaterial.SetFloat(PropDomainDim, _currentDim);

            if (cloudSeaMaterial != null && cloudSeaMaterial.HasProperty(PropDomainDim))
                cloudSeaMaterial.SetFloat(PropDomainDim, _currentDim);

            if (mainSunLight != null)
            {
                mainSunLight.intensity = Mathf.Lerp(_baseSunIntensity, _baseSunIntensity * 0.42f, _currentDim);
                mainSunLight.color = Color.Lerp(_baseSunColor, new Color(0.68f, 0.72f, 1.0f), _currentDim);
            }
        }

        public void SetKeystoneColor(Color hdrColor)
        {
            Material targetMat = Application.isPlaying && _keystoneMatInstance != null
                ? _keystoneMatInstance
                : (gateKeystoneRenderer != null ? gateKeystoneRenderer.sharedMaterial : null);
            if (targetMat == null) return;
            if (targetMat.HasProperty(PropBaseColor)) targetMat.SetColor(PropBaseColor, hdrColor);
            if (targetMat.HasProperty(PropEmissionColor)) targetMat.SetColor(PropEmissionColor, hdrColor);
        }

        public void ResetKeystoneColor() => SetKeystoneColor(_defaultKeystoneColor);

        public Vector3 GetMeridianGateCenter()
        {
            if (gateKeystoneRenderer != null)
            {
                Vector3 bc = gateKeystoneRenderer.bounds.center;
                if (bc.sqrMagnitude > 0.25f) return bc;
            }
            return new Vector3(0f, 5.4f, 7.2f);
        }
    }
}
