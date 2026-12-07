using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Track 1 + Track 3 AAA Environment Atmosphere & Impact Post-Processing Controller.
    /// Drives global High-Blue <-> Decree Domain transitions (_BTB_DomainDim across sky, 3D clouds,
    /// dual cloud sea, god rays, aerial perspective & sun), animates floating braziers/islets/keystone,
    /// shifts Meridian Gate Keystone crystal core color, AND drives Chromatic Aberration + Lens Distortion
    /// + Exposure punch pulses during Gatebreaker impacts & 5-Star Pull Breakthroughs!
    /// </summary>
    public class SkyArenaAtmosphereController : MonoBehaviour
    {
        private static readonly int PropDomainDim = Shader.PropertyToID("_DomainDim");
        private static readonly int PropGlobalDomainDim = Shader.PropertyToID("_BTB_DomainDim");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Light mainSunLight;
        [SerializeField] private Light skyFillLight;
        [SerializeField] private Material skyboxMaterial;
        [SerializeField] private Material cloudSeaMaterial;
        [SerializeField] private List<Material> extraDimMaterials = new List<Material>();
        [SerializeField] private Renderer gateKeystoneRenderer;
        [SerializeField] private List<Transform> floatingObjects = new List<Transform>();
        [SerializeField] private Volume globalPostVolume;

        private readonly List<Vector3> _basePositions = new List<Vector3>();
        [SerializeField] private float _baseSunIntensity = 1.38f;
        [SerializeField] private float _baseFillIntensity = 0.16f;
        [SerializeField] private float _baseReflectionIntensity = 0.74f;
        [SerializeField] private Color _baseSunColor = new Color(1.00f, 0.91f, 0.78f);
        [SerializeField] private Color _baseAmbientSky = new Color(0.32f, 0.54f, 0.88f);
        [SerializeField] private Color _baseAmbientEquator = new Color(0.38f, 0.50f, 0.72f);
        [SerializeField] private Color _baseAmbientGround = new Color(0.18f, 0.26f, 0.46f);
        private float _currentDim;
        private Material _keystoneCoreMatInstance;
        private Color _defaultKeystoneColor = new Color(0.32f, 1.95f, 2.75f, 1f);

        // Track 3 Post-Processing Impact Pulse state (Chromatic Aberration + Lens Distortion + Exposure Flash + Cinematic Bokeh DoF)
        private ChromaticAberration _chromatic;
        private LensDistortion _lensDistortion;
        private ColorAdjustments _colorAdj;
        private DepthOfField _depthOfField;
        [SerializeField] private float _basePostExposure = -0.05f;
        private float _pulseElapsed;
        private float _pulseDuration;
        private float _pulsePeakChromatic;
        private float _pulsePeakLens;
        private float _pulsePeakExposure;
        private bool _pulseActive;

        public void Configure(
            Light sun,
            Material skyMat,
            Material cloudMat,
            Renderer keystoneRenderer,
            List<Transform> floaters,
            List<Material> additionalDimMaterials = null,
            Volume postVolume = null,
            Light fillLight = null)
        {
            if (gateKeystoneRenderer != keystoneRenderer && _keystoneCoreMatInstance != null)
            {
                if (Application.isPlaying) Destroy(_keystoneCoreMatInstance);
                else DestroyImmediate(_keystoneCoreMatInstance);
                _keystoneCoreMatInstance = null;
            }
            mainSunLight = sun;
            skyFillLight = fillLight;
            skyboxMaterial = skyMat;
            cloudSeaMaterial = cloudMat;
            extraDimMaterials = additionalDimMaterials ?? new List<Material>();
            gateKeystoneRenderer = keystoneRenderer;
            floatingObjects = floaters ?? new List<Transform>();
            if (postVolume != null) globalPostVolume = postVolume;
            CacheBaseState();
        }

        private void Awake()
        {
            CacheBaseState();
            SetDecreeDomainDim(0f);
            ResetKeystoneColor();
            ResetImpactPostProcess();
        }

        private void OnDestroy()
        {
            // Always restore shared skybox/cloud/global atmosphere, keystone & post-process profile cleanly!
            SetDecreeDomainDim(0f);
            ResetImpactPostProcess();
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
            if (skyFillLight != null)
            {
                _baseFillIntensity = skyFillLight.intensity > 0.02f ? skyFillLight.intensity : 0.16f;
            }
            _baseReflectionIntensity = RenderSettings.reflectionIntensity > 0.05f ? RenderSettings.reflectionIntensity : 0.74f;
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
                Material[] mats = gateKeystoneRenderer.materials;
                if (mats != null && mats.Length > 0)
                    _keystoneCoreMatInstance = mats[0];
            }

            EnsurePostVolumeCached();
        }

        private void EnsurePostVolumeCached()
        {
            if (globalPostVolume == null)
                globalPostVolume = FindAnyObjectByType<Volume>();
            if (globalPostVolume == null || globalPostVolume.sharedProfile == null) return;

            // Use the runtime profile instance in PlayMode so we NEVER mutate or corrupt the shared asset on disk!
            VolumeProfile prof = Application.isPlaying ? globalPostVolume.profile : globalPostVolume.sharedProfile;
            if (prof == null) return;

            if (!prof.TryGet(out _chromatic) && Application.isPlaying)
            {
                _chromatic = prof.Add<ChromaticAberration>(true);
                _chromatic.intensity.overrideState = true;
                _chromatic.intensity.value = 0f;
            }
            if (!prof.TryGet(out _lensDistortion) && Application.isPlaying)
            {
                _lensDistortion = prof.Add<LensDistortion>(true);
                _lensDistortion.intensity.overrideState = true;
                _lensDistortion.intensity.value = 0f;
            }
            if (prof.TryGet(out _colorAdj))
            {
                _basePostExposure = _colorAdj.postExposure.overrideState ? _colorAdj.postExposure.value : -0.05f;
            }
            if (!prof.TryGet(out _depthOfField) && Application.isPlaying)
            {
                _depthOfField = prof.Add<DepthOfField>(false);
                _depthOfField.mode.overrideState = true;
                _depthOfField.mode.value = DepthOfFieldMode.Bokeh;
                _depthOfField.focusDistance.overrideState = true;
                _depthOfField.focusDistance.value = 10f;
                _depthOfField.focalLength.overrideState = true;
                _depthOfField.focalLength.value = 50f;
                _depthOfField.aperture.overrideState = true;
                _depthOfField.aperture.value = 5.6f;
                _depthOfField.active = false;
            }
        }

        private void Update()
        {
            if (floatingObjects != null)
            {
                float t = Time.unscaledTime;
                for (int i = 0; i < floatingObjects.Count && i < _basePositions.Count; i++)
                {
                    Transform tr = floatingObjects[i];
                    if (tr == null) continue;
                    float bob = Mathf.Sin(t * (1.10f + (i % 3) * 0.22f) + i * 1.4f) * 0.16f;
                    tr.localPosition = _basePositions[i] + Vector3.up * bob;
                    if (_basePositions[i].sqrMagnitude < 256f)
                        tr.Rotate(0f, (i % 2 == 0 ? 14f : -11f) * Time.unscaledDeltaTime, 0f, Space.Self);
                }
            }

            if (_pulseActive)
            {
                _pulseElapsed += Time.unscaledDeltaTime;
                if (_pulseElapsed >= _pulseDuration)
                {
                    ResetImpactPostProcess();
                }
                else
                {
                    float u = Mathf.Clamp01(_pulseElapsed / Mathf.Max(0.01f, _pulseDuration));
                    // Sharp instant punch (0..0.14) followed by smooth anime recoil decay (0.14..1.0)!
                    float env = u < 0.14f ? (u / 0.14f) : Mathf.Pow(1f - (u - 0.14f) / 0.86f, 2.2f);
                    float flashEnv = u < 0.22f ? (1f - u / 0.22f) : 0f;
                    ApplyImpactPostProcess(_pulsePeakChromatic * env, _pulsePeakLens * env, _pulsePeakExposure * flashEnv);
                }
            }
        }

        /// <summary>
        /// Track 3 Anime Impact Punctuation: crisp 2-frame exposure flash + radial Chromatic Aberration
        /// + subtle shockwave Lens Distortion punch on Ultimate Plunge & 5-Star Breakthrough!
        /// </summary>
        public void TriggerImpactPulse(float chromaticIntensity = 0.58f, float lensDistortion = -0.22f, float exposureFlash = 0.48f, float duration = 0.26f)
        {
            EnsurePostVolumeCached();
            _pulsePeakChromatic = Mathf.Clamp(chromaticIntensity, 0f, 1f);
            _pulsePeakLens = Mathf.Clamp(lensDistortion, -0.45f, 0.35f);
            _pulsePeakExposure = Mathf.Clamp(exposureFlash, 0f, 1.2f);
            _pulseDuration = Mathf.Max(0.08f, duration);
            _pulseElapsed = 0f;
            _pulseActive = true;
            ApplyImpactPostProcess(_pulsePeakChromatic, _pulsePeakLens, _pulsePeakExposure);
        }

        public void SetImpactPulseForPreview(float chromaticIntensity, float lensDistortion, float exposureOffset = 0f)
        {
            EnsurePostVolumeCached();
            _pulseActive = false;
            ApplyImpactPostProcess(chromaticIntensity, lensDistortion, exposureOffset);
        }

        public void ResetImpactPostProcess()
        {
            _pulseActive = false;
            _pulseElapsed = 0f;
            ApplyImpactPostProcess(0f, 0f, 0f);
            SetCinematicBokehDof(false, 10f, 5.6f);
        }

        /// <summary>
        /// Drives shallow cinematic Bokeh Depth of Field during Ultimate cut-ins / portraits and restores cleanly to off in Battle Overview.
        /// </summary>
        public void SetCinematicBokehDof(bool enabled, float focusDistance = 2.6f, float aperture = 2.8f, float focalLength = 52f)
        {
            EnsurePostVolumeCached();
            if (_depthOfField == null) return;
            _depthOfField.active = enabled;
            if (enabled)
            {
                _depthOfField.mode.overrideState = true;
                _depthOfField.mode.value = DepthOfFieldMode.Bokeh;
                _depthOfField.focusDistance.overrideState = true;
                _depthOfField.focusDistance.value = Mathf.Clamp(focusDistance, 0.4f, 60f);
                _depthOfField.aperture.overrideState = true;
                _depthOfField.aperture.value = Mathf.Clamp(aperture, 1.4f, 22f);
                _depthOfField.focalLength.overrideState = true;
                _depthOfField.focalLength.value = Mathf.Clamp(focalLength, 18f, 150f);
            }
        }

        private void ApplyImpactPostProcess(float chromatic, float lens, float exposureOffset)
        {
            if (_chromatic != null)
            {
                _chromatic.active = chromatic > 0.002f;
                _chromatic.intensity.overrideState = true;
                _chromatic.intensity.value = chromatic;
            }
            if (_lensDistortion != null)
            {
                _lensDistortion.active = Mathf.Abs(lens) > 0.002f;
                _lensDistortion.intensity.overrideState = true;
                _lensDistortion.intensity.value = lens;
            }
            if (_colorAdj != null)
            {
                _colorAdj.postExposure.overrideState = true;
                _colorAdj.postExposure.value = _basePostExposure + exposureOffset;
            }
        }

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
            if (skyFillLight != null)
            {
                skyFillLight.intensity = Mathf.Lerp(_baseFillIntensity, _baseFillIntensity * 0.35f, _currentDim);
            }

            RenderSettings.reflectionIntensity = Mathf.Lerp(_baseReflectionIntensity, 0.22f, _currentDim);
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
