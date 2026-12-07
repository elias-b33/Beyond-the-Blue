using System;
using System.Collections.Generic;
using System.Threading;
using BeyondTheBlue.Data;
using BeyondTheBlue.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace BeyondTheBlue.Overworld
{
    /// <summary>
    /// Honkai: Star Rail inspired Overworld Exploration HUD & Interactive Fast-Travel World Map
    /// styled in Beyond the Blue's Celestial Frosted Glass + Antique Gold Filigree + GPU SDF Typography palette.
    /// Safe in both Play Mode and EditMode screenshot verification captures.
    /// </summary>
    public class OverworldHudController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private OverworldExplorationController explorer;
        [SerializeField] private OverworldCameraController overworldCamera;
        [SerializeField] private SkyHubController skyHub;
        [SerializeField] private UiThemeAssets uiTheme;

        [Header("World Map Bounds (XZ)")]
        [SerializeField] private Vector2 worldMinXZ = new Vector2(-60f, -85f);
        [SerializeField] private Vector2 worldMaxXZ = new Vector2(60f, 15f);

        // Celestial Frosted-Glass + Antique Gold Filigree Palette (matches Step0BattleHUD & SkyHubController 100%)
        private static readonly Color ColBgDark = new Color(0.04f, 0.08f, 0.17f, 0.87f);
        private static readonly Color ColBgGlass = new Color(0.05f, 0.10f, 0.21f, 0.84f);
        private static readonly Color ColBgCard = new Color(0.07f, 0.13f, 0.25f, 0.90f);
        private static readonly Color ColBgCardActive = new Color(0.14f, 0.27f, 0.48f, 0.96f);
        private static readonly Color ColTextIce = new Color(0.88f, 0.94f, 1.00f, 1f);
        private static readonly Color ColTextSoft = new Color(0.72f, 0.83f, 0.95f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color ColGoldSoft = new Color(0.96f, 0.84f, 0.48f, 1f);
        private static readonly Color ColAmber = new Color(1.00f, 0.62f, 0.20f, 1f);
        private static readonly Color ColCrimson = new Color(0.94f, 0.24f, 0.28f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.92f, 0.62f, 1f);
        private static readonly Color ColMint = new Color(0.42f, 0.96f, 0.78f, 1f);
        private static readonly Color ColViolet = new Color(0.78f, 0.56f, 1.00f, 1f);
        private static readonly Color ColLocked = new Color(0.46f, 0.54f, 0.66f, 0.92f);
        private static readonly Color ColOutlineNavy = new Color(0.02f, 0.05f, 0.12f, 0.94f);
        private static readonly Color ColControlHintsBg = new Color(0.03f, 0.06f, 0.13f, 0.90f);
        private static readonly Color ColKeycapDark = new Color(0.015f, 0.035f, 0.085f, 0.98f);

        private const float MinimapDialSize = 164f;
        private const float MinimapInnerSize = 144f;
        private const float MinimapViewRadiusMeters = 30f;
        private const float WorldMarkerMaxDist = 28f;

        private AnimeUiSprites _sprites;
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private readonly List<Sprite> _ownedSprites = new List<Sprite>();

        private Sprite _minimapBezelSprite;
        private Sprite _playerChevronSprite;
        private Sprite _viewConeSprite;
        private Sprite _starEmblemSprite;
        private Sprite _radialSunburstSprite;
        private Sprite _squarePipSprite;

        private Texture2D _archipelagoMapTex;
        private Sprite _archipelagoMapSprite;
        private bool _mapBakedBridgeUnlocked;
        private bool _mapTexDirty = true;

        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;
        private TMP_FontAsset _subheaderFont;
        private TMP_FontAsset _numericFont;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private GameObject _hudContentRoot;
        private GameObject _explorationHudRoot;
        private bool _hudVisible = true;
        private bool _pausedExplorationForMap;
        private int _lastMapToggleFrame = -1;
        private float _periodicSyncTimer;

        private OverworldExplorationController _subscribedExplorer;
        private ResonancePuzzleBridgeController _puzzleBridge;
        private StoryDialogueOverlay _storyOverlay;

        private readonly List<OverworldInteractable> _interactables = new List<OverworldInteractable>();
        private readonly List<OverworldEnemyPatrol> _enemies = new List<OverworldEnemyPatrol>();

        // Layer 0: World-Projected Floating Markers
        private RectTransform _worldMarkersLayer;
        private readonly List<NpcMarkerWidget> _npcMarkers = new List<NpcMarkerWidget>();
        private readonly List<EnemyMarkerWidget> _enemyMarkers = new List<EnemyMarkerWidget>();

        // Layer 1: Top-Left Circular Minimap
        private RectTransform _minimapMapRect;
        private Image _minimapMapImage;
        private RectTransform _minimapBlipsLayer;
        private RectTransform _minimapViewConeRect;
        private RectTransform _minimapPlayerArrowRect;
        private readonly List<MinimapBlipWidget> _minimapBlips = new List<MinimapBlipWidget>();

        // Layer 2: Zone & Quest Objective Card
        private TextMeshProUGUI _zoneCardTitleText;
        private TextMeshProUGUI _objectiveText;
        private TextMeshProUGUI _progressCountersText;

        // Layer 3: Top-Right Action Pill Strip
        private TextMeshProUGUI _gemsText;

        // Layer 4: Right-Side 4-Hero Party Swap Strip
        private readonly PartySlotWidget[] _partySlots = new PartySlotWidget[4];
        private int _cachedActiveLeader = -1;

        // Layer 5: Center-Right Context Interact Pill
        private GameObject _interactPillRoot;
        private CanvasGroup _interactPillGroup;
        private RectTransform _interactPillRect;
        private Image _interactKeyBg;
        private TextMeshProUGUI _interactActionText;
        private TextMeshProUGUI _interactSubText;
        private bool _forcePreviewInteractPill;

        // Layer 6: Zone Entry Banner & Toast Banner
        private GameObject _zoneBannerRoot;
        private CanvasGroup _zoneBannerGroup;
        private TextMeshProUGUI _zoneBannerTitleText;
        private float _zoneBannerElapsed;
        private float _zoneBannerDuration;

        private GameObject _toastRoot;
        private RectTransform _toastRect;
        private CanvasGroup _toastGroup;
        private Image _toastAccentBar;
        private Image _toastPip;
        private TextMeshProUGUI _toastTitleText;
        private TextMeshProUGUI _toastSubtitleText;
        private float _toastElapsed;
        private float _toastDuration;

        // Layer 7: Bottom-Center Control Hints
        private GameObject _controlHintsRoot;

        // Layer 8: Fast-Travel World Map Modal
        private GameObject _mapModalRoot;
        private RectTransform _worldMapCanvasRect;
        private Image _worldMapImage;
        private RectTransform _worldMapPinsLayer;
        private RectTransform _worldMapPlayerArrowRect;
        private RectTransform _worldMapViewConeRect;
        private TextMeshProUGUI _worldMapZoneMetaText;
        private TextMeshProUGUI _worldMapBridgeTagText;
        private TextMeshProUGUI _worldMapProgressText;
        private RectTransform _worldMapWaypointListContainer;
        private readonly List<GameObject> _worldMapDynamicObjects = new List<GameObject>();

        // Layer 9: Battle-Transition Flash Curtain
        private GameObject _flashCurtainRoot;
        private CanvasGroup _flashCurtainGroup;
        private Image _flashBgImage;
        private Image _flashSunburstImage;
        private RectTransform _flashBannerRect;
        private Image _flashBannerTopBar;
        private Image _flashBannerBottomBar;
        private TextMeshProUGUI _flashTitleText;
        private TextMeshProUGUI _flashSubtitleText;

        private class PartySlotWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public Button Button;
            public Image Bg;
            public Image FiligreeRim;
            public Image AccentBar;
            public Image PortraitHalo;
            public Image PortraitImg;
            public TextMeshProUGUI MonogramText;
            public Image LeaderDiamond;
            public Image KeyBadgeBg;
            public TextMeshProUGUI KeyBadgeText;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI SubTagText;
            public Image HpFill;
            public float CurrentPopX;
        }

        private class MinimapBlipWidget
        {
            public RectTransform Rect;
            public Image Icon;
            public OverworldInteractable Interactable;
            public OverworldEnemyPatrol Enemy;
            public bool IsBoss;
            public Vector3 FallbackPos;
        }

        private class NpcMarkerWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public TextMeshProUGUI NameText;
            public OverworldInteractable Target;
        }

        private class EnemyMarkerWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image BadgeBg;
            public Image AlertFillRing;
            public TextMeshProUGUI SymbolText;
            public TextMeshProUGUI NameText;
            public OverworldEnemyPatrol Target;
        }

        public Canvas HudCanvas => _canvas;
        public bool IsMapOpen => _mapModalRoot != null && _mapModalRoot.activeSelf;

        // ==================== Public Contract API ====================
        public void Configure(
            OverworldExplorationController exp,
            OverworldCameraController cam,
            SkyHubController hub,
            UiThemeAssets theme)
        {
            if (exp != null) explorer = exp;
            if (cam != null) overworldCamera = cam;
            if (hub != null) skyHub = hub;
            if (theme != null) uiTheme = theme;

            ResolveOptionalSceneRefs();
            BindExplorerEvents(explorer);

            if (_canvas != null)
                RefreshHudState();
        }

        public void SetWorldMapBounds(Vector2 minXZ, Vector2 maxXZ)
        {
            if (maxXZ.x - minXZ.x < 1f || maxXZ.y - minXZ.y < 1f) return;
            worldMinXZ = minXZ;
            worldMaxXZ = maxXZ;
            _mapTexDirty = true;
            if (_canvas != null)
            {
                EnsureArchipelagoMapTexture(forceRebuild: true);
                UpdateMinimapVisuals();
                if (IsMapOpen) RebuildWorldMapDynamicPins();
            }
        }

        public void SetHudVisible(bool visible)
        {
            _hudVisible = visible;
            if (!visible && IsMapOpen)
                ToggleFastTravelMap(false);

            if (_hudContentRoot != null)
                _hudContentRoot.SetActive(visible);

            if (visible && _explorationHudRoot != null)
                _explorationHudRoot.SetActive(!IsMapOpen);

            if (visible && _canvas != null)
                RefreshHudState();
        }

        public void ToggleFastTravelMap(bool? forceState = null)
        {
            BuildHudIfNeeded();
            if (_mapModalRoot == null) return;
            if (forceState == null && _lastMapToggleFrame == Time.frameCount) return;

            bool desired = forceState ?? !IsMapOpen;
            if (desired == IsMapOpen)
            {
                // Still enforce exploration HUD isolation so forced preview calls stay 100% clean
                ApplyMapOverlayIsolation(desired);
                return;
            }

            _lastMapToggleFrame = Time.frameCount;
            _mapModalRoot.SetActive(desired);
            ApplyMapOverlayIsolation(desired);

            if (desired)
            {
                if (Application.isPlaying && explorer != null && explorer.IsExplorationEnabled)
                {
                    explorer.SetExplorationEnabled(false);
                    _pausedExplorationForMap = true;
                }
                if (Application.isPlaying)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                EnsureArchipelagoMapTexture(forceRebuild: false);
                RebuildWorldMapDynamicPins();
                UpdateWorldMapPlayerMarker();
                RefreshHudState();
            }
            else
            {
                if (Application.isPlaying && _pausedExplorationForMap && explorer != null)
                {
                    bool overworldStillActive = skyHub == null || skyHub.IsOverworldActive;
                    if (overworldStillActive)
                        explorer.SetExplorationEnabled(true);
                }
                _pausedExplorationForMap = false;
                RefreshHudState();
            }
        }

        private void ApplyMapOverlayIsolation(bool mapOpen)
        {
            // Hide ALL exploration HUD containers (Minimap, Zone Card, Top-Right Utility Strip,
            // Party Swap Strip, World Markers, Interact Pill, Zone Banner, Control Hints) whenever the World Map is open!
            if (_explorationHudRoot != null)
                _explorationHudRoot.SetActive(!mapOpen);

            if (_controlHintsRoot != null)
                _controlHintsRoot.SetActive(!mapOpen);

            if (mapOpen)
            {
                if (_interactPillRoot != null) _interactPillRoot.SetActive(false);
                if (_toastRoot != null) _toastRoot.SetActive(false);
                if (_zoneBannerRoot != null) _zoneBannerRoot.SetActive(false);
                HideAllWorldMarkers();
            }

            UpdateToastPositionForMapState();
        }

        public void ShowToast(string title, string subtitle, Color? accent = null, float duration = 2.8f)
        {
            BuildHudIfNeeded();
            if (_toastRoot == null) return;

            Color acc = accent ?? ColGold;
            if (_toastAccentBar != null) _toastAccentBar.color = acc;
            if (_toastPip != null) _toastPip.color = acc;
            if (_toastTitleText != null)
            {
                _toastTitleText.text = string.IsNullOrEmpty(title) ? "NOTICE" : title.ToUpperInvariant();
                _toastTitleText.color = acc;
            }
            if (_toastSubtitleText != null)
            {
                _toastSubtitleText.text = subtitle ?? "";
                _toastSubtitleText.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
            }

            _toastElapsed = 0f;
            _toastDuration = Mathf.Max(0.8f, duration);
            UpdateToastPositionForMapState();
            _toastRoot.SetActive(true);
            if (_toastGroup != null) _toastGroup.alpha = 1f;
        }

        private void UpdateToastPositionForMapState()
        {
            if (_toastRect == null) return;
            // Sits at -12 when expanded 1140x610 Astral Chart modal (top at -55) is open so it never overlaps modal header;
            // sits at -66 during exploration so it clears Top-Right pills at every aspect ratio!
            _toastRect.anchoredPosition = new Vector2(0f, IsMapOpen ? -12f : -66f);
        }

        public void ShowZoneBanner(string zoneName)
        {
            BuildHudIfNeeded();
            if (_zoneBannerRoot == null || string.IsNullOrWhiteSpace(zoneName)) return;

            if (_zoneBannerTitleText != null)
                _zoneBannerTitleText.text = zoneName.ToUpperInvariant();

            _zoneBannerElapsed = 0f;
            _zoneBannerDuration = 2.9f;
            _zoneBannerRoot.SetActive(true);
            if (_zoneBannerGroup != null) _zoneBannerGroup.alpha = Application.isPlaying ? 0.01f : 1f;

            if (_zoneCardTitleText != null)
                _zoneCardTitleText.text = zoneName.ToUpperInvariant();
        }

        public async Awaitable PlayBattleTransitionFlashAsync(bool isAmbush, CancellationToken ct)
        {
            BuildHudIfNeeded();
            if (_flashCurtainRoot == null) return;

            Color primaryAccent = isAmbush ? ColGold : ColSkyCyan;
            Color bgTint = isAmbush
                ? new Color(1.00f, 0.90f, 0.56f, 1f)
                : new Color(0.55f, 0.88f, 1.00f, 1f);

            if (_flashBgImage != null) _flashBgImage.color = new Color(bgTint.r, bgTint.g, bgTint.b, 0f);
            if (_flashSunburstImage != null) _flashSunburstImage.color = new Color(primaryAccent.r, primaryAccent.g, primaryAccent.b, 0.90f);
            if (_flashBannerTopBar != null) _flashBannerTopBar.color = primaryAccent;
            if (_flashBannerBottomBar != null) _flashBannerBottomBar.color = primaryAccent;
            if (_flashTitleText != null)
            {
                _flashTitleText.text = isAmbush ? "WEAKNESS AMBUSH!" : "ENCOUNTER!";
                _flashTitleText.color = isAmbush ? ColGold : Color.white;
            }
            if (_flashSubtitleText != null)
            {
                _flashSubtitleText.text = isAmbush
                    ? "FIRST-STRIKE ADVANTAGE  //  ENEMY GUARD SHAKEN"
                    : "HOSTILE SKY-PATROL ENGAGED";
                _flashSubtitleText.color = isAmbush ? ColTextIce : ColSkyCyan;
            }

            _flashCurtainRoot.SetActive(true);
            if (_flashCurtainGroup != null) _flashCurtainGroup.alpha = 1f;

            const float totalDuration = 0.62f;
            float elapsed = 0f;

            try
            {
                while (elapsed < totalDuration)
                {
                    ct.ThrowIfCancellationRequested();
                    elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
                    float t = Mathf.Clamp01(elapsed / totalDuration);

                    // Phase 1 (0..0.28): explosive punch-in; Phase 2 (0.28..0.68): crisp hold; Phase 3 (0.68..1): clean fade-out
                    float bgAlpha;
                    if (t < 0.24f)
                        bgAlpha = Mathf.SmoothStep(0f, 0.92f, t / 0.24f);
                    else if (t < 0.66f)
                        bgAlpha = Mathf.Lerp(0.92f, 0.80f, (t - 0.24f) / 0.42f);
                    else
                        bgAlpha = Mathf.Lerp(0.80f, 0f, (t - 0.66f) / 0.34f);

                    if (_flashBgImage != null)
                        _flashBgImage.color = new Color(bgTint.r, bgTint.g, bgTint.b, bgAlpha);

                    if (_flashSunburstImage != null)
                    {
                        float burstScale = Mathf.Lerp(0.55f, 1.55f, Mathf.SmoothStep(0f, 1f, t));
                        _flashSunburstImage.rectTransform.localScale = Vector3.one * burstScale;
                        _flashSunburstImage.rectTransform.localEulerAngles = new Vector3(0f, 0f, elapsed * (isAmbush ? 62f : -48f));
                        Color sc = primaryAccent;
                        sc.a = bgAlpha * 0.95f;
                        _flashSunburstImage.color = sc;
                    }

                    if (_flashBannerRect != null)
                    {
                        float scaleX = t < 0.22f ? Mathf.Lerp(1.55f, 1.0f, t / 0.22f) : 1.0f;
                        float scaleY = t < 0.18f ? Mathf.Lerp(0.25f, 1.0f, t / 0.18f) : 1.0f;
                        _flashBannerRect.localScale = new Vector3(scaleX, scaleY, 1f);
                    }

                    if (_flashCurtainGroup != null)
                        _flashCurtainGroup.alpha = t > 0.72f ? Mathf.Lerp(1f, 0f, (t - 0.72f) / 0.28f) : 1f;

                    await Awaitable.NextFrameAsync(ct);
                }
            }
            finally
            {
                if (_flashCurtainRoot != null)
                    _flashCurtainRoot.SetActive(false);
                if (_flashCurtainGroup != null)
                    _flashCurtainGroup.alpha = 0f;
            }
        }

        public void RegisterWorldObjects(
            IEnumerable<OverworldInteractable> interactables,
            IEnumerable<OverworldEnemyPatrol> enemies)
        {
            _interactables.Clear();
            if (interactables != null)
            {
                foreach (OverworldInteractable item in interactables)
                {
                    if (item != null && !_interactables.Contains(item))
                        _interactables.Add(item);
                }
            }

            _enemies.Clear();
            if (enemies != null)
            {
                foreach (OverworldEnemyPatrol enemy in enemies)
                {
                    if (enemy != null && !_enemies.Contains(enemy))
                        _enemies.Add(enemy);
                }
            }

            if (_canvas != null)
            {
                RebuildMinimapBlipPool();
                RebuildWorldMarkerPools();
                RefreshHudState();
                if (IsMapOpen) RebuildWorldMapDynamicPins();
            }
        }

        public void RefreshHudState()
        {
            if (_canvas == null) return;

            EnsureArchipelagoMapTexture(forceRebuild: false);
            RefreshTopResourceBar();
            RefreshZoneAndObjectiveCard();
            RefreshPartySwapStrip(snapImmediate: !Application.isPlaying);
            RefreshInteractPill(snapImmediate: !Application.isPlaying);
            UpdateMinimapVisuals();

            if (IsMapOpen)
            {
                RebuildWorldMapDynamicPins();
                UpdateWorldMapPlayerMarker();
            }
        }

        public void InitializeForPreviewCapture(
            bool showMap = false,
            bool showInteractPill = true,
            bool showToast = true)
        {
            ResolveOptionalSceneRefs();
            BindExplorerEvents(explorer);

            if (_interactables.Count == 0 && _enemies.Count == 0)
            {
                OverworldInteractable[] foundInteractables = FindObjectsByType<OverworldInteractable>();
                OverworldEnemyPatrol[] foundEnemies = FindObjectsByType<OverworldEnemyPatrol>();
                if (foundInteractables.Length > 0 || foundEnemies.Length > 0)
                    RegisterWorldObjects(foundInteractables, foundEnemies);
            }

            BuildHudIfNeeded();
            _forcePreviewInteractPill = showInteractPill;
            SetHudVisible(true);

            RebuildMinimapBlipPool();
            RebuildWorldMarkerPools();
            RefreshHudState();

            if (showInteractPill)
            {
                if (_interactPillRoot != null) _interactPillRoot.SetActive(true);
                if (_interactPillGroup != null) _interactPillGroup.alpha = 1f;
                if (explorer == null || explorer.FocusedInteractable == null)
                {
                    if (_interactActionText != null) _interactActionText.text = "Open Bountiful Chest";
                    if (_interactSubText != null)
                    {
                        _interactSubText.text = "SKY-VAULT CACHE  •  +240 GEMS";
                        _interactSubText.gameObject.SetActive(true);
                    }
                }
            }
            else if (_interactPillRoot != null)
            {
                _interactPillRoot.SetActive(false);
            }

            if (showToast && !showMap)
            {
                ShowToast("WAYPOINT ATTUNED", "Starlight Colonnade Plaza  •  Fast Travel Unlocked", ColSkyCyan, 3.0f);
                if (_toastGroup != null) _toastGroup.alpha = 1f;
            }
            else if (_toastRoot != null)
            {
                _toastRoot.SetActive(false);
            }

            if (_zoneBannerRoot != null) _zoneBannerRoot.SetActive(false);
            ToggleFastTravelMap(showMap);
            ApplyMapOverlayIsolation(showMap);
            if (!showMap)
            {
                UpdateMinimapVisuals();
                UpdateWorldMarkers();
            }
            Canvas.ForceUpdateCanvases();
        }

        // ==================== Unity Lifecycle ====================
        private void Awake()
        {
            ResolveOptionalSceneRefs();
            BindExplorerEvents(explorer);
        }

        private void Start()
        {
            ResolveOptionalSceneRefs();
            BindExplorerEvents(explorer);
            EnsureEventSystem();
            BuildHudIfNeeded();

            if (_interactables.Count == 0 && _enemies.Count == 0)
            {
                OverworldInteractable[] foundInteractables = FindObjectsByType<OverworldInteractable>();
                OverworldEnemyPatrol[] foundEnemies = FindObjectsByType<OverworldEnemyPatrol>();
                if (foundInteractables.Length > 0 || foundEnemies.Length > 0)
                    RegisterWorldObjects(foundInteractables, foundEnemies);
            }

            RefreshHudState();
        }

        private void OnDestroy()
        {
            BindExplorerEvents(null);

            if (_canvas != null)
            {
                DestroyObjectSafe(_canvas.gameObject);
                _canvas = null;
            }

            _sprites?.Dispose();
            _sprites = null;

            DestroyOwnedAssets();
        }

        private void Update()
        {
            if (_canvas == null) return;

            HandleMapHotkeys();

            if (!_hudVisible) return;

            UpdateMinimapVisuals();
            if (IsMapOpen) UpdateWorldMapPlayerMarker();

            UpdatePartySlotAnimations();
            UpdateInteractPillTransition();
            UpdateToastAndZoneBannerTimers();

            _periodicSyncTimer += Time.unscaledDeltaTime;
            if (_periodicSyncTimer >= 0.25f)
            {
                _periodicSyncTimer = 0f;
                EnsureArchipelagoMapTexture(forceRebuild: false);
                RefreshTopResourceBar();
                RefreshZoneAndObjectiveCard();
                if (explorer != null && explorer.ActiveLeaderIndex != _cachedActiveLeader)
                    RefreshPartySwapStrip(snapImmediate: false);
                RefreshInteractPill(snapImmediate: false);
            }
        }

        private void LateUpdate()
        {
            if (_canvas == null || !_hudVisible || IsMapOpen) return;
            UpdateWorldMarkers();
        }

        // ==================== Event Wiring & Input ====================
        private void ResolveOptionalSceneRefs()
        {
            if (explorer == null) explorer = FindAnyObjectByType<OverworldExplorationController>();
            if (overworldCamera == null) overworldCamera = FindAnyObjectByType<OverworldCameraController>();
            if (skyHub == null) skyHub = FindAnyObjectByType<SkyHubController>();
            if (_puzzleBridge == null) _puzzleBridge = FindAnyObjectByType<ResonancePuzzleBridgeController>();
            if (_storyOverlay == null) _storyOverlay = FindAnyObjectByType<StoryDialogueOverlay>();
        }

        private void BindExplorerEvents(OverworldExplorationController target)
        {
            if (_subscribedExplorer == target) return;

            if (_subscribedExplorer != null)
            {
                _subscribedExplorer.OnLeaderSwapped -= HandleLeaderSwapped;
                _subscribedExplorer.OnFocusedInteractableChanged -= HandleFocusedInteractableChanged;
                _subscribedExplorer.OnZoneChanged -= HandleZoneChanged;
            }

            _subscribedExplorer = target;
            if (_subscribedExplorer != null)
            {
                _subscribedExplorer.OnLeaderSwapped += HandleLeaderSwapped;
                _subscribedExplorer.OnFocusedInteractableChanged += HandleFocusedInteractableChanged;
                _subscribedExplorer.OnZoneChanged += HandleZoneChanged;
            }
        }

        private void HandleLeaderSwapped(int slotIndex, CharacterDefinitionSO leaderDef)
        {
            _cachedActiveLeader = slotIndex;
            RefreshPartySwapStrip(snapImmediate: false);
        }

        private void HandleFocusedInteractableChanged(OverworldInteractable interactable)
        {
            _forcePreviewInteractPill = false;
            RefreshInteractPill(snapImmediate: false);
        }

        private void HandleZoneChanged(string zoneName)
        {
            if (string.IsNullOrWhiteSpace(zoneName)) return;
            if (_zoneCardTitleText != null)
                _zoneCardTitleText.text = zoneName.ToUpperInvariant();
            if (_hudVisible && !IsMapOpen)
                ShowZoneBanner(zoneName);
        }

        private void HandleMapHotkeys()
        {
#if ENABLE_INPUT_SYSTEM
            if (!Application.isPlaying) return;
            if (!_hudVisible && !IsMapOpen) return;
            if (_storyOverlay != null && _storyOverlay.IsPlaying) return;
            if (skyHub != null && !skyHub.IsOverworldActive && !IsMapOpen) return;
            if (_lastMapToggleFrame == Time.frameCount) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.mKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            {
                ToggleFastTravelMap();
            }
            else if (IsMapOpen && kb.escapeKey.wasPressedThisFrame)
            {
                ToggleFastTravelMap(false);
            }
            else if (!IsMapOpen && kb.gKey.wasPressedThisFrame)
            {
                skyHub?.OpenHorizonGateFromOverworld();
            }
#endif
        }

        // ==================== Canvas & HUD Construction ====================
        private void EnsureEventSystem()
        {
            if (!Application.isPlaying) return;
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                es = go.GetComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM
            StandaloneInputModule oldMod = es.GetComponent<StandaloneInputModule>();
            if (oldMod != null)
            {
                oldMod.enabled = false;
                Destroy(oldMod);
            }
            InputSystemUIInputModule uiMod = es.GetComponent<InputSystemUIInputModule>();
            if (uiMod == null) uiMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (uiMod.actionsAsset == null) uiMod.AssignDefaultActions();
#endif
        }

        private void BuildHudIfNeeded()
        {
            if (_canvas != null) return;

            _sprites = new AnimeUiSprites();
            BuildCustomProceduralSprites();
            EnsureArchipelagoMapTexture(forceRebuild: true);

            TMP_FontAsset fallbackFont = TMP_Settings.defaultFontAsset != null
                ? TMP_Settings.defaultFontAsset
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            _font = (uiTheme != null && uiTheme.BodyFont != null) ? uiTheme.BodyFont : fallbackFont;
            _displayFont = (uiTheme != null && uiTheme.DisplayFont != null) ? uiTheme.DisplayFont : _font;
            _subheaderFont = (uiTheme != null && uiTheme.SubheaderFont != null) ? uiTheme.SubheaderFont : _font;
            _numericFont = (uiTheme != null && uiTheme.NumericFont != null) ? uiTheme.NumericFont : _font;

            var canvasGo = new GameObject("BeyondTheBlue_OverworldHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 15;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1.0f;

            // Main Overworld HUD Group (hidden cleanly when entering Sky Hub or Battle)
            RectTransform hudRoot = CreateRect("OverworldHudContent", _canvasRect);
            StretchFull(hudRoot);
            _hudContentRoot = hudRoot.gameObject;

            // Dedicated Exploration HUD Layer (hidden cleanly as a unit whenever the Astral Chart World Map is open!)
            RectTransform explorationRoot = CreateRect("ExplorationHudLayer", hudRoot);
            StretchFull(explorationRoot);
            _explorationHudRoot = explorationRoot.gameObject;

            BuildWorldMarkersLayer(explorationRoot);
            BuildTopLeftMinimap(explorationRoot);
            BuildZoneObjectiveCard(explorationRoot);
            BuildTopRightActionStrip(explorationRoot);
            BuildPartySwapStrip(explorationRoot);
            BuildContextInteractPill(explorationRoot);
            BuildZoneBanner(explorationRoot);
            BuildBottomControlHints(explorationRoot);
            BuildFastTravelMapModal(hudRoot);
            BuildToastBanner(hudRoot);

            // Battle-Transition Flash Curtain stays on top of _canvasRect directly so it works even as HUD toggles off!
            BuildBattleTransitionFlashCurtain(_canvasRect);

            RebuildMinimapBlipPool();
            RebuildWorldMarkerPools();
            _hudContentRoot.SetActive(_hudVisible);
        }

        private void BuildWorldMarkersLayer(RectTransform parent)
        {
            _worldMarkersLayer = CreateRect("WorldMarkersLayer", parent);
            StretchFull(_worldMarkersLayer);
        }

        private void BuildTopLeftMinimap(RectTransform parent)
        {
            // Clickable circular container so clicking the minimap opens the interactive Fast-Travel World Map!
            var dialGo = new GameObject("TopLeftMinimap", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            dialGo.transform.SetParent(parent, false);
            RectTransform dialRt = dialGo.GetComponent<RectTransform>();
            SetAnchored(dialRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(MinimapDialSize, MinimapDialSize));

            Image dialBg = dialGo.GetComponent<Image>();
            dialBg.sprite = _sprites.FilledCircle;
            dialBg.color = new Color(0.03f, 0.07f, 0.16f, 0.92f);
            if (uiTheme != null && uiTheme.CelestialGlassMat != null)
                dialBg.material = uiTheme.CelestialGlassMat;

            Button dialBtn = dialGo.GetComponent<Button>();
            dialBtn.targetGraphic = dialBg;
            dialBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            dialBtn.onClick.AddListener(() => ToggleFastTravelMap());

            // Circular Mask for Archipelago Blueprint & Blips
            var maskGo = new GameObject("MinimapCircleMask", typeof(RectTransform), typeof(Image), typeof(Mask));
            maskGo.transform.SetParent(dialRt, false);
            RectTransform maskRt = maskGo.GetComponent<RectTransform>();
            SetAnchored(maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MinimapInnerSize, MinimapInnerSize));
            Image maskImg = maskGo.GetComponent<Image>();
            maskImg.sprite = _sprites.FilledCircle;
            maskImg.color = new Color(0.04f, 0.09f, 0.19f, 1f);
            maskImg.raycastTarget = false;
            Mask maskComp = maskGo.GetComponent<Mask>();
            maskComp.showMaskGraphic = true;

            // Panning Procedural Archipelago Blueprint Image
            _minimapMapImage = CreateImage("ArchipelagoBlueprint", maskRt, _archipelagoMapSprite, Color.white);
            _minimapMapRect = _minimapMapImage.rectTransform;
            SetAnchored(_minimapMapRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, ComputeMinimapTextureDisplaySize());

            // Pooled World Object Blips inside Mask
            _minimapBlipsLayer = CreateRect("MinimapBlips", maskRt);
            StretchFull(_minimapBlipsLayer);

            // Soft Translucent Camera View-Cone following OverworldCameraController.Yaw
            Image coneImg = CreateImage("CameraViewCone", maskRt, _viewConeSprite, new Color(0.42f, 0.90f, 1.00f, 0.42f));
            _minimapViewConeRect = coneImg.rectTransform;
            SetAnchored(_minimapViewConeRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114f, 114f));

            // Center Golden Player Navigation Chevron
            Image arrowImg = CreateImage("PlayerChevron", maskRt, _playerChevronSprite, Color.white);
            _minimapPlayerArrowRect = arrowImg.rectTransform;
            SetAnchored(_minimapPlayerArrowRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));

            // Outer Gold Filigree Compass Bezel Ring
            Image bezelImg = CreateImage("GoldFiligreeBezel", dialRt, _minimapBezelSprite, Color.white);
            StretchFull(bezelImg.rectTransform);

            // Crisp N / E / S / W Cardinal Compass Ticks
            CreateCompassTick(dialRt, "N", new Vector2(0f, MinimapDialSize * 0.5f - 9f), ColGold, 11.5f);
            CreateCompassTick(dialRt, "S", new Vector2(0f, -MinimapDialSize * 0.5f + 9f), ColTextSoft, 10f);
            CreateCompassTick(dialRt, "E", new Vector2(MinimapDialSize * 0.5f - 9f, 0f), ColTextSoft, 10f);
            CreateCompassTick(dialRt, "W", new Vector2(-MinimapDialSize * 0.5f + 9f, 0f), ColTextSoft, 10f);

            // Sleek [M] Quick Badge tucked cleanly at bottom-right rim of minimap
            RectTransform mBadge = CreatePanel("MinimapKeyBadge", dialRt, ColBgDark, new Vector2(28f, 22f), withGoldFiligree: false);
            SetAnchored(mBadge, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-2f, 2f), new Vector2(28f, 22f));
            TextMeshProUGUI mTxt = CreateTmp("MTxt", mBadge, "M", 11.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, fontOverride: _numericFont);
            StretchFull(mTxt.rectTransform);
        }

        private void CreateCompassTick(RectTransform parent, string letter, Vector2 offset, Color color, float size)
        {
            Image dotBg = CreateImage($"CompassBg_{letter}", parent, _sprites.FilledCircle, new Color(0.03f, 0.06f, 0.14f, 0.88f));
            SetAnchored(dotBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), offset, new Vector2(17f, 17f));

            TextMeshProUGUI lbl = CreateTmp($"Compass_{letter}", dotBg.rectTransform, letter, size, FontStyles.Bold, color, TextAlignmentOptions.Center, fontOverride: _numericFont);
            StretchFull(lbl.rectTransform);
        }

        private void BuildZoneObjectiveCard(RectTransform parent)
        {
            RectTransform card = CreatePanel("ZoneObjectiveCard", parent, ColBgGlass, new Vector2(260f, 88f), withGoldFiligree: true);
            SetAnchored(card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -194f), new Vector2(260f, 88f));

            // Left antique-gold vertical accent stripe
            Image leftBar = CreateImage("LeftGoldAccent", card, null, ColGold);
            SetAnchored(leftBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(4f, -16f));

            // Row 1: Current Zone Name in SubheaderFont (Marcellus, crisp sunlit legibility)
            _zoneCardTitleText = CreateTmp("ZoneTitle", card, "MERIDIAN SKIFF WHARF", 14.5f, FontStyles.Bold, ColGoldSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f, fontOverride: _subheaderFont, outlineWidth: 0.16f);
            SetAnchored(_zoneCardTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -8f), new Vector2(-28f, 22f));

            // Subtle hairline divider
            Image divider = CreateImage("Divider", card, null, new Color(1f, 0.86f, 0.45f, 0.24f));
            SetAnchored(divider.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -33f), new Vector2(-28f, 1.5f));

            // Row 2: Quest Objective diamond pip + objective text
            Image objPip = CreateImage("ObjectivePip", card, _sprites.DiamondPip, ColSkyCyan);
            SetAnchored(objPip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, -48f), new Vector2(10f, 10f));

            _objectiveText = CreateTmp("ObjectiveLine", card, "Ascend to the Meridian Gate", 12.2f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f);
            SetAnchored(_objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(33f, -48f), new Vector2(-42f, 20f));

            // Row 3: NumericFont progress counters
            _progressCountersText = CreateTmp("ProgressCounters", card, "CHESTS 0/5   •   WAYPOINTS 1/3", 12.2f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _numericFont);
            SetAnchored(_progressCountersText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(18f, 8f), new Vector2(-26f, 20f));
        }

        private void BuildTopRightActionStrip(RectTransform parent)
        {
            RectTransform strip = CreateRect("TopRightActionStrip", parent);
            SetAnchored(strip, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(418f, 38f));

            // 1. Live Gems Pill (leftmost inside top-right strip)
            RectTransform gemsPill = CreatePanel("GemsPill", strip, ColBgDark, new Vector2(138f, 38f), withGoldFiligree: true);
            SetAnchored(gemsPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(138f, 38f));

            Image gemIcon = CreateImage("GemPip", gemsPill, _sprites.HexCrystal, ColGold);
            SetAnchored(gemIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(15f, 15f));

            _gemsText = CreateTmp("GemsText", gemsPill, "GEMS: 16,000", 13.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f, fontOverride: _numericFont);
            SetAnchored(_gemsText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(29f, 0f), new Vector2(-36f, 0f));

            // 2. [M] MAP Button
            CreateCompactActionPill(strip, "BtnMap", new Vector2(145f, 0f), new Vector2(80f, 38f), ColBgCard, ColSkyCyan, "M", "MAP", () => ToggleFastTravelMap());

            // 3. [H] SKY HUB Button
            CreateCompactActionPill(strip, "BtnSkyHub", new Vector2(232f, 0f), new Vector2(96f, 38f), new Color(0.08f, 0.22f, 0.38f, 0.92f), ColTextIce, "H", "SKY HUB", () => skyHub?.ToggleOverworldAndHub());

            // 4. [G] GATE Button
            CreateCompactActionPill(strip, "BtnHorizonGate", new Vector2(335f, 0f), new Vector2(83f, 38f), new Color(0.28f, 0.19f, 0.06f, 0.92f), ColGold, "G", "GATE", () => skyHub?.OpenHorizonGateFromOverworld());
        }

        private void CreateCompactActionPill(
            RectTransform parent,
            string name,
            Vector2 leftAnchoredPos,
            Vector2 size,
            Color bgColor,
            Color accentColor,
            string keyLabel,
            string label,
            Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            RectTransform rt = btn.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), leftAnchoredPos, size);

            Image topHairline = CreateImage("TopAccent", rt, null, accentColor);
            SetAnchored(topHairline.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-12f, 2.5f));

            RectTransform keyBox = CreatePanel("KeyCap", rt, new Color(0.03f, 0.06f, 0.14f, 0.95f), new Vector2(20f, 20f));
            SetAnchored(keyBox, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(7f, 0f), new Vector2(20f, 20f));
            TextMeshProUGUI keyTxt = CreateTmp("KeyTxt", keyBox, keyLabel, 11.5f, FontStyles.Bold, accentColor, TextAlignmentOptions.Center, fontOverride: _numericFont);
            StretchFull(keyTxt.rectTransform);

            TextMeshProUGUI lblTxt = CreateTmp("LabelTxt", rt, label, 12.2f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
            SetAnchored(lblTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(31f, 0f), new Vector2(-36f, 0f));
        }

        private void BuildPartySwapStrip(RectTransform parent)
        {
            RectTransform container = CreateRect("PartySwapStrip", parent);
            // 4 slanted translucent cutout badges x 58h + 3 x 8px gaps = 256px height, cleanly anchored middle-right
            SetAnchored(container, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, -10f), new Vector2(198f, 256f));

            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                Button btn = CreatePanelButton($"PartySlot_{i}", container, new Color(0.04f, 0.08f, 0.17f, 0.78f), () =>
                {
                    if (explorer != null)
                        explorer.TrySwapLeader(slotIdx, true);
                });
                RectTransform rt = btn.GetComponent<RectTransform>();
                float yPos = -(i * 66f);
                SetAnchored(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, yPos), new Vector2(198f, 58f));

                Image slotBg = btn.GetComponent<Image>();
                AddSlant(slotBg, 0.11f);

                // Slanted gold filigree active-leader highlight frame
                Image rim = CreateImage("ActiveGoldRim", rt,
                    (uiTheme != null && uiTheme.GoldFiligreeFrameSprite != null) ? uiTheme.GoldFiligreeFrameSprite : _sprites.RoundedPanel,
                    ColGold);
                rim.type = Image.Type.Sliced;
                StretchFull(rim.rectTransform);
                AddSlant(rim, 0.11f);
                rim.gameObject.SetActive(false);

                // Slanted Left Hero / Active-Leader Accent Stripe
                Image accentBar = CreateImage("AccentBar", rt, null, ColSkyCyan);
                SetAnchored(accentBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4.5f, -10f));
                AddSlant(accentBar, 0.11f);

                // Zero-Box Transparent Cutout Portrait Slot (NO opaque blue square box!)
                RectTransform portSlot = CreateRect("PortraitCutoutSlot", rt);
                SetAnchored(portSlot, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 1f), new Vector2(48f, 52f));

                Image portHalo = CreateImage("PortraitHalo", portSlot, AnimeUiSprites.RadialGlowHalo, new Color(0.30f, 0.88f, 1.00f, 0.24f));
                SetAnchored(portHalo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));

                Image portImg = CreateImage("Portrait", portSlot, null, Color.white);
                portImg.preserveAspect = true;
                StretchFull(portImg.rectTransform);
                portImg.gameObject.SetActive(false);

                TextMeshProUGUI mono = CreateTmp("Monogram", portSlot, "?", 20f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, fontOverride: _displayFont, outlineWidth: 0.18f);
                StretchFull(mono.rectTransform);

                // Crisp Golden Active-Leader Diamond Indicator beside Hero Name
                Image leaderDiamond = CreateImage("LeaderDiamond", rt, _sprites.DiamondPip, ColGold);
                SetAnchored(leaderDiamond.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(64f, -17f), new Vector2(9f, 9f));
                leaderDiamond.gameObject.SetActive(false);

                // Hero Name (crisp navy outline against sunlit sky)
                TextMeshProUGUI nameTxt = CreateTmp("HeroName", rt, "Soraia Kael", 13.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f, outlineWidth: 0.16f);
                SetAnchored(nameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(64f, -7f), new Vector2(-101f, 20f));

                // Slanted Key Badge [1]..[4]
                RectTransform keyBox = CreatePanel("KeyBadge", rt, ColKeycapDark, new Vector2(22f, 20f));
                SetAnchored(keyBox, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-9f, -7f), new Vector2(22f, 20f));
                Image keyBg = keyBox.GetComponent<Image>();
                AddSlant(keyBg, 0.11f);
                TextMeshProUGUI keyTxt = CreateTmp("KeyNum", keyBox, (i + 1).ToString(), 11.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, fontOverride: _numericFont);
                StretchFull(keyTxt.rectTransform);

                // Element / Active Sub-tag
                TextMeshProUGUI subTag = CreateTmp("SubTag", rt, "IRON", 10.2f, FontStyles.Bold, ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.5f, fontOverride: _numericFont, outlineWidth: 0.14f);
                SetAnchored(subTag.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(64f, 19f), new Vector2(-74f, 14f));

                // Slanted HP Bar Track
                RectTransform hpTrack = CreateSlantedMaskedBar("HpTrack", rt, new Vector2(62f, -43f), new Vector2(124f, 8f), new Color(0.02f, 0.05f, 0.12f, 0.94f));
                Image hpFill = CreateSolidBarFill("HpFill", hpTrack, ColEmerald);
                SetBarWidth(hpFill, 1f);

                _partySlots[i] = new PartySlotWidget
                {
                    Root = btn.gameObject,
                    Rect = rt,
                    Button = btn,
                    Bg = slotBg,
                    FiligreeRim = rim,
                    AccentBar = accentBar,
                    PortraitHalo = portHalo,
                    PortraitImg = portImg,
                    MonogramText = mono,
                    LeaderDiamond = leaderDiamond,
                    KeyBadgeBg = keyBg,
                    KeyBadgeText = keyTxt,
                    NameText = nameTxt,
                    SubTagText = subTag,
                    HpFill = hpFill,
                    CurrentPopX = 0f
                };
            }
        }

        private void BuildContextInteractPill(RectTransform parent)
        {
            RectTransform pill = CreatePanel("ContextInteractPill", parent, ColBgDark, new Vector2(278f, 48f), withGoldFiligree: true);
            SetAnchored(pill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(162f, -34f), new Vector2(278f, 48f));
            _interactPillRect = pill;
            _interactPillRoot = pill.gameObject;
            _interactPillGroup = pill.gameObject.AddComponent<CanvasGroup>();
            _interactPillGroup.blocksRaycasts = false;

            // Left gold accent bar
            Image leftBar = CreateImage("LeftGoldBar", pill, null, ColGold);
            SetAnchored(leftBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4f, -12f));

            // Glowing [E] Keycap Badge
            RectTransform keyBadge = CreatePanel("KeyCapE", pill, ColGold, new Vector2(30f, 30f));
            SetAnchored(keyBadge, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(15f, 0f), new Vector2(30f, 30f));
            _interactKeyBg = keyBadge.GetComponent<Image>();

            TextMeshProUGUI keyTxt = CreateTmp("KeyETxt", keyBadge, "E", 16f, FontStyles.Bold, new Color(0.05f, 0.08f, 0.15f, 1f), TextAlignmentOptions.Center, fontOverride: _numericFont);
            StretchFull(keyTxt.rectTransform);

            // Primary Action Prompt
            _interactActionText = CreateTmp("InteractAction", pill, "Open Bountiful Chest", 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
            SetAnchored(_interactActionText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(54f, -6f), new Vector2(-64f, 20f));

            // Secondary Sub-Caption (DisplayName / Reward hint)
            _interactSubText = CreateTmp("InteractSub", pill, "Meridian Skiff Wharf", 11f, FontStyles.Bold, ColGoldSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9f);
            SetAnchored(_interactSubText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(54f, 6f), new Vector2(-64f, 16f));

            _interactPillRoot.SetActive(false);
            _interactPillGroup.alpha = 0f;
        }

        private void BuildToastBanner(RectTransform parent)
        {
            // Reward / System Toast Banner (rendered above Fast-Travel Map so locked-waypoint notices show crisply!)
            RectTransform toast = CreatePanel("ToastBanner", parent, new Color(0.03f, 0.06f, 0.14f, 0.93f), new Vector2(404f, 54f), withGoldFiligree: true);
            SetAnchored(toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(404f, 54f));
            _toastRect = toast;
            _toastRoot = toast.gameObject;
            _toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.blocksRaycasts = false;

            _toastAccentBar = CreateImage("ToastAccentBar", toast, null, ColGold);
            SetAnchored(_toastAccentBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-14f, 3f));

            _toastPip = CreateImage("ToastDiamond", toast, _sprites.DiamondPip, ColGold);
            SetAnchored(_toastPip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(16f, 16f));

            _toastTitleText = CreateTmp("ToastTitle", toast, "TREASURE CLAIMED", 14.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f, fontOverride: _subheaderFont, outlineWidth: 0.18f);
            SetAnchored(_toastTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(38f, -7f), new Vector2(-48f, 20f));

            _toastSubtitleText = CreateTmp("ToastSub", toast, "+240 Gems  •  +2 Resonance Tokens", 12.2f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, outlineWidth: 0.16f);
            SetAnchored(_toastSubtitleText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(38f, 7f), new Vector2(-48f, 18f));

            _toastRoot.SetActive(false);
        }

        private void BuildZoneBanner(RectTransform parent)
        {
            // Cinematic Zone Entry Banner (Top-Center below toast)
            RectTransform zoneBanner = CreatePanel("ZoneEntryBanner", parent, new Color(0.03f, 0.07f, 0.16f, 0.80f), new Vector2(430f, 56f));
            SetAnchored(zoneBanner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(430f, 56f));
            _zoneBannerRoot = zoneBanner.gameObject;
            _zoneBannerGroup = zoneBanner.gameObject.AddComponent<CanvasGroup>();
            _zoneBannerGroup.blocksRaycasts = false;

            Image zTop = CreateImage("TopLine", zoneBanner, null, new Color(1f, 0.82f, 0.28f, 0.78f));
            SetAnchored(zTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-42f, 2f));
            Image zBot = CreateImage("BotLine", zoneBanner, null, new Color(1f, 0.82f, 0.28f, 0.78f));
            SetAnchored(zBot.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-42f, 2f));

            Image leftGem = CreateImage("LeftGem", zoneBanner, _sprites.DiamondPip, ColGold);
            SetAnchored(leftGem.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(12f, 12f));
            Image rightGem = CreateImage("RightGem", zoneBanner, _sprites.DiamondPip, ColGold);
            SetAnchored(rightGem.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(12f, 12f));

            TextMeshProUGUI zSub = CreateTmp("ZoneBannerSub", zoneBanner, "ENTERING SKY-SANCTUARY REGION", 10f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.Center, fontOverride: _numericFont);
            SetAnchored(zSub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(-40f, 14f));

            _zoneBannerTitleText = CreateTmp("ZoneBannerTitle", zoneBanner, "STARLIGHT COLONNADE PLAZA", 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 14f, fontOverride: _displayFont);
            SetAnchored(_zoneBannerTitleText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-56f, 30f));

            _zoneBannerRoot.SetActive(false);
        }

        private void BuildBottomControlHints(RectTransform parent)
        {
            // Sunlit Marble Contrast Hardening: rich deep sapphire bar (0.90 alpha) + crisp dark keycaps + 0.18f SDF outlines
            const float barW = 782f;
            const float barH = 34f;
            RectTransform bar = CreatePanel("ControlHintsBar", parent, ColControlHintsBg, new Vector2(barW, barH));
            SetAnchored(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(barW, barH));
            _controlHintsRoot = bar.gameObject;

            Image topHairline = CreateImage("HintsTopHairline", bar, null, new Color(1f, 0.84f, 0.36f, 0.38f));
            SetAnchored(topHairline.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-24f, 1.5f));

            (string key, string label, float keyW, float labelW)[] entries =
            {
                ("WASD", "Move", 44f, 40f),
                ("Shift", "Sprint", 40f, 52f),
                ("LMB", "Strike", 38f, 44f),
                ("RMB/QE", "Orbit", 56f, 36f),
                ("1-4", "Swap", 28f, 38f),
                ("M", "Map", 22f, 32f),
                ("H", "Hub", 22f, 32f)
            };

            const float keyToLabelGap = 6f;
            const float entryGap = 18f;
            float totalW = 0f;
            for (int i = 0; i < entries.Length; i++)
            {
                totalW += entries[i].keyW + keyToLabelGap + entries[i].labelW;
                if (i < entries.Length - 1) totalW += entryGap;
            }

            float cursorX = (barW - totalW) * 0.5f;
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];

                // Dark crisp keycap badge
                RectTransform cap = CreatePanel($"KeyCap_{e.key}", bar, ColKeycapDark, new Vector2(e.keyW, 21f));
                SetAnchored(cap, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cursorX, 0f), new Vector2(e.keyW, 21f));
                Image capTop = CreateImage("CapRim", cap, null, new Color(1f, 0.82f, 0.28f, 0.65f));
                SetAnchored(capTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-4f, 1.5f));

                TextMeshProUGUI keyTxt = CreateTmp($"KeyTxt_{e.key}", cap, e.key, 11.2f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, fontOverride: _numericFont, outlineWidth: 0.18f);
                StretchFull(keyTxt.rectTransform);

                cursorX += e.keyW + keyToLabelGap;

                TextMeshProUGUI lblTxt = CreateTmp($"HintLbl_{e.label}", bar, e.label, 12f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, outlineWidth: 0.18f);
                SetAnchored(lblTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cursorX, 0f), new Vector2(e.labelW, 22f));

                cursorX += e.labelW;

                if (i < entries.Length - 1)
                {
                    Image sepDot = CreateImage($"HintSep_{i}", bar, _sprites.DiamondPip, new Color(1f, 0.84f, 0.42f, 0.48f));
                    SetAnchored(sepDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cursorX + entryGap * 0.5f, 0f), new Vector2(5f, 5f));
                    cursorX += entryGap;
                }
            }
        }

        private void BuildFastTravelMapModal(RectTransform parent)
        {
            // Container holding full-screen darkened backdrop (alpha = 0.86) + expanded 1140x610 Astral Chart modal
            RectTransform modalRootRt = CreateRect("FastTravelMapModal", parent);
            StretchFull(modalRootRt);
            _mapModalRoot = modalRootRt.gameObject;

            var backdropGo = new GameObject("MapBackdropDismiss", typeof(RectTransform), typeof(Image), typeof(Button));
            backdropGo.transform.SetParent(modalRootRt, false);
            StretchFull(backdropGo.GetComponent<RectTransform>());
            Image backdropImg = backdropGo.GetComponent<Image>();
            backdropImg.color = new Color(0.02f, 0.04f, 0.10f, 0.86f);
            Button backdropBtn = backdropGo.GetComponent<Button>();
            backdropBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            backdropBtn.onClick.AddListener(() => ToggleFastTravelMap(false));

            // Centered 1140x610 Near-Fullscreen Astral Chart Modal (sibling after backdrop so clicking inside never dismisses!)
            RectTransform modal = CreatePanel("MapModalWindow", modalRootRt, new Color(0.03f, 0.07f, 0.15f, 0.96f), new Vector2(1140f, 610f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1140f, 610f));

            Image topGoldBar = CreateImage("TopGoldBar", modal, null, ColGold);
            SetAnchored(topGoldBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-18f, 3f));

            // Header Bar
            Image headerPip = CreateImage("HeaderPip", modal, _sprites.DiamondPip, ColGold);
            SetAnchored(headerPip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(20f, -29f), new Vector2(14f, 14f));

            TextMeshProUGUI headerTitle = CreateTmp("MapTitle", modal, "MERIDIAN ARCHIPELAGO  —  ASTRAL CHART", 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 15f, fontOverride: _displayFont, outlineWidth: 0.16f);
            SetAnchored(headerTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(44f, -29f), new Vector2(540f, 30f));

            _worldMapZoneMetaText = CreateTmp("MapZoneMeta", modal, "LOCATION: MERIDIAN SKIFF WHARF", 13f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight, autoSizeMin: 10.5f, fontOverride: _numericFont);
            SetAnchored(_worldMapZoneMetaText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-136f, -29f), new Vector2(360f, 24f));

            Button closeBtn = CreatePanelButton("BtnCloseMap", modal, new Color(0.18f, 0.12f, 0.22f, 0.94f), () => ToggleFastTravelMap(false));
            SetAnchored(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-18f, -29f), new Vector2(108f, 30f));
            TextMeshProUGUI closeTxt = CreateTmp("CloseTxt", closeBtn.GetComponent<RectTransform>(), "[ESC] CLOSE", 12f, FontStyles.Bold, ColGoldSoft, TextAlignmentOptions.Center, fontOverride: _numericFont);
            StretchFull(closeTxt.rectTransform);

            // Header Divider
            Image hdrDiv = CreateImage("HeaderDivider", modal, null, new Color(1f, 0.85f, 0.45f, 0.28f));
            SetAnchored(hdrDiv.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(-36f, 1.5f));

            // Left Archipelago Map Viewport (798 x 524)
            RectTransform mapFrame = CreatePanel("MapViewportFrame", modal, new Color(0.025f, 0.055f, 0.13f, 0.98f), new Vector2(798f, 524f), withGoldFiligree: true);
            SetAnchored(mapFrame, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(798f, 524f));

            // Exact 1.2:1 inner map canvas (612x510) matching X:[-60,+60] (120m) x Z:[-85,+15] (100m) 1:1!
            _worldMapCanvasRect = CreateRect("WorldMapCanvas", mapFrame);
            SetAnchored(_worldMapCanvasRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(612f, 510f));

            _worldMapImage = CreateImage("ArchipelagoHighResMap", _worldMapCanvasRect, _archipelagoMapSprite, Color.white);
            StretchFull(_worldMapImage.rectTransform);

            // Subtle Compass N Indicator inside Map Viewport
            Image northIcon = CreateImage("MapNorthChevron", mapFrame, _playerChevronSprite, ColGold);
            SetAnchored(northIcon.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -14f), new Vector2(14f, 14f));
            TextMeshProUGUI northBadge = CreateTmp("MapNorth", mapFrame, "N", 13.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
            SetAnchored(northBadge.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(16f, 18f));

            // Static Architectural Landmark Labels anchored directly onto exact archipelago world coordinates
            BuildWorldMapLandmarkLabel("MERIDIAN SKIFF WHARF", new Vector2(0f, -79.2f), ColTextIce);
            BuildWorldMapLandmarkLabel("STARLIGHT COLONNADE PLAZA", new Vector2(0f, -21.8f), ColTextIce);
            BuildWorldMapLandmarkLabel("WHISPERING BLOSSOM GARDEN", new Vector2(-43f, -51.2f), ColMint);
            BuildWorldMapLandmarkLabel("ASTRAL OBSERVATORY DECK", new Vector2(43f, -51.2f), ColSkyCyan);
            BuildWorldMapLandmarkLabel("MERIDIAN GATE SANCTUM", new Vector2(0f, 11.4f), ColGold);

            // Dynamic Shortcut Bridge Tag
            RectTransform bridgeTagPanel = CreatePanel("BridgeTag", _worldMapCanvasRect, new Color(0.03f, 0.06f, 0.14f, 0.88f), new Vector2(130f, 20f));
            Vector2 bridgeNorm = WorldXZToNormalized(-16.5f, -15.5f);
            SetAnchored(bridgeTagPanel, bridgeNorm, bridgeNorm, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 20f));
            _worldMapBridgeTagText = CreateTmp("BridgeTagTxt", bridgeTagPanel, "SKY-BRIDGE LOCKED", 10f, FontStyles.Bold, ColGoldSoft, TextAlignmentOptions.Center, autoSizeMin: 8.5f, fontOverride: _numericFont);
            StretchFull(_worldMapBridgeTagText.rectTransform);

            // Dynamic Pins Container (Chests, Pylons, Enemies, NPCs, Boss, Clickable Waypoints)
            _worldMapPinsLayer = CreateRect("WorldMapPinsLayer", _worldMapCanvasRect);
            StretchFull(_worldMapPinsLayer);

            // Live Player Position Marker + Camera Cone on World Map
            Image mapCone = CreateImage("WorldMapViewCone", _worldMapCanvasRect, _viewConeSprite, new Color(0.38f, 0.90f, 1.00f, 0.45f));
            _worldMapViewConeRect = mapCone.rectTransform;
            SetAnchored(_worldMapViewConeRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f));

            Image mapArrow = CreateImage("WorldMapPlayerArrow", _worldMapCanvasRect, _playerChevronSprite, Color.white);
            _worldMapPlayerArrowRect = mapArrow.rectTransform;
            SetAnchored(_worldMapPlayerArrowRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f));

            // Right Side Column (widened 290 x 524): Fast-Travel Beacons List + Progress + Legend
            RectTransform sideCol = CreatePanel("MapSideColumn", modal, ColBgGlass, new Vector2(290f, 524f));
            SetAnchored(sideCol, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(290f, 524f));

            // Section 1: Fast-Travel Beacons (SubheaderFont for crisp readability)
            TextMeshProUGUI wpHdr = CreateTmp("WpHdr", sideCol, "FAST-TRAVEL BEACONS", 13.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            SetAnchored(wpHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(-28f, 20f));

            TextMeshProUGUI wpHint = CreateTmp("WpHint", sideCol, "Click any attuned beacon to teleport", 11f, FontStyles.Normal, ColTextSoft, TextAlignmentOptions.MidlineLeft);
            SetAnchored(wpHint.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -32f), new Vector2(-28f, 16f));

            _worldMapWaypointListContainer = CreateRect("WaypointList", sideCol);
            SetAnchored(_worldMapWaypointListContainer, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(-20f, 152f));

            // Section 2: Exploration Progress
            Image div1 = CreateImage("SideDiv1", sideCol, null, new Color(1f, 0.85f, 0.45f, 0.24f));
            SetAnchored(div1.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(-28f, 1.5f));

            TextMeshProUGUI progHdr = CreateTmp("ProgHdr", sideCol, "ARCHIPELAGO PROGRESS", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            SetAnchored(progHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -222f), new Vector2(-28f, 20f));

            _worldMapProgressText = CreateTmp("ProgBody", sideCol, "", 12.8f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 10.5f, fontOverride: _numericFont);
            _worldMapProgressText.lineSpacing = 4f;
            SetAnchored(_worldMapProgressText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -246f), new Vector2(-28f, 80f));

            // Section 3: Crisp Map Legend
            Image div2 = CreateImage("SideDiv2", sideCol, null, new Color(1f, 0.85f, 0.45f, 0.24f));
            SetAnchored(div2.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -334f), new Vector2(-28f, 1.5f));

            TextMeshProUGUI legHdr = CreateTmp("LegHdr", sideCol, "MAP LEGEND", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            SetAnchored(legHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -344f), new Vector2(-28f, 20f));

            float ly = -370f;
            CreateLegendRow(sideCol, ly, _sprites.DiamondPip, ColSkyCyan, "Waypoint Beacon (Fast Travel)"); ly -= 24f;
            CreateLegendRow(sideCol, ly, _squarePipSprite, ColGold, "Unopened Sky-Vault Chest"); ly -= 24f;
            CreateLegendRow(sideCol, ly, _sprites.DiamondPip, ColViolet, "Resonance Bridge Pylon"); ly -= 24f;
            CreateLegendRow(sideCol, ly, _sprites.FilledCircle, ColMint, "Sky Sanctuary Ally / NPC"); ly -= 24f;
            CreateLegendRow(sideCol, ly, _sprites.FilledCircle, ColCrimson, "Active Patrol Enemy"); ly -= 24f;
            CreateLegendRow(sideCol, ly, _starEmblemSprite, ColGold, "Boss: Warden Veyr");

            _mapModalRoot.SetActive(false);
        }

        private void BuildWorldMapLandmarkLabel(string text, Vector2 worldXZ, Color color)
        {
            Vector2 norm = WorldXZToNormalized(worldXZ.x, worldXZ.y);
            RectTransform pill = CreatePanel($"Landmark_{text}", _worldMapCanvasRect, new Color(0.03f, 0.06f, 0.14f, 0.86f), new Vector2(174f, 20f));
            SetAnchored(pill, norm, norm, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(174f, 20f));
            pill.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI lbl = CreateTmp("Lbl", pill, text, 10.5f, FontStyles.Bold, color, TextAlignmentOptions.Center, autoSizeMin: 8.5f, fontOverride: _subheaderFont, outlineWidth: 0.16f);
            SetAnchored(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, 0f));
        }

        private void CreateLegendRow(RectTransform parent, float topY, Sprite iconSprite, Color iconColor, string label)
        {
            Image icon = CreateImage($"LegIcon_{label}", parent, iconSprite, iconColor);
            SetAnchored(icon.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, topY - 8f), new Vector2(12f, 12f));

            TextMeshProUGUI txt = CreateTmp($"LegTxt_{label}", parent, label, 11.2f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
            SetAnchored(txt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(32f, topY - 8f), new Vector2(-40f, 18f));
        }

        private void BuildBattleTransitionFlashCurtain(RectTransform parent)
        {
            var rootGo = new GameObject("BattleTransitionFlashCurtain", typeof(RectTransform), typeof(CanvasGroup));
            rootGo.transform.SetParent(parent, false);
            RectTransform rootRt = rootGo.GetComponent<RectTransform>();
            StretchFull(rootRt);
            _flashCurtainRoot = rootGo;
            _flashCurtainGroup = rootGo.GetComponent<CanvasGroup>();
            _flashCurtainGroup.blocksRaycasts = true;
            _flashCurtainGroup.alpha = 0f;

            _flashBgImage = CreateImage("FlashWash", rootRt, null, new Color(1f, 0.92f, 0.65f, 0f));
            StretchFull(_flashBgImage.rectTransform);

            _flashSunburstImage = CreateImage("FlashSunburst", rootRt, _radialSunburstSprite, ColGold);
            SetAnchored(_flashSunburstImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 1100f));

            // Dramatic Horizontal Slash Cut-In Banner
            _flashBannerRect = CreatePanel("FlashCutInBanner", rootRt, new Color(0.04f, 0.08f, 0.17f, 0.95f), new Vector2(820f, 118f));
            SetAnchored(_flashBannerRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 118f));

            _flashBannerTopBar = CreateImage("FlashTopBar", _flashBannerRect, null, ColGold);
            SetAnchored(_flashBannerTopBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f));

            _flashBannerBottomBar = CreateImage("FlashBottomBar", _flashBannerRect, null, ColGold);
            SetAnchored(_flashBannerBottomBar.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 4f));

            _flashTitleText = CreateTmp("FlashTitle", _flashBannerRect, "WEAKNESS AMBUSH!", 42f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 26f, fontOverride: _displayFont);
            SetAnchored(_flashTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-36f, 54f));

            _flashSubtitleText = CreateTmp("FlashSub", _flashBannerRect, "FIRST-STRIKE ADVANTAGE  //  ENEMY GUARD SHAKEN", 15f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, autoSizeMin: 11f, fontOverride: _numericFont);
            SetAnchored(_flashSubtitleText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(-36f, 26f));

            _flashCurtainRoot.SetActive(false);
        }

        // ==================== Live HUD Refresh Logic ====================
        private void RefreshTopResourceBar()
        {
            if (_gemsText == null) return;
            int gems = (skyHub != null && skyHub.SaveData != null) ? skyHub.SaveData.Gems : 16000;
            _gemsText.text = $"GEMS: {gems:N0}";
        }

        private void RefreshZoneAndObjectiveCard()
        {
            if (_zoneCardTitleText == null) return;

            string zoneName = (explorer != null && !string.IsNullOrWhiteSpace(explorer.CurrentZoneName))
                ? explorer.CurrentZoneName
                : "Meridian Skiff Wharf";
            _zoneCardTitleText.text = zoneName.ToUpperInvariant();

            ComputeProgressCounters(
                out int chestsOpened, out int chestsTotal,
                out int waypointsAttuned, out int waypointsTotal,
                out int pylonsActive, out int pylonsTotal,
                out bool bossDefeated, out bool bridgeUnlocked);

            if (_objectiveText != null)
            {
                if (bossDefeated)
                    _objectiveText.text = "Sanctum Cleared  •  Explore the Isles";
                else if (pylonsTotal > 0 && !bridgeUnlocked)
                    _objectiveText.text = $"Resonance Pylons: {pylonsActive}/{pylonsTotal}  •  Ascend Gate";
                else if (bridgeUnlocked)
                    _objectiveText.text = "Sky-Bridge Open  •  Ascend Meridian Gate";
                else
                    _objectiveText.text = "Ascend to the Meridian Gate";
            }

            if (_progressCountersText != null)
            {
                string chestColor = chestsOpened >= chestsTotal && chestsTotal > 0 ? "#3DF09E" : "#FFD66B";
                string wpColor = waypointsAttuned >= waypointsTotal && waypointsTotal > 0 ? "#3DF09E" : "#4DE0FF";
                _progressCountersText.text =
                    $"<color={chestColor}>CHESTS {chestsOpened}/{chestsTotal}</color>   •   " +
                    $"<color={wpColor}>WAYPOINTS {waypointsAttuned}/{waypointsTotal}</color>";
            }
        }

        private void RefreshPartySwapStrip(bool snapImmediate)
        {
            IReadOnlyList<CharacterDefinitionSO> party = ResolvePartyDefinitions();
            int activeIdx = explorer != null ? explorer.ActiveLeaderIndex : 0;
            if (skyHub != null && skyHub.SaveData != null && explorer == null)
                activeIdx = skyHub.SaveData.ActiveOverworldLeaderIndex;
            _cachedActiveLeader = activeIdx;

            int count = party != null ? Mathf.Min(4, party.Count) : 0;

            for (int i = 0; i < 4; i++)
            {
                PartySlotWidget slot = _partySlots[i];
                if (slot == null || slot.Root == null) continue;

                if (count == 0)
                {
                    // Graceful EditMode preview placeholders if no party configured yet
                    bool showFallback = !Application.isPlaying && i < 3;
                    slot.Root.SetActive(showFallback);
                    if (!showFallback) continue;

                    string[] fallbackNames = { "Soraia Kael", "Ren Vesper", "Caelum Vance", "Aurelia Sol" };
                    Color[] fallbackAccents = { ColGold, ColSkyCyan, ColEmerald, ColViolet };
                    bool isLeader = i == 0;
                    ApplyPartySlotVisuals(slot, fallbackNames[i], isLeader ? "LEADER" : "READY", null, fallbackAccents[i], isLeader, snapImmediate);
                    continue;
                }

                if (i >= count || party[i] == null)
                {
                    slot.Root.SetActive(false);
                    continue;
                }

                slot.Root.SetActive(true);
                CharacterDefinitionSO def = party[i];
                bool active = i == activeIdx;
                string subTag = active
                    ? $"ACTIVE  •  {def.NativeElement.ToString().ToUpperInvariant()}"
                    : def.NativeElement.ToString().ToUpperInvariant();
                ApplyPartySlotVisuals(slot, def.DisplayName, subTag, def.PortraitSprite, def.SignatureAccentColor, active, snapImmediate);
            }
        }

        private void ApplyPartySlotVisuals(
            PartySlotWidget slot,
            string heroName,
            string subTag,
            Sprite portrait,
            Color accentColor,
            bool isActive,
            bool snapImmediate)
        {
            slot.Bg.color = isActive
                ? new Color(0.11f, 0.22f, 0.40f, 0.90f)
                : new Color(0.04f, 0.08f, 0.17f, 0.76f);
            slot.FiligreeRim.gameObject.SetActive(isActive);
            slot.AccentBar.color = isActive ? ColGold : accentColor;

            if (slot.PortraitHalo != null)
            {
                Color haloCol = isActive ? ColGold : accentColor;
                haloCol.a = isActive ? 0.48f : 0.22f;
                slot.PortraitHalo.color = haloCol;
            }

            if (slot.LeaderDiamond != null)
                slot.LeaderDiamond.gameObject.SetActive(isActive);

            // Shift hero name slightly right when active golden leader diamond is visible (keeps 5px+ clearance before slanted KeyBadge)
            float nameLeftX = isActive ? 77f : 64f;
            float nameWidthInset = isActive ? -114f : -101f;
            SetAnchored(slot.NameText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(nameLeftX, -7f), new Vector2(nameWidthInset, 20f));

            slot.NameText.text = string.IsNullOrEmpty(heroName) ? "Wayfarer" : heroName;
            slot.NameText.color = isActive ? Color.white : ColTextIce;
            slot.SubTagText.text = subTag;
            slot.SubTagText.color = isActive ? ColGoldSoft : ColTextSoft;

            slot.KeyBadgeBg.color = isActive ? ColGold : ColKeycapDark;
            slot.KeyBadgeText.color = isActive ? new Color(0.05f, 0.08f, 0.14f, 1f) : ColTextIce;

            if (portrait != null)
            {
                slot.PortraitImg.sprite = portrait;
                slot.PortraitImg.gameObject.SetActive(true);
                slot.MonogramText.gameObject.SetActive(false);
            }
            else
            {
                slot.PortraitImg.gameObject.SetActive(false);
                slot.MonogramText.gameObject.SetActive(true);
                slot.MonogramText.text = !string.IsNullOrEmpty(heroName) ? heroName.Substring(0, 1).ToUpperInvariant() : "?";
                slot.MonogramText.color = isActive ? ColGold : accentColor;
            }

            SetBarWidth(slot.HpFill, 1f);
            slot.HpFill.color = isActive ? ColEmerald : new Color(0.24f, 0.80f, 0.62f, 0.86f);

            if (snapImmediate)
            {
                slot.CurrentPopX = isActive ? -10f : 0f;
                Vector2 pos = slot.Rect.anchoredPosition;
                pos.x = slot.CurrentPopX;
                slot.Rect.anchoredPosition = pos;
            }
        }

        private void UpdatePartySlotAnimations()
        {
            int activeIdx = explorer != null ? explorer.ActiveLeaderIndex : Mathf.Max(0, _cachedActiveLeader);
            float dt = Time.unscaledDeltaTime;
            float lerpT = 1f - Mathf.Exp(-14f * dt);

            for (int i = 0; i < 4; i++)
            {
                PartySlotWidget slot = _partySlots[i];
                if (slot == null || !slot.Root.activeSelf) continue;

                float targetX = (i == activeIdx) ? -10f : 0f;
                if (Mathf.Abs(slot.CurrentPopX - targetX) > 0.05f)
                {
                    slot.CurrentPopX = Mathf.Lerp(slot.CurrentPopX, targetX, lerpT);
                    Vector2 pos = slot.Rect.anchoredPosition;
                    pos.x = slot.CurrentPopX;
                    slot.Rect.anchoredPosition = pos;
                }
            }
        }

        private void RefreshInteractPill(bool snapImmediate)
        {
            if (_interactPillRoot == null) return;

            OverworldInteractable focused = explorer != null ? explorer.FocusedInteractable : null;
            bool shouldShow = (focused != null && focused.CanInteract && !IsMapOpen) || (_forcePreviewInteractPill && !IsMapOpen);

            if (focused != null && focused.CanInteract)
            {
                string prompt = !string.IsNullOrWhiteSpace(focused.ActionPrompt)
                    ? focused.ActionPrompt
                    : BuildDefaultPrompt(focused);
                if (_interactActionText != null) _interactActionText.text = prompt;

                string sub = BuildInteractSubtitle(focused);
                if (_interactSubText != null)
                {
                    _interactSubText.text = sub;
                    _interactSubText.gameObject.SetActive(!string.IsNullOrEmpty(sub));
                }

                if (_interactKeyBg != null)
                {
                    _interactKeyBg.color = focused.Kind switch
                    {
                        InteractableKind.WaypointBeacon => ColSkyCyan,
                        InteractableKind.ResonancePylon => ColViolet,
                        InteractableKind.NpcDialogue => ColMint,
                        InteractableKind.BossChallenge => ColCrimson,
                        _ => ColGold
                    };
                }
            }

            if (shouldShow && !_interactPillRoot.activeSelf)
                _interactPillRoot.SetActive(true);

            if (snapImmediate && _interactPillGroup != null)
            {
                _interactPillGroup.alpha = shouldShow ? 1f : 0f;
                _interactPillRoot.SetActive(shouldShow);
            }
        }

        private void UpdateInteractPillTransition()
        {
            if (_interactPillRoot == null || _interactPillGroup == null) return;

            OverworldInteractable focused = explorer != null ? explorer.FocusedInteractable : null;
            bool shouldShow = (focused != null && focused.CanInteract && !IsMapOpen) || (_forcePreviewInteractPill && !IsMapOpen);

            float targetAlpha = shouldShow ? 1f : 0f;
            float lerpT = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
            _interactPillGroup.alpha = Mathf.Lerp(_interactPillGroup.alpha, targetAlpha, lerpT);

            if (_interactPillRect != null)
            {
                float s = Mathf.Lerp(0.92f, 1.0f, _interactPillGroup.alpha);
                _interactPillRect.localScale = Vector3.one * s;
            }

            if (!shouldShow && _interactPillGroup.alpha < 0.02f && _interactPillRoot.activeSelf)
                _interactPillRoot.SetActive(false);
            else if (shouldShow && !_interactPillRoot.activeSelf)
                _interactPillRoot.SetActive(true);
        }

        private void UpdateToastAndZoneBannerTimers()
        {
            float dt = Time.unscaledDeltaTime;

            if (_toastRoot != null && _toastRoot.activeSelf && _toastDuration > 0f && Application.isPlaying)
            {
                _toastElapsed += dt;
                if (_toastElapsed >= _toastDuration)
                {
                    _toastRoot.SetActive(false);
                }
                else if (_toastGroup != null)
                {
                    float fadeIn = Mathf.Clamp01(_toastElapsed / 0.18f);
                    float remaining = _toastDuration - _toastElapsed;
                    float fadeOut = remaining < 0.45f ? Mathf.Clamp01(remaining / 0.45f) : 1f;
                    _toastGroup.alpha = Mathf.Min(fadeIn, fadeOut);
                }
            }

            if (_zoneBannerRoot != null && _zoneBannerRoot.activeSelf && _zoneBannerDuration > 0f && Application.isPlaying)
            {
                _zoneBannerElapsed += dt;
                if (_zoneBannerElapsed >= _zoneBannerDuration)
                {
                    _zoneBannerRoot.SetActive(false);
                }
                else if (_zoneBannerGroup != null)
                {
                    float fadeIn = Mathf.Clamp01(_zoneBannerElapsed / 0.30f);
                    float remaining = _zoneBannerDuration - _zoneBannerElapsed;
                    float fadeOut = remaining < 0.65f ? Mathf.Clamp01(remaining / 0.65f) : 1f;
                    _zoneBannerGroup.alpha = Mathf.Min(fadeIn, fadeOut);
                }
            }
        }

        // ==================== Minimap Live Updates ====================
        private Vector2 ComputeMinimapTextureDisplaySize()
        {
            float pxPerMeter = (MinimapInnerSize * 0.5f) / MinimapViewRadiusMeters;
            float worldW = Mathf.Max(1f, worldMaxXZ.x - worldMinXZ.x);
            float worldD = Mathf.Max(1f, worldMaxXZ.y - worldMinXZ.y);
            return new Vector2(worldW * pxPerMeter, worldD * pxPerMeter);
        }

        private void RebuildMinimapBlipPool()
        {
            if (_minimapBlipsLayer == null) return;
            ClearChildren(_minimapBlipsLayer);
            _minimapBlips.Clear();

            bool hasRealObjects = _interactables.Count > 0 || _enemies.Count > 0;
            if (!hasRealObjects)
            {
                // Graceful EditMode preview canonical blips if no world objects registered yet
                AddFallbackMinimapBlip(new Vector3(5.2f, -4.8f, -66.5f), _sprites.DiamondPip, ColSkyCyan, 13f);
                AddFallbackMinimapBlip(new Vector3(-11.2f, -2.4f, -39.5f), _sprites.DiamondPip, ColSkyCyan, 13f);
                AddFallbackMinimapBlip(new Vector3(4.35f, -1.2f, -14.1f), _sprites.DiamondPip, ColSkyCyan, 13f);
                AddFallbackMinimapBlip(new Vector3(0f, 0f, 2.55f), _starEmblemSprite, ColGold, 16f);
                return;
            }

            foreach (OverworldInteractable item in _interactables)
            {
                if (item == null || item.Kind == InteractableKind.BreakableAmphora) continue;

                Sprite sp;
                Color col;
                float sz;
                bool isBoss = false;
                switch (item.Kind)
                {
                    case InteractableKind.WaypointBeacon:
                        sp = _sprites.DiamondPip;
                        col = item.IsActivatedWaypoint ? ColSkyCyan : ColLocked;
                        sz = 13f;
                        break;
                    case InteractableKind.TreasureChest:
                        sp = _squarePipSprite;
                        col = ColGold;
                        sz = item.ChestRarity >= ChestTier.Precious ? 11.5f : 9.5f;
                        break;
                    case InteractableKind.ResonancePylon:
                        sp = _sprites.DiamondPip;
                        col = ColViolet;
                        sz = 11.5f;
                        break;
                    case InteractableKind.NpcDialogue:
                        sp = _sprites.FilledCircle;
                        col = ColMint;
                        sz = 9.5f;
                        break;
                    case InteractableKind.BossChallenge:
                        sp = _starEmblemSprite;
                        col = ColGold;
                        sz = 16.5f;
                        isBoss = true;
                        break;
                    default:
                        continue;
                }

                Image img = CreateImage($"Blip_{item.InteractableId}", _minimapBlipsLayer, sp, col);
                SetAnchored(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz, sz));
                _minimapBlips.Add(new MinimapBlipWidget
                {
                    Rect = img.rectTransform,
                    Icon = img,
                    Interactable = item,
                    IsBoss = isBoss
                });
            }

            foreach (OverworldEnemyPatrol enemy in _enemies)
            {
                if (enemy == null) continue;
                Sprite sp = enemy.IsBossEncounter ? _starEmblemSprite : _sprites.FilledCircle;
                Color col = enemy.IsBossEncounter ? ColGold : ColCrimson;
                float sz = enemy.IsBossEncounter ? 16.5f : 9.5f;

                Image img = CreateImage($"EnemyBlip_{enemy.EnemyId}", _minimapBlipsLayer, sp, col);
                SetAnchored(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz, sz));
                _minimapBlips.Add(new MinimapBlipWidget
                {
                    Rect = img.rectTransform,
                    Icon = img,
                    Enemy = enemy,
                    IsBoss = enemy.IsBossEncounter
                });
            }
        }

        private void AddFallbackMinimapBlip(Vector3 worldPos, Sprite sp, Color col, float sz)
        {
            Image img = CreateImage("FallbackBlip", _minimapBlipsLayer, sp, col);
            SetAnchored(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz, sz));
            _minimapBlips.Add(new MinimapBlipWidget
            {
                Rect = img.rectTransform,
                Icon = img,
                FallbackPos = worldPos
            });
        }

        private void UpdateMinimapVisuals()
        {
            if (_minimapMapRect == null) return;

            Vector3 playerPos = GetPlayerWorldPos();
            float playerYaw = GetPlayerYawDeg();
            float camYaw = GetCameraYawDeg();
            float pxPerMeter = (MinimapInnerSize * 0.5f) / MinimapViewRadiusMeters;

            // Pan procedural archipelago blueprint so player sits cleanly at dial center (North-up)
            Vector2 mapCenterWorld = (worldMinXZ + worldMaxXZ) * 0.5f;
            Vector2 offsetFromMapCenter = new Vector2(playerPos.x - mapCenterWorld.x, playerPos.z - mapCenterWorld.y);
            _minimapMapRect.sizeDelta = ComputeMinimapTextureDisplaySize();
            _minimapMapRect.anchoredPosition = -offsetFromMapCenter * pxPerMeter;

            if (_minimapPlayerArrowRect != null)
                _minimapPlayerArrowRect.localEulerAngles = new Vector3(0f, 0f, -playerYaw);

            if (_minimapViewConeRect != null)
                _minimapViewConeRect.localEulerAngles = new Vector3(0f, 0f, -camYaw);

            float maxBlipRadius = (MinimapInnerSize * 0.5f) - 4f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.5f);

            for (int i = 0; i < _minimapBlips.Count; i++)
            {
                MinimapBlipWidget b = _minimapBlips[i];
                if (b.Rect == null) continue;

                bool active = true;
                Vector3 pos;

                if (b.Interactable != null)
                {
                    if (!b.Interactable.gameObject.activeInHierarchy)
                    {
                        active = false;
                        pos = Vector3.zero;
                    }
                    else
                    {
                        pos = b.Interactable.transform.position;
                        switch (b.Interactable.Kind)
                        {
                            case InteractableKind.WaypointBeacon:
                                b.Icon.color = b.Interactable.IsActivatedWaypoint
                                    ? Color.Lerp(ColSkyCyan, Color.white, pulse * 0.30f)
                                    : new Color(0.62f, 0.72f, 0.84f, 0.78f);
                                break;
                            case InteractableKind.TreasureChest:
                                active = !b.Interactable.IsConsumed;
                                break;
                            case InteractableKind.ResonancePylon:
                                active = !b.Interactable.IsConsumed;
                                b.Icon.color = Color.Lerp(ColViolet, Color.white, pulse * 0.25f);
                                break;
                            case InteractableKind.NpcDialogue:
                                active = !b.Interactable.IsConsumed;
                                break;
                            case InteractableKind.BossChallenge:
                                active = !b.Interactable.IsConsumed;
                                b.Icon.color = Color.Lerp(ColCrimson, ColGold, 0.55f + 0.35f * pulse);
                                break;
                        }
                    }
                }
                else if (b.Enemy != null)
                {
                    active = b.Enemy.gameObject.activeInHierarchy && !b.Enemy.IsDefeated && b.Enemy.State != PatrolAlertState.Defeated;
                    pos = b.Enemy.transform.position;
                    if (active)
                    {
                        if (b.IsBoss)
                            b.Icon.color = Color.Lerp(ColCrimson, ColGold, 0.5f + 0.4f * pulse);
                        else if (b.Enemy.State == PatrolAlertState.Chasing)
                            b.Icon.color = Color.Lerp(ColCrimson, Color.white, pulse * 0.45f);
                        else if (b.Enemy.State == PatrolAlertState.Alerted)
                            b.Icon.color = Color.Lerp(ColAmber, ColCrimson, pulse);
                        else
                            b.Icon.color = ColCrimson;
                    }
                }
                else
                {
                    pos = b.FallbackPos;
                }

                if (!active)
                {
                    b.Rect.gameObject.SetActive(false);
                    continue;
                }

                Vector2 rel = new Vector2(pos.x - playerPos.x, pos.z - playerPos.z) * pxPerMeter;
                bool inRange = rel.sqrMagnitude <= (maxBlipRadius + 10f) * (maxBlipRadius + 10f);
                b.Rect.gameObject.SetActive(inRange);
                if (inRange)
                    b.Rect.anchoredPosition = rel;
            }
        }

        // ==================== World-Projected Floating Markers ====================
        private void RebuildWorldMarkerPools()
        {
            if (_worldMarkersLayer == null) return;
            ClearChildren(_worldMarkersLayer);
            _npcMarkers.Clear();
            _enemyMarkers.Clear();

            foreach (OverworldInteractable item in _interactables)
            {
                if (item == null || item.Kind != InteractableKind.NpcDialogue) continue;

                RectTransform root = CreateRect($"NpcMarker_{item.InteractableId}", _worldMarkersLayer);
                SetAnchored(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(150f, 36f));

                Image diamond = CreateImage("NpcDiamond", root, _sprites.DiamondPip, ColMint);
                SetAnchored(diamond.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(14f, 14f));

                RectTransform namePill = CreatePanel("NpcNamePill", root, new Color(0.03f, 0.06f, 0.14f, 0.92f), new Vector2(146f, 22f));
                SetAnchored(namePill, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(146f, 22f));
                namePill.GetComponent<Image>().raycastTarget = false;

                TextMeshProUGUI nameTxt = CreateTmp("NpcName", namePill, item.DisplayName ?? "Ally", 11.5f, FontStyles.Bold, ColMint, TextAlignmentOptions.Center, autoSizeMin: 9f, outlineWidth: 0.18f);
                SetAnchored(nameTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, 0f));

                root.gameObject.SetActive(false);
                _npcMarkers.Add(new NpcMarkerWidget
                {
                    Root = root.gameObject,
                    Rect = root,
                    NameText = nameTxt,
                    Target = item
                });
            }

            foreach (OverworldEnemyPatrol enemy in _enemies)
            {
                if (enemy == null) continue;

                RectTransform root = CreateRect($"EnemyMarker_{enemy.EnemyId}", _worldMarkersLayer);
                SetAnchored(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(130f, 46f));

                Image badgeBg = CreateImage("AlertBadgeBg", root, _sprites.FilledCircle, new Color(0.05f, 0.08f, 0.16f, 0.90f));
                SetAnchored(badgeBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(28f, 28f));

                Image ring = CreateImage("AlertRing", badgeBg.rectTransform, _sprites.BurstRing, ColAmber);
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.fillClockwise = true;
                StretchFull(ring.rectTransform);

                TextMeshProUGUI symTxt = CreateTmp("AlertSym", badgeBg.rectTransform, "?", 16f, FontStyles.Bold, ColAmber, TextAlignmentOptions.Center, fontOverride: _numericFont, outlineWidth: 0.18f);
                StretchFull(symTxt.rectTransform);

                TextMeshProUGUI nameTxt = CreateTmp("EnemyName", root, enemy.EncounterDisplayName ?? "", 10.5f, FontStyles.Bold, ColCrimson, TextAlignmentOptions.Center, autoSizeMin: 8.5f, outlineWidth: 0.18f);
                SetAnchored(nameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 16f));

                root.gameObject.SetActive(false);
                _enemyMarkers.Add(new EnemyMarkerWidget
                {
                    Root = root.gameObject,
                    Rect = root,
                    BadgeBg = badgeBg,
                    AlertFillRing = ring,
                    SymbolText = symTxt,
                    NameText = nameTxt,
                    Target = enemy
                });
            }
        }

        private void UpdateWorldMarkers()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                HideAllWorldMarkers();
                return;
            }

            Vector3 camPos = cam.transform.position;
            float maxDistSq = WorldMarkerMaxDist * WorldMarkerMaxDist;
            Camera uiCam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);

            for (int i = 0; i < _npcMarkers.Count; i++)
            {
                NpcMarkerWidget m = _npcMarkers[i];
                if (m.Root == null) continue;
                if (m.Target == null || !m.Target.gameObject.activeInHierarchy || m.Target.IsConsumed)
                {
                    m.Root.SetActive(false);
                    continue;
                }

                Vector3 worldPos = m.Target.transform.position + m.Target.MarkerOffset;
                if ((worldPos - camPos).sqrMagnitude > maxDistSq)
                {
                    m.Root.SetActive(false);
                    continue;
                }

                Vector3 sp = cam.WorldToScreenPoint(worldPos);
                bool visible = sp.z > 0.25f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
                m.Root.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, uiCam, out Vector2 local))
                    m.Rect.anchoredPosition = local;
            }

            for (int i = 0; i < _enemyMarkers.Count; i++)
            {
                EnemyMarkerWidget m = _enemyMarkers[i];
                if (m.Root == null) continue;
                if (m.Target == null || !m.Target.gameObject.activeInHierarchy || m.Target.IsDefeated || m.Target.State == PatrolAlertState.Defeated)
                {
                    m.Root.SetActive(false);
                    continue;
                }

                bool isAlert = m.Target.State == PatrolAlertState.Alerted
                    || m.Target.State == PatrolAlertState.Chasing
                    || m.Target.AlertFill01 > 0.04f;
                if (!isAlert)
                {
                    m.Root.SetActive(false);
                    continue;
                }

                Vector3 worldPos = m.Target.transform.position + m.Target.AlertMarkerOffset;
                if ((worldPos - camPos).sqrMagnitude > maxDistSq)
                {
                    m.Root.SetActive(false);
                    continue;
                }

                Vector3 sp = cam.WorldToScreenPoint(worldPos);
                bool visible = sp.z > 0.25f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height;
                m.Root.SetActive(visible);
                if (!visible) continue;

                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, uiCam, out Vector2 local))
                    m.Rect.anchoredPosition = local;

                bool chasing = m.Target.State == PatrolAlertState.Chasing;
                Color stateCol = chasing ? ColCrimson : ColAmber;
                m.SymbolText.text = chasing ? "!" : "?";
                m.SymbolText.color = chasing ? Color.white : stateCol;
                m.BadgeBg.color = chasing
                    ? Color.Lerp(new Color(0.68f, 0.12f, 0.16f, 0.96f), ColCrimson, pulse)
                    : new Color(0.06f, 0.09f, 0.18f, 0.92f);
                m.AlertFillRing.color = chasing ? ColGold : stateCol;
                m.AlertFillRing.fillAmount = chasing ? 1f : Mathf.Clamp01(Mathf.Max(0.15f, m.Target.AlertFill01));
                m.Rect.localScale = Vector3.one * (chasing ? Mathf.Lerp(1.0f, 1.14f, pulse) : 1.0f);
                m.NameText.gameObject.SetActive(chasing && !string.IsNullOrEmpty(m.Target.EncounterDisplayName));
            }
        }

        private void HideAllWorldMarkers()
        {
            for (int i = 0; i < _npcMarkers.Count; i++)
                if (_npcMarkers[i].Root != null) _npcMarkers[i].Root.SetActive(false);
            for (int i = 0; i < _enemyMarkers.Count; i++)
                if (_enemyMarkers[i].Root != null) _enemyMarkers[i].Root.SetActive(false);
        }

        // ==================== Fast-Travel World Map Modal ====================
        private void RebuildWorldMapDynamicPins()
        {
            if (_worldMapPinsLayer == null || _worldMapWaypointListContainer == null) return;

            for (int i = 0; i < _worldMapDynamicObjects.Count; i++)
            {
                if (_worldMapDynamicObjects[i] != null)
                    DestroyObjectSafe(_worldMapDynamicObjects[i]);
            }
            _worldMapDynamicObjects.Clear();
            ClearChildren(_worldMapPinsLayer);
            ClearChildren(_worldMapWaypointListContainer);

            ComputeProgressCounters(
                out int chestsOpened, out int chestsTotal,
                out int waypointsAttuned, out int waypointsTotal,
                out int pylonsActive, out int pylonsTotal,
                out bool bossDefeated, out bool bridgeUnlocked);

            if (_worldMapZoneMetaText != null)
            {
                string zn = (explorer != null && !string.IsNullOrWhiteSpace(explorer.CurrentZoneName))
                    ? explorer.CurrentZoneName
                    : "Meridian Skiff Wharf";
                _worldMapZoneMetaText.text = $"LOCATION: {zn.ToUpperInvariant()}";
            }

            if (_worldMapBridgeTagText != null)
            {
                _worldMapBridgeTagText.text = bridgeUnlocked ? "SKY-BRIDGE ACTIVE" : $"SKY-BRIDGE ({pylonsActive}/{pylonsTotal})";
                _worldMapBridgeTagText.color = bridgeUnlocked ? ColGold : ColTextSoft;
            }

            if (_worldMapProgressText != null)
            {
                string bridgeStatus = bridgeUnlocked ? "<color=#FFD66B>UNLOCKED</color>" : "<color=#9CB2CC>SEALED</color>";
                string bossStatus = bossDefeated ? "<color=#3DF09E>CLEARED</color>" : "<color=#FF6B6B>ACTIVE</color>";
                _worldMapProgressText.text =
                    $"Chests Opened:   <color=#FFD66B>{chestsOpened} / {chestsTotal}</color>\n" +
                    $"Sky Waypoints:   <color=#4DE0FF>{waypointsAttuned} / {waypointsTotal}</color>\n" +
                    $"Pylons / Bridge: <color=#C792FF>{pylonsActive} / {pylonsTotal}</color>  ({bridgeStatus})\n" +
                    $"Warden Veyr:     {bossStatus}";
            }

            var waypoints = new List<OverworldInteractable>();

            // 1. Place non-waypoint markers first (so clickable Waypoint pins sit cleanly on top!)
            foreach (OverworldInteractable item in _interactables)
            {
                if (item == null || !item.gameObject.activeInHierarchy) continue;

                if (item.Kind == InteractableKind.WaypointBeacon)
                {
                    waypoints.Add(item);
                    continue;
                }

                if (item.Kind == InteractableKind.BreakableAmphora || item.IsConsumed) continue;

                Sprite sp;
                Color col;
                float sz;
                switch (item.Kind)
                {
                    case InteractableKind.TreasureChest:
                        sp = _squarePipSprite;
                        col = ColGold;
                        sz = item.ChestRarity >= ChestTier.Precious ? 13f : 10.5f;
                        break;
                    case InteractableKind.ResonancePylon:
                        sp = _sprites.DiamondPip;
                        col = ColViolet;
                        sz = 13.5f;
                        break;
                    case InteractableKind.NpcDialogue:
                        sp = _sprites.FilledCircle;
                        col = ColMint;
                        sz = 11f;
                        break;
                    case InteractableKind.BossChallenge:
                        sp = _starEmblemSprite;
                        col = ColGold;
                        sz = 22f;
                        break;
                    default:
                        continue;
                }

                CreateStaticWorldMapPin(item.transform.position, sp, col, sz);
            }

            foreach (OverworldEnemyPatrol enemy in _enemies)
            {
                if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.IsDefeated || enemy.State == PatrolAlertState.Defeated)
                    continue;

                CreateStaticWorldMapPin(
                    enemy.transform.position,
                    enemy.IsBossEncounter ? _starEmblemSprite : _sprites.FilledCircle,
                    enemy.IsBossEncounter ? ColGold : ColCrimson,
                    enemy.IsBossEncounter ? 22f : 10.5f);
            }

            // 2. Place Clickable Fast-Travel Waypoint Pins + Right-Column Quick Buttons
            if (waypoints.Count > 0)
            {
                for (int i = 0; i < waypoints.Count; i++)
                {
                    OverworldInteractable wp = waypoints[i];
                    CreateWaypointPinAndListRow(
                        wp.DisplayName,
                        wp.ZoneName,
                        wp.transform.position,
                        wp.IsActivatedWaypoint,
                        i,
                        () => HandleWaypointFastTravelClick(wp));
                }
            }
            else
            {
                // Canonical 3 Waypoints fallback for EditMode preview captures when no scene objects are registered
                CreateStaticWorldMapPin(new Vector3(0f, 0f, 2.55f), _starEmblemSprite, ColGold, 22f);
                CreateStaticWorldMapPin(new Vector3(-48.5f, 0f, -34f), _squarePipSprite, ColGold, 12f);
                CreateStaticWorldMapPin(new Vector3(43f, 0f, -34f), _sprites.DiamondPip, ColViolet, 13.5f);

                CreateWaypointPinAndListRow("Wharf Beacon", "Meridian Skiff Wharf", new Vector3(5.2f, -4.8f, -66.5f), true, 0,
                    () => ExecutePreviewFastTravel("Wharf Beacon", new Vector3(5.2f, -4.8f, -66.5f)));
                CreateWaypointPinAndListRow("Colonnade Beacon", "Starlight Colonnade Plaza", new Vector3(-11.2f, -2.4f, -39.5f), true, 1,
                    () => ExecutePreviewFastTravel("Colonnade Beacon", new Vector3(-11.2f, -2.4f, -39.5f)));
                CreateWaypointPinAndListRow("Grand Ascent Beacon", "Grand Ascent Landing", new Vector3(4.35f, -1.2f, -14.1f), false, 2,
                    () => ShowToast("WAYPOINT LOCKED", "Attune Grand Ascent Beacon on foot to unlock fast travel.", ColAmber, 2.4f));
            }
        }

        private void CreateStaticWorldMapPin(Vector3 worldPos, Sprite sprite, Color color, float size)
        {
            Vector2 norm = WorldXZToNormalized(worldPos.x, worldPos.z);
            Image pin = CreateImage("MapPin", _worldMapPinsLayer, sprite, color);
            SetAnchored(pin.rectTransform, norm, norm, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            _worldMapDynamicObjects.Add(pin.gameObject);
        }

        private void CreateWaypointPinAndListRow(
            string displayName,
            string zoneName,
            Vector3 worldPos,
            bool isAttuned,
            int listIndex,
            Action onClick)
        {
            Vector2 norm = WorldXZToNormalized(worldPos.x, worldPos.z);
            Color pinCol = isAttuned ? ColSkyCyan : ColLocked;

            // Map Pin Button
            var pinGo = new GameObject($"MapWaypointPin_{listIndex}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            pinGo.transform.SetParent(_worldMapPinsLayer, false);
            RectTransform pinRt = pinGo.GetComponent<RectTransform>();
            SetAnchored(pinRt, norm, norm, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));

            Image halo = pinGo.GetComponent<Image>();
            halo.sprite = _sprites.BurstRing;
            halo.color = isAttuned ? new Color(0.30f, 0.88f, 1.00f, 0.85f) : new Color(0.45f, 0.54f, 0.66f, 0.45f);

            Image core = CreateImage("CoreDiamond", pinRt, _sprites.DiamondPip, pinCol);
            SetAnchored(core.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15f, 15f));

            Button pinBtn = pinGo.GetComponent<Button>();
            pinBtn.targetGraphic = halo;
            pinBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            pinBtn.onClick.AddListener(() => onClick?.Invoke());
            _worldMapDynamicObjects.Add(pinGo);

            // Side-Column Quick-Travel Row Button (fits up to 3 beacons cleanly in widened 290px column!)
            if (listIndex >= 3) return;
            Button rowBtn = CreatePanelButton($"WpListRow_{listIndex}", _worldMapWaypointListContainer,
                isAttuned ? new Color(0.08f, 0.20f, 0.34f, 0.94f) : new Color(0.06f, 0.09f, 0.16f, 0.80f),
                onClick);
            RectTransform rowRt = rowBtn.GetComponent<RectTransform>();
            SetAnchored(rowRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(listIndex * 50f)), new Vector2(0f, 44f));

            Image rowPip = CreateImage("RowPip", rowRt, _sprites.DiamondPip, pinCol);
            SetAnchored(rowPip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(12f, 12f));

            string titleStr = !string.IsNullOrWhiteSpace(displayName) ? displayName : (!string.IsNullOrWhiteSpace(zoneName) ? zoneName : $"Beacon {listIndex + 1}");
            TextMeshProUGUI rowTitle = CreateTmp("RowTitle", rowRt, titleStr, 11.8f, FontStyles.Bold, isAttuned ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.0f);
            SetAnchored(rowTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(26f, -5f), new Vector2(-96f, 18f));

            string zoneStr = !string.IsNullOrWhiteSpace(zoneName) && !string.Equals(zoneName, titleStr, StringComparison.OrdinalIgnoreCase)
                ? zoneName
                : (isAttuned ? "Fast-Travel Ready" : "Attune Beacon on Foot");
            TextMeshProUGUI rowZone = CreateTmp("RowZone", rowRt, zoneStr, 9.8f, FontStyles.Normal, isAttuned ? ColSkyCyan : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.2f);
            SetAnchored(rowZone.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(26f, 5f), new Vector2(-96f, 15f));

            TextMeshProUGUI rowStatus = CreateTmp("RowStatus", rowRt, isAttuned ? "TRAVEL >" : "LOCKED", 10.5f, FontStyles.Bold, isAttuned ? ColSkyCyan : ColLocked, TextAlignmentOptions.MidlineRight, fontOverride: _numericFont);
            SetAnchored(rowStatus.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(56f, 20f));

            _worldMapDynamicObjects.Add(rowBtn.gameObject);
        }

        private void HandleWaypointFastTravelClick(OverworldInteractable wp)
        {
            if (wp == null) return;
            if (!wp.IsActivatedWaypoint)
            {
                ShowToast("WAYPOINT LOCKED", $"Attune {wp.DisplayName} on foot to unlock fast travel.", ColAmber, 2.5f);
                return;
            }

            Vector3 targetPos = wp.FastTravelSpawnPoint != null
                ? wp.FastTravelSpawnPoint.position
                : wp.transform.position + Vector3.up * 0.25f;
            Quaternion targetRot = wp.FastTravelSpawnPoint != null
                ? wp.FastTravelSpawnPoint.rotation
                : Quaternion.identity;

            if (explorer != null)
                explorer.TeleportTo(targetPos, targetRot);

            ToggleFastTravelMap(false);
            string label = !string.IsNullOrWhiteSpace(wp.ZoneName) ? wp.ZoneName : wp.DisplayName;
            ShowToast("FAST TRAVEL COMPLETE", $"Arrived at {label}", ColSkyCyan, 2.5f);
            RefreshHudState();
        }

        private void ExecutePreviewFastTravel(string name, Vector3 pos)
        {
            if (explorer != null)
                explorer.TeleportTo(pos, Quaternion.identity);
            ToggleFastTravelMap(false);
            ShowToast("FAST TRAVEL COMPLETE", $"Arrived at {name}", ColSkyCyan, 2.5f);
        }

        private void UpdateWorldMapPlayerMarker()
        {
            if (_worldMapPlayerArrowRect == null) return;

            Vector3 p = GetPlayerWorldPos();
            Vector2 norm = WorldXZToNormalized(p.x, p.z);

            _worldMapPlayerArrowRect.anchorMin = norm;
            _worldMapPlayerArrowRect.anchorMax = norm;
            _worldMapPlayerArrowRect.anchoredPosition = Vector2.zero;
            _worldMapPlayerArrowRect.localEulerAngles = new Vector3(0f, 0f, -GetPlayerYawDeg());

            if (_worldMapViewConeRect != null)
            {
                _worldMapViewConeRect.anchorMin = norm;
                _worldMapViewConeRect.anchorMax = norm;
                _worldMapViewConeRect.anchoredPosition = Vector2.zero;
                _worldMapViewConeRect.localEulerAngles = new Vector3(0f, 0f, -GetCameraYawDeg());
            }
        }

        // ==================== Progress & Helper Calculations ====================
        private void ComputeProgressCounters(
            out int chestsOpened, out int chestsTotal,
            out int waypointsAttuned, out int waypointsTotal,
            out int pylonsActive, out int pylonsTotal,
            out bool bossDefeated, out bool bridgeUnlocked)
        {
            chestsOpened = 0;
            chestsTotal = 0;
            waypointsAttuned = 0;
            waypointsTotal = 0;
            pylonsActive = 0;
            pylonsTotal = 0;
            bossDefeated = false;

            for (int i = 0; i < _interactables.Count; i++)
            {
                OverworldInteractable item = _interactables[i];
                if (item == null) continue;
                switch (item.Kind)
                {
                    case InteractableKind.TreasureChest:
                        chestsTotal++;
                        if (item.IsConsumed) chestsOpened++;
                        break;
                    case InteractableKind.WaypointBeacon:
                        waypointsTotal++;
                        if (item.IsActivatedWaypoint) waypointsAttuned++;
                        break;
                    case InteractableKind.ResonancePylon:
                        pylonsTotal++;
                        if (item.IsConsumed) pylonsActive++;
                        break;
                    case InteractableKind.BossChallenge:
                        if (item.IsConsumed) bossDefeated = true;
                        break;
                }
            }

            for (int i = 0; i < _enemies.Count; i++)
            {
                OverworldEnemyPatrol e = _enemies[i];
                if (e != null && e.IsBossEncounter && e.IsDefeated)
                    bossDefeated = true;
            }

            if (_puzzleBridge != null)
            {
                if (_puzzleBridge.TotalCount > 0)
                {
                    pylonsActive = _puzzleBridge.ActivatedCount;
                    pylonsTotal = _puzzleBridge.TotalCount;
                }
            }

            bridgeUnlocked = IsSkyBridgeUnlocked();

            // Clean defaults if no world objects have been registered yet (e.g. standalone EditMode preview)
            if (chestsTotal == 0)
            {
                chestsTotal = 5;
                if (skyHub != null && skyHub.SaveData != null && skyHub.SaveData.OpenedChestIds != null)
                    chestsOpened = Mathf.Min(chestsTotal, skyHub.SaveData.OpenedChestIds.Count);
            }
            if (waypointsTotal == 0)
            {
                waypointsTotal = 3;
                if (skyHub != null && skyHub.SaveData != null && skyHub.SaveData.ActivatedWaypointIds != null)
                    waypointsAttuned = Mathf.Min(waypointsTotal, skyHub.SaveData.ActivatedWaypointIds.Count);
                else
                    waypointsAttuned = 1;
            }
            if (pylonsTotal == 0)
            {
                pylonsTotal = 3;
                if (skyHub != null && skyHub.SaveData != null && skyHub.SaveData.ActivatedPylonIds != null)
                    pylonsActive = Mathf.Min(pylonsTotal, skyHub.SaveData.ActivatedPylonIds.Count);
            }
        }

        private bool IsSkyBridgeUnlocked()
        {
            if (_puzzleBridge != null && _puzzleBridge.IsSolved) return true;
            if (skyHub != null && skyHub.SaveData != null && skyHub.SaveData.SkyBridgeUnlocked) return true;
            return false;
        }

        private IReadOnlyList<CharacterDefinitionSO> ResolvePartyDefinitions()
        {
            if (explorer != null && explorer.ExplorationParty != null && explorer.ExplorationParty.Count > 0)
                return explorer.ExplorationParty;
            if (skyHub != null)
                return skyHub.ResolveActiveSquadDefs();
            return null;
        }

        private Vector3 GetPlayerWorldPos()
        {
            if (explorer != null) return explorer.PlayerWorldPosition;
            return new Vector3(0f, -2.4f, -40f);
        }

        private float GetPlayerYawDeg()
        {
            if (explorer != null) return explorer.PlayerYawDeg;
            return 0f;
        }

        private float GetCameraYawDeg()
        {
            if (overworldCamera != null) return overworldCamera.Yaw;
            return GetPlayerYawDeg();
        }

        private Vector2 WorldXZToNormalized(float worldX, float worldZ)
        {
            float u = Mathf.InverseLerp(worldMinXZ.x, worldMaxXZ.x, worldX);
            float v = Mathf.InverseLerp(worldMinXZ.y, worldMaxXZ.y, worldZ);
            return new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
        }

        private static string BuildDefaultPrompt(OverworldInteractable item)
        {
            return item.Kind switch
            {
                InteractableKind.WaypointBeacon => item.IsActivatedWaypoint ? "Rest at Waypoint" : "Attune Sky Waypoint",
                InteractableKind.TreasureChest => $"Open {item.ChestRarity} Chest",
                InteractableKind.BreakableAmphora => "Shatter Sky Amphora",
                InteractableKind.ResonancePylon => "Resonate Bridge Pylon",
                InteractableKind.NpcDialogue => $"Speak with {item.DisplayName}",
                InteractableKind.BossChallenge => $"Challenge {item.DisplayName}",
                _ => $"Interact: {item.DisplayName}"
            };
        }

        private static string BuildInteractSubtitle(OverworldInteractable item)
        {
            if (item == null) return "";
            if (item.Kind == InteractableKind.TreasureChest && (item.GemReward > 0 || item.TokenReward > 0))
            {
                string g = item.GemReward > 0 ? $"+{item.GemReward:N0} GEMS" : "";
                string t = item.TokenReward > 0 ? $"+{item.TokenReward} TOKENS" : "";
                string sep = (!string.IsNullOrEmpty(g) && !string.IsNullOrEmpty(t)) ? "  •  " : "";
                return $"{item.DisplayName?.ToUpperInvariant()}  ({g}{sep}{t})";
            }
            if (!string.IsNullOrWhiteSpace(item.DisplayName) && !string.Equals(item.DisplayName, item.ActionPrompt, StringComparison.OrdinalIgnoreCase))
                return item.DisplayName.ToUpperInvariant();
            return !string.IsNullOrWhiteSpace(item.ZoneName) ? item.ZoneName.ToUpperInvariant() : "";
        }

        // ==================== Procedural 1:1 Archipelago Map Texture Baker ====================
        private void EnsureArchipelagoMapTexture(bool forceRebuild)
        {
            bool bridgeUnlocked = IsSkyBridgeUnlocked();
            if (!forceRebuild && !_mapTexDirty && _archipelagoMapTex != null && _mapBakedBridgeUnlocked == bridgeUnlocked)
                return;

            _mapBakedBridgeUnlocked = bridgeUnlocked;
            _mapTexDirty = false;

            const int texW = 600;
            const int texH = 500;

            if (_archipelagoMapTex == null)
            {
                _archipelagoMapTex = new Texture2D(texW, texH, TextureFormat.RGBA32, mipChain: false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _archipelagoMapSprite = Sprite.Create(_archipelagoMapTex, new Rect(0, 0, texW, texH), new Vector2(0.5f, 0.5f), 100f);
            }

            var pixels = new Color32[texW * texH];
            float minX = worldMinXZ.x;
            float maxX = worldMaxXZ.x;
            float minZ = worldMinXZ.y;
            float maxZ = worldMaxXZ.y;
            float spanX = Mathf.Max(1f, maxX - minX);
            float spanZ = Mathf.Max(1f, maxZ - minZ);

            // Golden Shortcut Sky-Bridge endpoints
            const float sbAx = -28.5f, sbAz = -21.5f;
            const float sbBx = -4.2f, sbBz = -14.1f;
            const float sbDx = sbBx - sbAx;
            const float sbDz = sbBz - sbAz;
            const float sbLenSq = sbDx * sbDx + sbDz * sbDz;
            float sbLen = Mathf.Sqrt(sbLenSq);

            for (int py = 0; py < texH; py++)
            {
                float wz = minZ + ((py + 0.5f) / texH) * spanZ;
                float ny = (py + 0.5f) / texH;

                for (int px = 0; px < texW; px++)
                {
                    float wx = minX + ((px + 0.5f) / texW) * spanX;
                    float nx = (px + 0.5f) / texW;

                    // 1. Deep Celestial Sapphire Cloud-Sea Background + Astrolabe Grid
                    float radVignette = Mathf.Sqrt((nx - 0.5f) * (nx - 0.5f) + (ny - 0.5f) * (ny - 0.5f));
                    float bgR = Mathf.Lerp(0.055f, 0.025f, radVignette * 1.4f);
                    float bgG = Mathf.Lerp(0.115f, 0.055f, radVignette * 1.4f);
                    float bgB = Mathf.Lerp(0.235f, 0.130f, radVignette * 1.4f);

                    // Subtle astrolabe latitude/longitude lines every 15m
                    float gridX = Mathf.Abs(Mathf.Repeat(wx + 7.5f, 15f) - 7.5f);
                    float gridZ = Mathf.Abs(Mathf.Repeat(wz + 7.5f, 15f) - 7.5f);
                    float gridLine = Mathf.Max(
                        Mathf.Clamp01(1f - gridX / 0.22f),
                        Mathf.Clamp01(1f - gridZ / 0.22f));

                    // Faint concentric astrolabe rings around Colonnade Plaza (0, -34)
                    float distPlaza = Mathf.Sqrt(wx * wx + (wz + 34f) * (wz + 34f));
                    float astroRing = Mathf.Max(
                        Mathf.Clamp01(1f - Mathf.Abs(distPlaza - 26f) / 0.26f),
                        Mathf.Clamp01(1f - Mathf.Abs(distPlaza - 52f) / 0.28f));

                    float gridAlpha = Mathf.Clamp01(gridLine * 0.10f + astroRing * 0.14f);
                    float r = Mathf.Lerp(bgR, 0.28f, gridAlpha);
                    float g = Mathf.Lerp(bgG, 0.56f, gridAlpha);
                    float b = Mathf.Lerp(bgB, 0.84f, gridAlpha);

                    // 2. Exact 1:1 Archipelago Island & Bridge SDFs
                    // Zone 1: Meridian Skiff Wharf + SW Jetty
                    float dWharf = SdChamferBox(wx, wz, 0f, -66f, 12f, 9f, 2.0f);
                    float dJetty = SdChamferBox(wx, wz, -5.5f, -78.5f, 2.5f, 3.5f, 0.6f);
                    float dZone1 = Mathf.Min(dWharf, dJetty);

                    // Stairway A: X in [-4,+4], Z in [-57,-48]
                    float dStairA = SdChamferBox(wx, wz, 0f, -52.5f, 4f, 4.5f, 0f);

                    // Zone 2: Starlight Colonnade Plaza ellipse (0, -34), Rx=17, Rz=14
                    float dZone2 = SdEllipse(wx, wz, 0f, -34f, 17f, 14f);

                    // West & East Marble Bridges
                    float dWestBridge = SdChamferBox(wx, wz, -23f, -34f, 6f, 2.7f, 0f);
                    float dEastBridge = SdChamferBox(wx, wz, 23f, -34f, 6f, 2.7f, 0f);

                    // Zone 3A: Whispering Blossom Garden X in [-57,-29], Z in [-48,-20]
                    float dZone3A = SdChamferBox(wx, wz, -43f, -34f, 14f, 14f, 4.2f);

                    // Zone 3B: Astral Observatory Deck circle (+43,-34), R=14
                    float dZone3B = SdCircle(wx, wz, 43f, -34f, 14f);

                    // Stairway B (Grand Ascent) + Mid-Landing
                    float dStairB = Mathf.Min(
                        SdChamferBox(wx, wz, 0f, -14f, 3.5f, 6f, 0f),
                        SdChamferBox(wx, wz, 0f, -14.1f, 5.1f, 1.2f, 0.5f));

                    // Zone 4: Upper Meridian Gate Sanctum circle (0,0), R=8.05
                    float dZone4 = SdCircle(wx, wz, 0f, 0f, 8.05f);

                    float dLand = Mathf.Min(dZone1, dStairA);
                    dLand = Mathf.Min(dLand, dZone2);
                    dLand = Mathf.Min(dLand, dWestBridge);
                    dLand = Mathf.Min(dLand, dEastBridge);
                    dLand = Mathf.Min(dLand, dZone3A);
                    dLand = Mathf.Min(dLand, dZone3B);
                    dLand = Mathf.Min(dLand, dStairB);
                    dLand = Mathf.Min(dLand, dZone4);

                    // 3. Golden Shortcut Sky-Bridge: (-28.5, -21.5) -> (-4.2, -14.1)
                    float sbH = Mathf.Clamp01(((wx - sbAx) * sbDx + (wz - sbAz) * sbDz) / sbLenSq);
                    float sbProjX = sbAx + sbDx * sbH;
                    float sbProjZ = sbAz + sbDz * sbH;
                    float dSkyBridge = Mathf.Sqrt((wx - sbProjX) * (wx - sbProjX) + (wz - sbProjZ) * (wz - sbProjZ)) - 1.35f;

                    // Outer floating-island cloud-sea drop halo
                    if (dLand > 0f && dLand < 3.6f)
                    {
                        float halo = Mathf.Clamp01(1f - dLand / 3.6f);
                        halo = halo * halo * 0.34f;
                        r = Mathf.Lerp(r, 0.24f, halo);
                        g = Mathf.Lerp(g, 0.64f, halo);
                        b = Mathf.Lerp(b, 0.96f, halo);
                    }

                    // Render Sky-Bridge over ocean (dashed gold when locked, glowing solid gold when unlocked!)
                    if (dSkyBridge < 2.2f && dLand > 0f)
                    {
                        if (bridgeUnlocked)
                        {
                            if (dSkyBridge < 2.2f && dSkyBridge > 0f)
                            {
                                float glow = Mathf.Clamp01(1f - dSkyBridge / 2.2f);
                                glow = glow * glow * 0.52f;
                                r = Mathf.Lerp(r, 1.00f, glow);
                                g = Mathf.Lerp(g, 0.80f, glow);
                                b = Mathf.Lerp(b, 0.25f, glow);
                            }
                            float bridgeMask = Mathf.Clamp01(0.5f - dSkyBridge * 2.5f);
                            if (bridgeMask > 0.001f)
                            {
                                float core = Mathf.Clamp01(-dSkyBridge / 1.35f);
                                float br = Mathf.Lerp(0.92f, 1.00f, core);
                                float bg = Mathf.Lerp(0.68f, 0.93f, core);
                                float bb = Mathf.Lerp(0.18f, 0.56f, core);
                                r = Mathf.Lerp(r, br, bridgeMask);
                                g = Mathf.Lerp(g, bg, bridgeMask);
                                b = Mathf.Lerp(b, bb, bridgeMask);
                            }
                        }
                        else
                        {
                            float along = sbH * sbLen;
                            bool dashOn = Mathf.Repeat(along, 3.0f) < 1.75f;
                            float bridgeMask = dashOn ? Mathf.Clamp01(0.5f - dSkyBridge * 2.5f) : 0f;
                            if (bridgeMask > 0.001f)
                            {
                                float a = bridgeMask * 0.52f;
                                r = Mathf.Lerp(r, 0.86f, a);
                                g = Mathf.Lerp(g, 0.68f, a);
                                b = Mathf.Lerp(b, 0.28f, a);
                            }
                        }
                    }

                    // Render Island & Bridge Architectural Blueprint Fill + Rim
                    float landMask = Mathf.Clamp01(0.5f - dLand * 2.5f);
                    if (landMask > 0.001f)
                    {
                        // Subtle biome elevation tint per island
                        float fillR = 0.14f, fillG = 0.27f, fillB = 0.46f;
                        float rimR = 0.45f, rimG = 0.80f, rimB = 0.98f;

                        if (dZone4 <= 0.3f)
                        {
                            // Zone 4 Sanctum: regal gold-trimmed ivory-blue
                            fillR = 0.22f; fillG = 0.34f; fillB = 0.54f;
                            rimR = 1.00f; rimG = 0.82f; rimB = 0.32f;
                        }
                        else if (dZone3A <= 0.3f)
                        {
                            // Zone 3A Blossom Garden: delicate sakura-azure sheen
                            fillR = 0.19f; fillG = 0.28f; fillB = 0.47f;
                            rimR = 0.58f; rimG = 0.88f; rimB = 0.82f;
                        }
                        else if (dZone3B <= 0.3f)
                        {
                            // Zone 3B Observatory Deck: astral sapphire-indigo
                            fillR = 0.14f; fillG = 0.24f; fillB = 0.48f;
                            rimR = 0.52f; rimG = 0.78f; rimB = 1.00f;
                        }
                        else if (dZone1 <= 0.3f)
                        {
                            // Zone 1 Wharf: deeper harbor blue
                            fillR = 0.12f; fillG = 0.24f; fillB = 0.42f;
                        }

                        // Inner architectural bevel shading
                        float innerShade = Mathf.Clamp01(-dLand / 5.5f);
                        fillR += innerShade * 0.05f;
                        fillG += innerShade * 0.07f;
                        fillB += innerShade * 0.08f;

                        // Stair-step architectural ticks on Stairway A and Stairway B
                        if ((dStairA < -0.3f && dZone1 > 0.2f && dZone2 > 0.2f) ||
                            (dStairB < -0.3f && dZone2 > 0.2f && dZone4 > 0.2f))
                        {
                            float step = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Repeat(wz, 1.5f) - 0.75f) / 0.18f);
                            fillR = Mathf.Lerp(fillR, 0.52f, step * 0.35f);
                            fillG = Mathf.Lerp(fillG, 0.78f, step * 0.35f);
                            fillB = Mathf.Lerp(fillB, 0.96f, step * 0.35f);
                        }

                        // Architectural Landmarks etched crisp inside each island:
                        // Astrolabe Fountain at (0, -34), R = 4.2
                        float dFountain = Mathf.Abs(SdCircle(wx, wz, 0f, -34f, 4.2f));
                        float dFountainInner = Mathf.Abs(SdCircle(wx, wz, 0f, -34f, 1.9f));
                        float fountainRing = Mathf.Max(
                            Mathf.Clamp01(1f - dFountain / 0.42f),
                            Mathf.Clamp01(1f - dFountainInner / 0.32f));
                        if (fountainRing > 0.01f)
                        {
                            fillR = Mathf.Lerp(fillR, 0.36f, fountainRing * 0.75f);
                            fillG = Mathf.Lerp(fillG, 0.88f, fountainRing * 0.75f);
                            fillB = Mathf.Lerp(fillB, 1.00f, fountainRing * 0.75f);
                        }

                        // Blossom Garden Gazebo at (-48.5, -34), R = 4.6
                        float dGazebo = Mathf.Abs(SdCircle(wx, wz, -48.5f, -34f, 4.6f));
                        float gazeboRing = Mathf.Clamp01(1f - dGazebo / 0.42f);
                        if (gazeboRing > 0.01f)
                        {
                            fillR = Mathf.Lerp(fillR, 0.96f, gazeboRing * 0.70f);
                            fillG = Mathf.Lerp(fillG, 0.82f, gazeboRing * 0.70f);
                            fillB = Mathf.Lerp(fillB, 0.44f, gazeboRing * 0.70f);
                        }

                        // Astral Observatory Orrery at (+43, -34), R = 6.2 & inner 3.1
                        float dOrrery = Mathf.Abs(SdCircle(wx, wz, 43f, -34f, 6.2f));
                        float dOrreryInner = Mathf.Abs(SdCircle(wx, wz, 43f, -34f, 3.1f));
                        float orreryRing = Mathf.Max(
                            Mathf.Clamp01(1f - dOrrery / 0.42f),
                            Mathf.Clamp01(1f - dOrreryInner / 0.34f));
                        if (orreryRing > 0.01f)
                        {
                            fillR = Mathf.Lerp(fillR, 0.76f, orreryRing * 0.72f);
                            fillG = Mathf.Lerp(fillG, 0.62f, orreryRing * 0.72f);
                            fillB = Mathf.Lerp(fillB, 1.00f, orreryRing * 0.72f);
                        }

                        // Zone 4 Sanctum Meridian Gate Arch at (0, +7.6) & Boss Sigil at (0, +2.55)
                        float dGateArch = SdChamferBox(wx, wz, 0f, 7.2f, 3.5f, 0.65f, 0.25f);
                        float gateMask = Mathf.Clamp01(0.5f - dGateArch * 2.5f);
                        if (gateMask > 0.01f)
                        {
                            fillR = Mathf.Lerp(fillR, 1.00f, gateMask * 0.92f);
                            fillG = Mathf.Lerp(fillG, 0.84f, gateMask * 0.92f);
                            fillB = Mathf.Lerp(fillB, 0.34f, gateMask * 0.92f);
                        }

                        float dBossRing = Mathf.Abs(SdCircle(wx, wz, 0f, 2.55f, 2.8f));
                        float bossRing = Mathf.Clamp01(1f - dBossRing / 0.36f);
                        if (bossRing > 0.01f)
                        {
                            fillR = Mathf.Lerp(fillR, 0.96f, bossRing * 0.55f);
                            fillG = Mathf.Lerp(fillG, 0.36f, bossRing * 0.55f);
                            fillB = Mathf.Lerp(fillB, 0.36f, bossRing * 0.55f);
                        }

                        // Crisp Architectural Border Rim
                        float rim = Mathf.Clamp01(1f - Mathf.Abs(dLand + 0.42f) / 0.48f);
                        float fr = Mathf.Lerp(fillR, rimR, rim * 0.88f);
                        float fg = Mathf.Lerp(fillG, rimG, rim * 0.88f);
                        float fb = Mathf.Lerp(fillB, rimB, rim * 0.88f);

                        r = Mathf.Lerp(r, fr, landMask);
                        g = Mathf.Lerp(g, fg, landMask);
                        b = Mathf.Lerp(b, fb, landMask);
                    }

                    pixels[py * texW + px] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                        255);
                }
            }

            _archipelagoMapTex.SetPixels32(pixels);
            _archipelagoMapTex.Apply(updateMipmaps: false, makeNoLongerReadable: false);

            if (_minimapMapImage != null) _minimapMapImage.sprite = _archipelagoMapSprite;
            if (_worldMapImage != null) _worldMapImage.sprite = _archipelagoMapSprite;
        }

        private static float SdCircle(float px, float pz, float cx, float cz, float radius)
        {
            float dx = px - cx;
            float dz = pz - cz;
            return Mathf.Sqrt(dx * dx + dz * dz) - radius;
        }

        private static float SdChamferBox(float px, float pz, float cx, float cz, float hx, float hz, float chamfer)
        {
            float ax = Mathf.Abs(px - cx);
            float az = Mathf.Abs(pz - cz);
            float dx = ax - hx;
            float dz = az - hz;
            float outX = dx > 0f ? dx : 0f;
            float outZ = dz > 0f ? dz : 0f;
            float dBox = Mathf.Sqrt(outX * outX + outZ * outZ) + Mathf.Min(Mathf.Max(dx, dz), 0f);
            if (chamfer <= 0f) return dBox;
            float dCut = (dx + dz + chamfer) * 0.70710678f;
            return Mathf.Max(dBox, dCut);
        }

        private static float SdEllipse(float px, float pz, float cx, float cz, float rx, float rz)
        {
            float x = px - cx;
            float z = pz - cz;
            float qx = x / rx;
            float qz = z / rz;
            float k0 = Mathf.Sqrt(qx * qx + qz * qz);
            if (k0 < 0.0001f) return -Mathf.Min(rx, rz);
            float gx = x / (rx * rx);
            float gz = z / (rz * rz);
            float k1 = Mathf.Sqrt(gx * gx + gz * gz);
            return k0 * (k0 - 1f) / k1;
        }

        // ==================== Custom Procedural Overworld UI Sprites ====================
        private void BuildCustomProceduralSprites()
        {
            _minimapBezelSprite = BuildMinimapBezelSprite(192);
            _playerChevronSprite = BuildPlayerChevronSprite(64);
            _viewConeSprite = BuildViewConeSprite(128);
            _starEmblemSprite = BuildStarEmblemSprite(64);
            _radialSunburstSprite = BuildRadialSunburstSprite(256);
            _squarePipSprite = BuildRoundedSquarePipSprite(40);
        }

        private Sprite BuildMinimapBezelSprite(int size)
        {
            Texture2D tex = CreateOwnedTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float outerR = size * 0.488f;
            float innerR = size * 0.436f;
            float innerHairR = size * 0.422f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float ringSdf = Mathf.Max(dist - outerR, innerR - dist);
                    float mainAlpha = Mathf.Clamp01(0.5f - ringSdf);

                    float hairSdf = Mathf.Abs(dist - innerHairR) - 0.9f;
                    float hairAlpha = Mathf.Clamp01(0.5f - hairSdf) * 0.70f;

                    // Subtle 8-point antique gold compass filigree highlight
                    float sheen = 0.72f + 0.28f * Mathf.Cos(ang * 4f);
                    float topLight = 0.85f + 0.15f * (dy / outerR);
                    Color goldCol = new Color(
                        Mathf.Clamp01(0.95f * sheen * topLight),
                        Mathf.Clamp01(0.77f * sheen * topLight),
                        Mathf.Clamp01(0.32f * sheen * topLight),
                        1f);

                    float alpha = Mathf.Max(mainAlpha, hairAlpha);
                    Color finalCol = mainAlpha >= hairAlpha ? goldCol : new Color(0.55f, 0.86f, 1f, 1f);
                    finalCol.a = alpha;
                    cols[y * size + x] = finalCol;
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateOwnedSprite(tex);
        }

        private Sprite BuildPlayerChevronSprite(int size)
        {
            Texture2D tex = CreateOwnedTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;

            // Crisp HSR notched arrowhead pointing UP (+Y)
            Vector2 tip = new Vector2(0f, size * 0.39f);
            Vector2 leftWing = new Vector2(-size * 0.30f, -size * 0.30f);
            Vector2 rightWing = new Vector2(size * 0.30f, -size * 0.30f);
            Vector2 notch = new Vector2(0f, -size * 0.12f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - c, y + 0.5f - c);
                    float dLeftTri = SdTriangle(p, tip, leftWing, notch);
                    float dRightTri = SdTriangle(p, tip, notch, rightWing);
                    float sdf = Mathf.Min(dLeftTri, dRightTri);

                    float outlineAlpha = Mathf.Clamp01(0.5f - (sdf - 2.6f));
                    float fillAlpha = Mathf.Clamp01(0.5f - sdf);

                    Color outlineCol = new Color(0.03f, 0.06f, 0.14f, 0.96f);
                    Color fillCol = p.x < 0f
                        ? new Color(1.00f, 0.88f, 0.42f, 1f)
                        : new Color(1.00f, 0.76f, 0.18f, 1f);

                    Color outC = Color.Lerp(outlineCol, fillCol, fillAlpha);
                    outC.a = outlineAlpha;
                    cols[y * size + x] = outC;
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateOwnedSprite(tex);
        }

        private Sprite BuildViewConeSprite(int size)
        {
            Texture2D tex = CreateOwnedTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float maxR = size * 0.48f;
            float halfAngleRad = 34f * Mathf.Deg2Rad;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r < 1f || r > maxR || dy < -1f)
                    {
                        cols[y * size + x] = Color.clear;
                        continue;
                    }

                    // Angle measured from UP (+Y)
                    float angleFromNorth = Mathf.Abs(Mathf.Atan2(dx, dy));
                    float angularMask = Mathf.Clamp01((halfAngleRad - angleFromNorth) / (6f * Mathf.Deg2Rad));
                    float radialFade = Mathf.Clamp01(1f - r / maxR);
                    radialFade = Mathf.Pow(radialFade, 1.35f);
                    float innerMask = Mathf.Clamp01((r - 4f) / 6f);

                    float alpha = angularMask * radialFade * innerMask;
                    cols[y * size + x] = new Color(0.76f, 0.96f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateOwnedSprite(tex);
        }

        private Sprite BuildStarEmblemSprite(int size)
        {
            Texture2D tex = CreateOwnedTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float rOuter = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - c);
                    float dy = Mathf.Abs(y + 0.5f - c);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    // Crisp 4-point celestial star + inner core diamond
                    float starA = (dx * 0.36f + dy) - rOuter * 0.50f;
                    float starB = (dy * 0.36f + dx) - rOuter * 0.50f;
                    float sdfStar = Mathf.Min(Mathf.Max(starA, dx - rOuter), Mathf.Max(starB, dy - rOuter));
                    float sdfCore = (dx + dy - rOuter * 0.56f) * 0.7071f;
                    float sdf = Mathf.Min(sdfStar, sdfCore);

                    float outlineA = Mathf.Clamp01(0.5f - (sdf - 2.2f));
                    float fillA = Mathf.Clamp01(0.5f - sdf);
                    float coreGlow = Mathf.Clamp01(1f - dist / (rOuter * 0.65f));

                    Color outlineCol = new Color(0.52f, 0.08f, 0.12f, 0.96f);
                    Color fillCol = Color.Lerp(new Color(1.00f, 0.72f, 0.22f, 1f), Color.white, coreGlow * 0.65f);
                    Color res = Color.Lerp(outlineCol, fillCol, fillA);
                    res.a = outlineA;
                    cols[y * size + x] = res;
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateOwnedSprite(tex);
        }

        private Sprite BuildRadialSunburstSprite(int size)
        {
            Texture2D tex = CreateOwnedTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float maxR = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / maxR;
                    if (r >= 1f)
                    {
                        cols[y * size + x] = Color.clear;
                        continue;
                    }

                    float ang = Mathf.Atan2(dy, dx);
                    float rays = 0.5f + 0.5f * Mathf.Cos(ang * 16f);
                    float fineRays = 0.5f + 0.5f * Mathf.Cos(ang * 32f + 0.4f);
                    float rayStrength = Mathf.Pow(rays, 2.2f) * 0.70f + Mathf.Pow(fineRays, 3.5f) * 0.30f;

                    float radial = Mathf.Clamp01(1f - r);
                    float centerCore = Mathf.Pow(radial, 2.6f);
                    float alpha = Mathf.Clamp01(centerCore * 0.78f + rayStrength * radial * 0.52f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateOwnedSprite(tex);
        }

        private Sprite BuildRoundedSquarePipSprite(int size)
        {
            Texture2D tex = CreateOwnedTex(size, size);
            var cols = new Color[size * size];
            float c = size * 0.5f;
            float half = size * 0.34f;
            float bevel = size * 0.09f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - c;
                    float py = y + 0.5f - c;
                    float sdf = SdChamferBox(px, py, 0f, 0f, half, half, bevel);
                    float outlineA = Mathf.Clamp01(0.5f - (sdf - 2.0f));
                    float fillA = Mathf.Clamp01(0.5f - sdf);
                    Color outC = Color.Lerp(new Color(0.05f, 0.08f, 0.14f, 0.95f), Color.white, fillA);
                    outC.a = outlineA;
                    cols[y * size + x] = outC;
                }
            }

            tex.SetPixels(cols);
            tex.Apply();
            return CreateOwnedSprite(tex);
        }

        private static float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private Texture2D CreateOwnedTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _ownedTextures.Add(t);
            return t;
        }

        private Sprite CreateOwnedSprite(Texture2D tex)
        {
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            _ownedSprites.Add(sp);
            return sp;
        }

        private void DestroyOwnedAssets()
        {
            if (_archipelagoMapSprite != null)
            {
                DestroyObjectSafe(_archipelagoMapSprite);
                _archipelagoMapSprite = null;
            }
            if (_archipelagoMapTex != null)
            {
                DestroyObjectSafe(_archipelagoMapTex);
                _archipelagoMapTex = null;
            }

            for (int i = 0; i < _ownedSprites.Count; i++)
                if (_ownedSprites[i] != null) DestroyObjectSafe(_ownedSprites[i]);
            _ownedSprites.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
                if (_ownedTextures[i] != null) DestroyObjectSafe(_ownedTextures[i]);
            _ownedTextures.Clear();
        }

        // ==================== UI Factory Helpers (Exact Celestial Glass Pattern) ====================
        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static void ClearChildren(RectTransform container)
        {
            if (container == null) return;
            for (int i = container.childCount - 1; i >= 0; i--)
                DestroyObjectSafe(container.GetChild(i).gameObject);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private RectTransform CreatePanel(string name, Transform parent, Color color, Vector2 size, bool withGoldFiligree = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = (uiTheme != null && uiTheme.CelestialPanelSprite != null) ? uiTheme.CelestialPanelSprite : _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = color;
            if (uiTheme != null && uiTheme.CelestialGlassMat != null && color.r < 0.35f && color.g < 0.42f)
                img.material = uiTheme.CelestialGlassMat;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            if (withGoldFiligree && uiTheme != null && uiTheme.GoldFiligreeFrameSprite != null)
            {
                var rim = new GameObject("GoldFiligreeRim", typeof(RectTransform), typeof(Image));
                rim.transform.SetParent(rt, false);
                var rimImg = rim.GetComponent<Image>();
                rimImg.sprite = uiTheme.GoldFiligreeFrameSprite;
                rimImg.type = Image.Type.Sliced;
                rimImg.color = new Color(1f, 0.96f, 0.85f, 0.84f);
                rimImg.raycastTarget = false;
                StretchFull(rim.GetComponent<RectTransform>());
            }
            return rt;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void AddSlant(Graphic graphic, float shearX = 0.11f)
        {
            if (graphic == null) return;
            UiSlantEffect slant = graphic.gameObject.GetComponent<UiSlantEffect>();
            if (slant == null) slant = graphic.gameObject.AddComponent<UiSlantEffect>();
            slant.shearX = shearX;
        }

        private TextMeshProUGUI CreateTmp(
            string name,
            Transform parent,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            bool wrap = false,
            float autoSizeMin = 0f,
            TMP_FontAsset fontOverride = null,
            float outlineWidth = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset chosen = fontOverride != null ? fontOverride : _font;
            if (chosen != null) tmp.font = chosen;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.extraPadding = true;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            if (autoSizeMin > 0f)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = autoSizeMin;
                tmp.fontSizeMax = fontSize;
            }
            if (outlineWidth > 0f)
            {
                tmp.outlineWidth = outlineWidth;
                tmp.outlineColor = ColOutlineNavy;
            }
            return tmp;
        }

        private Button CreatePanelButton(string name, Transform parent, Color bgColor, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = (uiTheme != null && uiTheme.CelestialPanelSprite != null) ? uiTheme.CelestialPanelSprite : _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            if (uiTheme != null && uiTheme.CelestialGlassMat != null && bgColor.r < 0.35f && bgColor.g < 0.42f)
                img.material = uiTheme.CelestialGlassMat;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        private RectTransform CreateSlantedMaskedBar(string name, Transform parent, Vector2 topLeftPos, Vector2 size, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Mask));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _sprites.SlantedBarMask;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = false;
            var mask = go.GetComponent<Mask>();
            mask.showMaskGraphic = true;

            var rt = go.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, size);
            return rt;
        }

        private static Image CreateSolidBarFill(string name, RectTransform track, Color color)
        {
            Image fill = CreateImage(name, track, null, color);
            StretchFull(fill.rectTransform);
            return fill;
        }

        private static void SetBarWidth(Image fill, float ratio)
        {
            if (fill == null) return;
            float safe = float.IsNaN(ratio) || float.IsInfinity(ratio) ? 0f : Mathf.Clamp01(ratio);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(safe, 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchored(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
