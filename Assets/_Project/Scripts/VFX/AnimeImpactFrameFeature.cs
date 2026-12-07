using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// URP 17.6 RenderGraph ScriptableRendererFeature for Beyond the Blue's 2-Beat Sakuga Anime Impact Frame.
    /// Executes at RenderPassEvent.AfterRenderingTransparents on Base cameras ONLY (never affects UI_OverlayCamera),
    /// capturing BOTH opaque characters/arena AND glowing transparent VFX (halberd trails, sky-cleave, plasma pillar)
    /// prior to post-processing and UI composition.
    /// Zero RenderGraph passes, zero temp RT allocations, and zero GPU cost when ActiveIntensity &lt;= 0.001f.
    /// </summary>
    public sealed class AnimeImpactFrameFeature : ScriptableRendererFeature
    {
        private static readonly int PropBlitTexture = Shader.PropertyToID("_BlitTexture");
        private static readonly int PropBlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropMode = Shader.PropertyToID("_Mode");
        private static readonly int PropFocusScreenUV = Shader.PropertyToID("_FocusScreenUV");
        private static readonly int PropCleaveAngleRad = Shader.PropertyToID("_CleaveAngleRad");
        private static readonly int PropCleaveFlash = Shader.PropertyToID("_CleaveFlash");
        private static readonly int PropSpeedlinePhase = Shader.PropertyToID("_SpeedlinePhase");
        private static readonly int PropSpeedlineTex = Shader.PropertyToID("_SpeedlineTex");

        [Header("Serialized Assets (Zero Shader.Find Strip Risk)")]
        [SerializeField] private Shader impactShader;
        [SerializeField] private Texture2D defaultSpeedlineTex;
        [SerializeField] private RenderPassEvent injectionEvent = RenderPassEvent.AfterRenderingTransparents;

        private static AnimeImpactFrameFeature s_Instance;
        private static Material s_OverrideMaterial;

        private AnimeImpactFramePass m_RenderPass;
        private Material m_RuntimeMaterial;

        /// <summary>Most recently created feature instance on the active URP Renderer.</summary>
        public static AnimeImpactFrameFeature Instance => s_Instance;

        /// <summary>Master Impact Frame blend intensity (0 = completely bypassed with zero GPU cost, 1 = full cut).</summary>
        public static float ActiveIntensity { get; set; }

        /// <summary>Impact beat mode: 0 = Beat A Pitch Ink (#07060D) / Warm Cream (#FFF9E8); 1 = Beat B Crimson-Obsidian (#160308) / Molten Gold (#FFC436).</summary>
        public static int ActiveMode { get; set; }

        /// <summary>Normalized viewport focal point (0..1, bottom-left origin) for polar speedlines and cleave slit.</summary>
        public static Vector2 FocusScreenUV { get; set; } = new Vector2(0.5f, 0.5f);

        /// <summary>Diagonal halberd cleave flash angle in radians.</summary>
        public static float CleaveAngleRad { get; set; } = -0.58f;

        /// <summary>Razor halberd cleave flash slit intensity multiplier.</summary>
        public static float CleaveFlash { get; set; } = 1.0f;

        /// <summary>Polar rotation phase offset (0..1) for T_GB_Speedlines_Polar.png.</summary>
        public static float SpeedlinePhase { get; set; }

        /// <summary>Optional runtime speedline texture override; falls back to serialized defaultSpeedlineTex.</summary>
        public static Texture2D SpeedlineTex { get; set; }

        /// <summary>
        /// Active ImpactFrameV2 material. Returns an explicit override if set, otherwise lazily constructs one from the serialized impactShader.
        /// </summary>
        public static Material ImpactMaterial
        {
            get => s_OverrideMaterial != null
                ? s_OverrideMaterial
                : (s_Instance != null ? s_Instance.GetOrCreateMaterial() : null);
            set => s_OverrideMaterial = value;
        }

        public Shader ImpactShader
        {
            get => impactShader;
            set => impactShader = value;
        }

        public Texture2D DefaultSpeedlineTex
        {
            get => defaultSpeedlineTex;
            set => defaultSpeedlineTex = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveIntensity = 0f;
            ActiveMode = 0;
            FocusScreenUV = new Vector2(0.5f, 0.5f);
            CleaveAngleRad = -0.58f;
            CleaveFlash = 1.0f;
            SpeedlinePhase = 0f;
            SpeedlineTex = null;
            s_OverrideMaterial = null;
        }

        /// <summary>Atomically sets all live impact frame parameters for deterministic sequencer / combat playback.</summary>
        public static void SetImpactState(
            float intensity,
            int mode,
            Vector2 focusScreenUV,
            float cleaveAngleRad = -0.58f,
            float cleaveFlash = 1.0f,
            float speedlinePhase = 0f,
            Texture2D speedlineTex = null)
        {
            ActiveIntensity = Mathf.Clamp01(intensity);
            ActiveMode = mode != 0 ? 1 : 0;
            FocusScreenUV = new Vector2(Mathf.Clamp01(focusScreenUV.x), Mathf.Clamp01(focusScreenUV.y));
            CleaveAngleRad = cleaveAngleRad;
            CleaveFlash = Mathf.Max(0f, cleaveFlash);
            SpeedlinePhase = speedlinePhase;
            if (speedlineTex != null)
            {
                SpeedlineTex = speedlineTex;
            }
        }

        /// <summary>Disables the impact frame immediately so subsequent frames incur zero GPU cost.</summary>
        public static void ClearImpactState()
        {
            ActiveIntensity = 0f;
            ActiveMode = 0;
            CleaveFlash = 0f;
        }

        public override void Create()
        {
            s_Instance = this;
            m_RenderPass = new AnimeImpactFramePass("AnimeImpactFrameV2")
            {
                renderPassEvent = injectionEvent,
                requiresIntermediateTexture = true
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            // Zero GPU cost when idle
            if (ActiveIntensity <= 0.001f)
                return;

            // Strictly Base cameras only: never execute on UI_OverlayCamera or other overlay/preview/reflection cameras
            if (renderingData.cameraData.renderType != CameraRenderType.Base)
                return;

            if (renderingData.cameraData.cameraType == CameraType.Preview ||
                renderingData.cameraData.cameraType == CameraType.Reflection)
                return;

            Material mat = ResolveMaterial();
            if (mat == null)
                return;

            if (m_RenderPass == null)
            {
                m_RenderPass = new AnimeImpactFramePass("AnimeImpactFrameV2");
            }

            m_RenderPass.renderPassEvent = injectionEvent;
            m_RenderPass.requiresIntermediateTexture = true;
            m_RenderPass.Setup(mat, SpeedlineTex != null ? SpeedlineTex : defaultSpeedlineTex);

            renderer.EnqueuePass(m_RenderPass);
        }

        protected override void Dispose(bool disposing)
        {
            if (s_Instance == this)
            {
                s_Instance = null;
            }

            if (m_RuntimeMaterial != null)
            {
                CoreUtils.Destroy(m_RuntimeMaterial);
                m_RuntimeMaterial = null;
            }
        }

        private Material ResolveMaterial()
        {
            if (s_OverrideMaterial != null)
                return s_OverrideMaterial;

            return GetOrCreateMaterial();
        }

        private Material GetOrCreateMaterial()
        {
            if (impactShader == null)
                return null;

            if (m_RuntimeMaterial != null && m_RuntimeMaterial.shader != impactShader)
            {
                CoreUtils.Destroy(m_RuntimeMaterial);
                m_RuntimeMaterial = null;
            }

            if (m_RuntimeMaterial == null)
            {
                m_RuntimeMaterial = CoreUtils.CreateEngineMaterial(impactShader);
                m_RuntimeMaterial.name = "BTB_ImpactFrameV2_RuntimeMat";
            }

            return m_RuntimeMaterial;
        }

        private sealed class AnimeImpactFramePass : ScriptableRenderPass
        {
            private readonly MaterialPropertyBlock m_PropertyBlock = new MaterialPropertyBlock();
            private Material m_Material;
            private Texture2D m_SpeedlineTex;

            public AnimeImpactFramePass(string passName)
            {
                profilingSampler = new ProfilingSampler(passName);
            }

            public void Setup(Material material, Texture2D speedlineTex)
            {
                m_Material = material;
                m_SpeedlineTex = speedlineTex;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (ActiveIntensity <= 0.001f || m_Material == null)
                    return;

                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                if (cameraData.renderType != CameraRenderType.Base)
                    return;

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer || !resourceData.cameraColor.IsValid())
                    return;

                TextureHandle cameraColor = resourceData.cameraColor;
                TextureDesc copyDesc = renderGraph.GetTextureDesc(cameraColor);
                copyDesc.name = "_AnimeImpactFrameSourceCopy";
                copyDesc.clearBuffer = false;
                copyDesc.msaaSamples = MSAASamples.None;
                copyDesc.bindTextureMS = false;
                copyDesc.depthBufferBits = DepthBits.None;

                TextureHandle sourceCopy = renderGraph.CreateTexture(copyDesc);

                // Pass 1: Copy (and resolve if MSAA) active camera color containing opaques + transparent VFX
                renderGraph.AddBlitPass(
                    cameraColor,
                    sourceCopy,
                    Vector2.one,
                    Vector2.zero,
                    passName: "AnimeImpactFrameV2 CopyColor");

                // Pass 2: Composite Sakuga Impact Frame directly back into activeColorTexture
                TextureHandle destination = resourceData.activeColorTexture;
                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(passName, out PassData passData, profilingSampler))
                {
                    passData.source = sourceCopy;
                    passData.destination = destination;
                    passData.material = m_Material;
                    passData.propertyBlock = m_PropertyBlock;
                    passData.intensity = Mathf.Clamp01(ActiveIntensity);
                    passData.mode = ActiveMode != 0 ? 1f : 0f;
                    passData.focusUV = new Vector4(FocusScreenUV.x, FocusScreenUV.y, 0f, 0f);
                    passData.cleaveAngleRad = CleaveAngleRad;
                    passData.cleaveFlash = Mathf.Max(0f, CleaveFlash);
                    passData.speedlinePhase = SpeedlinePhase;
                    passData.speedlineTex = m_SpeedlineTex;

                    builder.UseTexture(passData.source, AccessFlags.Read);
                    builder.SetRenderAttachment(passData.destination, 0, AccessFlags.Write);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext rgContext) =>
                    {
                        RTHandle srcHandle = data.source;
                        Vector2 scale = srcHandle is { useScaling: true }
                            ? new Vector2(srcHandle.rtHandleProperties.rtHandleScale.x, srcHandle.rtHandleProperties.rtHandleScale.y)
                            : Vector2.one;

                        bool yFlip = rgContext.GetTextureUVOrigin(in data.source) != rgContext.GetTextureUVOrigin(in data.destination);
                        Vector4 scaleBias = yFlip
                            ? new Vector4(scale.x, -scale.y, 0f, scale.y)
                            : new Vector4(scale.x, scale.y, 0f, 0f);

                        MaterialPropertyBlock mpb = data.propertyBlock;
                        mpb.Clear();
                        mpb.SetTexture(PropBlitTexture, data.source);
                        mpb.SetVector(PropBlitScaleBias, scaleBias);
                        mpb.SetFloat(PropIntensity, data.intensity);
                        mpb.SetFloat(PropMode, data.mode);
                        mpb.SetVector(PropFocusScreenUV, data.focusUV);
                        mpb.SetFloat(PropCleaveAngleRad, data.cleaveAngleRad);
                        mpb.SetFloat(PropCleaveFlash, data.cleaveFlash);
                        mpb.SetFloat(PropSpeedlinePhase, data.speedlinePhase);
                        if (data.speedlineTex != null)
                        {
                            mpb.SetTexture(PropSpeedlineTex, data.speedlineTex);
                        }

                        rgContext.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, mpb);
                    });
                }
            }

            private sealed class PassData
            {
                public TextureHandle source;
                public TextureHandle destination;
                public Material material;
                public MaterialPropertyBlock propertyBlock;
                public float intensity;
                public float mode;
                public Vector4 focusUV;
                public float cleaveAngleRad;
                public float cleaveFlash;
                public float speedlinePhase;
                public Texture2D speedlineTex;
            }
        }
    }
}
