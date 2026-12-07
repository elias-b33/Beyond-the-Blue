using UnityEngine;
using UnityEngine.Rendering;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// URP-safe 2-Beat Sakuga Anime Impact Frame Controller (ZERO PC_Renderer.asset fragility!).
    /// Spawns a tiny camera-parented fullscreen quad on Layer 0 (nearClipPlane + 0.06m, Queue=Overlay-10,
    /// ZTest Always, ZWrite Off) rendered by Main Camera BEFORE UI_OverlayCamera renders Layer 5 UI!
    /// - Beat A (0..42%, ~22ms): Stark monochrome ink (#06060C) vs blazing white-gold (#FFF8DC) + radial speedlines
    /// - Beat B (42..100%, ~22..48ms): Inverted crimson-obsidian vs molten gold (#FFB830) silhouette snap
    /// Off by default (renderer disabled -> zero GPU cost when idle).
    /// </summary>
    public class AnimeImpactFrameController : MonoBehaviour
    {
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropFocalUV = Shader.PropertyToID("_FocalUV");
        private static readonly int PropTimeSeed = Shader.PropertyToID("_TimeSeed");

        [SerializeField] private Shader impactFrameShader;
        [SerializeField] private Camera targetCamera;

        private static AnimeImpactFrameController _instance;

        private GameObject _quadGo;
        private Mesh _quadMesh;
        private MeshRenderer _quadRenderer;
        private Material _quadMat;

        private bool _isPlaying;
        private bool _isPreview;
        private float _elapsed;
        private float _duration = 0.055f;
        private Vector2 _focalUV = new Vector2(0.5f, 0.5f);
        private float _seed;

        public bool IsActive => _isPlaying || _isPreview;

        public static AnimeImpactFrameController EnsureInstance(Camera cam = null)
        {
            if (_instance != null)
            {
                if (cam != null) _instance.BindCamera(cam);
                return _instance;
            }

            _instance = FindAnyObjectByType<AnimeImpactFrameController>();
            if (_instance != null)
            {
                if (cam != null) _instance.BindCamera(cam);
                return _instance;
            }

            Camera resolvedCam = cam != null ? cam : Camera.main;
            GameObject host = resolvedCam != null ? resolvedCam.gameObject : new GameObject("BTB_AnimeImpactFrameController");
            _instance = host.GetComponent<AnimeImpactFrameController>();
            if (_instance == null)
                _instance = host.AddComponent<AnimeImpactFrameController>();
            if (resolvedCam != null)
                _instance.BindCamera(resolvedCam);
            return _instance;
        }

        public void BindCamera(Camera cam)
        {
            if (cam == null) return;
            targetCamera = cam;
            if (_quadGo != null && _quadGo.transform.parent != targetCamera.transform)
            {
                _quadGo.transform.SetParent(targetCamera.transform, false);
                SyncQuadToCameraFrustum();
            }
        }

        private void Awake()
        {
            if (_instance == null) _instance = this;
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>() ?? Camera.main;
            EnsureOverlayReady();
            SetQuadVisible(false);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            SetQuadVisible(false);
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            if (_instance == this) _instance = null;
            DestroySafe(_quadGo); _quadGo = null;
            DestroySafe(_quadMat); _quadMat = null;
            DestroySafe(_quadMesh); _quadMesh = null;
            _quadRenderer = null;
        }

        private void LateUpdate()
        {
            if (_isPreview)
            {
                SyncQuadToCameraFrustum();
                return;
            }

            if (!_isPlaying)
                return;

            // Advance strictly in unscaled time so 48-55ms impact frames snap crisply even during 0.06x hitstop!
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _duration)
            {
                ClearImpactFrame();
                return;
            }

            float norm = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _duration));
            int mode = norm < 0.42f ? 0 : 1;
            float intensity = mode == 0 ? 0.96f : (norm < 0.88f ? 0.94f : Mathf.Lerp(0.94f, 0f, (norm - 0.88f) / 0.12f));

            ApplyMaterialState(intensity, _focalUV, mode);
            SyncQuadToCameraFrustum();
        }

        private void HandleBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (_quadGo == null || _quadRenderer == null || !_quadRenderer.enabled)
                return;

            // Keep overlay strictly aligned with whichever primary world camera is rendering (never UI_OverlayCamera!)
            if (cam == null || cam.cullingMask == (1 << 5))
                return;
            if (targetCamera != null && cam != targetCamera)
                return;

            SyncQuadToCameraFrustum(cam);
        }

        /// <summary>
        /// Triggers a genuine 2-beat Sakuga Impact Frame (Beat A ink flash -> Beat B inverted crimson-gold snap)
        /// with radial manga speedlines converging on the projected world focus position!
        /// </summary>
        public void TriggerImpactFrame(Vector3 worldFocusPos, float duration = 0.055f)
        {
            Camera cam = ResolveCamera();
            if (cam == null) return;
            if (!EnsureOverlayReady()) return;

            Vector3 vp = cam.WorldToViewportPoint(worldFocusPos);
            if (vp.z < 0.05f)
                _focalUV = new Vector2(0.5f, 0.5f);
            else
                _focalUV = new Vector2(Mathf.Clamp(vp.x, 0.14f, 0.86f), Mathf.Clamp(vp.y, 0.14f, 0.86f));

            _duration = Mathf.Clamp(duration, 0.025f, 0.14f);
            _elapsed = 0f;
            _isPreview = false;
            _isPlaying = true;
            _seed += 1.37f;

            ApplyMaterialState(0.96f, _focalUV, 0);
            SyncQuadToCameraFrustum(cam);
            SetQuadVisible(true);
        }

        /// <summary>
        /// Editor / verification preview hook (off by default!). Pass intensity &lt;= 0 to turn off cleanly.
        /// mode: 0 = Beat A (#06060C ink vs #FFF8DC white-gold), 1 = Beat B (inverted crimson-obsidian vs #FFB830 molten gold).
        /// </summary>
        public void SetPreviewImpactFrame(float intensity, Vector2 focalUV, int mode)
        {
            if (intensity <= 0.002f)
            {
                ClearImpactFrame();
                return;
            }

            Camera cam = ResolveCamera();
            if (cam == null) return;
            if (!EnsureOverlayReady()) return;

            _isPlaying = false;
            _isPreview = true;
            _focalUV = new Vector2(Mathf.Clamp01(focalUV.x), Mathf.Clamp01(focalUV.y));
            _seed = mode == 0 ? 1.0f : 2.37f;

            ApplyMaterialState(Mathf.Clamp01(intensity), _focalUV, mode != 0 ? 1 : 0);
            SyncQuadToCameraFrustum(cam);
            SetQuadVisible(true);
        }

        public void ClearImpactFrame()
        {
            _isPlaying = false;
            _isPreview = false;
            _elapsed = 0f;
            if (_quadMat != null)
                _quadMat.SetFloat(PropIntensity, 0f);
            SetQuadVisible(false);
        }

        private Camera ResolveCamera()
        {
            if (targetCamera == null)
                targetCamera = GetComponent<Camera>() ?? Camera.main;
            return targetCamera;
        }

        private bool EnsureOverlayReady()
        {
            Camera cam = ResolveCamera();
            if (cam == null) return false;

            if (_quadMat == null)
            {
                Shader sh = impactFrameShader != null ? impactFrameShader : Shader.Find("BeyondTheBlue/ImpactFrame");
                if (sh == null) return false;
                impactFrameShader = sh;
                _quadMat = new Material(sh) { name = "BTB_ImpactFrame_RuntimeMat" };
                _quadMat.SetFloat(PropIntensity, 0f);
            }

            if (_quadMesh == null)
                _quadMesh = BuildFullscreenQuadMesh();

            if (_quadGo == null)
            {
                _quadGo = new GameObject("VFX_AnimeImpactFrameQuad", typeof(MeshFilter), typeof(MeshRenderer));
                // Layer 0 -> rendered by Main Camera (cullingMask ~(1 << 5)) BEFORE UI_OverlayCamera renders Layer 5 UI!
                _quadGo.layer = 0;
                _quadGo.hideFlags = HideFlags.DontSave;
                _quadGo.transform.SetParent(cam.transform, false);

                var mf = _quadGo.GetComponent<MeshFilter>();
                mf.sharedMesh = _quadMesh;

                _quadRenderer = _quadGo.GetComponent<MeshRenderer>();
                _quadRenderer.sharedMaterial = _quadMat;
                _quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _quadRenderer.receiveShadows = false;
                _quadRenderer.lightProbeUsage = LightProbeUsage.Off;
                _quadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _quadRenderer.allowOcclusionWhenDynamic = false;
                _quadRenderer.enabled = false;
            }
            else if (_quadGo.transform.parent != cam.transform)
            {
                _quadGo.transform.SetParent(cam.transform, false);
            }

            return _quadRenderer != null && _quadMat != null;
        }

        private void ApplyMaterialState(float intensity, Vector2 focalUV, int mode)
        {
            if (_quadMat == null) return;
            _quadMat.SetFloat(PropIntensity, Mathf.Clamp01(intensity));
            _quadMat.SetFloat(PropMode, mode != 0 ? 1f : 0f);
            _quadMat.SetVector(PropFocalUV, new Vector4(focalUV.x, focalUV.y, 0f, 0f));
            _quadMat.SetFloat(PropTimeSeed, _seed + (mode != 0 ? 17.13f : 0f));
        }

        private void SyncQuadToCameraFrustum(Camera cam = null)
        {
            Camera c = cam != null ? cam : ResolveCamera();
            if (c == null || _quadGo == null) return;

            float dist = c.nearClipPlane + 0.06f;
            float h;
            float w;
            if (c.orthographic)
            {
                h = c.orthographicSize * 2.25f;
                w = h * Mathf.Max(1.0f, c.aspect);
            }
            else
            {
                h = 2f * dist * Mathf.Tan(c.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.24f;
                w = h * Mathf.Max(1.0f, c.aspect) * 1.24f;
            }

            Transform tr = _quadGo.transform;
            tr.localPosition = new Vector3(0f, 0f, dist);
            tr.localRotation = Quaternion.identity;
            tr.localScale = new Vector3(w, h, 1f);
        }

        private void SetQuadVisible(bool visible)
        {
            if (_quadRenderer != null)
                _quadRenderer.enabled = visible;
        }

        private static Mesh BuildFullscreenQuadMesh()
        {
            var m = new Mesh { name = "BTB_ImpactFrameQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            return m;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
