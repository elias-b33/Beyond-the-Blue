using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Track 1 AAA Environment Atmosphere Controller.
    /// Drives global High-Blue <-> Decree Domain transitions (_BTB_DomainDim across sky, 3D clouds,
    /// dual cloud sea, god rays, aerial perspective & sun), gently animates floating braziers/islets/keystone,
    /// and shifts the Meridian Gate Keystone crystal core color cleanly during Ultimates & 5-Star Pull Rituals.
    /// </summary>
    public class SkyArenaAtmosphereController : MonoBehaviour
    {
        private static readonly int PropDomainDim = Shader.PropertyToID("_DomainDim");
        private static readonly int PropGlobalDomainDim = Shader.PropertyToID("_BTB_DomainDim");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Light mainSunLight;
        [SerializeField] private Material skyboxMaterial;
        [SerializeField] private Material cloudSeaMaterial;
        [SerializeField] private List<Material> extraDimMaterials = new List<Material>();
        [SerializeField] private Renderer gateKeystoneRenderer;
        [SerializeField] private List<Transform> floatingObjects = new List<Transform>();

        private readonly List<Vector3> _basePositions = new List<Vector3>();
        private float _baseSunIntensity = 1.38f;
        private Color _baseSunColor = new Color(1.0f, 0.96f, 0.87f);
        private Color _baseAmbientSky = new Color(0.42f, 0.68f, 0.98f);
        private Color _baseAmbientEquator = new Color(0.66f, 0.78f, 0.94f);
        private Color _baseAmbientGround = new Color(0.30f, 0.40f, 0.60f);
        private float _currentDim;
        private Material _keystoneCoreMatInstance;
        private Color _defaultKeystoneColor = new Color(0.32f, 1.95f, 2.75f, 1f);

        public void Configure(
            Light sun,
            Material skyMat,
            Material cloudMat,
            Renderer keystoneRenderer,
            List<Transform> floaters,
            List<Material> additionalDimMaterials = null)
        {
            if (gateKeystoneRenderer != keystoneRenderer && _keystoneCoreMatInstance != null)
            {
                if (Application.isPlaying) Destroy(_keystoneCoreMatInstance);
                else DestroyImmediate(_keystoneCoreMatInstance);
                _keystoneCoreMatInstance = null;
            }
            mainSunLight = sun;
            skyboxMaterial = skyMat;
            cloudSeaMaterial = cloudMat;
            extraDimMaterials = additionalDimMaterials ?? new List<Material>();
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
            // Always restore shared skybox/cloud/global atmosphere & keystone material to clean daylight on exit!
            SetDecreeDomainDim(0f);
            if (_keystoneCoreMatInstance != null)
            {
                if (Application.isPlaying) Destroy(_keystoneCoreMatInstance);
                else DestroyImmediate(_keystoneCoreMatInstance);
                _keystoneCoreMatInstance = null;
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
                _baseSunIntensity = mainSunLight.intensity > 0.05f ? mainSunLight.intensity : 1.38f;
                _baseSunColor = mainSunLight.color;
            }
            _baseAmbientSky = RenderSettings.ambientSkyColor;
            _baseAmbientEquator = RenderSettings.ambientEquatorColor;
            _baseAmbientGround = RenderSettings.ambientGroundColor;

            _basePositions.Clear();
            if (floatingObjects != null)
            {
                foreach (Transform t in floatingObjects)
                    _basePositions.Add(t != null ? t.localPosition : Vector3.zero);
            }

            if (Application.isPlaying && gateKeystoneRenderer != null && _keystoneCoreMatInstance == null)
            {
                // Instance only material slot 0 (Crystal Core) so slot 1 (Gold Gimbal Rings) stays shared gold!
                Material[] mats = gateKeystoneRenderer.materials;
                if (mats != null && mats.Length > 0)
                    _keystoneCoreMatInstance = mats[0];
            }
        }

        private void Update()
        {
            if (floatingObjects == null) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < floatingObjects.Count && i < _basePositions.Count; i++)
            {
                Transform tr = floatingObjects[i];
                if (tr == null) continue;
                float bob = Mathf.Sin(t * (1.10f + (i % 3) * 0.22f) + i * 1.4f) * 0.16f;
                tr.localPosition = _basePositions[i] + Vector3.up * bob;
                // Distant islands shouldn't spin wildly — spin only compact crystals & braziers (dist < 16m)!
                if (_basePositions[i].sqrMagnitude < 256f)
                    tr.Rotate(0f, (i % 2 == 0 ? 14f : -11f) * Time.unscaledDeltaTime, 0f, Space.Self);
            }
        }

        /// <summary>
        /// Smoothly transitions the High-Blue Sky Sanctuary into a dramatic midnight-indigo "Decree Domain"
        /// across sky dome, 3D horizon clouds, dual cloud sea, god rays, and atmospheric perspective!
        /// </summary>
        public void SetDecreeDomainDim(float dim01)
        {
            _currentDim = Mathf.Clamp01(dim01);

            Shader.SetGlobalFloat(PropGlobalDomainDim, _currentDim);

            if (skyboxMaterial != null && skyboxMaterial.HasProperty(PropDomainDim))
                skyboxMaterial.SetFloat(PropDomainDim, _currentDim);

            if (cloudSeaMaterial != null && cloudSeaMaterial.HasProperty(PropDomainDim))
                cloudSeaMaterial.SetFloat(PropDomainDim, _currentDim);

            if (extraDimMaterials != null)
            {
                for (int i = 0; i < extraDimMaterials.Count; i++)
                {
                    Material m = extraDimMaterials[i];
                    if (m != null && m.HasProperty(PropDomainDim))
                        m.SetFloat(PropDomainDim, _currentDim);
                }
            }

            if (mainSunLight != null)
            {
                mainSunLight.intensity = Mathf.Lerp(_baseSunIntensity, _baseSunIntensity * 0.28f, _currentDim);
                mainSunLight.color = Color.Lerp(_baseSunColor, new Color(0.54f, 0.62f, 1.0f), _currentDim);
            }

            // Plunge foreground stone & trees into dramatic royal midnight twilight during Decree Domain!
            RenderSettings.ambientSkyColor = Color.Lerp(_baseAmbientSky, new Color(0.14f, 0.18f, 0.44f), _currentDim);
            RenderSettings.ambientEquatorColor = Color.Lerp(_baseAmbientEquator, new Color(0.20f, 0.17f, 0.36f), _currentDim);
            RenderSettings.ambientGroundColor = Color.Lerp(_baseAmbientGround, new Color(0.08f, 0.09f, 0.20f), _currentDim);
        }

        public void SetKeystoneColor(Color hdrColor)
        {
            Material targetMat = null;
            if (Application.isPlaying && _keystoneCoreMatInstance != null)
            {
                targetMat = _keystoneCoreMatInstance;
            }
            else if (gateKeystoneRenderer != null)
            {
                Material[] shared = gateKeystoneRenderer.sharedMaterials;
                if (shared != null && shared.Length > 0) targetMat = shared[0];
            }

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
            return new Vector3(0f, 4.95f, 7.6f);
        }
    }
}
