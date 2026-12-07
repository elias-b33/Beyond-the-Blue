using System;
using System.Collections.Generic;
using System.Reflection;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// Procedural 16-segment Catmull-Rom dual-edge anime blade ribbon tracking WeaponRootSocket &amp; WeaponTipSocket.
    /// - Auto-discovers or creates estimated hilt/tip sockets along weaponRenderer bounds if explicit sockets aren't wired.
    /// - Driven by BTB_ErosionSlashVFX (element-tinted + Temper T2 molten ruby-crimson -> tangerine -> white-hot upgrade).
    /// - Smoothly fades trail width &amp; alpha when SetEmitting(false) is called (zero abrupt pop or ghosting).
    /// - Automatically subscribes to UnitVisualController.OnWeaponTrailToggled via reflection if present.
    /// </summary>
    public class WeaponTrailController : MonoBehaviour
    {
        private const int SegmentCount = 16;
        private const int VertexCount = (SegmentCount + 1) * 2;
        private const int IndexCount = SegmentCount * 6;
        private const int MaxControlSamples = 28;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropRimDarkColor = Shader.PropertyToID("_RimDarkColor");
        private static readonly int PropOuterColor = Shader.PropertyToID("_OuterColor");
        private static readonly int PropMidColor = Shader.PropertyToID("_MidColor");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropBurnEdgeColor = Shader.PropertyToID("_BurnEdgeColor");
        private static readonly int PropCoreThreshold = Shader.PropertyToID("_CoreThreshold");
        private static readonly int PropCoreScale = Shader.PropertyToID("_CoreScale");
        private static readonly int PropCylinderFresnel = Shader.PropertyToID("_CylinderFresnel");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropNoiseTiling = Shader.PropertyToID("_NoiseTiling");
        private static readonly int PropDistortStrength = Shader.PropertyToID("_DistortStrength");
        private static readonly int PropErosionAmount = Shader.PropertyToID("_ErosionAmount");
        private static readonly int PropErosionSharpness = Shader.PropertyToID("_ErosionSharpness");
        private static readonly int PropBurnWidth = Shader.PropertyToID("_BurnWidth");
        private static readonly int PropUseSweep = Shader.PropertyToID("_UseSweep");
        private static readonly int PropSoftDepth = Shader.PropertyToID("_SoftDepth");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropSrcBlend = Shader.PropertyToID("_SrcBlend");
        private static readonly int PropDstBlend = Shader.PropertyToID("_DstBlend");

        [Header("Blade Edge Sockets (Auto-Estimated if Unassigned)")]
        [SerializeField] private Transform weaponRootSocket;
        [SerializeField] private Transform weaponTipSocket;
        [SerializeField] private Renderer weaponRendererOverride = null;

        [Header("Ribbon & Shader Settings")]
        [SerializeField] private Shader erosionSlashShader = null;
        [SerializeField] private Texture2D slashBrushMask;
        [SerializeField] private Texture2D voronoiNoiseTex;
        [SerializeField] private ElementType elementType = ElementType.Iron;
        [SerializeField] private int temperTier = 0;
        [SerializeField] private float sampleLifetime = 0.24f;
        [SerializeField] private float fadeOutDuration = 0.16f;
        [SerializeField] private float minSampleMoveDistance = 0.018f;

        private struct TrailSample
        {
            public Vector3 Root;
            public Vector3 Tip;
            public float Age;
        }

        private readonly List<TrailSample> _samples = new List<TrailSample>(MaxControlSamples);
        private readonly Vector3[] _verts = new Vector3[VertexCount];
        private readonly Vector3[] _normals = new Vector3[VertexCount];
        private readonly Vector2[] _uvs = new Vector2[VertexCount];
        private readonly Color32[] _colors = new Color32[VertexCount];
        private readonly int[] _tris = new int[IndexCount];

        private GameObject _ribbonGo;
        private Mesh _ribbonMesh;
        private MeshRenderer _ribbonRenderer;
        private Material _ribbonMat;
        private Texture2D _fallbackRibbonTex;

        private bool _isEmitting;
        private float _fadeWeight;
        private Color? _tintOverride;
        private bool _socketsResolved;

        // Optional reflection subscription to UnitVisualController.OnWeaponTrailToggled
        private UnitVisualController _visualController;
        private EventInfo _trailEventInfo;
        private Delegate _trailEventHandler;

        public bool IsEmitting => _isEmitting;
        public Transform WeaponRootSocket => weaponRootSocket;
        public Transform WeaponTipSocket => weaponTipSocket;

        private void Awake()
        {
            BuildStaticTopology();
            EnsureSocketsResolved();
            EnsureRibbonBuilt();
            ApplyMaterialPalette();
            SetRibbonVisible(false);
        }

        private void OnEnable()
        {
            TrySubscribeVisualControllerEvent();
        }

        private void OnDisable()
        {
            UnsubscribeVisualControllerEvent();
            SetRibbonVisible(false);
        }

        private void OnDestroy()
        {
            UnsubscribeVisualControllerEvent();
            DestroySafe(_ribbonGo); _ribbonGo = null;
            DestroySafe(_ribbonMesh); _ribbonMesh = null;
            DestroySafe(_ribbonMat); _ribbonMat = null;
            DestroySafe(_fallbackRibbonTex); _fallbackRibbonTex = null;
            _ribbonRenderer = null;
        }

        public void Configure(Transform rootSocket, Transform tipSocket, ElementType element = ElementType.Iron, int temper = 0)
        {
            if (rootSocket != null) weaponRootSocket = rootSocket;
            if (tipSocket != null) weaponTipSocket = tipSocket;
            _socketsResolved = weaponRootSocket != null && weaponTipSocket != null;
            elementType = element;
            temperTier = Mathf.Clamp(temper, 0, 2);
            EnsureSocketsResolved();
            EnsureRibbonBuilt();
            ApplyMaterialPalette();
        }

        public void SetElementAndTemper(ElementType element, int temper)
        {
            elementType = element;
            temperTier = Mathf.Clamp(temper, 0, 2);
            ApplyMaterialPalette();
        }

        /// <summary>
        /// Activates or smoothly fades out the procedural 16-segment Catmull-Rom blade ribbon.
        /// </summary>
        public void SetEmitting(bool active, Color? tintOverride = null)
        {
            EnsureSocketsResolved();
            EnsureRibbonBuilt();

            if (active)
            {
                bool wasInactive = !_isEmitting && _fadeWeight <= 0.01f;
                _isEmitting = true;
                _fadeWeight = 1f;
                _tintOverride = tintOverride;
                ApplyMaterialPalette();

                if (wasInactive)
                {
                    _samples.Clear();
                    CaptureSample(force: true);
                }
            }
            else
            {
                _isEmitting = false;
                if (tintOverride.HasValue)
                {
                    _tintOverride = tintOverride;
                    ApplyMaterialPalette();
                }
            }
        }

        public void ClearImmediate()
        {
            _isEmitting = false;
            _fadeWeight = 0f;
            _samples.Clear();
            SetRibbonVisible(false);
        }

        private void LateUpdate()
        {
            if (!_socketsResolved)
                EnsureSocketsResolved();

            if (weaponRootSocket == null || weaponTipSocket == null)
            {
                SetRibbonVisible(false);
                return;
            }

            float dt = Time.deltaTime;

            // Age existing blade samples (respects hitstop Time.deltaTime so trails freeze cleanly on impact!)
            for (int i = _samples.Count - 1; i >= 0; i--)
            {
                TrailSample s = _samples[i];
                s.Age += dt;
                if (s.Age >= sampleLifetime)
                    _samples.RemoveAt(i);
                else
                    _samples[i] = s;
            }

            if (_isEmitting)
            {
                _fadeWeight = 1f;
                CaptureSample(force: _samples.Count == 0);
            }
            else if (_fadeWeight > 0f)
            {
                float fadeStep = fadeOutDuration > 0.005f ? (dt / fadeOutDuration) : 1f;
                _fadeWeight = Mathf.Max(0f, _fadeWeight - fadeStep);
                if (_fadeWeight <= 0.001f)
                {
                    _samples.Clear();
                    SetRibbonVisible(false);
                    return;
                }
            }
            else
            {
                SetRibbonVisible(false);
                return;
            }

            if (_samples.Count < 2)
            {
                SetRibbonVisible(false);
                return;
            }

            RebuildCatmullRomRibbonMesh();
            SetRibbonVisible(true);
        }

        private void CaptureSample(bool force)
        {
            if (weaponRootSocket == null || weaponTipSocket == null) return;
            Vector3 rootPos = weaponRootSocket.position;
            Vector3 tipPos = weaponTipSocket.position;

            if (!force && _samples.Count > 0)
            {
                TrailSample newest = _samples[_samples.Count - 1];
                float tipMoveSq = (tipPos - newest.Tip).sqrMagnitude;
                float rootMoveSq = (rootPos - newest.Root).sqrMagnitude;
                if (tipMoveSq < minSampleMoveDistance * minSampleMoveDistance
                    && rootMoveSq < minSampleMoveDistance * minSampleMoveDistance
                    && newest.Age < 0.016f)
                {
                    // Refresh live head vertex so the cutting edge stays locked to the blade
                    newest.Root = rootPos;
                    newest.Tip = tipPos;
                    newest.Age = 0f;
                    _samples[_samples.Count - 1] = newest;
                    return;
                }
            }

            if (_samples.Count >= MaxControlSamples)
                _samples.RemoveAt(0);

            _samples.Add(new TrailSample { Root = rootPos, Tip = tipPos, Age = 0f });
        }

        private void RebuildCatmullRomRibbonMesh()
        {
            if (_ribbonMesh == null || _ribbonMat == null) return;

            int n = _samples.Count;
            // While emitting, pin head sample tightly to live blade sockets for crisp contact frames
            Vector3 liveRoot = weaponRootSocket.position;
            Vector3 liveTip = weaponTipSocket.position;

            float widthScale = Mathf.Lerp(0.18f, 1.0f, _fadeWeight);
            float erosion = Mathf.Lerp(0.72f, 0.08f, _fadeWeight);
            _ribbonMat.SetFloat(PropErosionAmount, erosion);
            _ribbonMat.SetFloat(PropAlpha, Mathf.Clamp01(_fadeWeight));

            for (int i = 0; i <= SegmentCount; i++)
            {
                float u = (float)i / SegmentCount; // 0 = oldest tail, 1 = live cutting edge
                float scaled = u * (n - 1);
                int seg = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, n - 2);
                float localT = scaled - seg;

                int i0 = Mathf.Max(0, seg - 1);
                int i1 = seg;
                int i2 = Mathf.Min(n - 1, seg + 1);
                int i3 = Mathf.Min(n - 1, seg + 2);

                Vector3 rPos = EvalCatmullRom(_samples[i0].Root, _samples[i1].Root, _samples[i2].Root, _samples[i3].Root, localT);
                Vector3 tPos = EvalCatmullRom(_samples[i0].Tip,  _samples[i1].Tip,  _samples[i2].Tip,  _samples[i3].Tip,  localT);

                if (i == SegmentCount && _isEmitting)
                {
                    rPos = liveRoot;
                    tPos = liveTip;
                }

                // Graceful tail + fade-out width taper (pinches hilt toward tip as trail dissolves!)
                float ageT = Mathf.Lerp(_samples[i1].Age, _samples[i2].Age, localT) / Mathf.Max(0.02f, sampleLifetime);
                float lifeAlpha = Mathf.Clamp01(1f - ageT);
                float tailTaper = Mathf.Pow(u, 0.72f) * widthScale;
                Vector3 pinchedRoot = Vector3.Lerp(tPos, rPos, Mathf.Clamp01(0.28f + 0.72f * tailTaper));

                int vIdx = i * 2;
                _verts[vIdx] = pinchedRoot;
                _verts[vIdx + 1] = tPos;

                byte alphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Pow(u, 0.85f) * lifeAlpha * _fadeWeight * 255f), 0, 255);
                var col = new Color32(255, 255, 255, alphaByte);
                _colors[vIdx] = col;
                _colors[vIdx + 1] = col;
            }

            // Compute smooth ribbon face normals
            for (int i = 0; i <= SegmentCount; i++)
            {
                int prev = Mathf.Max(0, i - 1);
                int next = Mathf.Min(SegmentCount, i + 1);
                Vector3 motionTan = _verts[next * 2 + 1] - _verts[prev * 2 + 1];
                Vector3 bladeDir = _verts[i * 2 + 1] - _verts[i * 2];
                Vector3 normal = Vector3.Cross(bladeDir, motionTan);
                if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;
                else normal.Normalize();

                _normals[i * 2] = normal;
                _normals[i * 2 + 1] = normal;
            }

            _ribbonMesh.vertices = _verts;
            _ribbonMesh.normals = _normals;
            _ribbonMesh.colors32 = _colors;
            _ribbonMesh.RecalculateBounds();
        }

        private static Vector3 EvalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private void BuildStaticTopology()
        {
            for (int i = 0; i <= SegmentCount; i++)
            {
                float u = (float)i / SegmentCount;
                _uvs[i * 2] = new Vector2(u, 0f);
                _uvs[i * 2 + 1] = new Vector2(u, 1f);
                _normals[i * 2] = Vector3.up;
                _normals[i * 2 + 1] = Vector3.up;
                _colors[i * 2] = new Color32(255, 255, 255, 255);
                _colors[i * 2 + 1] = new Color32(255, 255, 255, 255);
            }

            for (int i = 0; i < SegmentCount; i++)
            {
                int t = i * 6;
                int b = i * 2;
                _tris[t] = b;
                _tris[t + 1] = b + 1;
                _tris[t + 2] = b + 3;
                _tris[t + 3] = b;
                _tris[t + 4] = b + 3;
                _tris[t + 5] = b + 2;
            }
        }

        private void EnsureRibbonBuilt()
        {
            if (_ribbonMesh == null)
            {
                _ribbonMesh = new Mesh { name = "BTB_WeaponTrailRibbon16" };
                _ribbonMesh.MarkDynamic();
                _ribbonMesh.vertices = _verts;
                _ribbonMesh.normals = _normals;
                _ribbonMesh.uv = _uvs;
                _ribbonMesh.colors32 = _colors;
                _ribbonMesh.triangles = _tris;
            }

            if (_ribbonMat == null)
            {
                Shader sh = erosionSlashShader != null ? erosionSlashShader : Shader.Find("BeyondTheBlue/ErosionSlashVFX");
                if (sh == null) sh = Shader.Find("BeyondTheBlue/LuminousVFX");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null)
                {
                    _ribbonMat = new Material(sh) { name = "BTB_WeaponTrail_RuntimeMat" };
                    ResolveTexturesFromSceneIfNeeded();
                    Texture2D mainTex = slashBrushMask != null ? slashBrushMask : GetOrCreateFallbackRibbonTexture();
                    if (_ribbonMat.HasProperty(PropMainTex)) _ribbonMat.SetTexture(PropMainTex, mainTex);
                    if (voronoiNoiseTex != null && _ribbonMat.HasProperty(PropNoiseTex))
                        _ribbonMat.SetTexture(PropNoiseTex, voronoiNoiseTex);
                    if (_ribbonMat.HasProperty(PropUseSweep)) _ribbonMat.SetFloat(PropUseSweep, 0f);
                    if (_ribbonMat.HasProperty(PropScrollSpeed)) _ribbonMat.SetVector(PropScrollSpeed, new Vector4(-2.4f, 0.15f, 0f, 0f));
                    if (_ribbonMat.HasProperty(PropNoiseTiling)) _ribbonMat.SetVector(PropNoiseTiling, new Vector4(2.8f, 1.2f, 0f, 0f));
                    if (_ribbonMat.HasProperty(PropDistortStrength)) _ribbonMat.SetFloat(PropDistortStrength, 0.038f);
                    if (_ribbonMat.HasProperty(PropErosionSharpness)) _ribbonMat.SetFloat(PropErosionSharpness, 0.055f);
                    if (_ribbonMat.HasProperty(PropBurnWidth)) _ribbonMat.SetFloat(PropBurnWidth, 0.14f);
                    if (_ribbonMat.HasProperty(PropCoreThreshold)) _ribbonMat.SetFloat(PropCoreThreshold, 0.80f);
                    if (_ribbonMat.HasProperty(PropCoreScale)) _ribbonMat.SetFloat(PropCoreScale, 0.65f);
                    if (_ribbonMat.HasProperty(PropCylinderFresnel)) _ribbonMat.SetFloat(PropCylinderFresnel, 0f);
                    if (_ribbonMat.HasProperty(PropSoftDepth)) _ribbonMat.SetFloat(PropSoftDepth, 0.22f);
                    if (_ribbonMat.HasProperty(PropSrcBlend)) _ribbonMat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
                    if (_ribbonMat.HasProperty(PropDstBlend)) _ribbonMat.SetFloat(PropDstBlend, (float)BlendMode.One);
                    _ribbonMat.renderQueue = 3067;
                }
            }

            if (_ribbonGo == null)
            {
                _ribbonGo = new GameObject($"{gameObject.name}_WeaponTrailRibbon", typeof(MeshFilter), typeof(MeshRenderer));
                _ribbonGo.layer = 0;
                _ribbonGo.hideFlags = HideFlags.DontSave;
                _ribbonGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                _ribbonGo.transform.localScale = Vector3.one;

                _ribbonGo.GetComponent<MeshFilter>().sharedMesh = _ribbonMesh;
                _ribbonRenderer = _ribbonGo.GetComponent<MeshRenderer>();
                _ribbonRenderer.sharedMaterial = _ribbonMat;
                _ribbonRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _ribbonRenderer.receiveShadows = false;
                _ribbonRenderer.lightProbeUsage = LightProbeUsage.Off;
                _ribbonRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        private void ApplyMaterialPalette()
        {
            if (_ribbonMat == null) return;

            Color rimEdge, outerCol, midCol, burnCol, coreCol;
            coreCol = new Color(4.6f, 4.35f, 3.85f, 1f);

            if (_tintOverride.HasValue)
            {
                Color c = _tintOverride.Value;
                outerCol = new Color(Mathf.Clamp(c.r * 3.4f, 0.15f, 3.8f), Mathf.Clamp(c.g * 2.1f, 0.10f, 3.6f), Mathf.Clamp(c.b * 3.4f, 0.08f, 4.0f), 1f);
                midCol = new Color(Mathf.Clamp(c.r * 3.8f, 0.35f, 4.0f), Mathf.Clamp(c.g * 3.0f, 0.25f, 3.8f), Mathf.Clamp(c.b * 3.8f, 0.15f, 4.2f), 1f);
                burnCol = midCol * 1.10f;
                rimEdge = outerCol * 0.45f;
            }
            else if (temperTier >= 2)
            {
                // Temper T2 Molten Crimson-Gold Sakuga fire walk (low G in ruby avoids ACES banana crush!)
                rimEdge = new Color(1.55f, 0.10f, 0.03f, 1f);
                outerCol = new Color(3.60f, 0.22f, 0.02f, 1f);
                midCol = new Color(3.85f, 0.88f, 0.08f, 1f);
                burnCol = new Color(4.10f, 1.35f, 0.12f, 1f);
            }
            else if (temperTier == 1)
            {
                rimEdge = new Color(1.45f, 0.32f, 0.04f, 1f);
                outerCol = new Color(3.55f, 0.68f, 0.06f, 1f);
                midCol = new Color(3.85f, 1.45f, 0.14f, 1f);
                burnCol = new Color(4.05f, 1.85f, 0.22f, 1f);
            }
            else
            {
                switch (elementType)
                {
                    case ElementType.Solar:
                        rimEdge = new Color(1.50f, 0.22f, 0.03f, 1f);
                        outerCol = new Color(3.60f, 0.45f, 0.04f, 1f);
                        midCol = new Color(3.85f, 1.35f, 0.12f, 1f);
                        burnCol = new Color(4.00f, 1.75f, 0.20f, 1f);
                        break;
                    case ElementType.Gale:
                        rimEdge = new Color(0.06f, 1.15f, 0.78f, 1f);
                        outerCol = new Color(0.14f, 2.55f, 1.55f, 1f);
                        midCol = new Color(0.38f, 3.35f, 2.35f, 1f);
                        burnCol = new Color(0.65f, 3.65f, 2.80f, 1f);
                        break;
                    case ElementType.Abyss:
                        rimEdge = new Color(0.34f, 0.12f, 1.65f, 1f);
                        outerCol = new Color(0.95f, 0.26f, 3.65f, 1f);
                        midCol = new Color(1.85f, 0.55f, 3.90f, 1f);
                        burnCol = new Color(2.40f, 0.85f, 4.10f, 1f);
                        break;
                    default: // Iron / Celestial Blue-Cyan
                        rimEdge = new Color(0.10f, 0.58f, 1.75f, 1f);
                        outerCol = new Color(0.20f, 1.45f, 3.85f, 1f);
                        midCol = new Color(0.32f, 2.55f, 4.10f, 1f);
                        burnCol = new Color(0.68f, 3.15f, 4.25f, 1f);
                        break;
                }
            }

            if (_ribbonMat.HasProperty(PropRimDarkColor)) _ribbonMat.SetColor(PropRimDarkColor, rimEdge);
            if (_ribbonMat.HasProperty(PropOuterColor)) _ribbonMat.SetColor(PropOuterColor, outerCol);
            if (_ribbonMat.HasProperty(PropMidColor)) _ribbonMat.SetColor(PropMidColor, midCol);
            if (_ribbonMat.HasProperty(PropBurnEdgeColor)) _ribbonMat.SetColor(PropBurnEdgeColor, burnCol);
            if (_ribbonMat.HasProperty(PropCoreColor)) _ribbonMat.SetColor(PropCoreColor, coreCol);
        }

        private void EnsureSocketsResolved()
        {
            if (weaponRootSocket != null && weaponTipSocket != null)
            {
                _socketsResolved = true;
                return;
            }

            // 1. Check for explicitly named child sockets first
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform c = children[i];
                if (c == null) continue;
                if (weaponRootSocket == null && string.Equals(c.name, "WeaponRootSocket", StringComparison.OrdinalIgnoreCase))
                    weaponRootSocket = c;
                else if (weaponTipSocket == null && string.Equals(c.name, "WeaponTipSocket", StringComparison.OrdinalIgnoreCase))
                    weaponTipSocket = c;
            }

            if (weaponRootSocket != null && weaponTipSocket != null)
            {
                _socketsResolved = true;
                return;
            }

            // 2. Discover weaponRenderer (override -> UnitVisualController private field -> heuristic child renderer)
            Renderer weaponRend = weaponRendererOverride != null ? weaponRendererOverride : FindWeaponRenderer();
            if (weaponRend != null)
            {
                Bounds localBounds = GetLocalBounds(weaponRend);
                Vector3 size = localBounds.size;
                Vector3 center = localBounds.center;

                // Pick longest local axis as blade length axis
                int axis = 1;
                if (size.x >= size.y && size.x >= size.z) axis = 0;
                else if (size.z >= size.x && size.z >= size.y) axis = 2;

                float halfLen = Mathf.Max(0.25f, size[axis] * 0.5f);
                Vector3 axisDir = axis == 0 ? Vector3.right : (axis == 1 ? Vector3.up : Vector3.forward);

                Vector3 rootLocal = center - axisDir * (halfLen * 0.64f);
                Vector3 tipLocal = center + axisDir * (halfLen * 0.94f);

                if (weaponRootSocket == null)
                {
                    var rootGo = new GameObject("WeaponRootSocket");
                    rootGo.transform.SetParent(weaponRend.transform, false);
                    rootGo.transform.localPosition = rootLocal;
                    weaponRootSocket = rootGo.transform;
                }
                if (weaponTipSocket == null)
                {
                    var tipGo = new GameObject("WeaponTipSocket");
                    tipGo.transform.SetParent(weaponRend.transform, false);
                    tipGo.transform.localPosition = tipLocal;
                    weaponTipSocket = tipGo.transform;
                }
                _socketsResolved = true;
                return;
            }

            // 3. Fallback: estimate from UnitVisualController RightHand / WeaponTip sockets
            var visuals = GetComponent<UnitVisualController>() ?? GetComponentInParent<UnitVisualController>();
            Transform hand = visuals != null ? visuals.GetSocket(SocketType.RightHand) : transform;
            if (hand != null)
            {
                if (weaponRootSocket == null)
                {
                    var rootGo = new GameObject("WeaponRootSocket");
                    rootGo.transform.SetParent(hand, false);
                    rootGo.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                    weaponRootSocket = rootGo.transform;
                }
                if (weaponTipSocket == null)
                {
                    Transform existingTip = visuals != null ? visuals.GetSocket(SocketType.WeaponTip) : null;
                    if (existingTip != null && existingTip != hand && existingTip != transform)
                    {
                        weaponTipSocket = existingTip;
                    }
                    else
                    {
                        var tipGo = new GameObject("WeaponTipSocket");
                        tipGo.transform.SetParent(hand, false);
                        tipGo.transform.localPosition = new Vector3(0f, 0f, 1.32f);
                        weaponTipSocket = tipGo.transform;
                    }
                }
                _socketsResolved = true;
            }
        }

        private Renderer FindWeaponRenderer()
        {
            var visuals = GetComponent<UnitVisualController>() ?? GetComponentInParent<UnitVisualController>();
            if (visuals != null)
            {
                FieldInfo field = typeof(UnitVisualController).GetField("weaponRenderer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    var r = field.GetValue(visuals) as Renderer;
                    if (r != null) return r;
                }
            }

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r == _ribbonRenderer) continue;
                string n = r.gameObject.name;
                if (n.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("blade", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("sword", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("spear", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("lance", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("halberd", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("staff", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return r;
                }
            }
            return null;
        }

        private static Bounds GetLocalBounds(Renderer r)
        {
            if (r is SkinnedMeshRenderer smr)
                return smr.localBounds;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                return mf.sharedMesh.bounds;
            return new Bounds(Vector3.zero, new Vector3(0.15f, 1.25f, 0.15f));
        }

        private void ResolveTexturesFromSceneIfNeeded()
        {
            if (slashBrushMask != null && voronoiNoiseTex != null) return;
            var vfx = FindAnyObjectByType<CombatVfxController>();
            if (vfx == null) return;
            if (slashBrushMask == null && vfx.SlashBrushTexture != null)
                slashBrushMask = vfx.SlashBrushTexture;
            if (voronoiNoiseTex == null && vfx.VoronoiErosionTexture != null)
                voronoiNoiseTex = vfx.VoronoiErosionTexture;
        }

        private Texture2D GetOrCreateFallbackRibbonTexture()
        {
            if (_fallbackRibbonTex != null) return _fallbackRibbonTex;
            const int w = 128;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float tail = Mathf.SmoothStep(0f, 0.25f, u) * Mathf.SmoothStep(1f, 0.90f, u);
                    float body = Mathf.Clamp01(Mathf.Pow(v, 0.95f) * Mathf.SmoothStep(1f, 0.92f, v) * tail);
                    float ridge = Mathf.Abs(v - 0.86f) / 0.095f;
                    float core = Mathf.Clamp01(Mathf.Exp(-ridge * ridge * 2.6f) * tail);
                    cols[y * w + x] = new Color(body, core, 0f, body);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _fallbackRibbonTex = tex;
            return _fallbackRibbonTex;
        }

        private void SetRibbonVisible(bool visible)
        {
            if (_ribbonRenderer != null)
                _ribbonRenderer.enabled = visible;
        }

        private void TrySubscribeVisualControllerEvent()
        {
            UnsubscribeVisualControllerEvent();
            _visualController = GetComponent<UnitVisualController>() ?? GetComponentInParent<UnitVisualController>();
            if (_visualController == null) return;

            EventInfo ev = typeof(UnitVisualController).GetEvent("OnWeaponTrailToggled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (ev == null) return;

            Type handlerType = ev.EventHandlerType;
            Delegate handler = null;
            if (handlerType == typeof(Action<bool>))
            {
                handler = (Action<bool>)HandleTrailEventBool;
            }
            else if (handlerType == typeof(Action<bool, Color?>))
            {
                handler = (Action<bool, Color?>)HandleTrailEventBoolNullableColor;
            }
            else if (handlerType == typeof(Action<bool, Color>))
            {
                handler = (Action<bool, Color>)HandleTrailEventBoolColor;
            }
            else if (handlerType == typeof(Action<bool, int>))
            {
                handler = (Action<bool, int>)HandleTrailEventBoolTemper;
            }

            if (handler != null)
            {
                ev.AddEventHandler(_visualController, handler);
                _trailEventInfo = ev;
                _trailEventHandler = handler;
            }
        }

        private void UnsubscribeVisualControllerEvent()
        {
            if (_visualController != null && _trailEventInfo != null && _trailEventHandler != null)
            {
                try { _trailEventInfo.RemoveEventHandler(_visualController, _trailEventHandler); }
                catch { /* ignore on teardown */ }
            }
            _trailEventInfo = null;
            _trailEventHandler = null;
        }

        private void HandleTrailEventBool(bool active) => SetEmitting(active);
        private void HandleTrailEventBoolNullableColor(bool active, Color? tint) => SetEmitting(active, tint);
        private void HandleTrailEventBoolColor(bool active, Color tint)
        {
            Color? resolved = (tint.a > 0.01f && tint.maxColorComponent > 0.01f) ? tint : (Color?)null;
            SetEmitting(active, resolved);
        }
        private void HandleTrailEventBoolTemper(bool active, int temper)
        {
            temperTier = Mathf.Clamp(temper, 0, 2);
            SetEmitting(active);
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
