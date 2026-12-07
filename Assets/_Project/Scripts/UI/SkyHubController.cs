using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
using BeyondTheBlue.Overworld;
using BeyondTheBlue.Story;
using BeyondTheBlue.VFX;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace BeyondTheBlue.UI
{
    public enum SkyHubView
    {
        SanctuaryHome = 0,
        SquadLoadout = 1,
        HorizonGate = 2,
        PullRitual = 3,
        PullResults = 4,
        InBattle = 5,
        ChronicleDreams = 6,
        Overworld = 7,
        PullFiveStarReveal = 8
    }

    /// <summary>
    /// Phase 4 AAA Sky Sanctuary Hub, Open-Left 3D Squad/Driftfruit Loadout, Full-Bleed Live-3D Horizon Gate Banner,
    /// Full-Screen 5-Star Splash Reveal & Frameless Slanted Light-Pillar 10-Pull Showcase.
    /// Shares one persistent PlayerSaveData profile with Step0BattleHUD and orchestrates clean transitions
    /// between Overworld <-> Sanctuary Hub <-> Live Combat <-> 3D Horizon Gate Pull Ritual with zero leaked rigs.
    /// </summary>
    public class SkyHubController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private CombatStateMachine battle;
        [SerializeField] private Step0BattleHUD battleHud;
        [SerializeField] private BattleCameraController battleCamera;
        [SerializeField] private SkyArenaAtmosphereController atmosphere;
        [SerializeField] private BannerDefinitionSO activeBanner;
        [SerializeField] private UiThemeAssets uiTheme;

        [Header("Catalog")]
        [SerializeField] private List<CharacterDefinitionSO> heroCatalog = new List<CharacterDefinitionSO>();
        [SerializeField] private List<DriftfruitSO> fruitCatalog = new List<DriftfruitSO>();
        [SerializeField] private List<CharacterDefinitionSO> storyCharacterCatalog = new List<CharacterDefinitionSO>();

        [Header("Semi-Open-World Overworld References")]
        [SerializeField] private OverworldExplorationController overworldExplorer;
        [SerializeField] private OverworldCameraController overworldCamera;
        [SerializeField] private OverworldHudController overworldHud;
        [SerializeField] private GameObject overworldBossAnchor;
        [SerializeField] private bool startInOverworldOnPlay = true;

        // Phase 4 Honkai: Star Rail / Wuthering Waves Obsidian-Celestial Glass & Antique Gold Palette
        private static readonly Color ColBgDark = new Color(0.035f, 0.060f, 0.125f, 0.86f);
        private static readonly Color ColBgGlass = new Color(0.045f, 0.075f, 0.155f, 0.80f);
        private static readonly Color ColBgCard = new Color(0.060f, 0.105f, 0.205f, 0.88f);
        private static readonly Color ColBgCardActive = new Color(0.115f, 0.215f, 0.380f, 0.94f);
        private static readonly Color ColBgDisabled = new Color(0.045f, 0.070f, 0.130f, 0.72f);
        private static readonly Color ColObsidianPill = new Color(0.030f, 0.052f, 0.110f, 0.80f);
        private static readonly Color ColIvoryPearl = new Color(0.955f, 0.938f, 0.892f, 0.96f);
        private static readonly Color ColDarkInk = new Color(0.075f, 0.105f, 0.185f, 1f);
        private static readonly Color ColTextIce = new Color(0.90f, 0.94f, 1.00f, 1f);
        private static readonly Color ColTextSoft = new Color(0.72f, 0.81f, 0.94f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color ColChampagne = new Color(0.98f, 0.88f, 0.62f, 1f);
        private static readonly Color ColAntiqueHairline = new Color(0.92f, 0.78f, 0.44f, 0.74f);
        private static readonly Color ColMolten = new Color(0.94f, 0.68f, 0.18f, 0.98f);
        private static readonly Color ColCrimson = new Color(0.88f, 0.22f, 0.26f, 1f);
        private static readonly Color ColCoralWarn = new Color(1.00f, 0.56f, 0.48f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.90f, 0.58f, 1f);
        private static readonly Color ColViolet = new Color(0.80f, 0.58f, 1.00f, 1f);
        private static readonly Color ColVioletStar = new Color(0.96f, 0.82f, 1.00f, 1f);

        // Cinema camera framing constants
        private static readonly Vector3 HorizonGateCamPos = new Vector3(-0.55f, 1.55f, -2.55f);
        private static readonly Vector3 HorizonGateCamLookAt = new Vector3(0.25f, 1.48f, 1.85f);
        private const float HorizonGateCamFov = 38f;

        private static readonly Vector3 SquadLoadoutCamPos = new Vector3(1.65f, 1.75f, -5.60f);
        private static readonly Vector3 SquadLoadoutCamLookAt = new Vector3(1.85f, 1.35f, 1.10f);
        private const float SquadLoadoutCamFov = 45f;

        private AnimeUiSprites _sprites;
        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;
        private TMP_FontAsset _subheaderFont;
        private TMP_FontAsset _numericFont;
        private Canvas _hubCanvas;
        private RectTransform _canvasRect;

        private PullRitualDirector _ritualDirector;
        private StoryDialogueOverlay _storyOverlay;
        private CombatVfxController _vfx;
        private CombatAudioService _audio;

        private GachaEngine _gachaEngine;
        private IEconomyService _economy;
        private PlayerSaveData _save;
        private BannerPoolSnapshot _bannerSnap;

        private readonly List<PullResult> _lastPulls = new List<PullResult>();
        private readonly List<PullResult> _pendingFiveStarReveals = new List<PullResult>();
        private int _currentFiveStarIndex;
        private float _revealElapsed;
        private bool _revealAnimating;
        private float _gateToastTimer;

        private SkyHubView _currentView = SkyHubView.SanctuaryHome;
        private int _selectedEncounterTier;
        private int _selectedSquadSlot = 1; // Default highlight Soraia Kael (center slot)
        private bool _isStartingPull;
        private bool _isTransitioningBattle;
        private bool _returnToOverworldAfterBattle;
        private OverworldEnemyPatrol _activeOverworldEnemy;
        private BattleEncounterConfig _pendingOverworldConfig;
        private Vector3 _savedOverworldPos;
        private Quaternion _savedOverworldRot = Quaternion.identity;
        private CombatStateMachine _subscribedBattle;

        // Top Resource Bar (strictly 2 sleek currency pills: Gems + Resonance Tokens)
        private GameObject _topResourceBarRoot;
        private TextMeshProUGUI _resGemsText;
        private TextMeshProUGUI _resTokensText;

        // View 1: Sanctuary Home
        private GameObject _homeViewRoot;
        private Button _tier1Btn;
        private Button _tier2Btn;
        private Image _tier1Bg;
        private Image _tier2Bg;
        private TextMeshProUGUI _tier1Txt;
        private TextMeshProUGUI _tier2Txt;
        private TextMeshProUGUI _deploySubtitleText;
        private TextMeshProUGUI _gateSubtitleText;
        private TextMeshProUGUI _squadSubtitleText;
        private readonly List<HomeSquadPill> _homeSquadPills = new List<HomeSquadPill>();

        // View 2: Open-Left 3D Squad & Driftfruit Loadout
        private GameObject _loadoutViewRoot;
        private RectTransform _loadoutSlotsContainer;
        private RectTransform _loadoutRosterContainer;
        private RectTransform _loadoutFruitContainer;
        private TextMeshProUGUI _loadoutHeroTitle;
        private TextMeshProUGUI _loadoutHeroSubtitle;
        private Image _loadoutHeroElemIcon;
        private RectTransform _loadoutHeroStarContainer;
        private TextMeshProUGUI _loadoutHeroStats;
        private TextMeshProUGUI _loadoutPathStatus;

        // View 3: Full-Bleed Live-3D Horizon Gate Banner
        private GameObject _gateViewRoot;
        private TextMeshProUGUI _gateHeroPityText;
        private Image _gateHeroPityFill;
        private TextMeshProUGUI _gateFruitPityText;
        private Image _gateFruitPityFill;
        private TextMeshProUGUI _gateExchangeChipText;
        private GameObject _gateDetailsModalRoot;
        private TextMeshProUGUI _gateDetailsBodyText;
        private GameObject _gateExchangeModalRoot;
        private TextMeshProUGUI _gateExchangeBalanceText;
        private GameObject _gateDevPopoverRoot;
        private GameObject _gateStatusToastRoot;
        private TextMeshProUGUI _gateStatusToast;
        private Button _pull1Btn;
        private Button _pull10Btn;
        private Button _exchangeCharBtn;
        private Button _exchangeFruitBtn;
        private TextMeshProUGUI _exchangeCharTxt;
        private TextMeshProUGUI _exchangeFruitTxt;

        // View 4: 3D Ritual Overlay
        private GameObject _ritualOverlayRoot;
        private Image _ritualBannerAccent;
        private TextMeshProUGUI _ritualBannerSub;
        private TextMeshProUGUI _ritualBannerTitle;

        // View 5: Dedicated Full-Screen 5-Star Splash Reveal
        private GameObject _fiveStarRevealRoot;
        private Image _revealWatermarkImg;
        private RectTransform _revealWatermarkRt;
        private Image _revealShaftPrimary;
        private Image _revealShaftSecondary;
        private Image _revealHaloPrimary;
        private Image _revealHaloSecondary;
        private Image _revealFruitRing;
        private Image _revealArtImg;
        private RectTransform _revealArtRt;
        private Image _revealArtFlashImg;
        private Image _revealScreenFlashImg;
        private Image _revealElemIcon;
        private GameObject _revealBadgeRoot;
        private Image _revealBadgeImg;
        private TextMeshProUGUI _revealBadgeText;
        private TextMeshProUGUI _revealCounterText;
        private TextMeshProUGUI _revealNameText;
        private TextMeshProUGUI _revealSubtitleText;
        private Image _revealHairlineImg;
        private TextMeshProUGUI _revealQuoteText;
        private TextMeshProUGUI _revealContinuePrompt;
        private readonly List<Image> _revealStars = new List<Image>();

        // View 6: Frameless 10 Tall Slanted Light-Pillar Pull Results
        private GameObject _resultsViewRoot;
        private TextMeshProUGUI _resultsHeaderMeta;
        private RectTransform _resultsPillarLayer;
        private RectTransform _resultsGridRoot;
        private Button _pullAgain10Btn;

        // View 7: Chronicle & Hero Dream Vignettes
        private GameObject _chronicleViewRoot;
        private RectTransform _chronicleScenesContainer;
        private RectTransform _chronicleDreamsContainer;

        private class HomeSquadPill
        {
            public GameObject Root;
            public Image Accent;
            public Image GlowHalo;
            public Image PortraitImg;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI PathText;
            public TextMeshProUGUI MetaRarityNum;
            public Image MetaStarIcon;
            public TextMeshProUGUI MetaText;
        }

        public SkyHubView CurrentView => _currentView;
        public bool IsHubBlockingBattleInput => _currentView != SkyHubView.InBattle || (_storyOverlay != null && _storyOverlay.IsPlaying);
        public bool IsOverworldActive => _currentView == SkyHubView.Overworld && (_storyOverlay == null || !_storyOverlay.IsPlaying);
        public bool ShouldReturnToOverworld => _returnToOverworldAfterBattle && overworldExplorer != null;
        public Canvas HubCanvas => _hubCanvas;
        public PlayerSaveData SaveData => _save;
        public IEconomyService EconomyService => _economy;

        public void ConfigureOverworld(
            OverworldExplorationController explorer,
            OverworldCameraController cam,
            OverworldHudController hud,
            GameObject bossAnchor,
            bool startInOverworld = true)
        {
            overworldExplorer = explorer;
            overworldCamera = cam;
            overworldHud = hud;
            overworldBossAnchor = bossAnchor;
            startInOverworldOnPlay = startInOverworld;
        }

        public void Configure(
            CombatStateMachine stateMachine,
            Step0BattleHUD hud,
            BattleCameraController cam,
            SkyArenaAtmosphereController atmo,
            BannerDefinitionSO banner,
            List<CharacterDefinitionSO> heroes,
            List<DriftfruitSO> fruits,
            List<CharacterDefinitionSO> storyChars = null,
            UiThemeAssets theme = null)
        {
            battle = stateMachine;
            battleHud = hud;
            battleCamera = cam;
            atmosphere = atmo;
            activeBanner = banner;
            heroCatalog = heroes ?? new List<CharacterDefinitionSO>();
            fruitCatalog = fruits ?? new List<DriftfruitSO>();
            storyCharacterCatalog = storyChars ?? new List<CharacterDefinitionSO>(heroCatalog);
            if (theme != null) uiTheme = theme;
        }

        private void Awake()
        {
            EnsureCoreServices();
        }

        private void Start()
        {
            EnsureCoreServices();
            EnsureEventSystem();
            BuildHubCanvas();
            BindBattleEvents(battle);

            if (battleHud != null)
                battleHud.SetHubController(this);

            InitializeOverworldWorldState();

            if (startInOverworldOnPlay && overworldExplorer != null)
                EnterOverworldMode(snapCamera: true);
            else
                EnterSanctuaryHome(snapCamera: true);
        }

        private void OnDestroy()
        {
            BindBattleEvents(null);
            if (_hubCanvas != null)
            {
                if (Application.isPlaying) Destroy(_hubCanvas.gameObject);
                else DestroyImmediate(_hubCanvas.gameObject);
                _hubCanvas = null;
            }
            _sprites?.Dispose();
            _sprites = null;
        }

        private void Update()
        {
            if (_currentView == SkyHubView.PullRitual && _ritualDirector != null && _ritualDirector.IsPlaying)
            {
                bool skipPressed = false;
#if ENABLE_INPUT_SYSTEM
                Keyboard kb = Keyboard.current;
                if (kb != null) skipPressed = kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame;
#else
                skipPressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape);
#endif
                if (skipPressed)
                    _ritualDirector.RequestSkip();
            }
            else if (_currentView == SkyHubView.PullFiveStarReveal)
            {
                TickFiveStarReveal(Time.unscaledDeltaTime);

                bool advancePressed = false;
                bool skipAllPressed = false;
#if ENABLE_INPUT_SYSTEM
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    advancePressed = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
                    skipAllPressed = kb.escapeKey.wasPressedThisFrame;
                }
#else
                advancePressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
                skipAllPressed = Input.GetKeyDown(KeyCode.Escape);
#endif
                if (skipAllPressed)
                    SkipAllFiveStarReveals();
                else if (advancePressed)
                    AdvanceFiveStarReveal();
            }
            else if (_currentView == SkyHubView.HorizonGate)
            {
                if (_gateToastTimer > 0f)
                {
                    _gateToastTimer -= Time.unscaledDeltaTime;
                    if (_gateToastTimer <= 0f && _gateStatusToastRoot != null)
                        _gateStatusToastRoot.SetActive(false);
                }

                bool escPressed = false;
#if ENABLE_INPUT_SYSTEM
                Keyboard kb = Keyboard.current;
                if (kb != null) escPressed = kb.escapeKey.wasPressedThisFrame;
#else
                escPressed = Input.GetKeyDown(KeyCode.Escape);
#endif
                if (escPressed)
                {
                    if ((_gateDetailsModalRoot != null && _gateDetailsModalRoot.activeSelf)
                        || (_gateExchangeModalRoot != null && _gateExchangeModalRoot.activeSelf)
                        || (_gateDevPopoverRoot != null && _gateDevPopoverRoot.activeSelf))
                    {
                        CloseHorizonGatePopups();
                    }
                    else
                    {
                        EnterSanctuaryHome();
                    }
                }
            }
            else if (_currentView == SkyHubView.SanctuaryHome && (_storyOverlay == null || !_storyOverlay.IsPlaying) && overworldExplorer != null)
            {
                bool toggleH = false;
#if ENABLE_INPUT_SYSTEM
                Keyboard kb = Keyboard.current;
                if (kb != null) toggleH = kb.hKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame;
#else
                toggleH = Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.Escape);
#endif
                if (toggleH) EnterOverworldMode(snapCamera: false);
            }
        }

        private void EnsureCoreServices()
        {
            if (battle == null) battle = FindAnyObjectByType<CombatStateMachine>();
            if (battleHud == null) battleHud = FindAnyObjectByType<Step0BattleHUD>();
            if (battleCamera == null) battleCamera = FindAnyObjectByType<BattleCameraController>();
            if (atmosphere == null) atmosphere = FindAnyObjectByType<SkyArenaAtmosphereController>();
            if (overworldExplorer == null) overworldExplorer = FindAnyObjectByType<OverworldExplorationController>();
            if (overworldCamera == null) overworldCamera = FindAnyObjectByType<OverworldCameraController>();
            if (overworldHud == null) overworldHud = FindAnyObjectByType<OverworldHudController>();

            if (_vfx == null && battle != null)
            {
                _vfx = battle.GetComponent<CombatVfxController>();
                if (_vfx == null) _vfx = battle.gameObject.AddComponent<CombatVfxController>();
            }
            if (_audio == null && battle != null)
            {
                _audio = battle.GetComponent<CombatAudioService>();
                if (_audio == null) _audio = battle.gameObject.AddComponent<CombatAudioService>();
            }
            if (_ritualDirector == null)
            {
                _ritualDirector = GetComponent<PullRitualDirector>();
                if (_ritualDirector == null) _ritualDirector = gameObject.AddComponent<PullRitualDirector>();
            }
            if (_storyOverlay == null)
            {
                _storyOverlay = GetComponent<StoryDialogueOverlay>();
                if (_storyOverlay == null) _storyOverlay = FindAnyObjectByType<StoryDialogueOverlay>();
                if (_storyOverlay == null) _storyOverlay = gameObject.AddComponent<StoryDialogueOverlay>();
            }

            if (_gachaEngine == null) _gachaEngine = new GachaEngine();
            if (_economy == null) _economy = new JsonLocalEconomyService();
            if (_save == null) _save = _economy.Load();
            if (_bannerSnap == null && activeBanner != null)
                _bannerSnap = BannerSnapshotMapper.FromAsset(activeBanner);
        }

        private void BindBattleEvents(CombatStateMachine target)
        {
            if (_subscribedBattle == target) return;
            if (_subscribedBattle != null)
            {
                _subscribedBattle.OnBattleEnded -= HandleBattleEnded;
                if (_subscribedBattle.BossHalfHpDialogueHandler == HandleBossHalfHpDialogueAsync)
                    _subscribedBattle.BossHalfHpDialogueHandler = null;
            }
            _subscribedBattle = target;
            if (_subscribedBattle != null)
            {
                _subscribedBattle.OnBattleEnded += HandleBattleEnded;
                _subscribedBattle.BossHalfHpDialogueHandler = HandleBossHalfHpDialogueAsync;
            }
        }

        private async Awaitable HandleBossHalfHpDialogueAsync(CombatUnitRuntime boss, CancellationToken ct)
        {
            if (_storyOverlay == null || _currentView != SkyHubView.InBattle) return;
            await _storyOverlay.PlaySceneAsync(StoryCatalog.Act0MidBoss, ResolveStoryCharacterById, applySkyDim: false, ct);
        }

        public CharacterDefinitionSO ResolveStoryCharacterById(string charId)
        {
            if (string.IsNullOrEmpty(charId)) return null;
            CharacterDefinitionSO found = storyCharacterCatalog?.FirstOrDefault(c => c != null && c.CharacterId == charId);
            return found != null ? found : FindHeroById(charId);
        }

        private void HandleBattleEnded(bool won)
        {
            if (!won || _save == null) return;

            _save.BattlesWon++;
            BattleEncounterConfig enc = battle != null ? battle.ActiveEncounter : null;

            // Overworld Patrol Encounter Victory (fast skirmish bounty + clears world patrol!)
            if (enc != null && !enc.IsBossEncounter)
            {
                int g = Mathf.Max(80, enc.VictoryGemReward);
                int t = Mathf.Max(0, enc.VictoryTokenReward);
                if (_activeOverworldEnemy != null)
                {
                    _activeOverworldEnemy.MarkDefeated();
                    if (!string.IsNullOrEmpty(_activeOverworldEnemy.EnemyId) && !_save.DefeatedOverworldIds.Contains(_activeOverworldEnemy.EnemyId))
                        _save.DefeatedOverworldIds.Add(_activeOverworldEnemy.EnemyId);
                }
                _save.Gems += g;
                _save.Pity.PermanentResonanceTokens += t;
                _economy?.Save(_save);
                if (_audio != null) _audio.PlayVictoryFanfare();

                string rLine = $"SKIRMISH CLEARED!  +{g:N0} GEMS  |  +{t} RESONANCE TOKENS  (Total: {_save.Gems:N0} Gems)";
                if (battleHud != null) battleHud.SetVictoryRewardSummary(rLine);
                RefreshAllHubWidgets();
                return;
            }

            bool isTier2 = battle != null && battle.ActiveEncounterTier >= 1;
            bool isFirstClear = isTier2 ? !_save.Tier2FirstClearClaimed : !_save.Tier1FirstClearClaimed;

            int gemsAwarded;
            int tokensAwarded;
            if (isTier2)
            {
                gemsAwarded = isFirstClear ? 2400 : 800;
                tokensAwarded = isFirstClear ? 15 : 6;
                _save.Tier2FirstClearClaimed = true;
            }
            else
            {
                gemsAwarded = isFirstClear ? 1600 : 480;
                tokensAwarded = isFirstClear ? 10 : 5;
                _save.Tier1FirstClearClaimed = true;
            }

            _save.Gems += gemsAwarded;
            _save.Pity.PermanentResonanceTokens += tokensAwarded;
            _economy?.Save(_save);
            if (_audio != null) _audio.PlayVictoryFanfare();

            string tag = isFirstClear ? "FIRST CLEAR BONUS!" : "VICTORY BOUNTY";
            string rewardLine = $"{tag}  +{gemsAwarded:N0} GEMS  |  +{tokensAwarded} RESONANCE TOKENS  (Total: {_save.Gems:N0} Gems)";
            if (battleHud != null)
                battleHud.SetVictoryRewardSummary(rewardLine);

            // Play Act 0 Epilogue automatically on the player's very first victory!
            if (isFirstClear && !isTier2 && _storyOverlay != null)
                _storyOverlay.PlaySceneFireAndForget(StoryCatalog.Act0Victory, ResolveStoryCharacterById, applySkyDim: true);

            RefreshAllHubWidgets();
        }

        // ==================== Semi-Open-World Overworld Coordinator API ====================
        private void InitializeOverworldWorldState()
        {
            if (overworldExplorer == null || _save == null) return;

            var allInteractables = FindObjectsByType<OverworldInteractable>();
            foreach (OverworldInteractable item in allInteractables)
                item?.InitializeFromSave(_save);

            var allPuzzles = FindObjectsByType<ResonancePuzzleBridgeController>();
            foreach (ResonancePuzzleBridgeController puz in allPuzzles)
                puz?.InitializeFromSave(_save);

            var allPatrols = FindObjectsByType<OverworldEnemyPatrol>();
            foreach (OverworldEnemyPatrol pat in allPatrols)
                pat?.InitializeFromSave(_save);

            if (overworldHud != null)
            {
                overworldHud.RegisterWorldObjects(allInteractables, allPatrols);
                overworldHud.RefreshHudState();
            }

            List<CharacterDefinitionSO> exploreParty = BuildOverworldExplorationParty();
            overworldExplorer.RefreshPartyRoster(exploreParty, _save.ActiveOverworldLeaderIndex);
            _savedOverworldPos = overworldExplorer.transform.position;
            _savedOverworldRot = overworldExplorer.transform.rotation;
        }

        private List<CharacterDefinitionSO> BuildOverworldExplorationParty()
        {
            var roster = new List<CharacterDefinitionSO>();
            foreach (CharacterDefinitionSO def in ResolveActiveSquadDefs())
                if (def != null && !roster.Contains(def)) roster.Add(def);
            // Add 4th hero (e.g. Nyx Valen) so all 4 [1-4] HSR overworld leader swap slots are playable!
            if (heroCatalog != null)
            {
                foreach (CharacterDefinitionSO def in heroCatalog)
                {
                    if (def != null && !roster.Contains(def))
                    {
                        roster.Add(def);
                        if (roster.Count >= 4) break;
                    }
                }
            }
            return roster;
        }

        private void SuspendOverworldForMenuOrBattle(bool hideWorldEntities = true)
        {
            if (overworldExplorer != null)
            {
                overworldExplorer.SetExplorationEnabled(false);
                if (hideWorldEntities) overworldExplorer.SetAvatarVisible(false);
            }
            if (overworldCamera != null) overworldCamera.SetActive(false);
            if (overworldHud != null)
            {
                overworldHud.ToggleFastTravelMap(false);
                overworldHud.SetHudVisible(false);
            }
            if (hideWorldEntities)
            {
                if (overworldBossAnchor != null) overworldBossAnchor.SetActive(false);
                foreach (OverworldEnemyPatrol p in FindObjectsByType<OverworldEnemyPatrol>())
                {
                    if (p == null) continue;
                    p.SetOverworldPaused(true);
                    p.SetWorldVisible(false);
                }
            }
        }

        public void EnterOverworldMode(bool snapCamera = false)
        {
            EnsureCoreServices();
            if (overworldExplorer == null)
            {
                EnterSanctuaryHome(snapCamera);
                return;
            }
            _currentView = SkyHubView.Overworld;
            _returnToOverworldAfterBattle = false;
            _activeOverworldEnemy = null;
            _pendingOverworldConfig = null;

            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0f);
                atmosphere.ResetKeystoneColor();
                atmosphere.ResetImpactPostProcess();
            }
            if (battleHud != null) battleHud.SetAllGameplayHudVisible(false);
            if (battle != null) battle.EnterHubMode(null, showSquadRigs: false);

            SetActiveHubPanel(SkyHubView.Overworld);

            overworldExplorer.RefreshPartyRoster(BuildOverworldExplorationParty(), _save != null ? _save.ActiveOverworldLeaderIndex : 0);
            overworldExplorer.SetAvatarVisible(true);
            overworldExplorer.SetExplorationEnabled(true);

            if (overworldBossAnchor != null) overworldBossAnchor.SetActive(true);
            foreach (OverworldEnemyPatrol p in FindObjectsByType<OverworldEnemyPatrol>())
            {
                if (p == null || p.IsDefeated) continue;
                p.SetWorldVisible(true);
                p.SetOverworldPaused(false);
            }

            if (overworldCamera != null) overworldCamera.SetActive(true, snapImmediate: snapCamera);
            if (overworldHud != null)
            {
                overworldHud.SetHudVisible(true);
                overworldHud.RefreshHudState();
            }
        }

        public void ToggleOverworldAndHub()
        {
            if (_currentView == SkyHubView.Overworld)
                EnterSanctuaryHome(snapCamera: false);
            else if (overworldExplorer != null)
                EnterOverworldMode(snapCamera: false);
        }

        public void OpenHorizonGateFromOverworld()
        {
            OpenHorizonGate(snapCamera: false);
        }

        public void SaveProgress()
        {
            if (_save != null) _economy?.Save(_save);
        }

        public void AwardOverworldReward(int gems, int tokens, string toastTitle = null, string toastSubtitle = null)
        {
            if (_save != null)
            {
                if (gems > 0) _save.Gems += gems;
                if (tokens > 0 && _save.Pity != null) _save.Pity.PermanentResonanceTokens += tokens;
                _economy?.Save(_save);
            }
            RefreshAllHubWidgets();
            if (overworldHud != null)
            {
                overworldHud.RefreshHudState();
                if (!string.IsNullOrEmpty(toastTitle))
                    overworldHud.ShowToast(toastTitle, toastSubtitle ?? $"+{gems:N0} Gems", ColGold);
            }
        }

        public void PlayOverworldNpcDialogue(string speakerId, string speakerTitle, Color accentColor, string[] lines)
        {
            if (_storyOverlay == null || _storyOverlay.IsPlaying || lines == null || lines.Length == 0) return;
            var scene = new StorySceneDefinition
            {
                SceneId = $"npc_{speakerId}",
                ChapterTag = "HIGH-BLUE CITADEL  //  MERIDIAN PROMENADE",
                SceneTitle = speakerTitle,
                Summary = "",
                SkyDimAmount = 0.04f,
                Lines = new List<StoryLine>()
            };
            foreach (string line in lines)
            {
                scene.Lines.Add(new StoryLine
                {
                    SpeakerCharId = speakerId,
                    SpeakerName = speakerTitle,
                    SpeakerTitle = "Sanctuary Resident",
                    Side = SpeakerAlignment.RightEnemyOrRival,
                    AccentColor = accentColor,
                    Text = line
                });
            }

            if (overworldExplorer != null) overworldExplorer.SetExplorationEnabled(false);
            if (overworldHud != null) overworldHud.SetHudVisible(false);
            _storyOverlay.PlaySceneFireAndForget(scene, ResolveStoryCharacterById, applySkyDim: false, onComplete: () =>
            {
                if (_currentView == SkyHubView.Overworld)
                {
                    if (overworldExplorer != null) overworldExplorer.SetExplorationEnabled(true);
                    if (overworldHud != null) overworldHud.SetHudVisible(true);
                }
            });
        }

        public void TriggerOverworldBattle(OverworldEnemyPatrol source, bool isAmbush)
        {
            if (_isTransitioningBattle || source == null || source.IsDefeated) return;
            var cfg = new BattleEncounterConfig
            {
                EncounterId = source.EnemyId,
                EncounterTitle = source.EncounterDisplayName,
                Enemies = source.EncounterEnemies != null && source.EncounterEnemies.Count > 0 ? new List<CharacterDefinitionSO>(source.EncounterEnemies) : null,
                EncounterTier = 0,
                IsBossEncounter = source.IsBossEncounter,
                PlayerAmbushBonus = isAmbush,
                VictoryGemReward = source.VictoryGemReward,
                VictoryTokenReward = source.VictoryTokenReward,
                ReturnToOverworldOnExit = true
            };
            _ = TransitionFromOverworldToBattleAsync(source, cfg, isAmbush);
        }

        public void TriggerOverworldBossBattle(CharacterDefinitionSO bossDef, int encounterTier)
        {
            if (_isTransitioningBattle) return;
            var cfg = new BattleEncounterConfig
            {
                EncounterId = "boss_warden_veyr",
                EncounterTitle = bossDef != null ? bossDef.DisplayName : "Warden Veyr",
                Enemies = bossDef != null ? new List<CharacterDefinitionSO> { bossDef } : null,
                EncounterTier = Mathf.Clamp(encounterTier, 0, 1),
                IsBossEncounter = true,
                PlayerAmbushBonus = false,
                VictoryGemReward = 1600,
                VictoryTokenReward = 10,
                ReturnToOverworldOnExit = true
            };
            _ = TransitionFromOverworldToBattleAsync(null, cfg, isAmbush: false);
        }

        private async Awaitable TransitionFromOverworldToBattleAsync(OverworldEnemyPatrol source, BattleEncounterConfig cfg, bool isAmbush)
        {
            _isTransitioningBattle = true;
            try
            {
                EnsureCoreServices();
                _activeOverworldEnemy = source;
                _pendingOverworldConfig = cfg;
                _returnToOverworldAfterBattle = true;

                if (overworldExplorer != null)
                {
                    _savedOverworldPos = overworldExplorer.transform.position;
                    _savedOverworldRot = overworldExplorer.transform.rotation;
                    overworldExplorer.SetExplorationEnabled(false);
                }
                foreach (OverworldEnemyPatrol p in FindObjectsByType<OverworldEnemyPatrol>())
                    p?.SetOverworldPaused(true);

                if (_audio != null)
                {
                    if (isAmbush) _audio.PlayVeilShatter();
                    else _audio.PlayBurstCutIn();
                }
                if (atmosphere != null)
                    atmosphere.TriggerImpactPulse(0.65f, -0.26f, 0.55f, 0.36f);
                if (overworldHud != null)
                    await overworldHud.PlayBattleTransitionFlashAsync(isAmbush, destroyCancellationToken);

                SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
                if (battleCamera != null) battleCamera.FocusOverview();

                if (cfg.IsBossEncounter && _save != null && !_save.IntroStorySeen && _storyOverlay != null)
                {
                    _save.IntroStorySeen = true;
                    _economy?.Save(_save);
                    _storyOverlay.PlaySceneFireAndForget(StoryCatalog.Act0Opening, ResolveStoryCharacterById, applySkyDim: false, onComplete: () => StartPendingOverworldEncounter());
                }
                else
                {
                    StartPendingOverworldEncounter();
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                _isTransitioningBattle = false;
            }
        }

        private void StartPendingOverworldEncounter()
        {
            _currentView = SkyHubView.InBattle;
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0f);
                atmosphere.ResetKeystoneColor();
                atmosphere.ResetImpactPostProcess();
            }

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            List<DriftfruitSO> fruits = ResolveActiveSquadFruits(squad);

            SetActiveHubPanel(SkyHubView.InBattle);
            if (battleHud != null)
            {
                battleHud.SyncExternalSaveData(_save, _economy);
                battleHud.SetAllGameplayHudVisible(true);
            }
            if (battle != null)
            {
                battle.ConfigureOverworldEncounter(squad, fruits, _pendingOverworldConfig);
                battle.RestartBattle();
            }
        }

        public void ReturnToOverworldAfterBattle(bool won)
        {
            if (overworldExplorer == null)
            {
                EnterSanctuaryHome(false);
                return;
            }
            OverworldEnemyPatrol prevEnemy = _activeOverworldEnemy;
            EnterOverworldMode(snapCamera: true);
            overworldExplorer.TeleportTo(_savedOverworldPos, _savedOverworldRot);
            if (overworldCamera != null) overworldCamera.SnapBehindTarget();
            if (!won && prevEnemy != null && !prevEnemy.IsDefeated)
                prevEnemy.ApplyPostRetreatGrace(3.5f);
            if (won && overworldHud != null)
                overworldHud.ShowToast("VICTORY!", "Returned to High-Blue Citadel", ColGold, 2.6f);
        }

        // ==================== Public Navigation API ====================
        public void EnterSanctuaryHome(bool snapCamera = false)
        {
            EnsureCoreServices();
            SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
            CloseHorizonGatePopups();
            _currentView = SkyHubView.SanctuaryHome;
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0f);
                atmosphere.ResetKeystoneColor();
            }

            if (battleHud != null)
                battleHud.SetAllGameplayHudVisible(false);

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            if (battle != null) battle.EnterHubMode(squad, showSquadRigs: true);

            // Low-hero sunlit sanctuary framing: Kael front-center, Ren & Caelum flanking, full Meridian Gate arch + Keystone rising behind!
            if (battleCamera != null)
            {
                battleCamera.SetCinematicPose(
                    new Vector3(0.80f, 2.05f, -6.10f),
                    new Vector3(0.55f, 2.35f, 2.50f),
                    fov: 49f,
                    rollDeg: 0f,
                    speed: 7.5f,
                    snapImmediate: snapCamera);
            }

            SetActiveHubPanel(SkyHubView.SanctuaryHome);
            RefreshAllHubWidgets();
        }

        public void OpenSquadLoadout(int focusSlot = -1)
        {
            EnsureCoreServices();
            SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
            CloseHorizonGatePopups();
            if (focusSlot >= 0 && focusSlot < 3) _selectedSquadSlot = focusSlot;
            _currentView = SkyHubView.SquadLoadout;
            if (_audio != null) _audio.PlayUiClick();
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0.14f);
                atmosphere.ResetKeystoneColor();
            }
            if (battleHud != null)
                battleHud.SetAllGameplayHudVisible(false);

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            if (battle != null)
            {
                bool showingBannerSolo = battle.HubPreviewRigs.Count > 0
                    && battle.HubPreviewRigs[0] != null
                    && battle.HubPreviewRigs[0].name.StartsWith("BannerShowcaseHero_", StringComparison.Ordinal);
                bool hasFullSquadRigs = battle.IsInHubMode && !showingBannerSolo && battle.HubPreviewRigs.Count >= squad.Count;
                if (!hasFullSquadRigs)
                    battle.EnterHubMode(squad, showSquadRigs: true);
                else
                    battle.SetHubSquadVisible(true);
            }

            // HSR / WuWa open-left 3D stage framing: live 3D squad stands cleanly in the open left 46% viewport!
            if (battleCamera != null)
                battleCamera.SetCinematicPose(SquadLoadoutCamPos, SquadLoadoutCamLookAt, SquadLoadoutCamFov, 0f, 7.5f);

            SetActiveHubPanel(SkyHubView.SquadLoadout);
            RefreshAllHubWidgets();
        }

        public void OpenHorizonGate(bool snapCamera = false)
        {
            EnsureCoreServices();
            SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
            CloseHorizonGatePopups();
            _currentView = SkyHubView.HorizonGate;
            if (_audio != null) _audio.PlayUiClick();
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0.22f);
                atmosphere.ResetKeystoneColor();
            }

            if (battleHud != null)
                battleHud.SetAllGameplayHudVisible(false);

            CharacterDefinitionSO featuredHero = ResolveFeaturedBannerHero();
            if (battle != null)
            {
                if (!battle.IsInHubMode)
                    battle.EnterHubMode(null, showSquadRigs: false);
                if (featuredHero != null)
                    battle.SpawnBannerShowcaseHero(featuredHero);
                else
                    battle.SetHubSquadVisible(false);
            }

            // Dramatic 38° low-angle cinema framing: live 3D featured 5-star hero fills ~70% vertical height
            // with the golden Meridian Gate archway haloing behind her!
            if (battleCamera != null)
            {
                battleCamera.SetCinematicPose(
                    HorizonGateCamPos,
                    HorizonGateCamLookAt,
                    fov: HorizonGateCamFov,
                    rollDeg: 0f,
                    speed: 7.5f,
                    snapImmediate: snapCamera);
            }

            SetActiveHubPanel(SkyHubView.HorizonGate);
            RefreshAllHubWidgets();
        }

        public void OpenChronicleDreams()
        {
            EnsureCoreServices();
            SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
            CloseHorizonGatePopups();
            _currentView = SkyHubView.ChronicleDreams;
            if (_audio != null) _audio.PlayUiClick();
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0.32f);
                atmosphere.ResetKeystoneColor();
            }
            if (battleHud != null)
                battleHud.SetAllGameplayHudVisible(false);
            if (battle != null) battle.SetHubSquadVisible(false);

            Vector3 gateCenter = atmosphere != null ? atmosphere.GetMeridianGateCenter() : new Vector3(0f, 5.4f, 7.2f);
            if (battleCamera != null)
                battleCamera.SetCinematicPose(new Vector3(0f, 2.4f, -5.8f), gateCenter - Vector3.up * 0.6f, 50f, 0f, 7f);

            SetActiveHubPanel(SkyHubView.ChronicleDreams);
            RefreshAllHubWidgets();
        }

        public void WatchStorySceneFromChronicle(StorySceneDefinition scene)
        {
            if (scene == null || _storyOverlay == null || _storyOverlay.IsPlaying) return;
            if (_audio != null) _audio.PlayUiClick();
            if (_hubCanvas != null) _hubCanvas.gameObject.SetActive(false);
            _storyOverlay.PlaySceneFireAndForget(scene, ResolveStoryCharacterById, applySkyDim: true, onComplete: () =>
            {
                if (_currentView == SkyHubView.ChronicleDreams)
                {
                    if (_hubCanvas != null) _hubCanvas.gameObject.SetActive(true);
                    if (atmosphere != null) atmosphere.SetDecreeDomainDim(0.32f);
                }
            });
        }

        public void DeployToBattle()
        {
            EnsureCoreServices();
            if (_storyOverlay != null && _storyOverlay.IsPlaying) return;
            if (_audio != null) _audio.PlayTemperCharge(1);

            if (_save != null && !_save.IntroStorySeen && _storyOverlay != null)
            {
                _save.IntroStorySeen = true;
                _economy?.Save(_save);
                if (_hubCanvas != null) _hubCanvas.gameObject.SetActive(false);
                _storyOverlay.PlaySceneFireAndForget(StoryCatalog.Act0Opening, ResolveStoryCharacterById, applySkyDim: false, onComplete: BeginBattleImmediate);
                return;
            }

            BeginBattleImmediate();
        }

        private void BeginBattleImmediate()
        {
            SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
            CloseHorizonGatePopups();
            _returnToOverworldAfterBattle = false;
            _activeOverworldEnemy = null;
            _currentView = SkyHubView.InBattle;
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0f);
                atmosphere.ResetKeystoneColor();
            }

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            List<DriftfruitSO> fruits = ResolveActiveSquadFruits(squad);

            SetActiveHubPanel(SkyHubView.InBattle);
            if (battleHud != null)
            {
                battleHud.SyncExternalSaveData(_save, _economy);
                battleHud.SetAllGameplayHudVisible(true);
            }

            if (battle != null)
            {
                battle.SetPartyAndEncounter(squad, fruits, _selectedEncounterTier);
                battle.RestartBattle();
            }
        }

        public void ExecutePullWithRitual(int count)
        {
            if (_isStartingPull || _currentView == SkyHubView.PullFiveStarReveal || (_ritualDirector != null && _ritualDirector.IsPlaying)) return;
            EnsureCoreServices();
            if (_save == null || _bannerSnap == null) return;

            CloseHorizonGatePopups();
            int cost = count * BattleConstants.GemsPerPull;
            if (_save.Gems < cost)
            {
                ShowHorizonGateToast($"Insufficient Gems — need {cost:N0} (have {_save.Gems:N0}).");
                return;
            }

            var results = _gachaEngine.ExecutePulls(_save, _bannerSnap, count, spendGems: true);
            if (results == null || results.Count == 0) return;

            _economy?.Save(_save);
            _lastPulls.Clear();
            _lastPulls.AddRange(results);

            _ = RunPullRitualAndShowResultsAsync(results);
        }

        private async Awaitable RunPullRitualAndShowResultsAsync(List<PullResult> results)
        {
            _isStartingPull = true;
            try
            {
                _currentView = SkyHubView.PullRitual;
                if (battle != null) battle.SetHubSquadVisible(false);
                SetActiveHubPanel(SkyHubView.PullRitual);

                await _ritualDirector.PlayPullRitualAsync(
                    results,
                    battleCamera,
                    atmosphere,
                    _vfx,
                    _audio,
                    onRitualBanner: (sub, title, accent) =>
                    {
                        if (_ritualBannerAccent != null) _ritualBannerAccent.color = accent;
                        if (_ritualBannerSub != null)
                        {
                            _ritualBannerSub.text = SanitizeRitualBannerSub(sub);
                            _ritualBannerSub.color = accent;
                        }
                        if (_ritualBannerTitle != null) _ritualBannerTitle.text = title;
                    },
                    destroyCancellationToken);

                // Collect every 5-Star Hero & 5-Star Driftfruit drop to step through dedicated Splash Reveals!
                _pendingFiveStarReveals.Clear();
                foreach (PullResult r in results
                    .Where(x => x != null && x.Rarity == Rarity.FiveStar && (x.Kind == PullItemKind.Character || x.Kind == PullItemKind.Driftfruit))
                    .OrderBy(x => x.Kind == PullItemKind.Character ? 0 : 1)
                    .ThenByDescending(x => x.IsDoubleMiracleBonus ? 1 : 0))
                {
                    _pendingFiveStarReveals.Add(r);
                }

                if (_pendingFiveStarReveals.Count > 0)
                {
                    _currentFiveStarIndex = 0;
                    _currentView = SkyHubView.PullFiveStarReveal;
                    if (atmosphere != null) atmosphere.SetDecreeDomainDim(0.72f);
                    SetActiveHubPanel(SkyHubView.PullFiveStarReveal);
                    PresentFiveStarReveal(_pendingFiveStarReveals[0], instantForPreview: false);
                }
                else
                {
                    TransitionToPullResults();
                }
            }
            catch (OperationCanceledException)
            {
                // Expected on scene destroy
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                OpenHorizonGate();
            }
            finally
            {
                _isStartingPull = false;
            }
        }

        private void AdvanceFiveStarReveal()
        {
            if (_currentView != SkyHubView.PullFiveStarReveal) return;

            // If still in initial flash-in burst (< 0.24s), snap reveal to crisp illuminated state first
            if (_revealAnimating && _revealElapsed < 0.24f)
            {
                ApplyFiveStarRevealFrame(10f);
                _revealAnimating = false;
                return;
            }

            if (_audio != null) _audio.PlayUiClick();
            _currentFiveStarIndex++;
            if (_currentFiveStarIndex < _pendingFiveStarReveals.Count)
            {
                PresentFiveStarReveal(_pendingFiveStarReveals[_currentFiveStarIndex], instantForPreview: false);
            }
            else
            {
                TransitionToPullResults();
            }
        }

        private void SkipAllFiveStarReveals()
        {
            if (_currentView != SkyHubView.PullFiveStarReveal) return;
            if (_audio != null) _audio.PlayUiClick();
            _pendingFiveStarReveals.Clear();
            TransitionToPullResults();
        }

        private void TransitionToPullResults()
        {
            _revealAnimating = false;
            _currentView = SkyHubView.PullResults;
            if (battle != null) battle.SetHubSquadVisible(false);
            if (atmosphere != null) atmosphere.SetDecreeDomainDim(0.62f);
            SetActiveHubPanel(SkyHubView.PullResults);
            RefreshAllHubWidgets();
        }

        // ==================== Editor GPU Preview Helpers ====================
        public void InitializeForPreviewCapture()
        {
            EnsureCoreServices();
            if (_hubCanvas == null)
                BuildHubCanvas();
            RefreshAllHubWidgets();
            Canvas.ForceUpdateCanvases();
        }

        public void ShowPreviewView(SkyHubView view, List<PullResult> samplePulls = null, int previewSlot = -1)
        {
            InitializeForPreviewCapture();
            CloseHorizonGatePopups();
            if (previewSlot >= 0 && previewSlot < 3) _selectedSquadSlot = previewSlot;
            if (samplePulls != null)
            {
                _lastPulls.Clear();
                _lastPulls.AddRange(samplePulls);
            }

            _currentView = view;
            SetActiveHubPanel(view);

            if (view == SkyHubView.HorizonGate)
            {
                CharacterDefinitionSO featuredHero = ResolveFeaturedBannerHero();
                if (battle != null)
                {
                    bool alreadyHasShowcase = battle.HubPreviewRigs.Count == 1
                        && battle.HubPreviewRigs[0] != null
                        && battle.HubPreviewRigs[0].name.StartsWith("BannerShowcaseHero_", StringComparison.Ordinal);
                    if (!alreadyHasShowcase && featuredHero != null)
                        battle.SpawnBannerShowcaseHero(featuredHero);
                    else if (alreadyHasShowcase)
                        battle.SetHubSquadVisible(true);
                }

                if (atmosphere != null)
                {
                    atmosphere.SetDecreeDomainDim(0.22f);
                    atmosphere.ResetKeystoneColor();
                }

                ApplyCameraPoseImmediate(HorizonGateCamPos, HorizonGateCamLookAt, HorizonGateCamFov);
            }
            else if (view == SkyHubView.SquadLoadout)
            {
                if (battle != null)
                {
                    List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
                    if (battle.HubPreviewRigs.Count < Mathf.Min(2, squad.Count))
                        battle.SpawnHubSquadPreview(squad);
                    else
                        battle.SetHubSquadVisible(true);
                }

                ApplyCameraPoseImmediate(SquadLoadoutCamPos, SquadLoadoutCamLookAt, SquadLoadoutCamFov);
            }
            else if (view == SkyHubView.PullRitual)
            {
                if (_ritualBannerAccent != null) _ritualBannerAccent.color = ColGold;
                if (_ritualBannerSub != null) { _ritualBannerSub.text = "DOUBLE MIRACLE!!  •  5-STAR HERO + 5-STAR DRIFTFRUIT"; _ritualBannerSub.color = ColGold; }
                if (_ritualBannerTitle != null) _ritualBannerTitle.text = "TWIN HORIZON BREAKTHROUGH!";
            }
            else if (view == SkyHubView.PullFiveStarReveal)
            {
                if (battle != null) battle.SetHubSquadVisible(false);
                if (atmosphere != null) atmosphere.SetDecreeDomainDim(0.72f);

                PullResult revealItem = _lastPulls.FirstOrDefault(r => r != null && r.Rarity == Rarity.FiveStar);
                if (revealItem == null)
                {
                    revealItem = new PullResult
                    {
                        Kind = PullItemKind.Character,
                        Rarity = Rarity.FiveStar,
                        ItemId = "char_nyx_valen",
                        DisplayName = "Nyx Valen",
                        IsNew = true,
                        IsFeatured = false,
                        IsDoubleMiracleBonus = true
                    };
                }

                _pendingFiveStarReveals.Clear();
                _pendingFiveStarReveals.Add(revealItem);
                _currentFiveStarIndex = 0;
                PresentFiveStarReveal(revealItem, instantForPreview: true);
            }
            else if (view == SkyHubView.PullResults)
            {
                if (battle != null) battle.SetHubSquadVisible(false);
            }

            RefreshAllHubWidgets();
            Canvas.ForceUpdateCanvases();
        }

        private void ApplyCameraPoseImmediate(Vector3 pos, Vector3 lookAt, float fov)
        {
            if (battleCamera != null)
                battleCamera.SetCinematicPose(pos, lookAt, fov: fov, rollDeg: 0f, speed: 12f, snapImmediate: true);

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.fieldOfView = fov;
                cam.transform.position = pos;
                cam.transform.LookAt(lookAt);
            }
        }

        private CharacterDefinitionSO ResolveFeaturedBannerHero()
        {
            if (activeBanner != null && activeBanner.FeaturedFiveStarCharacter != null)
                return activeBanner.FeaturedFiveStarCharacter;
            return FindHeroById("char_soraia_kael") ?? ResolveStoryCharacterById("char_soraia_kael");
        }

        private DriftfruitSO ResolveFeaturedBannerFruit()
        {
            if (activeBanner != null && activeBanner.FeaturedFiveStarFruit != null)
                return activeBanner.FeaturedFiveStarFruit;
            return FindFruitById("fruit_rift_mist");
        }

        // ==================== Roster & Loadout Helpers ====================
        public List<CharacterDefinitionSO> ResolveActiveSquadDefs()
        {
            var result = new List<CharacterDefinitionSO>();
            if (_save != null && _save.ActiveSquadIds != null)
            {
                foreach (string id in _save.ActiveSquadIds)
                {
                    if (!IsHeroOwned(id)) continue;
                    CharacterDefinitionSO found = FindHeroById(id);
                    if (found != null && !result.Contains(found))
                    {
                        result.Add(found);
                        if (result.Count >= 3) break;
                    }
                }
            }

            if (result.Count < 3 && heroCatalog != null)
            {
                foreach (CharacterDefinitionSO h in heroCatalog)
                {
                    if (h != null && !result.Contains(h) && IsHeroOwned(h.CharacterId))
                    {
                        result.Add(h);
                        if (result.Count >= 3) break;
                    }
                }
            }
            return result;
        }

        public List<DriftfruitSO> ResolveActiveSquadFruits(List<CharacterDefinitionSO> squad)
        {
            var fruits = new List<DriftfruitSO>();
            var usedIds = new HashSet<string>();
            if (squad == null) return fruits;

            foreach (CharacterDefinitionSO hero in squad)
            {
                if (hero == null || !hero.CanEquipFruit)
                {
                    fruits.Add(null);
                    continue;
                }

                CharacterOwnership own = GetOwnership(hero.CharacterId);
                string fId = own != null ? own.EquippedFruitId : "";
                if (!string.IsNullOrEmpty(fId) && IsFruitOwned(fId) && usedIds.Add(fId))
                    fruits.Add(FindFruitById(fId));
                else
                    fruits.Add(null);
            }
            return fruits;
        }

        private CharacterDefinitionSO FindHeroById(string charId) =>
            heroCatalog?.FirstOrDefault(c => c != null && c.CharacterId == charId);

        private DriftfruitSO FindFruitById(string fruitId) =>
            fruitCatalog?.FirstOrDefault(f => f != null && f.FruitId == fruitId);

        private CharacterOwnership GetOwnership(string charId) =>
            _save?.OwnedCharacters?.FirstOrDefault(c => c != null && c.CharacterId == charId);

        private bool IsHeroOwned(string charId) => GetOwnership(charId) != null;

        private bool IsFruitOwned(string fruitId) =>
            _save != null && _save.OwnedFruitIds != null && _save.OwnedFruitIds.Contains(fruitId);

        private void AssignHeroToSquadSlot(int slotIndex, string charId)
        {
            if (_save == null || !IsHeroOwned(charId) || slotIndex < 0 || slotIndex >= 3) return;
            if (_save.ActiveSquadIds == null) _save.ActiveSquadIds = new List<string>();
            while (_save.ActiveSquadIds.Count < 3) _save.ActiveSquadIds.Add("");

            int existingIdx = _save.ActiveSquadIds.IndexOf(charId);
            if (existingIdx >= 0 && existingIdx != slotIndex)
            {
                // Swap slots cleanly so no duplicate hero ever appears twice!
                string prev = _save.ActiveSquadIds[slotIndex];
                _save.ActiveSquadIds[slotIndex] = charId;
                _save.ActiveSquadIds[existingIdx] = prev;
            }
            else
            {
                _save.ActiveSquadIds[slotIndex] = charId;
            }

            _economy?.Save(_save);
            if (_audio != null) _audio.PlayUiClick();
            if (battle != null) battle.SpawnHubSquadPreview(ResolveActiveSquadDefs());
            RefreshAllHubWidgets();
        }

        private void EquipFruitOnHero(string charId, string fruitId)
        {
            if (_save == null) return;
            CharacterDefinitionSO def = FindHeroById(charId);
            if (def == null || !def.CanEquipFruit) return;

            CharacterOwnership own = GetOwnership(charId);
            if (own == null) return;

            if (string.IsNullOrEmpty(fruitId))
            {
                own.EquippedFruitId = "";
            }
            else
            {
                if (!IsFruitOwned(fruitId)) return;
                // Enforce strict 1-of-1 unique Driftfruit ownership across all heroes!
                foreach (CharacterOwnership other in _save.OwnedCharacters)
                {
                    if (other != null && other.CharacterId != charId && other.EquippedFruitId == fruitId)
                        other.EquippedFruitId = "";
                }
                own.EquippedFruitId = fruitId;
            }

            _economy?.Save(_save);
            if (_audio != null) _audio.PlayTemperCharge(string.IsNullOrEmpty(fruitId) ? 2 : 1);
            RefreshAllHubWidgets();
        }

        private void TryExchangeDispenser(bool isCharacter)
        {
            if (_save == null || activeBanner == null) return;
            if (isCharacter && activeBanner.FeaturedFiveStarCharacter == null) return;
            if (!isCharacter && activeBanner.FeaturedFiveStarFruit == null) return;

            PullResult granted;
            bool ok = isCharacter
                ? _gachaEngine.TryExchangeDispenserCharacter(_save, activeBanner.FeaturedFiveStarCharacter.CharacterId, activeBanner.FeaturedFiveStarCharacter.DisplayName, out granted)
                : _gachaEngine.TryExchangeDispenserFruit(_save, activeBanner.FeaturedFiveStarFruit.FruitId, activeBanner.FeaturedFiveStarFruit.DisplayName, out granted);

            if (ok && granted != null)
            {
                _economy?.Save(_save);
                if (_audio != null) _audio.PlayPullReveal5Star();
                ShowHorizonGateToast($"Exchanged! Claimed {granted.DisplayName} via Resonance Tokens.");
                RefreshAllHubWidgets();
            }
            else
            {
                ShowHorizonGateToast(isCharacter
                    ? $"Need {BattleConstants.DispenserFiveStarCharCost} Resonance Tokens to claim Soraia Kael."
                    : $"Need {BattleConstants.DispenserFiveStarFruitCost} Tokens (and Fruit must be unowned).");
            }
        }

        private void ShowHorizonGateToast(string message)
        {
            if (_gateStatusToast == null || _gateStatusToastRoot == null) return;
            _gateStatusToast.text = message;
            _gateStatusToastRoot.SetActive(true);
            _gateToastTimer = 3.2f;
        }

        private void CloseHorizonGatePopups()
        {
            if (_gateDetailsModalRoot != null) _gateDetailsModalRoot.SetActive(false);
            if (_gateExchangeModalRoot != null) _gateExchangeModalRoot.SetActive(false);
            if (_gateDevPopoverRoot != null) _gateDevPopoverRoot.SetActive(false);
        }

        // ==================== UI Construction ====================
        private void EnsureEventSystem()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                es = go.GetComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM
            StandaloneInputModule oldMod = es.GetComponent<StandaloneInputModule>();
            if (oldMod != null) { oldMod.enabled = false; Destroy(oldMod); }
            InputSystemUIInputModule uiMod = es.GetComponent<InputSystemUIInputModule>();
            if (uiMod == null) uiMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (uiMod.actionsAsset == null) uiMod.AssignDefaultActions();
#else
            if (es.GetComponent<StandaloneInputModule>() == null)
                es.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildHubCanvas()
        {
            if (_hubCanvas != null) return;
            _sprites = new AnimeUiSprites();
            TMP_FontAsset fallbackFont = TMP_Settings.defaultFontAsset != null
                ? TMP_Settings.defaultFontAsset
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            _font = (uiTheme != null && uiTheme.BodyFont != null) ? uiTheme.BodyFont : fallbackFont;
            _displayFont = (uiTheme != null && uiTheme.DisplayFont != null) ? uiTheme.DisplayFont : _font;
            _subheaderFont = (uiTheme != null && uiTheme.SubheaderFont != null) ? uiTheme.SubheaderFont : _font;
            _numericFont = (uiTheme != null && uiTheme.NumericFont != null) ? uiTheme.NumericFont : _font;

            var canvasGo = new GameObject("BeyondTheBlue_SkyHubCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _hubCanvas = canvasGo.GetComponent<Canvas>();
            _hubCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hubCanvas.sortingOrder = 20;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1.0f;

            BuildSanctuaryHomeView();
            BuildSquadLoadoutView();
            BuildHorizonGateView();
            BuildRitualOverlayView();
            BuildFiveStarRevealView();
            BuildPullResultsView();
            BuildChronicleDreamsView();
            // Build last so currency pills render crisply above view vignette scrims when visible
            BuildSharedTopResourceBar();
        }

        private void BuildSharedTopResourceBar()
        {
            RectTransform bar = CreateRect("HubTopResourceBar", _canvasRect);
            SetAnchored(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -16f), new Vector2(270f, 36f));

            // Pill 1: Gems (strictly luxury currency readout — zero dev clutter!)
            RectTransform gemPill = CreateObsidianPill("GemCurrencyPill", bar, new Vector2(146f, 36f), ColObsidianPill, ColAntiqueHairline);
            SetAnchored(gemPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(146f, 36f));

            Image gemGlow = CreateImage("GemGlow", gemPill, AnimeUiSprites.RadialGlowHalo, new Color(1.00f, 0.80f, 0.24f, 0.32f));
            SetAnchored(gemGlow.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(34f, 34f));

            Image gemIcon = CreateImage("GemIcon", gemPill, _sprites.HexCrystal, ColGold);
            SetAnchored(gemIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(18f, 18f));

            _resGemsText = CreateTmp("GemsTxt", gemPill, "16,000", 16f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineRight, autoSizeMin: 12f, fontOverride: _numericFont);
            SetAnchored(_resGemsText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f, 0f), new Vector2(-46f, 26f));

            // Pill 2: Resonance Tokens
            RectTransform tknPill = CreateObsidianPill("TokenCurrencyPill", bar, new Vector2(114f, 36f), ColObsidianPill, new Color(0.30f, 0.84f, 1.00f, 0.52f));
            SetAnchored(tknPill, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(114f, 36f));

            Image tknRing = CreateImage("TokenRing", tknPill, _sprites.BurstRing, new Color(0.30f, 0.88f, 1.00f, 0.72f));
            SetAnchored(tknRing.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(21f, 0f), new Vector2(19f, 19f));

            Image tknPip = CreateImage("TokenPip", tknPill, _sprites.DiamondPip, ColSkyCyan);
            SetAnchored(tknPip.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(21f, 0f), new Vector2(10f, 10f));

            _resTokensText = CreateTmp("TokensTxt", tknPill, "0", 16f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight, autoSizeMin: 12f, fontOverride: _numericFont);
            SetAnchored(_resTokensText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(10f, 0f), new Vector2(-44f, 26f));

            _topResourceBarRoot = bar.gameObject;
        }

        private void BuildSanctuaryHomeView()
        {
            RectTransform root = CreateRect("View_SanctuaryHome", _canvasRect);
            StretchFull(root);
            _homeViewRoot = root.gameObject;

            // Subtle bottom atmospheric gradient scrim so bottom-left squad strip floats cleanly
            Image botScrim = CreateImage("HomeBottomScrim", root, AnimeUiSprites.SoftVerticalGradient, new Color(0.015f, 0.030f, 0.080f, 0.56f));
            SetAnchored(botScrim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.22f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // Top-Left Floating Luxury Title Crest (borderless HSR typography + thin gold rule)
            RectTransform crest = CreateRect("TitleCrest", root);
            SetAnchored(crest, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -18f), new Vector2(420f, 70f));

            TextMeshProUGUI sub = CreateTmp("GameSub", crest, "HIGH-BLUE SKY SANCTUARY  •  ACT 0", 12f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _subheaderFont);
            sub.characterSpacing = 4f;
            AddSoftShadow(sub.gameObject, 1.5f, -1.5f, 0.85f);
            SetAnchored(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 18f));

            TextMeshProUGUI title = CreateTmp("GameTitle", crest, "BEYOND THE BLUE", 31f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 22f, fontOverride: _displayFont);
            title.outlineWidth = 0.20f;
            title.outlineColor = new Color(0.02f, 0.05f, 0.12f, 0.92f);
            AddSoftShadow(title.gameObject, 2f, -2.5f, 0.88f);
            SetAnchored(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, -18f), new Vector2(0f, 40f));

            Image titleRule = CreateImage("TitleRule", crest, AnimeUiSprites.SoftHorizontalGradient, ColGold);
            SetAnchored(titleRule.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 4f), new Vector2(280f, 2f));

            // Sleek Obsidian Explore Citadel pill cleanly tucked below Title Crest
            Button exploreBtn = CreatePanelButton("BtnExploreCitadel", root, ColObsidianPill, () => EnterOverworldMode(snapCamera: false));
            RectTransform expRt = exploreBtn.GetComponent<RectTransform>();
            SetAnchored(expRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -96f), new Vector2(214f, 34f));
            CreateHairlineBorder(expRt, new Color(0.30f, 0.86f, 1.00f, 0.56f), 1.2f);
            Image expIcon = CreateImage("ExpIcon", expRt, AnimeUiSprites.IconBurstStar, ColSkyCyan);
            SetAnchored(expIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(16f, 16f));
            TextMeshProUGUI expTxt = CreateTmp("ExpTxt", expRt, "EXPLORE CITADEL  [H]", 12.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f);
            expTxt.characterSpacing = 1.5f;
            SetAnchored(expTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(-44f, 0f));

            // Right-Side Asymmetric HSR Obsidian-Glass Navigation Ribbons (zero heavy colored slabs!)
            RectTransform navCol = CreateRect("RightNavColumn", root);
            SetAnchored(navCol, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, -14f), new Vector2(342f, 332f));

            // Slim Difficulty Tier Selector Pills
            _tier1Btn = CreatePanelButton("BtnTier1", navCol, ColGold, () =>
            {
                _selectedEncounterTier = 0;
                if (_audio != null) _audio.PlayUiClick();
                RefreshAllHubWidgets();
            });
            RectTransform t1Rt = _tier1Btn.GetComponent<RectTransform>();
            SetAnchored(t1Rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-168f, 0f), new Vector2(160f, 28f));
            _tier1Bg = _tier1Btn.GetComponent<Image>();
            _tier1Txt = CreateTmp("T1Txt", t1Rt, "ACT 0  •  LV.80", 12f, FontStyles.Bold, ColDarkInk, TextAlignmentOptions.Center, autoSizeMin: 10f);
            StretchFull(_tier1Txt.rectTransform);

            _tier2Btn = CreatePanelButton("BtnTier2", navCol, ColObsidianPill, () =>
            {
                _selectedEncounterTier = 1;
                if (_audio != null) _audio.PlayUiClick();
                RefreshAllHubWidgets();
            });
            RectTransform t2Rt = _tier2Btn.GetComponent<RectTransform>();
            SetAnchored(t2Rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(160f, 28f));
            _tier2Bg = _tier2Btn.GetComponent<Image>();
            _tier2Txt = CreateTmp("T2Txt", t2Rt, "TRIAL II  •  LV.85", 12f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, autoSizeMin: 10f);
            StretchFull(_tier2Txt.rectTransform);

            // Primary Asymmetric Ribbon: DEPLOY (luminous gold-trimmed obsidian-amber ribbon!)
            Button deployBtn = CreateHubNavRibbon(
                "BtnDeployBattle", navCol,
                anchoredPos: new Vector2(0f, -38f),
                size: new Vector2(336f, 76f),
                bgColor: new Color(0.145f, 0.105f, 0.045f, 0.90f),
                accentColor: ColGold,
                iconSprite: AnimeUiSprites.IconSword,
                title: "DEPLOY",
                subtitle: "Warden Veyr  •  Lv.80  •  +1,600 Gems",
                isPrimary: true,
                out _deploySubtitleText,
                DeployToBattle);

            // 3 Slimmer Asymmetric Obsidian Tabs (60px height, subtly stepped right for HSR luxury silhouette)
            Button gateBtn = CreateHubNavRibbon(
                "BtnHorizonGate", navCol,
                anchoredPos: new Vector2(0f, -124f),
                size: new Vector2(314f, 60f),
                bgColor: ColObsidianPill,
                accentColor: ColSkyCyan,
                iconSprite: AnimeUiSprites.IconBurstStar,
                title: "HORIZON GATE",
                subtitle: "Echoes of the Meridian  •  Convening",
                isPrimary: false,
                out _gateSubtitleText,
                () => OpenHorizonGate());

            Button squadBtn = CreateHubNavRibbon(
                "BtnSquadLoadout", navCol,
                anchoredPos: new Vector2(0f, -194f),
                size: new Vector2(314f, 60f),
                bgColor: ColObsidianPill,
                accentColor: ColViolet,
                iconSprite: AnimeUiSprites.IconOathShield,
                title: "SQUAD LOADOUT",
                subtitle: "Heroes & Non-Dupe Driftfruits",
                isPrimary: false,
                out _squadSubtitleText,
                () => OpenSquadLoadout());

            Button chronBtn = CreateHubNavRibbon(
                "BtnChronicleDreams", navCol,
                anchoredPos: new Vector2(0f, -264f),
                size: new Vector2(314f, 60f),
                bgColor: ColObsidianPill,
                accentColor: ColEmerald,
                iconSprite: AnimeUiSprites.IconSkillCrescent,
                title: "CHRONICLE & DREAMS",
                subtitle: "Act 0 Story  •  4 Hero Dream Vignettes",
                isPrimary: false,
                out _,
                OpenChronicleDreams);

            if (deployBtn == null || gateBtn == null || squadBtn == null || chronBtn == null) return;

            // Bottom-Left Active Squad Strip (zero "(Click to customize)" clutter, transparent cutout portraits!)
            RectTransform strip = CreateRect("HomeSquadStrip", root);
            SetAnchored(strip, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(640f, 102f));

            TextMeshProUGUI stripHdr = CreateTmp("StripHdr", strip, "ACTIVE DEPLOYMENT SQUAD", 11.5f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _subheaderFont);
            stripHdr.characterSpacing = 3.5f;
            AddSoftShadow(stripHdr.gameObject, 1.2f, -1.5f, 0.85f);
            SetAnchored(stripHdr.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(2f, 0f), new Vector2(340f, 20f));

            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                Button pillBtn = CreatePanelButton($"HomeSquadPill_{i}", strip, ColObsidianPill, () => OpenSquadLoadout(slotIdx));
                RectTransform prt = pillBtn.GetComponent<RectTransform>();
                SetAnchored(prt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 212f, 0f), new Vector2(204f, 74f));
                CreateHairlineBorder(prt, new Color(0.86f, 0.78f, 0.56f, 0.32f), 1f);

                Image acc = CreateImage("Acc", prt, AnimeUiSprites.SoftHorizontalGradient, ColGold);
                SetAnchored(acc.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(-8f, 2.5f));

                Image halo = CreateImage("Halo", prt, AnimeUiSprites.RadialGlowHalo, new Color(1f, 0.82f, 0.35f, 0.24f));
                SetAnchored(halo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(74f, 74f));

                Image pImg = CreateImage("Portrait", prt, null, Color.white);
                SetAnchored(pImg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(36f, 2f), new Vector2(68f, 72f));
                pImg.preserveAspect = true;
                pImg.gameObject.SetActive(false);

                TextMeshProUGUI hName = CreateTmp("Name", prt, "Soraia Kael", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11.5f);
                SetAnchored(hName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(72f, -8f), new Vector2(-80f, 22f));

                TextMeshProUGUI hPath = CreateTmp("Path", prt, "UNBITTEN OATH", 11.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
                SetAnchored(hPath.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(72f, -30f), new Vector2(-80f, 18f));

                // Clean vector star rarity + element/imprint metadata (zero "5*" ASCII!)
                TextMeshProUGUI rNum = CreateTmp("RarityNum", prt, "5", 11.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
                SetAnchored(rNum.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(72f, 8f), new Vector2(10f, 16f));

                Image rStar = CreateImage("RarityStar", prt, AnimeUiSprites.StarIcon, ColGold);
                SetAnchored(rStar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(86f, 16f), new Vector2(11f, 11f));

                TextMeshProUGUI hMeta = CreateTmp("Meta", prt, "IRON  •  IMP 0", 11f, FontStyles.Normal, ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9f);
                SetAnchored(hMeta.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(96f, 8f), new Vector2(-102f, 16f));

                _homeSquadPills.Add(new HomeSquadPill
                {
                    Root = prt.gameObject,
                    Accent = acc,
                    GlowHalo = halo,
                    PortraitImg = pImg,
                    NameText = hName,
                    PathText = hPath,
                    MetaRarityNum = rNum,
                    MetaStarIcon = rStar,
                    MetaText = hMeta
                });
            }
        }

        private void BuildSquadLoadoutView()
        {
            RectTransform root = CreateRect("View_SquadLoadout", _canvasRect);
            StretchFull(root);
            _loadoutViewRoot = root.gameObject;

            // HSR / WuWa Split Framing: Left 46% completely open showcasing live 3D squad & selected hero!
            // Subtle bottom-left atmospheric scrim behind slim selector bar
            Image botLeftScrim = CreateImage("LoadoutBotScrim", root, AnimeUiSprites.SoftVerticalGradient, new Color(0.015f, 0.030f, 0.080f, 0.64f));
            SetAnchored(botLeftScrim.rectTransform, new Vector2(0f, 0f), new Vector2(0.54f, 0.28f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // Top-Left Back Pill + Floating Display Title
            Button backBtn = CreateBackPillButton("BtnLoadoutBack", root, "SKY SANCTUARY", new Vector2(22f, -16f), () => EnterSanctuaryHome());
            if (backBtn == null) return;

            TextMeshProUGUI viewTitle = CreateTmp("LoadoutFloatingTitle", root, "SQUAD & DRIFTFRUIT LOADOUT", 21f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 15f, fontOverride: _displayFont);
            viewTitle.outlineWidth = 0.20f;
            viewTitle.outlineColor = new Color(0.02f, 0.05f, 0.12f, 0.92f);
            AddSoftShadow(viewTitle.gameObject, 1.8f, -2f, 0.85f);
            SetAnchored(viewTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(216f, -18f), new Vector2(390f, 34f));

            // Bottom-Left Slim Hero Portrait Selector Bar (Active 3 Slots + Quick Roster Swap Strip)
            RectTransform leftBar = CreateRect("LeftHeroSelectorBar", root);
            SetAnchored(leftBar, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 18f), new Vector2(566f, 154f));

            TextMeshProUGUI sHdr = CreateTmp("SlotHdr", leftBar, "ACTIVE SQUAD", 11f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            sHdr.characterSpacing = 3.5f;
            AddSoftShadow(sHdr.gameObject, 1.2f, -1.5f, 0.85f);
            SetAnchored(sHdr.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(2f, 0f), new Vector2(0f, 18f));

            _loadoutSlotsContainer = CreateRect("SlotsList", leftBar);
            SetAnchored(_loadoutSlotsContainer, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(0f, 76f));

            TextMeshProUGUI rHdr = CreateTmp("RosterHdr", leftBar, "ROSTER  •  ASSIGN TO SELECTED SLOT", 10.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            rHdr.characterSpacing = 2.8f;
            AddSoftShadow(rHdr.gameObject, 1.2f, -1.5f, 0.85f);
            SetAnchored(rHdr.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(2f, 40f), new Vector2(0f, 16f));

            _loadoutRosterContainer = CreateRect("RosterList", leftBar);
            SetAnchored(_loadoutRosterContainer, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 38f));

            // Right 48% Docked Obsidian Loadout Panel (leaving left 52% open for live 3D squad!)
            RectTransform rightPanel = CreatePanel("RightLoadoutDock", root, new Color(0.035f, 0.062f, 0.130f, 0.88f), new Vector2(604f, 618f), withGoldFiligree: true);
            SetAnchored(rightPanel, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(604f, 618f));

            Image topAccent = CreateImage("TopAccent", rightPanel, AnimeUiSprites.SoftHorizontalGradient, ColGold);
            SetAnchored(topAccent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-24f, 2.5f));

            // Selected Hero Header: Element Medallion + Name + Subheader + Vector Stars + Deploy Button
            RectTransform elemDisc = CreateRect("HeroElemDisc", rightPanel);
            SetAnchored(elemDisc, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -18f), new Vector2(40f, 40f));
            Image elemBg = CreateImage("ElemBg", elemDisc, _sprites.FilledCircle, new Color(0.08f, 0.14f, 0.26f, 0.92f));
            StretchFull(elemBg.rectTransform);
            Image elemRing = CreateImage("ElemRing", elemDisc, _sprites.BurstRing, ColAntiqueHairline);
            StretchFull(elemRing.rectTransform);
            _loadoutHeroElemIcon = CreateImage("ElemIcon", elemDisc, AnimeUiSprites.GetElementIcon(ElementType.Iron), ColGold);
            SetAnchored(_loadoutHeroElemIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));

            _loadoutHeroTitle = CreateTmp("HeroTitle", rightPanel, "SORAIA KAEL", 24f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 17f, fontOverride: _displayFont);
            SetAnchored(_loadoutHeroTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(70f, -14f), new Vector2(-242f, 30f));

            _loadoutHeroSubtitle = CreateTmp("HeroSub", rightPanel, "UNBITTEN BREAKER", 12.5f, FontStyles.Normal, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f, fontOverride: _subheaderFont);
            _loadoutHeroSubtitle.characterSpacing = 3.5f;
            SetAnchored(_loadoutHeroSubtitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(70f, -44f), new Vector2(-242f, 18f));

            _loadoutHeroStarContainer = CreateRect("HeroStars", rightPanel);
            SetAnchored(_loadoutHeroStarContainer, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -66f), new Vector2(120f, 18f));

            Button deployNowBtn = CreateAnchoredButton("BtnLoadoutDeploy", rightPanel, "DEPLOY SQUAD",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(150f, 36f),
                ColMolten, ColDarkInk, 13.5f, DeployToBattle);
            if (uiTheme != null && uiTheme.HoloGoldCardMat != null)
                deployNowBtn.GetComponent<Image>().material = uiTheme.HoloGoldCardMat;

            _loadoutHeroStats = CreateTmp("HeroStats", rightPanel, "", 13.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f, fontOverride: _numericFont);
            SetAnchored(_loadoutHeroStats.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -88f), new Vector2(-44f, 22f));

            Image statsRule = CreateImage("StatsRule", rightPanel, AnimeUiSprites.SoftHorizontalGradient, new Color(0.92f, 0.78f, 0.44f, 0.40f));
            SetAnchored(statsRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -114f), new Vector2(-44f, 1.5f));

            _loadoutPathStatus = CreateTmp("PathStatus", rightPanel, "", 13f, FontStyles.Normal, ColChampagne, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11f);
            SetAnchored(_loadoutPathStatus.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -122f), new Vector2(-44f, 40f));

            _loadoutFruitContainer = CreateRect("FruitCards", rightPanel);
            SetAnchored(_loadoutFruitContainer, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(-36f, -182f));
            _loadoutFruitContainer.gameObject.AddComponent<RectMask2D>();

            _loadoutViewRoot.SetActive(false);
        }

        private void BuildHorizonGateView()
        {
            RectTransform root = CreateRect("View_HorizonGate", _canvasRect);
            StretchFull(root);
            _gateViewRoot = root.gameObject;

            // Borderless Atmospheric Directional Vignette Scrims (NO opaque sidebars — live 3D Soraia Kael & Meridian Gate breathe full-bleed!)
            Image leftScrim = CreateImage("GateLeftScrim", root, AnimeUiSprites.SoftHorizontalGradient, new Color(0.015f, 0.032f, 0.088f, 0.78f));
            SetAnchored(leftScrim.rectTransform, new Vector2(0f, 0f), new Vector2(0.42f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

            Image botScrim = CreateImage("GateBottomScrim", root, AnimeUiSprites.SoftVerticalGradient, new Color(0.015f, 0.030f, 0.082f, 0.74f));
            SetAnchored(botScrim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.21f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // Top-Left: Sleek < SKY SANCTUARY Pill + Compact HSR Vertical Banner Tab
            CreateBackPillButton("BtnGateBack", root, "SKY SANCTUARY", new Vector2(24f, -16f), () => EnterSanctuaryHome());

            RectTransform bannerTab = CreateObsidianPill("ActiveBannerTab", root, new Vector2(226f, 46f), new Color(0.045f, 0.075f, 0.145f, 0.86f), ColAntiqueHairline);
            SetAnchored(bannerTab, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -64f), new Vector2(226f, 46f));

            Image tabLeftGlow = CreateImage("TabGlow", bannerTab, null, ColGold);
            SetAnchored(tabLeftGlow.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(3.5f, -12f));

            Image tabStar = CreateImage("TabStar", bannerTab, AnimeUiSprites.StarIcon, ColGold);
            SetAnchored(tabStar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(21f, 0f), new Vector2(13f, 13f));

            TextMeshProUGUI tabTitle = CreateTmp("TabTitle", bannerTab, "ECHOES OF THE MERIDIAN", 11.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
            SetAnchored(tabTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(34f, -6f), new Vector2(-42f, 18f));

            TextMeshProUGUI tabSub = CreateTmp("TabSub", bannerTab, "FEATURED CONVENING", 9.5f, FontStyles.Normal, ColChampagne, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            tabSub.characterSpacing = 2.5f;
            SetAnchored(tabSub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(34f, 6f), new Vector2(-42f, 14f));

            // Mid-Left Floating Banner Identity (ZERO outer box — pure luxury typography over soft vignette!)
            CharacterDefinitionSO featHeroDef = ResolveFeaturedBannerHero();
            DriftfruitSO featFruitDef = ResolveFeaturedBannerFruit();
            string heroDisplay = featHeroDef != null ? featHeroDef.DisplayName.ToUpperInvariant() : "SORAIA KAEL";
            string heroSub = featHeroDef != null ? featHeroDef.Title : "Unbitten Breaker";
            ElementType heroElem = featHeroDef != null ? featHeroDef.NativeElement : ElementType.Iron;

            RectTransform identity = CreateRect("FloatingBannerIdentity", root);
            SetAnchored(identity, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 14f), new Vector2(436f, 304f));

            TextMeshProUGUI eyebrow = CreateTmp("BannerEyebrow", identity, "MERIDIAN CONVENING  •  RATE-UP", 12f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _subheaderFont);
            eyebrow.characterSpacing = 4.5f;
            AddSoftShadow(eyebrow.gameObject, 1.4f, -1.6f, 0.88f);
            SetAnchored(eyebrow.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 20f));

            TextMeshProUGUI bannerTitle = CreateTmp("BannerTitle", identity, "ECHOES OF THE\nMERIDIAN", 38f, FontStyles.Bold, Color.white, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 26f, fontOverride: _displayFont);
            bannerTitle.lineSpacing = -8f;
            AddSoftShadow(bannerTitle.gameObject, 2.2f, -3f, 0.90f);
            SetAnchored(bannerTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, -24f), new Vector2(0f, 88f));

            Image goldDivider = CreateImage("TitleGoldRule", identity, AnimeUiSprites.SoftHorizontalGradient, ColGold);
            SetAnchored(goldDivider.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -118f), new Vector2(212f, 2f));

            // 5 Radiant Gold Vector Stars + Element Vector Icon Badge
            CreateVectorStarRow(identity, 5, 18f, 4f, ColGold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -130f));

            Image elemDiv = CreateImage("ElemDivider", identity, null, new Color(1f, 0.92f, 0.72f, 0.40f));
            SetAnchored(elemDiv.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -131f), new Vector2(1.5f, 16f));

            RectTransform elemBadge = CreateRect("FeatHeroElemBadge", identity);
            SetAnchored(elemBadge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(128f, -127f), new Vector2(24f, 24f));
            Image elemDisc = CreateImage("Disc", elemBadge, _sprites.FilledCircle, new Color(0.05f, 0.09f, 0.18f, 0.86f));
            StretchFull(elemDisc.rectTransform);
            Image elemRing = CreateImage("Ring", elemBadge, _sprites.BurstRing, ColAntiqueHairline);
            StretchFull(elemRing.rectTransform);
            Image elemIc = CreateImage("Icon", elemBadge, AnimeUiSprites.GetElementIcon(heroElem), GetElementAccentColor(heroElem));
            SetAnchored(elemIc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15f, 15f));

            TextMeshProUGUI elemLbl = CreateTmp("ElemLbl", identity, heroElem.ToString().ToUpperInvariant(), 11f, FontStyles.Bold, GetElementAccentColor(heroElem), TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            elemLbl.characterSpacing = 2.5f;
            AddSoftShadow(elemLbl.gameObject, 1.2f, -1.4f, 0.84f);
            SetAnchored(elemLbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(158f, -130f), new Vector2(96f, 18f));

            // Featured Hero Name (26pt bold) + SubheaderFont Title
            TextMeshProUGUI heroNameTxt = CreateTmp("FeatHeroName", identity, heroDisplay, 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 18f);
            heroNameTxt.characterSpacing = 2.2f;
            AddSoftShadow(heroNameTxt.gameObject, 2f, -2.5f, 0.90f);
            SetAnchored(heroNameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, -156f), new Vector2(0f, 34f));

            TextMeshProUGUI heroSubTxt = CreateTmp("FeatHeroSub", identity, heroSub, 16.5f, FontStyles.Normal, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f, fontOverride: _subheaderFont);
            heroSubTxt.characterSpacing = 3.5f;
            AddSoftShadow(heroSubTxt.gameObject, 1.4f, -1.8f, 0.86f);
            SetAnchored(heroSubTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, -191f), new Vector2(0f, 24f));

            // ONE Sleek Floating Glass Pill (304x54px) for Featured Non-Dupe Driftfruit
            RectTransform fruitPill = CreateObsidianPill("FeatFruitFloatingPill", identity, new Vector2(304f, 54f), new Color(0.035f, 0.072f, 0.155f, 0.78f), new Color(0.30f, 0.86f, 1.00f, 0.56f));
            SetAnchored(fruitPill, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -234f), new Vector2(304f, 54f));

            Image fBar = CreateImage("LeftCyanBar", fruitPill, null, ColSkyCyan);
            SetAnchored(fBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(3f, -14f));

            Image fHalo = CreateImage("FruitHalo", fruitPill, AnimeUiSprites.RadialGlowHalo, new Color(0.28f, 0.86f, 1.00f, 0.34f));
            SetAnchored(fHalo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(31f, 0f), new Vector2(52f, 52f));

            Sprite featFruitIcon = uiTheme != null
                ? (uiTheme.IconRiftMist != null ? uiTheme.IconRiftMist : uiTheme.ResolveRelicIcon(featFruitDef != null ? featFruitDef.FruitId : "fruit_rift_mist"))
                : null;
            if (featFruitIcon != null)
            {
                Image fImg = CreateImage("FruitIcon", fruitPill, featFruitIcon, Color.white);
                fImg.preserveAspect = true;
                SetAnchored(fImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(31f, 0f), new Vector2(40f, 40f));
            }

            // Crisp vector 5-star badge + "Non-Dupe Driftfruit • Rift-Mist"
            TextMeshProUGUI fFive = CreateTmp("F5", fruitPill, "5", 11.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
            SetAnchored(fFive.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -7f), new Vector2(10f, 16f));

            Image fStar = CreateImage("FStar", fruitPill, AnimeUiSprites.StarIcon, ColGold);
            SetAnchored(fStar.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(72f, -15f), new Vector2(11f, 11f));

            TextMeshProUGUI fTag = CreateTmp("FTag", fruitPill, "NON-DUPE DRIFTFRUIT  •  RIFT-MIST", 10.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.8f);
            SetAnchored(fTag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(82f, -7f), new Vector2(-90f, 16f));

            string fruitDisplayName = featFruitDef != null ? $"{featFruitDef.DisplayName}  •  {FormatFruitClass(featFruitDef.FruitClass)}" : "Rift-Mist Fruit  •  Phase • Elemental";
            TextMeshProUGUI fName = CreateTmp("FName", fruitPill, fruitDisplayName, 13.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f);
            SetAnchored(fName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(58f, 7f), new Vector2(-66f, 20f));

            // Bottom-Left Micro-Pity Pills (32px tall frosted glass with hairline progress bars) + Utility Chips + Discreet Dev Gear
            RectTransform heroPityPill = CreatePityProgressPill("HeroPityPill", root, new Vector2(28f, 26f), new Vector2(188f, 32f), ColGold, "Hero Pity 0/70 (50/50)", out _gateHeroPityText, out _gateHeroPityFill);
            RectTransform fruitPityPill = CreatePityProgressPill("FruitPityPill", root, new Vector2(224f, 26f), new Vector2(198f, 32f), ColSkyCyan, "Fruit Pity 0/80 (No Dupes)", out _gateFruitPityText, out _gateFruitPityFill);
            if (heroPityPill == null || fruitPityPill == null) return;

            Button detailsChip = CreatePanelButton("BtnGateDetails", root, ColObsidianPill, () =>
            {
                if (_audio != null) _audio.PlayUiClick();
                bool open = _gateDetailsModalRoot == null || !_gateDetailsModalRoot.activeSelf;
                CloseHorizonGatePopups();
                if (_gateDetailsModalRoot != null) _gateDetailsModalRoot.SetActive(open);
            });
            RectTransform detRt = detailsChip.GetComponent<RectTransform>();
            SetAnchored(detRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(430f, 26f), new Vector2(82f, 32f));
            CreateHairlineBorder(detRt, new Color(0.86f, 0.90f, 1.00f, 0.34f), 1f);
            TextMeshProUGUI detTxt = CreateTmp("DetTxt", detRt, "Details", 12.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, autoSizeMin: 10f);
            StretchFull(detTxt.rectTransform);

            Button exchangeChip = CreatePanelButton("BtnGateExchange", root, ColObsidianPill, () =>
            {
                if (_audio != null) _audio.PlayUiClick();
                bool open = _gateExchangeModalRoot == null || !_gateExchangeModalRoot.activeSelf;
                CloseHorizonGatePopups();
                if (_gateExchangeModalRoot != null) _gateExchangeModalRoot.SetActive(open);
                RefreshHorizonGateView();
            });
            RectTransform exRt = exchangeChip.GetComponent<RectTransform>();
            SetAnchored(exRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(520f, 26f), new Vector2(118f, 32f));
            CreateHairlineBorder(exRt, ColAntiqueHairline, 1f);
            _gateExchangeChipText = CreateTmp("ExChipTxt", exRt, "Exchange (0)", 12.5f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.Center, autoSizeMin: 10f);
            StretchFull(_gateExchangeChipText.rectTransform);

            // Discreet Corner Gear Icon (procedural vector cog — opens compact Dev popover for +16K Gems & Reset Save)
            Button devGearBtn = CreatePanelButton("BtnGateDevGear", root, new Color(0.03f, 0.05f, 0.11f, 0.60f), () =>
            {
                if (_audio != null) _audio.PlayUiClick();
                bool open = _gateDevPopoverRoot == null || !_gateDevPopoverRoot.activeSelf;
                CloseHorizonGatePopups();
                if (_gateDevPopoverRoot != null) _gateDevPopoverRoot.SetActive(open);
            });
            RectTransform gearRt = devGearBtn.GetComponent<RectTransform>();
            SetAnchored(gearRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(646f, 26f), new Vector2(32f, 32f));
            CreateHairlineBorder(gearRt, new Color(0.75f, 0.84f, 0.96f, 0.26f), 1f);
            CreateGearIcon(gearRt, 16f, new Color(0.78f, 0.86f, 0.96f, 0.78f));

            // Bottom-Right Radiant Summon Pills (y = 26px)
            // 1. INVOKE ×1 (206x62px, luminous ivory-pearl frosted pill, antique-gold hairline, dark-navy text)
            _pull1Btn = CreatePanelButton("BtnPull1", root, ColIvoryPearl, () => ExecutePullWithRitual(1));
            RectTransform p1Rt = _pull1Btn.GetComponent<RectTransform>();
            SetAnchored(p1Rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-296f, 26f), new Vector2(206f, 62f));
            CreateHairlineBorder(p1Rt, ColAntiqueHairline, 1.5f);

            TextMeshProUGUI p1Top = CreateTmp("P1Top", p1Rt, "INVOKE ×1", 17.5f, FontStyles.Bold, ColDarkInk, TextAlignmentOptions.Center, autoSizeMin: 14f);
            p1Top.characterSpacing = 1.2f;
            SetAnchored(p1Top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-16f, 24f));

            Image p1GemIc = CreateImage("P1Gem", p1Rt, _sprites.HexCrystal, new Color(0.76f, 0.56f, 0.14f, 1f));
            SetAnchored(p1GemIc.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-26f, 16f), new Vector2(14f, 14f));

            TextMeshProUGUI p1Cost = CreateTmp("P1Cost", p1Rt, "160", 14.5f, FontStyles.Bold, new Color(0.24f, 0.20f, 0.13f, 1f), TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
            SetAnchored(p1Cost.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(-14f, 16f), new Vector2(60f, 20f));

            // 2. INVOKE ×10 (256x66px, radiant molten-gold-to-champagne pill with HoloGoldCardMat sheen + crisp 4★+ GUARANTEED corner ribbon)
            _pull10Btn = CreatePanelButton("BtnPull10", root, ColMolten, () => ExecutePullWithRitual(10));
            RectTransform p10Rt = _pull10Btn.GetComponent<RectTransform>();
            SetAnchored(p10Rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-26f, 26f), new Vector2(256f, 66f));
            if (uiTheme != null && uiTheme.HoloGoldCardMat != null)
                _pull10Btn.GetComponent<Image>().material = uiTheme.HoloGoldCardMat;

            Image p10ChampagneSheen = CreateImage("ChampagneSheen", p10Rt, AnimeUiSprites.SoftVerticalGradient, new Color(1.00f, 0.96f, 0.80f, 0.28f));
            p10ChampagneSheen.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
            StretchFull(p10ChampagneSheen.rectTransform);
            CreateHairlineBorder(p10Rt, new Color(1.00f, 0.94f, 0.72f, 0.92f), 1.6f);

            TextMeshProUGUI p10Top = CreateTmp("P10Top", p10Rt, "INVOKE ×10", 19.5f, FontStyles.Bold, new Color(0.11f, 0.07f, 0.02f, 1f), TextAlignmentOptions.Center, autoSizeMin: 15f);
            p10Top.characterSpacing = 1.5f;
            SetAnchored(p10Top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -9f), new Vector2(-18f, 26f));

            Image p10GemIc = CreateImage("P10Gem", p10Rt, _sprites.HexCrystal, new Color(0.28f, 0.16f, 0.02f, 1f));
            SetAnchored(p10GemIc.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-34f, 17f), new Vector2(15f, 15f));

            TextMeshProUGUI p10Cost = CreateTmp("P10Cost", p10Rt, "1,600", 15.5f, FontStyles.Bold, new Color(0.18f, 0.11f, 0.02f, 1f), TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
            SetAnchored(p10Cost.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(-21f, 17f), new Vector2(72f, 20f));

            // Crisp Corner Ribbon: 4★+ GUARANTEED (using crisp vector StarIcon — zero tofu!)
            RectTransform guarRibbon = CreateObsidianPill("GuaranteedRibbon", p10Rt, new Vector2(132f, 20f), new Color(0.06f, 0.09f, 0.20f, 0.96f), ColAntiqueHairline);
            SetAnchored(guarRibbon, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-8f, 1f), new Vector2(132f, 20f));

            TextMeshProUGUI gFour = CreateTmp("GFour", guarRibbon, "4", 10.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineRight, fontOverride: _numericFont);
            SetAnchored(gFour.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(10f, 16f));

            Image gStar = CreateImage("GStar", guarRibbon, AnimeUiSprites.StarIcon, ColGold);
            SetAnchored(gStar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 0f), new Vector2(10f, 10f));

            TextMeshProUGUI gRest = CreateTmp("GRest", guarRibbon, "+ GUARANTEED", 9.8f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.5f);
            SetAnchored(gRest.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(33f, 0f), new Vector2(-38f, 16f));

            // Auto-fading Toast Banner (hidden by default so luxury banner stays pristine)
            RectTransform toastBg = CreateObsidianPill("GateStatusToastBg", root, new Vector2(460f, 34f), new Color(0.03f, 0.06f, 0.14f, 0.92f), ColAntiqueHairline);
            SetAnchored(toastBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 102f), new Vector2(460f, 34f));
            _gateStatusToast = CreateTmp("GateToast", toastBg, "", 13f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.Center, autoSizeMin: 10.5f);
            SetAnchored(_gateStatusToast.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -4f));
            _gateStatusToastRoot = toastBg.gameObject;
            _gateStatusToastRoot.SetActive(false);

            // Overlay Modals & Discreet Dev Popover (hidden by default)
            BuildHorizonGateDetailsModal(root);
            BuildHorizonGateExchangeModal(root);
            BuildHorizonGateDevPopover(root);

            _gateViewRoot.SetActive(false);
        }

        private void BuildHorizonGateDetailsModal(RectTransform parent)
        {
            RectTransform overlay = CreateRect("GateDetailsModalOverlay", parent);
            StretchFull(overlay);
            _gateDetailsModalRoot = overlay.gameObject;

            Button dimBg = CreateInvisibleBackdrop("DetailsBackdrop", overlay, new Color(0.01f, 0.02f, 0.06f, 0.72f), CloseHorizonGatePopups);
            if (dimBg == null) return;

            RectTransform modal = CreatePanel("DetailsModal", overlay, new Color(0.035f, 0.062f, 0.135f, 0.95f), new Vector2(640f, 414f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 414f));

            TextMeshProUGUI hdr = CreateTmp("DetailsHdr", modal, "CONVENING DETAILS  —  ECHOES OF THE MERIDIAN", 18.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f, fontOverride: _displayFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(-88f, 30f));

            CreateAnchoredButton("BtnDetailsClose", modal, "×",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(34f, 34f),
                ColObsidianPill, ColTextIce, 20f, CloseHorizonGatePopups);

            Image rule = CreateImage("DetailsRule", modal, AnimeUiSprites.SoftHorizontalGradient, ColGold);
            SetAnchored(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(-48f, 2f));

            _gateDetailsBodyText = CreateTmp("DetailsBody", modal, "", 13.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11f);
            _gateDetailsBodyText.lineSpacing = 8f;
            SetAnchored(_gateDetailsBodyText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(-48f, -86f));

            _gateDetailsModalRoot.SetActive(false);
        }

        private void BuildHorizonGateExchangeModal(RectTransform parent)
        {
            RectTransform overlay = CreateRect("GateExchangeModalOverlay", parent);
            StretchFull(overlay);
            _gateExchangeModalRoot = overlay.gameObject;

            Button dimBg = CreateInvisibleBackdrop("ExchangeBackdrop", overlay, new Color(0.01f, 0.02f, 0.06f, 0.72f), CloseHorizonGatePopups);
            if (dimBg == null) return;

            RectTransform modal = CreatePanel("ExchangeModal", overlay, new Color(0.035f, 0.062f, 0.135f, 0.95f), new Vector2(580f, 316f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 316f));

            TextMeshProUGUI hdr = CreateTmp("ExModalHdr", modal, "RESONANCE TOKEN EXCHANGE", 19f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 15f, fontOverride: _displayFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(-180f, 30f));

            _gateExchangeBalanceText = CreateTmp("ExBalTxt", modal, "Tokens: 0", 14f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight, fontOverride: _numericFont);
            SetAnchored(_gateExchangeBalanceText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-64f, -20f), new Vector2(140f, 26f));

            CreateAnchoredButton("BtnExchangeClose", modal, "×",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -16f), new Vector2(34f, 34f),
                ColObsidianPill, ColTextIce, 20f, CloseHorizonGatePopups);

            TextMeshProUGUI sub = CreateTmp("ExModalSub", modal, "Permanent Resonance Tokens never expire and directly guarantee featured rewards.", 12.5f, FontStyles.Normal, ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f);
            SetAnchored(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -52f), new Vector2(-48f, 20f));

            // Row 1: Featured 5-Star Hero (Soraia Kael — 160 Tokens)
            CharacterDefinitionSO featHero = ResolveFeaturedBannerHero();
            RectTransform rowHero = CreatePanel("ExRowHero", modal, ColBgCard, new Vector2(532f, 92f), withGoldFiligree: false);
            SetAnchored(rowHero, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(532f, 92f));
            CreateHairlineBorder(rowHero, ColAntiqueHairline, 1f);

            Image hGlow = CreateImage("HGlow", rowHero, AnimeUiSprites.RadialGlowHalo, new Color(1f, 0.80f, 0.24f, 0.30f));
            SetAnchored(hGlow.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(76f, 76f));
            Sprite hArt = GetHeroVisualSprite(featHero);
            if (hArt != null)
            {
                Image hImg = CreateImage("HArt", rowHero, hArt, Color.white);
                hImg.preserveAspect = true;
                SetAnchored(hImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(70f, 76f));
            }
            CreateVectorStarRow(rowHero, 5, 11f, 2f, ColGold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -14f));
            TextMeshProUGUI hName = CreateTmp("ExHName", rowHero, featHero != null ? featHero.DisplayName : "Soraia Kael", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            SetAnchored(hName.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, 1f), new Vector2(90f, -30f), new Vector2(0f, 26f));
            TextMeshProUGUI hSub = CreateTmp("ExHSub", rowHero, "Featured Hero  •  Unbitten Breaker", 12f, FontStyles.Normal, ColChampagne, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            SetAnchored(hSub.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 0f), new Vector2(0f, 0f), new Vector2(90f, 14f), new Vector2(0f, 18f));

            _exchangeCharBtn = CreatePanelButton("BtnExChar", rowHero, ColMolten, () => TryExchangeDispenser(isCharacter: true));
            SetAnchored(_exchangeCharBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(168f, 44f));
            _exchangeCharTxt = CreateTmp("ExCharTxt", _exchangeCharBtn.GetComponent<RectTransform>(), "CLAIM  (0/160 TKN)", 12.5f, FontStyles.Bold, ColDarkInk, TextAlignmentOptions.Center, autoSizeMin: 10f);
            StretchFull(_exchangeCharTxt.rectTransform);

            // Row 2: Featured 5-Star Driftfruit (Rift-Mist Fruit — 120 Tokens)
            DriftfruitSO featFruit = ResolveFeaturedBannerFruit();
            RectTransform rowFruit = CreatePanel("ExRowFruit", modal, ColBgCard, new Vector2(532f, 92f), withGoldFiligree: false);
            SetAnchored(rowFruit, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(532f, 92f));
            CreateHairlineBorder(rowFruit, new Color(0.30f, 0.86f, 1.00f, 0.56f), 1f);

            Image fGlow = CreateImage("FGlow", rowFruit, AnimeUiSprites.RadialGlowHalo, new Color(0.28f, 0.86f, 1.00f, 0.34f));
            SetAnchored(fGlow.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(76f, 76f));
            Sprite fIcon = uiTheme != null ? uiTheme.ResolveRelicIcon(featFruit != null ? featFruit.FruitId : "fruit_rift_mist") : null;
            if (fIcon != null)
            {
                Image fImg = CreateImage("FArt", rowFruit, fIcon, Color.white);
                fImg.preserveAspect = true;
                SetAnchored(fImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 0f), new Vector2(64f, 64f));
            }
            CreateVectorStarRow(rowFruit, 5, 11f, 2f, ColGold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -14f));
            TextMeshProUGUI fName = CreateTmp("ExFName", rowFruit, featFruit != null ? featFruit.DisplayName : "Rift-Mist Fruit", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
            SetAnchored(fName.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, 1f), new Vector2(90f, -30f), new Vector2(0f, 26f));
            TextMeshProUGUI fSub = CreateTmp("ExFSub", rowFruit, "Non-Dupe Driftfruit  •  Phase • Elemental", 12f, FontStyles.Normal, ColSkyCyan, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            SetAnchored(fSub.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 0f), new Vector2(0f, 0f), new Vector2(90f, 14f), new Vector2(0f, 18f));

            _exchangeFruitBtn = CreatePanelButton("BtnExFruit", rowFruit, new Color(0.16f, 0.58f, 0.78f, 0.96f), () => TryExchangeDispenser(isCharacter: false));
            SetAnchored(_exchangeFruitBtn.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(168f, 44f));
            _exchangeFruitTxt = CreateTmp("ExFruitTxt", _exchangeFruitBtn.GetComponent<RectTransform>(), "CLAIM  (0/120 TKN)", 12.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 10f);
            StretchFull(_exchangeFruitTxt.rectTransform);

            _gateExchangeModalRoot.SetActive(false);
        }

        private void BuildHorizonGateDevPopover(RectTransform parent)
        {
            RectTransform pop = CreateObsidianPill("GateDevPopover", parent, new Vector2(182f, 94f), new Color(0.03f, 0.055f, 0.12f, 0.96f), new Color(0.75f, 0.84f, 0.96f, 0.36f));
            SetAnchored(pop, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(560f, 66f), new Vector2(182f, 94f));
            _gateDevPopoverRoot = pop.gameObject;

            CreateAnchoredButton("BtnDevAddGems", pop, "+16,000 Gems",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(160f, 32f),
                ColBgCardActive, ColChampagne, 12.5f, () =>
                {
                    if (_save == null) return;
                    _save.Gems += 16000;
                    _economy?.Save(_save);
                    if (_audio != null) _audio.PlayUiClick();
                    CloseHorizonGatePopups();
                    ShowHorizonGateToast("Added +16,000 Gems to balance.");
                    RefreshAllHubWidgets();
                });

            CreateAnchoredButton("BtnDevResetSave", pop, "Reset Save",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(160f, 32f),
                new Color(0.46f, 0.14f, 0.18f, 0.95f), Color.white, 12.5f, () =>
                {
                    _economy?.ResetSave();
                    _save = _economy?.Load();
                    _lastPulls.Clear();
                    if (_audio != null) _audio.PlayUiClick();
                    CloseHorizonGatePopups();
                    ShowHorizonGateToast("Save profile reset with 16,000 starter Gems.");
                    RefreshAllHubWidgets();
                });

            _gateDevPopoverRoot.SetActive(false);
        }

        private void BuildRitualOverlayView()
        {
            RectTransform root = CreateRect("View_PullRitualOverlay", _canvasRect);
            StretchFull(root);
            _ritualOverlayRoot = root.gameObject;

            Button skipBtn = CreateAnchoredButton("BtnSkipRitual", root, "SKIP  [SPACE]",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(168f, 38f),
                ColObsidianPill, ColTextIce, 13.5f, () => { if (_ritualDirector != null) _ritualDirector.RequestSkip(); });
            CreateHairlineBorder(skipBtn.GetComponent<RectTransform>(), ColAntiqueHairline, 1f);

            RectTransform banner = CreatePanel("RitualBanner", root, new Color(0.035f, 0.062f, 0.140f, 0.86f), new Vector2(560f, 86f), withGoldFiligree: true);
            SetAnchored(banner, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 36f), new Vector2(560f, 86f));

            _ritualBannerAccent = CreateImage("Acc", banner, null, ColGold);
            SetAnchored(_ritualBannerAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(6f, -18f));

            _ritualBannerSub = CreateTmp("Sub", banner, "HORIZON GATE  •  AWAKENING", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f, fontOverride: _subheaderFont);
            _ritualBannerSub.characterSpacing = 3f;
            SetAnchored(_ritualBannerSub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(-36f, 22f));

            _ritualBannerTitle = CreateTmp("Title", banner, "THE MERIDIAN GATE ANSWERS!", 26f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 18f, fontOverride: _displayFont);
            SetAnchored(_ritualBannerTitle.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(-36f, 42f));

            _ritualOverlayRoot.SetActive(false);
        }

        private void BuildFiveStarRevealView()
        {
            RectTransform root = CreateRect("View_PullFiveStarReveal", _canvasRect);
            StretchFull(root);
            _fiveStarRevealRoot = root.gameObject;

            // Deep starry dimmed Meridian Gate backdrop tint
            Image backdropTint = CreateImage("RevealBackdropTint", root, null, new Color(0.014f, 0.028f, 0.082f, 0.80f));
            StretchFull(backdropTint.rectTransform);

            // Soft left-to-right & bottom dark cinema scrims
            Image leftVignette = CreateImage("RevealLeftScrim", root, AnimeUiSprites.SoftHorizontalGradient, new Color(0.008f, 0.018f, 0.055f, 0.72f));
            SetAnchored(leftVignette.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

            Image botVignette = CreateImage("RevealBotScrim", root, AnimeUiSprites.SoftVerticalGradient, new Color(0.008f, 0.018f, 0.055f, 0.72f));
            SetAnchored(botVignette.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.24f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // Subtle 45° golden / prismatic light shafts (LightPillarGlow tilted)
            _revealShaftPrimary = CreateImage("RevealLightShaftPrimary", root, AnimeUiSprites.LightPillarGlow, new Color(1.00f, 0.80f, 0.26f, 0.44f));
            SetAnchored(_revealShaftPrimary.rectTransform, new Vector2(0.62f, 0.50f), new Vector2(0.62f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 1280f));
            _revealShaftPrimary.rectTransform.localEulerAngles = new Vector3(0f, 0f, -38f);

            _revealShaftSecondary = CreateImage("RevealLightShaftSecondary", root, AnimeUiSprites.LightPillarGlow, new Color(0.28f, 0.88f, 1.00f, 0.28f));
            SetAnchored(_revealShaftSecondary.rectTransform, new Vector2(0.66f, 0.50f), new Vector2(0.66f, 0.50f), new Vector2(0.5f, 0.5f), new Vector2(40f, 0f), new Vector2(300f, 1260f));
            _revealShaftSecondary.rectTransform.localEulerAngles = new Vector3(0f, 0f, -43f);

            // Faint rotating Element crest watermark (alpha = 0.12)
            _revealWatermarkImg = CreateImage("RevealElementWatermark", root, AnimeUiSprites.GetElementIcon(ElementType.Abyss), new Color(1.00f, 0.94f, 0.76f, 0.12f));
            _revealWatermarkRt = _revealWatermarkImg.rectTransform;
            SetAnchored(_revealWatermarkRt, new Vector2(0.35f, 0.52f), new Vector2(0.35f, 0.52f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(430f, 430f));

            // Center-Right Radiant Halos behind character/fruit showcase
            _revealHaloPrimary = CreateImage("RevealHaloPrimary", root, AnimeUiSprites.RadialGlowHalo, new Color(1.00f, 0.80f, 0.24f, 0.42f));
            SetAnchored(_revealHaloPrimary.rectTransform, new Vector2(0.66f, 0.50f), new Vector2(0.66f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 640f));

            _revealHaloSecondary = CreateImage("RevealHaloSecondary", root, AnimeUiSprites.RadialGlowHalo, new Color(0.28f, 0.88f, 1.00f, 0.24f));
            SetAnchored(_revealHaloSecondary.rectTransform, new Vector2(0.66f, 0.50f), new Vector2(0.66f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 480f));

            _revealFruitRing = CreateImage("RevealFruitRing", root, _sprites.BurstRing, new Color(1.00f, 0.84f, 0.36f, 0.30f));
            SetAnchored(_revealFruitRing.rectTransform, new Vector2(0.66f, 0.50f), new Vector2(0.66f, 0.50f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 420f));
            _revealFruitRing.gameObject.SetActive(false);

            // Center-Right Massive 620px-Tall Transparent Character Cutout (ZERO square box!)
            _revealArtImg = CreateImage("RevealSplashCutout", root, null, Color.white);
            _revealArtImg.preserveAspect = true;
            _revealArtRt = _revealArtImg.rectTransform;
            SetAnchored(_revealArtRt, new Vector2(0.66f, 0.50f), new Vector2(0.66f, 0.50f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(620f, 620f));

            // Gold silhouette flash overlay (animates 1.0 -> 0.0 during 0.00..0.24s entrance!)
            _revealArtFlashImg = CreateImage("RevealSilhouetteFlash", _revealArtRt, null, new Color(1.00f, 0.88f, 0.38f, 0f));
            _revealArtFlashImg.preserveAspect = true;
            StretchFull(_revealArtFlashImg.rectTransform);

            // Left Asymmetric Title Stack (Element medallion + glowing pill + 50pt DisplayFont + SubheaderFont + 5 vector gold stars + tapered hairline + quote)
            RectTransform titleStack = CreateRect("RevealLeftTitleStack", root);
            SetAnchored(titleStack, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58f, 12f), new Vector2(530f, 340f));

            // Row 1: Element Medallion + Status Pill + Batch Counter
            RectTransform elemMed = CreateRect("RevealElemMedallion", titleStack);
            SetAnchored(elemMed, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(48f, 48f));
            Image medBg = CreateImage("MedBg", elemMed, _sprites.FilledCircle, new Color(0.05f, 0.09f, 0.19f, 0.90f));
            StretchFull(medBg.rectTransform);
            Image medRing = CreateImage("MedRing", elemMed, _sprites.BurstRing, ColGold);
            StretchFull(medRing.rectTransform);
            _revealElemIcon = CreateImage("MedIcon", elemMed, AnimeUiSprites.GetElementIcon(ElementType.Abyss), ColGold);
            SetAnchored(_revealElemIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f));

            RectTransform badgeRt = CreateObsidianPill("RevealStatusPill", titleStack, new Vector2(182f, 28f), ColGold, new Color(1f, 0.95f, 0.78f, 0.95f));
            SetAnchored(badgeRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(62f, -24f), new Vector2(182f, 28f));
            _revealBadgeRoot = badgeRt.gameObject;
            _revealBadgeImg = badgeRt.GetComponent<Image>();
            if (uiTheme != null && uiTheme.HoloGoldCardMat != null)
                _revealBadgeImg.material = uiTheme.HoloGoldCardMat;
            _revealBadgeText = CreateTmp("RevealBadgeTxt", badgeRt, "DOUBLE MIRACLE!!", 12f, FontStyles.Bold, ColDarkInk, TextAlignmentOptions.Center, autoSizeMin: 9.5f);
            _revealBadgeText.characterSpacing = 1.6f;
            StretchFull(_revealBadgeText.rectTransform);

            _revealCounterText = CreateTmp("RevealCounterTxt", titleStack, "", 12f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
            SetAnchored(_revealCounterText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(256f, -24f), new Vector2(96f, 24f));

            // Row 2: Massive 50pt DisplayFont Character Name
            _revealNameText = CreateTmp("RevealName", titleStack, "NYX VALEN", 50f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 32f, fontOverride: _displayFont);
            AddSoftShadow(_revealNameText.gameObject, 2.5f, -3.5f, 0.92f);
            SetAnchored(_revealNameText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, -62f), new Vector2(0f, 64f));

            // Row 3: SubheaderFont Tracked Subtitle
            _revealSubtitleText = CreateTmp("RevealSubtitle", titleStack, "GATE CARTOGRAPHER", 18f, FontStyles.Normal, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f, fontOverride: _subheaderFont);
            _revealSubtitleText.characterSpacing = 6f;
            AddSoftShadow(_revealSubtitleText.gameObject, 1.5f, -2f, 0.86f);
            SetAnchored(_revealSubtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(2f, -132f), new Vector2(0f, 28f));

            // Row 4: 5 Crisp Vector Gold Stars (staggered 0.06s punch-in!)
            _revealStars.Clear();
            for (int s = 0; s < 5; s++)
            {
                Image star = CreateImage($"RevealStar_{s}", titleStack, AnimeUiSprites.StarIcon, ColGold);
                SetAnchored(star.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(14f + s * 36f, -184f), new Vector2(28f, 28f));
                AddSoftShadow(star.gameObject, 1.5f, -2f, 0.72f);
                _revealStars.Add(star);
            }

            // Row 5: Thin Tapered Gold Hairline
            _revealHairlineImg = CreateImage("RevealGoldHairline", titleStack, AnimeUiSprites.SoftHorizontalGradient, ColGold);
            SetAnchored(_revealHairlineImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -214f), new Vector2(396f, 2.5f));

            // Row 6: 1-Line Character Quote
            _revealQuoteText = CreateTmp("RevealQuote", titleStack, "", 14.5f, FontStyles.Italic, new Color(0.90f, 0.94f, 1.00f, 0.94f), TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11.5f, fontOverride: _subheaderFont);
            _revealQuoteText.maxVisibleLines = 2;
            AddSoftShadow(_revealQuoteText.gameObject, 1.2f, -1.6f, 0.85f);
            SetAnchored(_revealQuoteText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -230f), new Vector2(468f, 56f));

            // Subtle Bottom-Right CLICK TO CONTINUE Prompt
            _revealContinuePrompt = CreateTmp("RevealContinuePrompt", root, "CLICK TO CONTINUE", 12.5f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineRight, fontOverride: _subheaderFont);
            _revealContinuePrompt.characterSpacing = 4f;
            AddSoftShadow(_revealContinuePrompt.gameObject, 1.2f, -1.5f, 0.85f);
            SetAnchored(_revealContinuePrompt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 26f), new Vector2(240f, 24f));

            // Full-Screen Click-to-Advance Button (sits cleanly beneath SKIP ALL button!)
            Button fullClickBtn = CreateInvisibleBackdrop("RevealClickAdvance", root, new Color(0f, 0f, 0f, 0f), AdvanceFiveStarReveal);
            if (fullClickBtn == null) return;

            // Top-Right SKIP ALL [SPACE] Pill (sits above full-screen click catcher!)
            Button skipAllBtn = CreateAnchoredButton("BtnSkipAllReveal", root, "SKIP ALL  [SPACE]",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(182f, 36f),
                ColObsidianPill, ColTextIce, 12.5f, SkipAllFiveStarReveals);
            CreateHairlineBorder(skipAllBtn.GetComponent<RectTransform>(), ColAntiqueHairline, 1f);

            // Screen-wide golden arrival flash (non-raycast)
            _revealScreenFlashImg = CreateImage("RevealScreenFlash", root, null, new Color(1.00f, 0.92f, 0.62f, 0f));
            StretchFull(_revealScreenFlashImg.rectTransform);

            _fiveStarRevealRoot.SetActive(false);
        }

        private void BuildPullResultsView()
        {
            RectTransform root = CreateRect("View_PullResults", _canvasRect);
            StretchFull(root);
            _resultsViewRoot = root.gameObject;

            // Frameless Starry Meridian Backdrop — NO giant 1176x592 opaque box!
            Image starWash = CreateImage("ResultsStarWash", root, null, new Color(0.014f, 0.028f, 0.082f, 0.46f));
            StretchFull(starWash.rectTransform);

            Image botScrim = CreateImage("ResultsBottomScrim", root, AnimeUiSprites.SoftVerticalGradient, new Color(0.012f, 0.024f, 0.070f, 0.72f));
            SetAnchored(botScrim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.20f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);

            // Minimal Floating Header (zero outer shell!)
            TextMeshProUGUI hdr = CreateTmp("ResHdr", root, "HORIZON GATE  —  RESONANCE RESULTS", 21f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, autoSizeMin: 15f, fontOverride: _displayFont);
            AddSoftShadow(hdr.gameObject, 1.8f, -2.2f, 0.88f);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, 1f), new Vector2(28f, -18f), new Vector2(0f, 32f));

            _resultsHeaderMeta = CreateTmp("ResMeta", root, "", 13.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineRight, autoSizeMin: 11f, fontOverride: _numericFont);
            AddSoftShadow(_resultsHeaderMeta.gameObject, 1.4f, -1.6f, 0.85f);
            SetAnchored(_resultsHeaderMeta.rectTransform, new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -20f), new Vector2(0f, 28f));

            // Layer 1 (Back): Full-Height Vertical Light Pillars (AnimeUiSprites.LightPillarGlow) behind all cards
            _resultsPillarLayer = CreateRect("ResultsLightPillars", root);
            SetAnchored(_resultsPillarLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1240f, 660f));

            // Layer 2 (Front): Centered Horizontal Row of Tall Slanted Vertical Glass Strips
            _resultsGridRoot = CreateRect("ResultsSlantedRow", root);
            SetAnchored(_resultsGridRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1240f, 480f));

            // Clean Floating Bottom Action Bar (y = 22px)
            _pullAgain10Btn = CreateAnchoredButton("BtnPullAgain10", root, "INVOKE ×10 AGAIN",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-226f, 22f), new Vector2(236f, 46f),
                ColMolten, ColDarkInk, 14.5f, () => ExecutePullWithRitual(10));
            if (uiTheme != null && uiTheme.HoloGoldCardMat != null)
                _pullAgain10Btn.GetComponent<Image>().material = uiTheme.HoloGoldCardMat;
            CreateHairlineBorder(_pullAgain10Btn.GetComponent<RectTransform>(), new Color(1f, 0.94f, 0.72f, 0.90f), 1.4f);

            Button squadBtn = CreateAnchoredButton("BtnResEquip", root, "SQUAD LOADOUT",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(8f, 22f), new Vector2(194f, 46f),
                ColObsidianPill, ColTextIce, 14f, () => OpenSquadLoadout());
            CreateHairlineBorder(squadBtn.GetComponent<RectTransform>(), new Color(0.30f, 0.86f, 1.00f, 0.56f), 1.2f);

            Button gateBtn = CreateAnchoredButton("BtnResBack", root, "HORIZON GATE",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(218f, 22f), new Vector2(188f, 46f),
                ColObsidianPill, ColChampagne, 14f, () => OpenHorizonGate());
            CreateHairlineBorder(gateBtn.GetComponent<RectTransform>(), ColAntiqueHairline, 1.2f);

            _resultsViewRoot.SetActive(false);
        }

        private void BuildChronicleDreamsView()
        {
            RectTransform root = CreateRect("View_ChronicleDreams", _canvasRect);
            StretchFull(root);
            _chronicleViewRoot = root.gameObject;

            RectTransform modal = CreatePanel("ChronicleModal", root, new Color(0.035f, 0.062f, 0.135f, 0.88f), new Vector2(1112f, 574f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(1112f, 574f));

            Image topRule = CreateImage("TopRule", modal, AnimeUiSprites.SoftHorizontalGradient, ColEmerald);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-24f, 2.5f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "CHRONICLE & HERO DREAM VIGNETTES", 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 16f, fontOverride: _displayFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(-220f, 32f));

            Button backBtn = CreateAnchoredButton("BtnChronBack", modal, "SKY SANCTUARY",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -14f), new Vector2(154f, 34f),
                ColObsidianPill, ColChampagne, 13f, () => EnterSanctuaryHome());
            CreateHairlineBorder(backBtn.GetComponent<RectTransform>(), ColAntiqueHairline, 1f);

            // Left Column: Act 0 Story Mini-Arc Replay
            RectTransform leftCol = CreatePanel("Act0Col", modal, new Color(0.045f, 0.080f, 0.165f, 0.82f), new Vector2(476f, 488f));
            SetAnchored(leftCol, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 20f), new Vector2(476f, 488f));

            TextMeshProUGUI aHdr = CreateTmp("ActHdr", leftCol, "ACT 0 STORY  —  THE SILENT MERIDIAN", 13.5f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            aHdr.characterSpacing = 2.5f;
            SetAnchored(aHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(-32f, 22f));

            _chronicleScenesContainer = CreateRect("ScenesList", leftCol);
            SetAnchored(_chronicleScenesContainer, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(-24f, -52f));

            // Right Column: 4 Unlockable Hero Dream Vignettes (transparent cutout busts over character-accented glass gradients!)
            RectTransform rightCol = CreatePanel("DreamsCol", modal, new Color(0.045f, 0.080f, 0.165f, 0.82f), new Vector2(578f, 488f));
            SetAnchored(rightCol, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 20f), new Vector2(578f, 488f));

            TextMeshProUGUI dHdr = CreateTmp("DreamHdr", rightCol, "FOUND-FAMILY DREAM VIGNETTES", 13.5f, FontStyles.Bold, ColEmerald, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            dHdr.characterSpacing = 2.5f;
            SetAnchored(dHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(-32f, 22f));

            _chronicleDreamsContainer = CreateRect("DreamsList", rightCol);
            SetAnchored(_chronicleDreamsContainer, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(-24f, -52f));

            _chronicleViewRoot.SetActive(false);
        }

        private void SetActiveHubPanel(SkyHubView view)
        {
            if (_hubCanvas == null) return;
            bool hubOpen = view != SkyHubView.InBattle && view != SkyHubView.Overworld;
            _hubCanvas.gameObject.SetActive(hubOpen);
            if (!hubOpen) return;

            bool showTopCurrency = view != SkyHubView.PullRitual
                && view != SkyHubView.PullFiveStarReveal
                && view != SkyHubView.PullResults;
            if (_topResourceBarRoot != null) _topResourceBarRoot.SetActive(showTopCurrency);
            if (_homeViewRoot != null) _homeViewRoot.SetActive(view == SkyHubView.SanctuaryHome);
            if (_loadoutViewRoot != null) _loadoutViewRoot.SetActive(view == SkyHubView.SquadLoadout);
            if (_gateViewRoot != null) _gateViewRoot.SetActive(view == SkyHubView.HorizonGate);
            if (_ritualOverlayRoot != null) _ritualOverlayRoot.SetActive(view == SkyHubView.PullRitual);
            if (_fiveStarRevealRoot != null) _fiveStarRevealRoot.SetActive(view == SkyHubView.PullFiveStarReveal);
            if (_resultsViewRoot != null) _resultsViewRoot.SetActive(view == SkyHubView.PullResults);
            if (_chronicleViewRoot != null) _chronicleViewRoot.SetActive(view == SkyHubView.ChronicleDreams);
        }

        // ==================== Widget Refresh ====================
        private void RefreshAllHubWidgets()
        {
            if (_hubCanvas == null || _save == null || _save.Pity == null) return;
            GachaPityState p = _save.Pity;

            if (_resGemsText != null) _resGemsText.text = $"{_save.Gems:N0}";
            if (_resTokensText != null) _resTokensText.text = $"{p.PermanentResonanceTokens:N0}";

            RefreshHomeView();
            if (_currentView == SkyHubView.SquadLoadout) RefreshSquadLoadoutView();
            if (_currentView == SkyHubView.HorizonGate) RefreshHorizonGateView();
            if (_currentView == SkyHubView.PullResults) RefreshPullResultsGrid();
            if (_currentView == SkyHubView.ChronicleDreams) RefreshChronicleDreamsView();
        }

        private void RefreshHomeView()
        {
            if (_homeViewRoot == null) return;

            bool isT2 = _selectedEncounterTier >= 1;
            if (_tier1Bg != null) _tier1Bg.color = !isT2 ? ColGold : ColObsidianPill;
            if (_tier1Txt != null) _tier1Txt.color = !isT2 ? ColDarkInk : ColTextSoft;
            if (_tier2Bg != null) _tier2Bg.color = isT2 ? ColMolten : ColObsidianPill;
            if (_tier2Txt != null) _tier2Txt.color = isT2 ? ColDarkInk : ColTextSoft;

            if (_deploySubtitleText != null)
            {
                if (isT2)
                {
                    string reward = !_save.Tier2FirstClearClaimed ? "+2,400 Gems First Clear" : "+800 Gems Bounty";
                    _deploySubtitleText.text = $"Sovereign Veyr (Lv.85)  •  {reward}";
                }
                else
                {
                    string reward = !_save.Tier1FirstClearClaimed ? "+1,600 Gems First Clear" : "+480 Gems Bounty";
                    _deploySubtitleText.text = $"Warden Veyr (Lv.80)  •  {reward}";
                }
            }

            int pullsAvail = _save.Gems / BattleConstants.GemsPerPull;
            if (_gateSubtitleText != null)
                _gateSubtitleText.text = pullsAvail >= 10
                    ? $"{pullsAvail} Invocations Ready  •  Hero {_save.Pity.FiveStarCharPity}/70"
                    : $"Hero Pity {_save.Pity.FiveStarCharPity}/70  •  Fruit {_save.Pity.FiveStarFruitPity}/80";

            int ownedHeroes = _save.OwnedCharacters != null ? _save.OwnedCharacters.Count : 0;
            int ownedFruits = _save.OwnedFruitIds != null ? _save.OwnedFruitIds.Count : 0;
            if (_squadSubtitleText != null)
                _squadSubtitleText.text = $"Heroes {ownedHeroes}/{Mathf.Max(4, heroCatalog.Count)}  •  Unique Fruits {ownedFruits}/{Mathf.Max(3, fruitCatalog.Count)}";

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            List<DriftfruitSO> fruits = ResolveActiveSquadFruits(squad);

            for (int i = 0; i < _homeSquadPills.Count; i++)
            {
                HomeSquadPill pill = _homeSquadPills[i];
                if (i >= squad.Count || squad[i] == null)
                {
                    pill.Root.SetActive(false);
                    continue;
                }
                pill.Root.SetActive(true);
                CharacterDefinitionSO h = squad[i];
                DriftfruitSO f = i < fruits.Count ? fruits[i] : null;
                CharacterOwnership own = GetOwnership(h.CharacterId);
                bool unbitten = !h.CanEquipFruit || f == null;

                pill.Accent.color = h.SignatureAccentColor;
                if (pill.GlowHalo != null)
                    pill.GlowHalo.color = new Color(h.SignatureAccentColor.r, h.SignatureAccentColor.g, h.SignatureAccentColor.b, 0.28f);

                Sprite visualSprite = GetHeroVisualSprite(h);
                if (pill.PortraitImg != null)
                {
                    pill.PortraitImg.sprite = visualSprite;
                    pill.PortraitImg.gameObject.SetActive(visualSprite != null);
                }
                pill.NameText.text = h.DisplayName;
                pill.PathText.text = unbitten ? "UNBITTEN OATH (5 MT)" : f.DisplayName.Replace(" Fruit", "").ToUpperInvariant();
                pill.PathText.color = unbitten ? ColGold : ColSkyCyan;

                bool is5Star = h.Rarity == Rarity.FiveStar;
                Color rCol = is5Star ? ColGold : ColVioletStar;
                if (pill.MetaRarityNum != null) { pill.MetaRarityNum.text = is5Star ? "5" : "4"; pill.MetaRarityNum.color = rCol; }
                if (pill.MetaStarIcon != null) pill.MetaStarIcon.color = rCol;

                int imp = own != null ? own.ImprintLevel : 0;
                pill.MetaText.text = $"{h.NativeElement.ToString().ToUpperInvariant()}  •  IMP {imp}";
            }
        }

        private void RefreshSquadLoadoutView()
        {
            if (_loadoutSlotsContainer == null) return;
            ClearChildren(_loadoutSlotsContainer);
            ClearChildren(_loadoutRosterContainer);
            ClearChildren(_loadoutFruitContainer);

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            List<DriftfruitSO> squadFruits = ResolveActiveSquadFruits(squad);
            _selectedSquadSlot = Mathf.Clamp(_selectedSquadSlot, 0, Mathf.Max(0, squad.Count - 1));

            // 1. Bottom-Left Slim Horizontal 3-Slot Portrait Selector Bar (leaves upper 3D squad wide open!)
            const float slotW = 182f;
            const float slotGap = 10f;
            for (int i = 0; i < 3 && i < squad.Count; i++)
            {
                int idx = i;
                CharacterDefinitionSO h = squad[i];
                DriftfruitSO f = i < squadFruits.Count ? squadFruits[i] : null;
                bool sel = i == _selectedSquadSlot;

                Button btn = CreatePanelButton($"SlotBtn_{i}", _loadoutSlotsContainer,
                    sel ? new Color(0.11f, 0.19f, 0.34f, 0.94f) : ColObsidianPill,
                    () =>
                    {
                        _selectedSquadSlot = idx;
                        if (_audio != null) _audio.PlayUiClick();
                        RefreshSquadLoadoutView();
                    });
                RectTransform brt = btn.GetComponent<RectTransform>();
                SetAnchored(brt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * (slotW + slotGap), 0f), new Vector2(slotW, 74f));
                CreateHairlineBorder(brt, sel ? ColGold : new Color(0.84f, 0.88f, 1.00f, 0.24f), sel ? 1.6f : 1f);

                Image botBar = CreateImage("BotBar", brt, AnimeUiSprites.SoftHorizontalGradient, sel ? ColGold : h.SignatureAccentColor);
                SetAnchored(botBar.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(-8f, 2.5f));

                Image halo = CreateImage("SlotHalo", brt, AnimeUiSprites.RadialGlowHalo, new Color(h.SignatureAccentColor.r, h.SignatureAccentColor.g, h.SignatureAccentColor.b, sel ? 0.36f : 0.20f));
                SetAnchored(halo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(32f, 0f), new Vector2(68f, 68f));

                Sprite hSprite = GetHeroVisualSprite(h);
                if (hSprite != null)
                {
                    Image pImg = CreateImage("SlotPortrait", brt, hSprite, Color.white);
                    pImg.preserveAspect = true;
                    SetAnchored(pImg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(32f, 2f), new Vector2(62f, 70f));
                }

                string posTag = i == 1 ? "CENTER" : (i == 0 ? "LEFT" : "RIGHT");
                TextMeshProUGUI tagTxt = CreateTmp("PosTag", brt, sel ? $"{posTag}  •  ACTIVE" : posTag, 9.5f, FontStyles.Bold, sel ? ColGold : ColTextSoft, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
                tagTxt.characterSpacing = 1.6f;
                SetAnchored(tagTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(64f, -6f), new Vector2(-70f, 14f));

                TextMeshProUGUI nTxt = CreateTmp("N", brt, h.DisplayName, 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
                SetAnchored(nTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(64f, -23f), new Vector2(-70f, 20f));

                bool unb = !h.CanEquipFruit || f == null;
                TextMeshProUGUI pTxt = CreateTmp("P", brt, unb ? "UNBITTEN OATH" : f.DisplayName.Replace(" Fruit", ""), 10.5f, FontStyles.Bold, unb ? ColChampagne : ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9f);
                SetAnchored(pTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(64f, 8f), new Vector2(-70f, 16f));
            }

            // 2. Bottom-Left Horizontal Quick-Assign Roster Chips (supports swapping Nyx Valen once pulled!)
            if (heroCatalog != null && heroCatalog.Count > 0)
            {
                int chipCount = Mathf.Min(4, heroCatalog.Count);
                float chipGap = 8f;
                float chipW = (566f - chipGap * (chipCount - 1)) / chipCount;
                for (int r = 0; r < chipCount; r++)
                {
                    CharacterDefinitionSO hero = heroCatalog[r];
                    if (hero == null) continue;
                    string capturedId = hero.CharacterId;
                    bool owned = IsHeroOwned(capturedId);
                    bool inSquad = squad.Contains(hero);

                    Button rBtn = CreatePanelButton($"RosterChip_{r}", _loadoutRosterContainer,
                        owned ? (inSquad ? new Color(0.08f, 0.18f, 0.28f, 0.92f) : ColObsidianPill) : ColBgDisabled,
                        () => AssignHeroToSquadSlot(_selectedSquadSlot, capturedId));
                    rBtn.interactable = owned;
                    RectTransform rrt = rBtn.GetComponent<RectTransform>();
                    SetAnchored(rrt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(r * (chipW + chipGap), 0f), new Vector2(chipW, 36f));
                    CreateHairlineBorder(rrt, !owned ? new Color(0.75f, 0.34f, 0.34f, 0.35f) : (inSquad ? new Color(0.24f, 0.90f, 0.58f, 0.50f) : ColAntiqueHairline), 1f);

                    bool is5 = hero.Rarity == Rarity.FiveStar;
                    Image st = CreateImage("Star", rrt, AnimeUiSprites.StarIcon, is5 ? ColGold : ColVioletStar);
                    SetAnchored(st.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(13f, 6f), new Vector2(10f, 10f));

                    string shortName = hero.DisplayName.Split(' ')[0];
                    TextMeshProUGUI rn = CreateTmp("RN", rrt, shortName, 12f, FontStyles.Bold, owned ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f);
                    SetAnchored(rn.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -3f), new Vector2(-26f, 17f));

                    string badge = !owned ? "LOCKED" : (inSquad ? "IN SQUAD" : $"SET SLOT {_selectedSquadSlot + 1}");
                    Color bCol = !owned ? ColCoralWarn : (inSquad ? ColEmerald : ColGold);
                    TextMeshProUGUI rb = CreateTmp("RB", rrt, badge, 9.5f, FontStyles.Bold, bCol, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.5f);
                    SetAnchored(rb.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(10f, 3f), new Vector2(-14f, 14f));
                }
            }

            // 3. Right 48% Docked Panel: Selected Hero Identity + Stats + Unbitten Oath / Humanized Driftfruit Cards
            CharacterDefinitionSO activeHero = _selectedSquadSlot < squad.Count ? squad[_selectedSquadSlot] : null;
            if (activeHero == null) return;
            DriftfruitSO activeFruit = _selectedSquadSlot < squadFruits.Count ? squadFruits[_selectedSquadSlot] : null;
            bool isHeroUnbitten = !activeHero.CanEquipFruit || activeFruit == null;

            if (_loadoutHeroElemIcon != null)
            {
                _loadoutHeroElemIcon.sprite = AnimeUiSprites.GetElementIcon(activeHero.NativeElement);
                _loadoutHeroElemIcon.color = GetElementAccentColor(activeHero.NativeElement);
            }
            if (_loadoutHeroTitle != null) _loadoutHeroTitle.text = activeHero.DisplayName.ToUpperInvariant();
            if (_loadoutHeroSubtitle != null) _loadoutHeroSubtitle.text = $"{activeHero.Title.ToUpperInvariant()}  •  {activeHero.NativeElement.ToString().ToUpperInvariant()}";

            if (_loadoutHeroStarContainer != null)
            {
                ClearChildren(_loadoutHeroStarContainer);
                int stars = activeHero.Rarity == Rarity.FiveStar ? 5 : 4;
                CreateVectorStarRow(_loadoutHeroStarContainer, stars, 14f, 3f, stars == 5 ? ColGold : ColVioletStar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero);
            }

            int maxMt = isHeroUnbitten ? activeHero.UnbittenMaxMettle : BattleConstants.FruitBoundMaxMettle;
            _loadoutHeroStats.text = $"HP {activeHero.MaxHP:N0}   •   ATK {activeHero.BaseAttack}   •   DEF {activeHero.BaseDefense}   •   SPD {activeHero.BaseSpeed}   •   MAX METTLE {maxMt}";

            if (!activeHero.CanEquipFruit)
            {
                _loadoutPathStatus.text = "PURE UNBITTEN HERO — Refuses Driftfruits. Commands 5 Max Mettle, +20% Guard Break bonus, and permanent immunity to Null-Brine Fruit Silence.";
                _loadoutPathStatus.color = ColChampagne;

                RectTransform card = CreatePanel("PureUnbittenBanner", _loadoutFruitContainer, new Color(0.18f, 0.13f, 0.04f, 0.94f), new Vector2(560f, 134f), withGoldFiligree: true);
                SetAnchored(card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(560f, 134f));

                Image oathIc = CreateImage("OathIc", card, AnimeUiSprites.IconOathShield, ColGold);
                SetAnchored(oathIc.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(36f, 36f));

                TextMeshProUGUI t1 = CreateTmp("U1", card, "UNBITTEN OATH ACTIVE  —  5 MAX METTLE", 16.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f);
                SetAnchored(t1.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(66f, -16f), new Vector2(-84f, 24f));

                string oathDesc = activeHero.UnbittenOathSkill != null
                    ? $"{activeHero.UnbittenOathSkill.SkillName}: {SanitizeProse(activeHero.UnbittenOathSkill.Description)}"
                    : "Channels raw Temper Mettle without any Driftfruit backlash.";
                TextMeshProUGUI t2 = CreateTmp("U2", card, oathDesc, 13.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11.5f);
                SetAnchored(t2.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(66f, 16f), new Vector2(-84f, 70f));
                return;
            }

            _loadoutPathStatus.text = isHeroUnbitten
                ? "ACTIVE PATH: Unbitten Oath (5 Max Mettle, Silence-Immune). Bind any owned unique Driftfruit below."
                : $"BOUND DRIFTFRUIT: {activeFruit.DisplayName}  •  {FormatFruitClass(activeFruit.FruitClass)}  (3 Max Mettle)";
            _loadoutPathStatus.color = isHeroUnbitten ? ColChampagne : ColSkyCyan;

            // Card 0: Unbitten Oath Option
            CreateFruitOptionRow(
                _loadoutFruitContainer,
                0,
                rarityStars: 0,
                title: "UNBITTEN OATH  —  No Driftfruit",
                classTag: "5 Max Mettle  •  Silence-Immune",
                desc: "Channels Hero Oath Skill without Driftfruit silence vulnerability.",
                isEquipped: isHeroUnbitten,
                isOwned: true,
                holderName: null,
                accent: ColGold,
                onClick: () => EquipFruitOnHero(activeHero.CharacterId, ""),
                iconSprite: AnimeUiSprites.IconOathShield,
                tintIcon: ColGold);

            // Cards 1..N: Finite Non-Dupe Driftfruit Catalog (with humanized Fruit Class names!)
            if (fruitCatalog != null)
            {
                int rowIdx = 1;
                foreach (DriftfruitSO fruit in fruitCatalog)
                {
                    if (fruit == null) continue;
                    string fId = fruit.FruitId;
                    bool owned = IsFruitOwned(fId);
                    bool equippedHere = activeFruit == fruit;

                    string holder = null;
                    if (owned && !equippedHere && _save.OwnedCharacters != null)
                    {
                        var other = _save.OwnedCharacters.FirstOrDefault(o => o != null && o.CharacterId != activeHero.CharacterId && o.EquippedFruitId == fId);
                        if (other != null)
                        {
                            CharacterDefinitionSO otherDef = FindHeroById(other.CharacterId);
                            holder = otherDef != null ? otherDef.DisplayName : other.CharacterId;
                        }
                    }

                    int stars = fruit.Rarity == Rarity.FiveStar ? 5 : 4;
                    CreateFruitOptionRow(
                        _loadoutFruitContainer,
                        rowIdx++,
                        rarityStars: stars,
                        title: fruit.DisplayName,
                        classTag: FormatFruitClass(fruit.FruitClass),
                        desc: SanitizeProse(fruit.LoreSummary),
                        isEquipped: equippedHere,
                        isOwned: owned,
                        holderName: holder,
                        accent: fruit.Rarity == Rarity.FiveStar ? ColSkyCyan : ColViolet,
                        onClick: () => EquipFruitOnHero(activeHero.CharacterId, fId),
                        iconSprite: uiTheme != null ? uiTheme.ResolveRelicIcon(fId) : null,
                        tintIcon: Color.white);
                }
            }
        }

        private void CreateFruitOptionRow(
            RectTransform parent,
            int rowIndex,
            int rarityStars,
            string title,
            string classTag,
            string desc,
            bool isEquipped,
            bool isOwned,
            string holderName,
            Color accent,
            Action onClick,
            Sprite iconSprite = null,
            Color? tintIcon = null)
        {
            Color bg = !isOwned ? ColBgDisabled : (isEquipped ? ColBgCardActive : ColBgDark);
            Button btn = CreatePanelButton($"FruitOpt_{rowIndex}", parent, bg, onClick);
            btn.interactable = isOwned;
            RectTransform rt = btn.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f - rowIndex * 98f), new Vector2(560f, 88f));
            CreateHairlineBorder(rt, isEquipped ? ColGold : new Color(accent.r, accent.g, accent.b, isOwned ? 0.42f : 0.20f), isEquipped ? 1.4f : 1f);

            Image bar = CreateImage("Bar", rt, null, isOwned ? accent : ColCrimson);
            SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4f, -18f));

            float textLeft = 20f;
            if (iconSprite != null)
            {
                Image halo = CreateImage("IconHalo", rt, AnimeUiSprites.RadialGlowHalo, new Color(accent.r, accent.g, accent.b, isOwned ? 0.30f : 0.12f));
                SetAnchored(halo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 0f), new Vector2(68f, 68f));

                Color icCol = tintIcon ?? Color.white;
                if (!isOwned) icCol = new Color(icCol.r * 0.55f, icCol.g * 0.55f, icCol.b * 0.65f, 0.80f);
                Image ic = CreateImage("FruitIcon", rt, iconSprite, icCol);
                ic.preserveAspect = true;
                float iconDim = rarityStars == 0 ? 34f : 52f;
                SetAnchored(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 0f), new Vector2(iconDim, iconDim));
                textLeft = 80f;
            }

            float titleOffset = textLeft;
            if (rarityStars > 0)
            {
                Color starCol = rarityStars == 5 ? ColGold : ColVioletStar;
                TextMeshProUGUI numTxt = CreateTmp("RNum", rt, rarityStars.ToString(), 12.5f, FontStyles.Bold, starCol, TextAlignmentOptions.MidlineLeft, fontOverride: _numericFont);
                SetAnchored(numTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(textLeft, -9f), new Vector2(10f, 20f));
                Image stIc = CreateImage("RStar", rt, AnimeUiSprites.StarIcon, starCol);
                SetAnchored(stIc.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(textLeft + 15f, -19f), new Vector2(12f, 12f));
                titleOffset = textLeft + 26f;
            }

            TextMeshProUGUI tTxt = CreateTmp("T", rt, title, 15f, FontStyles.Bold, isOwned ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
            SetAnchored(tTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.77f, 1f), new Vector2(0f, 1f), new Vector2(titleOffset, -8f), new Vector2(-titleOffset + 4f, 22f));

            TextMeshProUGUI cTxt = CreateTmp("ClassTag", rt, classTag, 11.5f, FontStyles.Bold, isOwned ? accent : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f, fontOverride: _subheaderFont);
            SetAnchored(cTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.77f, 1f), new Vector2(0f, 1f), new Vector2(textLeft, -30f), new Vector2(-textLeft + 4f, 16f));

            TextMeshProUGUI dTxt = CreateTmp("D", rt, desc, 12f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 10f);
            dTxt.maxVisibleLines = 2;
            SetAnchored(dTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.77f, 0f), new Vector2(0f, 0f), new Vector2(textLeft, 6f), new Vector2(-textLeft + 4f, 34f));

            string status = !isOwned
                ? "HORIZON\nGATE"
                : (isEquipped ? "EQUIPPED" : (!string.IsNullOrEmpty(holderName) ? $"MOVE FROM\n{holderName.Split(' ')[0].ToUpperInvariant()}" : "EQUIP"));
            Color sCol = !isOwned ? ColCoralWarn : (isEquipped ? ColEmerald : ColGold);
            TextMeshProUGUI sTxt = CreateTmp("S", rt, status, 12f, FontStyles.Bold, sCol, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 9.5f);
            SetAnchored(sTxt.rectTransform, new Vector2(0.77f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(-8f, 44f));
        }

        private void RefreshHorizonGateView()
        {
            if (_save == null || _save.Pity == null) return;
            GachaPityState p = _save.Pity;
            int ownedFruits = _save.OwnedFruitIds != null ? _save.OwnedFruitIds.Count : 0;
            int totalFruits = fruitCatalog != null ? fruitCatalog.Count : 3;

            string featLabel = p.FiveStarCharGuaranteedFeatured ? "Guaranteed" : "50/50";
            if (_gateHeroPityText != null)
                _gateHeroPityText.text = $"Hero Pity {p.FiveStarCharPity}/{BattleConstants.FiveStarCharHardPity} ({featLabel})";
            if (_gateHeroPityFill != null)
            {
                float ratio = Mathf.Clamp01(p.FiveStarCharPity / (float)BattleConstants.FiveStarCharHardPity);
                _gateHeroPityFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, ratio), 1f);
            }

            if (_gateFruitPityText != null)
                _gateFruitPityText.text = $"Fruit Pity {p.FiveStarFruitPity}/{BattleConstants.FiveStarFruitHardPity} (No Dupes)";
            if (_gateFruitPityFill != null)
            {
                float ratio = Mathf.Clamp01(p.FiveStarFruitPity / (float)BattleConstants.FiveStarFruitHardPity);
                _gateFruitPityFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, ratio), 1f);
            }

            if (_gateExchangeChipText != null)
                _gateExchangeChipText.text = $"Exchange ({p.PermanentResonanceTokens})";

            if (_gateExchangeBalanceText != null)
                _gateExchangeBalanceText.text = $"Tokens: {p.PermanentResonanceTokens:N0}";

            if (_gateDetailsBodyText != null)
            {
                CharacterDefinitionSO featHero = ResolveFeaturedBannerHero();
                DriftfruitSO featFruit = ResolveFeaturedBannerFruit();
                string hName = featHero != null ? featHero.DisplayName : "Soraia Kael";
                string fName = featFruit != null ? featFruit.DisplayName : "Rift-Mist Fruit";
                string guarStatus = p.FiveStarCharGuaranteedFeatured ? "Featured Guaranteed Next" : "50/50 Rate-Up Active";

                _gateDetailsBodyText.text =
                    $"<color=#FFD24C><b>FEATURED 5-STAR HERO — {hName.ToUpperInvariant()}</b></color>\n" +
                    $"Base Rate: 1.0%  •  Soft Pity: {BattleConstants.FiveStarCharSoftPity}  •  Hard Pity: {BattleConstants.FiveStarCharHardPity}\n" +
                    $"Current Progress: <color=#FFD24C>{p.FiveStarCharPity} / {BattleConstants.FiveStarCharHardPity}</color>  ({guarStatus})\n\n" +
                    $"<color=#4CE4FF><b>INDEPENDENT 5-STAR NON-DUPE DRIFTFRUIT — {fName.ToUpperInvariant()}</b></color>\n" +
                    $"Base Rate: 0.8%  •  Soft Pity: {BattleConstants.FiveStarFruitSoftPity}  •  Hard Pity: {BattleConstants.FiveStarFruitHardPity}\n" +
                    $"Current Progress: <color=#4CE4FF>{p.FiveStarFruitPity} / {BattleConstants.FiveStarFruitHardPity}</color>  •  Owned: {ownedFruits}/{totalFruits} (Zero Duplicates!)\n\n" +
                    $"<color=#F8E09E><b>DOUBLE MIRACLE & TOKEN GUARANTEE</b></color>\n" +
                    $"• 5-Star Driftfruits run on an independent track and NEVER reset 5-Star Hero pity — both can trigger in the same invocation!\n" +
                    $"• Every 10 invocations guarantee at least one 4-Star or higher Hero or Driftfruit.\n" +
                    $"• Permanent Resonance Tokens ({p.PermanentResonanceTokens}) never expire and exchange directly for featured 5-Star rewards.";
            }

            if (_pull1Btn != null) _pull1Btn.interactable = _save.Gems >= BattleConstants.GemsPerPull;
            if (_pull10Btn != null) _pull10Btn.interactable = _save.Gems >= BattleConstants.GemsPerPull * 10;

            bool canExChar = p.PermanentResonanceTokens >= BattleConstants.DispenserFiveStarCharCost;
            DriftfruitSO bannerFruit = ResolveFeaturedBannerFruit();
            bool fruitOwned = bannerFruit != null && IsFruitOwned(bannerFruit.FruitId);
            bool canExFruit = !fruitOwned && p.PermanentResonanceTokens >= BattleConstants.DispenserFiveStarFruitCost;

            if (_exchangeCharBtn != null) _exchangeCharBtn.interactable = canExChar;
            if (_exchangeCharTxt != null) _exchangeCharTxt.text = $"CLAIM  ({p.PermanentResonanceTokens}/{BattleConstants.DispenserFiveStarCharCost} TKN)";
            if (_exchangeFruitBtn != null) _exchangeFruitBtn.interactable = canExFruit;
            if (_exchangeFruitTxt != null) _exchangeFruitTxt.text = fruitOwned
                ? "ALREADY OWNED"
                : $"CLAIM  ({p.PermanentResonanceTokens}/{BattleConstants.DispenserFiveStarFruitCost} TKN)";
        }

        // ==================== Dedicated Full-Screen 5-Star Splash Reveal ====================
        private void PresentFiveStarReveal(PullResult r, bool instantForPreview)
        {
            if (_fiveStarRevealRoot == null || r == null) return;

            bool isFruit = r.Kind == PullItemKind.Driftfruit;
            CharacterDefinitionSO heroDef = !isFruit ? ResolveStoryCharacterById(r.ItemId) : null;
            DriftfruitSO fruitDef = isFruit ? FindFruitById(r.ItemId) : null;

            ElementType elem = isFruit
                ? (fruitDef != null ? fruitDef.FruitElement : ElementType.Abyss)
                : (heroDef != null ? heroDef.NativeElement : ElementType.Abyss);

            Color elemAccent = GetElementAccentColor(elem);
            bool isPrismatic = isFruit || r.IsDoubleMiracleBonus;

            // Artwork (ZERO square box — massive 620px transparent SplashCutoutSprite ?? PortraitSprite!)
            Sprite artSprite = isFruit
                ? (uiTheme != null ? uiTheme.ResolveRelicIcon(r.ItemId) : null)
                : GetHeroVisualSprite(heroDef);

            if (_revealArtImg != null)
            {
                _revealArtImg.sprite = artSprite;
                _revealArtImg.gameObject.SetActive(artSprite != null);
                float dim = isFruit ? 360f : 620f;
                Vector2 artPos = isFruit ? new Vector2(0f, 8f) : new Vector2(0f, -10f);
                SetAnchored(_revealArtRt, new Vector2(0.66f, 0.50f), new Vector2(0.66f, 0.50f), new Vector2(0.5f, 0.5f), artPos, new Vector2(dim, dim));
            }
            if (_revealArtFlashImg != null)
                _revealArtFlashImg.sprite = artSprite;

            if (_revealFruitRing != null)
                _revealFruitRing.gameObject.SetActive(isFruit);

            // Light shafts & radial halos
            if (_revealShaftPrimary != null)
                _revealShaftPrimary.color = isFruit
                    ? new Color(1.00f, 0.80f, 0.24f, 0.42f)
                    : new Color(1.00f, 0.80f, 0.24f, 0.46f);
            if (_revealShaftSecondary != null)
            {
                _revealShaftSecondary.gameObject.SetActive(isPrismatic);
                _revealShaftSecondary.color = new Color(0.26f, 0.88f, 1.00f, isFruit ? 0.38f : 0.26f);
            }
            if (_revealHaloPrimary != null)
                _revealHaloPrimary.color = isFruit
                    ? new Color(0.28f, 0.88f, 1.00f, 0.46f)
                    : new Color(1.00f, 0.80f, 0.24f, 0.42f);
            if (_revealHaloSecondary != null)
            {
                _revealHaloSecondary.gameObject.SetActive(isPrismatic);
                _revealHaloSecondary.color = isFruit
                    ? new Color(1.00f, 0.80f, 0.24f, 0.34f)
                    : new Color(elemAccent.r, elemAccent.g, elemAccent.b, 0.26f);
            }

            // Rotating faint Element crest watermark (alpha = 0.12)
            if (_revealWatermarkImg != null)
            {
                _revealWatermarkImg.sprite = AnimeUiSprites.GetElementIcon(elem);
                _revealWatermarkImg.color = new Color(1.00f, 0.94f, 0.78f, 0.12f);
            }

            // Left Asymmetric Title Stack
            if (_revealElemIcon != null)
            {
                _revealElemIcon.sprite = AnimeUiSprites.GetElementIcon(elem);
                _revealElemIcon.color = elemAccent;
            }

            string badgeText = r.IsDoubleMiracleBonus
                ? "DOUBLE MIRACLE!!"
                : (r.IsNew ? "NEW" : (isFruit ? "NON-DUPE FRUIT" : "IMPRINT UP"));
            if (_revealBadgeText != null) _revealBadgeText.text = badgeText;
            if (_revealBadgeRoot != null)
            {
                float bw = badgeText.Length > 8 ? 194f : 86f;
                SetAnchored(_revealBadgeRoot.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(62f, -24f), new Vector2(bw, 28f));
            }
            if (_revealBadgeImg != null)
                _revealBadgeImg.color = (r.IsDoubleMiracleBonus || r.IsNew) ? ColGold : ColSkyCyan;

            if (_revealCounterText != null)
            {
                bool showCount = _pendingFiveStarReveals.Count > 1;
                _revealCounterText.text = showCount ? $"{_currentFiveStarIndex + 1} / {_pendingFiveStarReveals.Count}" : "";
                float bw = badgeText.Length > 8 ? 194f : 86f;
                SetAnchored(_revealCounterText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(74f + bw, -24f), new Vector2(88f, 24f));
            }

            if (_revealNameText != null)
                _revealNameText.text = (r.DisplayName ?? r.ItemId ?? "UNKNOWN").ToUpperInvariant();

            if (_revealSubtitleText != null)
            {
                string sub = isFruit
                    ? (fruitDef != null ? $"{FormatFruitClass(fruitDef.FruitClass).ToUpperInvariant()}  •  DRIFTFRUIT" : "UNIQUE DRIFTFRUIT")
                    : (heroDef != null ? heroDef.Title.ToUpperInvariant() : "FIVE-STAR WAYFARER");
                _revealSubtitleText.text = sub;
            }

            if (_revealHairlineImg != null)
                _revealHairlineImg.color = isFruit ? ColSkyCyan : ColGold;

            if (_revealQuoteText != null)
                _revealQuoteText.text = GetRevealQuote(heroDef, fruitDef);

            if (!instantForPreview && _audio != null)
                _audio.PlayPullReveal5Star();

            if (instantForPreview)
            {
                _revealElapsed = 10f;
                _revealAnimating = false;
                ApplyFiveStarRevealFrame(10f);
            }
            else
            {
                _revealElapsed = 0f;
                _revealAnimating = true;
                ApplyFiveStarRevealFrame(0f);
            }
        }

        private void TickFiveStarReveal(float dt)
        {
            _revealElapsed += dt;
            if (_revealWatermarkRt != null)
                _revealWatermarkRt.Rotate(0f, 0f, -8f * dt);

            if (_revealFruitRing != null && _revealFruitRing.gameObject.activeSelf)
                _revealFruitRing.rectTransform.Rotate(0f, 0f, 14f * dt);

            if (_revealAnimating)
            {
                ApplyFiveStarRevealFrame(_revealElapsed);
                if (_revealElapsed >= 0.90f)
                    _revealAnimating = false;
            }

            if (_revealContinuePrompt != null)
            {
                float pulse = 0.58f + 0.36f * (0.5f + 0.5f * Mathf.Sin(_revealElapsed * 3.2f));
                _revealContinuePrompt.color = new Color(ColChampagne.r, ColChampagne.g, ColChampagne.b, pulse);
            }
        }

        private void ApplyFiveStarRevealFrame(float t)
        {
            // 0.00..0.22s: Flash-in from radiant gold silhouette -> crisp illuminated full color
            float colorT = Mathf.Clamp01(t / 0.22f);
            float smoothColor = colorT * colorT * (3f - 2f * colorT);
            Color goldSilhouette = new Color(1.00f, 0.84f, 0.30f, 1f);
            if (_revealArtImg != null)
                _revealArtImg.color = Color.Lerp(goldSilhouette, Color.white, smoothColor);

            // Overlay gold silhouette burst fading 1.0 -> 0.0 cleanly across 0.06..0.26s
            if (_revealArtFlashImg != null)
            {
                float flashAlpha = t < 0.06f ? 0.92f : Mathf.Clamp01(1f - (t - 0.06f) / 0.20f) * 0.92f;
                _revealArtFlashImg.color = new Color(1.00f, 0.90f, 0.44f, flashAlpha);
            }

            // Smooth ease-out scale 1.08 -> 1.00 across 0.00..0.42s
            if (_revealArtRt != null)
            {
                float scaleT = Mathf.Clamp01(t / 0.42f);
                float easeOut = 1f - Mathf.Pow(1f - scaleT, 3f);
                float s = Mathf.Lerp(1.08f, 1.00f, easeOut);
                _revealArtRt.localScale = new Vector3(s, s, 1f);
            }

            // Arrival screen flash 0.52 -> 0.00 across 0.00..0.24s
            if (_revealScreenFlashImg != null)
            {
                float sf = Mathf.Clamp01(1f - t / 0.24f);
                _revealScreenFlashImg.color = new Color(1.00f, 0.94f, 0.68f, sf * sf * 0.52f);
            }

            // 5 crisp vector gold stars punching in with 0.06s stagger!
            for (int i = 0; i < _revealStars.Count; i++)
            {
                Image star = _revealStars[i];
                if (star == null) continue;
                float start = 0.14f + i * 0.06f;
                float st = Mathf.Clamp01((t - start) / 0.16f);
                float ease = 1f - Mathf.Pow(1f - st, 3f);
                float sc = st <= 0f ? 0.01f : Mathf.Lerp(1.75f, 1.00f, ease);
                star.rectTransform.localScale = new Vector3(sc, sc, 1f);
                star.color = new Color(ColGold.r, ColGold.g, ColGold.b, st > 0f ? Mathf.Clamp01(st * 1.6f) : 0f);
            }

            if (_revealContinuePrompt != null && t >= 5f)
                _revealContinuePrompt.color = new Color(ColChampagne.r, ColChampagne.g, ColChampagne.b, 0.85f);
        }

        // ==================== Chronicle & Hero Dreams Refresh ====================
        private void RefreshChronicleDreamsView()
        {
            if (_chronicleScenesContainer == null || _chronicleDreamsContainer == null) return;
            ClearChildren(_chronicleScenesContainer);
            ClearChildren(_chronicleDreamsContainer);

            // 1. Act 0 Story Scene Replay Cards
            for (int i = 0; i < StoryCatalog.AllAct0Scenes.Count; i++)
            {
                StorySceneDefinition sc = StoryCatalog.AllAct0Scenes[i];
                Button btn = CreatePanelButton($"Act0Scene_{i}", _chronicleScenesContainer, ColBgDark, () => WatchStorySceneFromChronicle(sc));
                RectTransform rt = btn.GetComponent<RectTransform>();
                SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - i * 138f), new Vector2(448f, 126f));
                CreateHairlineBorder(rt, new Color(0.90f, 0.80f, 0.52f, 0.24f), 1f);

                Image bar = CreateImage("Bar", rt, null, i == 1 ? ColSkyCyan : ColGold);
                SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(4f, -20f));

                TextMeshProUGUI tag = CreateTmp("Tag", rt, SanitizeProse(sc.ChapterTag), 11.5f, FontStyles.Bold, ColChampagne, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
                tag.characterSpacing = 2f;
                SetAnchored(tag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(-34f, 18f));

                TextMeshProUGUI title = CreateTmp("Title", rt, sc.SceneTitle, 17.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f);
                SetAnchored(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -30f), new Vector2(-34f, 24f));

                TextMeshProUGUI sum = CreateTmp("Sum", rt, SanitizeProse(sc.Summary), 12.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 10.5f);
                sum.maxVisibleLines = 2;
                SetAnchored(sum.rectTransform, new Vector2(0f, 0f), new Vector2(0.76f, 0f), new Vector2(0f, 0f), new Vector2(20f, 12f), new Vector2(-16f, 44f));

                TextMeshProUGUI playLbl = CreateTmp("Play", rt, "WATCH", 12.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight);
                SetAnchored(playLbl.rectTransform, new Vector2(0.74f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 18f), new Vector2(-8f, 24f));

                Image chev = CreateImage("Chev", rt, AnimeUiSprites.ChevronDownIcon, ColSkyCyan);
                chev.rectTransform.localEulerAngles = new Vector3(0f, 0f, 90f);
                SetAnchored(chev.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-16f, 30f), new Vector2(12f, 12f));
            }

            // 2. Hero Dream Vignettes (transparent cutout busts over character-accented glass gradients — ZERO nested blue squares & ZERO "--"!)
            for (int d = 0; d < StoryCatalog.AllDreamVignettes.Count; d++)
            {
                DreamVignetteDefinition dv = StoryCatalog.AllDreamVignettes[d];
                bool unlocked = dv.UnlockedByDefault || IsHeroOwned(dv.HeroCharId);
                CharacterDefinitionSO heroDef = ResolveStoryCharacterById(dv.HeroCharId);
                Color accent = heroDef != null ? heroDef.SignatureAccentColor : ColGold;

                Button btn = CreatePanelButton($"DreamCard_{d}", _chronicleDreamsContainer, unlocked ? ColBgDark : ColBgDisabled, () =>
                {
                    if (unlocked) WatchStorySceneFromChronicle(dv.Scene);
                });
                btn.interactable = unlocked;
                RectTransform rt = btn.GetComponent<RectTransform>();
                SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - d * 106f), new Vector2(552f, 98f));
                CreateHairlineBorder(rt, unlocked ? new Color(accent.r, accent.g, accent.b, 0.42f) : new Color(0.80f, 0.40f, 0.36f, 0.28f), 1f);

                // Soft character-accented glass gradient wash behind the left portrait side (NO opaque blue square!)
                Image leftGrad = CreateImage("CharAccentWash", rt, AnimeUiSprites.SoftHorizontalGradient, new Color(accent.r, accent.g, accent.b, unlocked ? 0.28f : 0.12f));
                SetAnchored(leftGrad.rectTransform, new Vector2(0f, 0f), new Vector2(0.32f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(0f, -6f));

                Image bar = CreateImage("Bar", rt, null, unlocked ? accent : ColCoralWarn);
                SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4f, -18f));

                // Subtle radial halo + transparent Hero Cutout Bust (zero opaque square box!)
                Image halo = CreateImage("DreamHalo", rt, AnimeUiSprites.RadialGlowHalo, new Color(accent.r, accent.g, accent.b, unlocked ? 0.34f : 0.12f));
                SetAnchored(halo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(56f, 0f), new Vector2(92f, 92f));

                Sprite dreamBust = GetHeroVisualSprite(heroDef);
                if (dreamBust != null)
                {
                    Image pImg = CreateImage("PortImg", rt, dreamBust, unlocked ? Color.white : new Color(0.55f, 0.55f, 0.65f, 0.78f));
                    pImg.preserveAspect = true;
                    SetAnchored(pImg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(56f, 2f), new Vector2(86f, 92f));
                }

                TextMeshProUGUI hName = CreateTmp("HName", rt, $"{dv.HeroName.ToUpperInvariant()}  —  {dv.DreamTitle}", 15f, FontStyles.Bold, unlocked ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
                SetAnchored(hName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(108f, -12f), new Vector2(336f, 24f));

                TextMeshProUGUI desc = CreateTmp("Desc", rt, SanitizeProse(dv.Scene.Summary), 12.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 10.5f);
                desc.maxVisibleLines = 2;
                SetAnchored(desc.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(108f, 10f), new Vector2(336f, 44f));

                string statusStr = unlocked ? "WATCH\nDREAM" : "HORIZON\nGATE";
                TextMeshProUGUI st = CreateTmp("St", rt, statusStr, 12f, FontStyles.Bold, unlocked ? ColEmerald : ColCoralWarn, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 10f);
                SetAnchored(st.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(84f, 44f));
            }
        }

        // ==================== Frameless 10 Tall Slanted Light-Pillar Pull Results ====================
        private void RefreshPullResultsGrid()
        {
            if (_resultsGridRoot == null) return;
            ClearChildren(_resultsGridRoot);
            if (_resultsPillarLayer != null) ClearChildren(_resultsPillarLayer);

            if (_resultsHeaderMeta != null && _save != null && _save.Pity != null)
                _resultsHeaderMeta.text = $"Gems: {_save.Gems:N0}   •   Hero Pity: {_save.Pity.FiveStarCharPity}/70   •   Fruit Pity: {_save.Pity.FiveStarFruitPity}/80";

            if (_pullAgain10Btn != null)
                _pullAgain10Btn.interactable = _save != null && _save.Gems >= BattleConstants.GemsPerPull * 10;

            if (_lastPulls.Count == 0) return;

            // Sort ALL pulls BEFORE slicing so a 5-Star Double Miracle Driftfruit at index 10 is NEVER truncated!
            var sorted = _lastPulls
                .Where(r => r != null)
                .OrderByDescending(r => (int)r.Rarity)
                .ThenByDescending(r => r.IsDoubleMiracleBonus ? 1 : 0)
                .ThenBy(r => (int)r.Kind)
                .Take(12)
                .ToList();

            if (sorted.Count == 0) return;

            // Single Centered Horizontal Row of Tall Slanted Vertical Glass Strips
            float cardW;
            float baseCardH;
            float threeStarH;
            float gapX;

            if (sorted.Count == 1)
            {
                cardW = 164f;
                baseCardH = 456f;
                threeStarH = 420f;
                gapX = 0f;
            }
            else if (sorted.Count >= 11)
            {
                // Auto-scales cleanly for 11-12 Double Miracle pulls
                cardW = 92f;
                baseCardH = 428f;
                threeStarH = 386f;
                gapX = 8f;
            }
            else
            {
                // Standard 10-pull luxury proportions: 104x440px, gap 10px (3-star recessed to 396px)
                cardW = 104f;
                baseCardH = 440f;
                threeStarH = 396f;
                gapX = 10f;
            }

            for (int i = 0; i < sorted.Count; i++)
            {
                PullResult item = sorted[i];
                float x = (i - (sorted.Count - 1) * 0.5f) * (cardW + gapX);
                float h = item.Rarity == Rarity.ThreeStar ? threeStarH : baseCardH;
                float y = item.Rarity == Rarity.FiveStar ? 6f : (item.Rarity == Rarity.ThreeStar ? -6f : 0f);
                BuildPullResultStrip(item, new Vector2(x, y), new Vector2(cardW, h));
            }
        }

        private void BuildPullResultStrip(PullResult r, Vector2 centerPos, Vector2 size)
        {
            const float shear = 0.09f;
            bool is5 = r.Rarity == Rarity.FiveStar;
            bool is4 = r.Rarity == Rarity.FourStar;
            bool is3 = r.Rarity == Rarity.ThreeStar;
            bool isFruit = r.Kind == PullItemKind.Driftfruit;
            bool isHero = r.Kind == PullItemKind.Character;
            bool isDoubleMiracle5Fruit = is5 && (isFruit || r.IsDoubleMiracleBonus);

            // 1. Full-Height Vertical Light Pillar BEHIND each card (rendered in back layer so beams never bleed across neighbor portraits!)
            if (_resultsPillarLayer != null)
            {
                if (is5 && isFruit)
                {
                    // 5★ Driftfruit (Double Miracle): 640px Twin Radiant Gold + Celestial Cyan god-ray beam!
                    Image goldBeam = CreateImage("Pillar5FruitGold", _resultsPillarLayer, AnimeUiSprites.LightPillarGlow, new Color(1.00f, 0.80f, 0.22f, 0.84f));
                    SetAnchored(goldBeam.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, new Vector2(size.x * 1.85f, 640f));

                    Image cyanBeam = CreateImage("Pillar5FruitCyan", _resultsPillarLayer, AnimeUiSprites.LightPillarGlow, new Color(0.24f, 0.90f, 1.00f, 0.78f));
                    SetAnchored(cyanBeam.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, new Vector2(size.x * 1.15f, 628f));
                }
                else if (is5)
                {
                    // 5★ Hero: 640px Radiant Solar Gold god-ray beam!
                    Image goldBeam = CreateImage("Pillar5HeroOuter", _resultsPillarLayer, AnimeUiSprites.LightPillarGlow, new Color(1.00f, 0.80f, 0.20f, 0.90f));
                    SetAnchored(goldBeam.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, new Vector2(size.x * 1.78f, 640f));

                    Image coreBeam = CreateImage("Pillar5HeroCore", _resultsPillarLayer, AnimeUiSprites.LightPillarGlow, new Color(1.00f, 0.96f, 0.76f, 0.56f));
                    SetAnchored(coreBeam.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, new Vector2(size.x * 0.72f, 624f));
                }
                else if (is4)
                {
                    // 4★ Hero / Fruit: 560px Amethyst Violet beam!
                    Image violetBeam = CreateImage("Pillar4Violet", _resultsPillarLayer, AnimeUiSprites.LightPillarGlow, new Color(0.76f, 0.42f, 1.00f, 0.74f));
                    SetAnchored(violetBeam.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, new Vector2(size.x * 1.38f, 560f));
                }
                else
                {
                    // 3★ Scroll: subtle muted cobalt glow
                    Image slateBeam = CreateImage("Pillar3Slate", _resultsPillarLayer, AnimeUiSprites.LightPillarGlow, new Color(0.32f, 0.58f, 0.92f, 0.22f));
                    SetAnchored(slateBeam.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, new Vector2(size.x * 0.90f, 440f));
                }
            }

            // 2. Slanted Vertical Glass Strip Container
            RectTransform card = CreateRect("PullSlantedStrip", _resultsGridRoot);
            SetAnchored(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, size);
            card.gameObject.AddComponent<UiHoverPulse>();

            // Muted luminance on 3★ Scrolls so 4★ & 5★ pillars dramatically dominate!
            if (is3)
            {
                CanvasGroup cg = card.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0.78f;
            }

            Color rimCol;
            Color bodyCol;
            Material holoMat = null;
            if (is5)
            {
                rimCol = ColGold;
                bodyCol = isFruit
                    ? new Color(0.06f, 0.14f, 0.20f, 0.92f)
                    : new Color(0.15f, 0.11f, 0.04f, 0.92f);
                holoMat = uiTheme != null ? uiTheme.HoloGoldCardMat : null;
            }
            else if (is4)
            {
                rimCol = ColViolet;
                bodyCol = new Color(0.11f, 0.07f, 0.20f, 0.90f);
                holoMat = uiTheme != null ? uiTheme.HoloVioletCardMat : null;
            }
            else
            {
                rimCol = new Color(0.36f, 0.56f, 0.80f, 0.58f);
                bodyCol = new Color(0.05f, 0.09f, 0.17f, 0.84f);
            }

            // Luminous Outer Slanted Rim (UiSlantEffect shearX = 0.09f)
            Image rimImg = CreateImage("SlantedRim", card, null, rimCol);
            rimImg.raycastTarget = true; // Enables UiHoverPulse pointer response!
            SetAnchored(rimImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size + new Vector2(4f, 4f));
            AddSlant(rimImg, shear);
            if (holoMat != null) rimImg.material = holoMat;

            // Inner Slanted Obsidian Glass Body
            Image bodyImg = CreateImage("SlantedGlassBody", card, null, bodyCol);
            SetAnchored(bodyImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            AddSlant(bodyImg, shear);

            // Slanted Stencil Mask Container (clips Hero Cutouts & Scrims cleanly to exact 0.09f parallelogram!)
            RectTransform maskRt = CreateRect("SlantedMask", card);
            SetAnchored(maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(3f, 3f));
            Image maskImg = maskRt.gameObject.AddComponent<Image>();
            maskImg.color = Color.white;
            maskImg.raycastTarget = false;
            AddSlant(maskImg, shear);
            Mask stencilMask = maskRt.gameObject.AddComponent<Mask>();
            stencilMask.showMaskGraphic = false;

            // Resolve Hero / Fruit / Scroll visual metadata
            CharacterDefinitionSO hDef = isHero ? ResolveStoryCharacterById(r.ItemId) : null;
            DriftfruitSO fDef = isFruit ? FindFruitById(r.ItemId) : null;
            ElementType elem = isHero
                ? (hDef != null ? hDef.NativeElement : ElementType.Iron)
                : (isFruit && fDef != null ? fDef.FruitElement : ElementType.None);

            // Soft interior ambient glow behind art
            Color haloTint = is5 && isFruit
                ? new Color(0.28f, 0.90f, 1.00f, 0.48f)
                : (is5 ? new Color(1.00f, 0.80f, 0.24f, 0.44f)
                    : (is4 ? new Color(0.76f, 0.48f, 1.00f, 0.40f)
                        : new Color(0.36f, 0.64f, 0.96f, 0.22f)));
            Image artHalo = CreateImage("InteriorHalo", maskRt, AnimeUiSprites.RadialGlowHalo, haloTint);
            SetAnchored(artHalo.rectTransform, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x * 1.9f, size.x * 1.9f));

            if (isHero)
            {
                // Full-Height Transparent Hero Cutout masked cleanly inside slanted strip (upright, undistorted!)
                Sprite heroArt = GetHeroVisualSprite(hDef);
                if (heroArt != null)
                {
                    Image artImg = CreateImage("HeroCutout", maskRt, heroArt, Color.white);
                    artImg.preserveAspect = true;
                    SetAnchored(artImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(size.x * 2.25f, size.y * 0.88f));
                }
            }
            else
            {
                // Fruits & Scrolls: Transparent alpha icon floating cleanly over glowing RadialGlowHalo (ZERO nested blue square!)
                if (is5 && isFruit)
                {
                    Image goldHalo = CreateImage("GoldMiracleHalo", maskRt, AnimeUiSprites.RadialGlowHalo, new Color(1.00f, 0.82f, 0.26f, 0.40f));
                    SetAnchored(goldHalo.rectTransform, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x * 1.45f, size.x * 1.45f));
                }

                Sprite relicSprite = uiTheme != null ? uiTheme.ResolveRelicIcon(r.ItemId) : null;
                if (relicSprite != null)
                {
                    Image relicImg = CreateImage("RelicIcon", maskRt, relicSprite, Color.white);
                    relicImg.preserveAspect = true;
                    float rSz = is5 ? size.x * 0.84f : (is4 ? size.x * 0.78f : size.x * 0.66f);
                    SetAnchored(relicImg.rectTransform, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(rSz, rSz));
                }
            }

            // Ultra-subtle prismatic sheen on 5-star cards
            if (is5 && holoMat != null)
            {
                Image glaze = CreateImage("PrismaticGlaze", maskRt, null, new Color(1f, 0.96f, 0.84f, 0.06f));
                glaze.material = holoMat;
                StretchFull(glaze.rectTransform);
                AddSlant(glaze, shear);
            }

            // Bottom Dark Gradient Scrim inside mask for razor-crisp bottom text/stars!
            Image botScrim = CreateImage("StripBottomScrim", maskRt, AnimeUiSprites.SoftVerticalGradient, new Color(0.015f, 0.030f, 0.075f, 0.96f));
            SetAnchored(botScrim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(0.5f, 0f), new Vector2(-18f, 0f), new Vector2(44f, 0f));

            // 3. Crisp Top Crest / Badges (positioned along the slanted top overhang!)
            float topSlantX = size.y * 0.5f * shear;
            if (isDoubleMiracle5Fruit && r.IsDoubleMiracleBonus)
            {
                // Glowing Gold MIRACLE Top Crest Ribbon!
                RectTransform crest = CreateObsidianPill("MiracleCrest", card, new Vector2(size.x - 10f, 20f), ColGold, new Color(1f, 0.96f, 0.80f, 0.96f));
                SetAnchored(crest, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(topSlantX, 4f), new Vector2(size.x - 10f, 20f));
                if (holoMat != null) crest.GetComponent<Image>().material = holoMat;
                TextMeshProUGUI mTxt = CreateTmp("MiracleTxt", crest, "MIRACLE", 10.5f, FontStyles.Bold, ColDarkInk, TextAlignmentOptions.Center, autoSizeMin: 8.5f);
                mTxt.characterSpacing = 1.6f;
                StretchFull(mTxt.rectTransform);
            }
            else if (r.IsNew && !is3)
            {
                RectTransform newPill = CreateObsidianPill("NewCrest", card, new Vector2(54f, 18f), ColEmerald, new Color(0.84f, 1f, 0.92f, 0.90f));
                SetAnchored(newPill, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(topSlantX, -14f), new Vector2(54f, 18f));
                TextMeshProUGUI nTxt = CreateTmp("NewTxt", newPill, "NEW", 10f, FontStyles.Bold, ColDarkInk, TextAlignmentOptions.Center);
                nTxt.characterSpacing = 1.5f;
                StretchFull(nTxt.rectTransform);
            }

            // 4. Crisp Bottom Info Stack (horizontally centered in the slanted lower trapezoid!)
            float elemY = 108f;
            float nameY = 62f;
            float starY = 38f;
            float badgeY = 14f;

            float slantAtElem = (elemY - size.y * 0.5f) * shear;
            float slantAtName = (nameY - size.y * 0.5f) * shear;
            float slantAtStars = (starY - size.y * 0.5f) * shear;
            float slantAtBadge = (badgeY - size.y * 0.5f) * shear;

            // Element / Kind Icon Medallion
            RectTransform elemDisc = CreateRect("ElemDisc", card);
            SetAnchored(elemDisc, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(slantAtElem, elemY), new Vector2(26f, 26f));
            Image eBg = CreateImage("EBg", elemDisc, _sprites.FilledCircle, new Color(0.04f, 0.08f, 0.16f, 0.90f));
            StretchFull(eBg.rectTransform);
            Image eRing = CreateImage("ERing", elemDisc, _sprites.BurstRing, is5 ? ColGold : (is4 ? ColViolet : new Color(0.45f, 0.68f, 0.92f, 0.65f)));
            StretchFull(eRing.rectTransform);
            Sprite elemSp = elem != ElementType.None ? AnimeUiSprites.GetElementIcon(elem) : AnimeUiSprites.IconSkillCrescent;
            Color elemCol = elem != ElementType.None ? GetElementAccentColor(elem) : new Color(0.62f, 0.82f, 0.98f, 0.90f);
            Image eIc = CreateImage("EIc", elemDisc, elemSp, elemCol);
            SetAnchored(eIc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(15f, 15f));

            // Item Name
            string displayItemName = r.DisplayName ?? r.ItemId ?? "";
            TextMeshProUGUI nameTxt = CreateTmp("ItemName", card, displayItemName, 12.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 9f);
            nameTxt.maxVisibleLines = 2;
            AddSoftShadow(nameTxt.gameObject, 1.2f, -1.5f, 0.90f);
            SetAnchored(nameTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(slantAtName, nameY + 12f), new Vector2(size.x - 10f, 34f));

            // Vector Rarity Stars (5★ Heroes AND 5★ Driftfruits BOTH receive 5 crisp GOLD vector stars!)
            int starCount = is5 ? 5 : (is4 ? 4 : 3);
            Color starColor = is5 ? ColGold : (is4 ? ColVioletStar : new Color(0.54f, 0.78f, 0.98f, 0.88f));
            float starSz = size.x <= 94f ? 11.5f : (is3 ? 11f : 13f);
            float starGap = size.x <= 94f ? 2f : 2.5f;
            CreateVectorStarRow(card, starCount, starSz, starGap, starColor,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(slantAtStars, starY), centered: true);

            // Bottom Micro-Tag (NEW / MIRACLE / IMPRINT / TOKEN)
            string subTag;
            Color subCol;
            if (r.IsDoubleMiracleBonus)
            {
                subTag = "NON-DUPE NEW";
                subCol = ColGold;
            }
            else if (r.IsNew)
            {
                subTag = isHero ? "NEW HERO" : "NEW FRUIT";
                subCol = ColEmerald;
            }
            else if (isHero)
            {
                subTag = $"+1 IMP • +{r.BonusTokensGranted}";
                subCol = ColChampagne;
            }
            else
            {
                subTag = "+1 TOKEN";
                subCol = ColTextSoft;
            }

            TextMeshProUGUI tagTxt = CreateTmp("BottomTag", card, subTag, 9.5f, FontStyles.Bold, subCol, TextAlignmentOptions.Center, autoSizeMin: 8f);
            SetAnchored(tagTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(slantAtBadge, badgeY), new Vector2(size.x - 8f, 16f));
        }

        // ==================== UI Factory & Styling Helpers ====================
        private Button CreateHubNavRibbon(
            string name,
            RectTransform parent,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color accentColor,
            Sprite iconSprite,
            string title,
            string subtitle,
            bool isPrimary,
            out TextMeshProUGUI subtitleOut,
            Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            RectTransform rt = btn.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), anchoredPos, size);

            Image bgImg = btn.GetComponent<Image>();
            AddSlant(bgImg, 0.06f);
            if (isPrimary && uiTheme != null && uiTheme.HoloGoldCardMat != null)
                bgImg.material = uiTheme.HoloGoldCardMat;

            // Delicate top & bottom antique-gold or accent hairlines
            Image topRule = CreateImage("TopRule", rt, AnimeUiSprites.SoftHorizontalGradient, isPrimary ? ColGold : new Color(accentColor.r, accentColor.g, accentColor.b, 0.58f));
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(2f, -1f), new Vector2(-12f, isPrimary ? 2f : 1.4f));

            Image leftBar = CreateImage("LeftBar", rt, null, accentColor);
            SetAnchored(leftBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(isPrimary ? 5f : 3.5f, -14f));
            AddSlant(leftBar, 0.06f);

            // Crisp vector icon medallion on left
            float icSize = isPrimary ? 28f : 22f;
            Image icHalo = CreateImage("IcHalo", rt, AnimeUiSprites.RadialGlowHalo, new Color(accentColor.r, accentColor.g, accentColor.b, isPrimary ? 0.42f : 0.24f));
            SetAnchored(icHalo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(46f, 46f));

            Image icImg = CreateImage("Icon", rt, iconSprite, isPrimary ? ColGold : accentColor);
            SetAnchored(icImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(icSize, icSize));

            TextMeshProUGUI tTxt = CreateTmp("Title", rt, title, isPrimary ? 22f : 16f, FontStyles.Bold, isPrimary ? ColChampagne : Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f, fontOverride: isPrimary ? _displayFont : _font);
            tTxt.characterSpacing = isPrimary ? 2.5f : 1.5f;
            SetAnchored(tTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(62f, isPrimary ? -11f : -8f), new Vector2(-84f, isPrimary ? 28f : 22f));

            subtitleOut = CreateTmp("Sub", rt, subtitle, isPrimary ? 12.5f : 11f, FontStyles.Normal, isPrimary ? ColTextIce : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9f);
            SetAnchored(subtitleOut.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(62f, isPrimary ? 11f : 8f), new Vector2(-84f, 18f));

            Image chev = CreateImage("Chev", rt, AnimeUiSprites.ChevronDownIcon, isPrimary ? ColGold : new Color(accentColor.r, accentColor.g, accentColor.b, 0.72f));
            chev.rectTransform.localEulerAngles = new Vector3(0f, 0f, 90f);
            SetAnchored(chev.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-18f, 0f), new Vector2(13f, 13f));

            return btn;
        }

        private RectTransform CreateObsidianPill(string name, Transform parent, Vector2 size, Color bgColor, Color borderColor)
        {
            RectTransform rt = CreatePanel(name, parent, bgColor, size, withGoldFiligree: false);
            CreateHairlineBorder(rt, borderColor, 1.1f);
            return rt;
        }

        private Button CreateBackPillButton(string name, Transform parent, string label, Vector2 anchoredTopLeftPos, Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, ColObsidianPill, onClick);
            RectTransform rt = btn.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), anchoredTopLeftPos, new Vector2(182f, 36f));
            CreateHairlineBorder(rt, ColAntiqueHairline, 1.1f);

            Image chev = CreateImage("BackChev", rt, AnimeUiSprites.ChevronDownIcon, ColChampagne);
            chev.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
            SetAnchored(chev.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(13f, 13f));

            TextMeshProUGUI txt = CreateTmp("BackTxt", rt, label, 12.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f);
            txt.characterSpacing = 1.6f;
            SetAnchored(txt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(-42f, 0f));
            return btn;
        }

        private RectTransform CreatePityProgressPill(
            string name,
            Transform parent,
            Vector2 anchoredBottomLeftPos,
            Vector2 size,
            Color barColor,
            string initialLabel,
            out TextMeshProUGUI labelOut,
            out Image fillOut)
        {
            RectTransform pill = CreateObsidianPill(name, parent, size, ColObsidianPill, new Color(barColor.r, barColor.g, barColor.b, 0.36f));
            SetAnchored(pill, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), anchoredBottomLeftPos, size);

            labelOut = CreateTmp("PityLbl", pill, initialLabel, 11.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, autoSizeMin: 9.5f, fontOverride: _numericFont);
            SetAnchored(labelOut.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(-14f, -8f));

            // Hairline progress track along bottom edge
            RectTransform track = CreateRect("Track", pill);
            SetAnchored(track, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-14f, 2.5f));
            Image trackBg = track.gameObject.AddComponent<Image>();
            trackBg.color = new Color(1f, 1f, 1f, 0.14f);
            trackBg.raycastTarget = false;

            fillOut = CreateImage("Fill", track, null, barColor);
            fillOut.rectTransform.anchorMin = Vector2.zero;
            fillOut.rectTransform.anchorMax = new Vector2(0.05f, 1f);
            fillOut.rectTransform.offsetMin = Vector2.zero;
            fillOut.rectTransform.offsetMax = Vector2.zero;

            return pill;
        }

        private Button CreateInvisibleBackdrop(string name, Transform parent, Color tint, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = tint;
            var rt = go.GetComponent<RectTransform>();
            StretchFull(rt);
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        private void CreateHairlineBorder(RectTransform parent, Color color, float thickness = 1.1f)
        {
            Image top = CreateImage("RimT", parent, null, color);
            SetAnchored(top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-6f, thickness));

            Image bot = CreateImage("RimB", parent, null, new Color(color.r, color.g, color.b, color.a * 0.72f));
            SetAnchored(bot.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-6f, thickness));

            Image left = CreateImage("RimL", parent, null, new Color(color.r, color.g, color.b, color.a * 0.65f));
            SetAnchored(left.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(thickness, -6f));

            Image right = CreateImage("RimR", parent, null, new Color(color.r, color.g, color.b, color.a * 0.65f));
            SetAnchored(right.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(thickness, -6f));
        }

        private void CreateVectorStarRow(
            Transform parent,
            int count,
            float starSize,
            float spacing,
            Color color,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 pos,
            bool centered = false)
        {
            float totalW = count * starSize + Mathf.Max(0, count - 1) * spacing;
            RectTransform row = CreateRect("StarRow", parent);
            SetAnchored(row, anchor, anchor, pivot, pos, new Vector2(totalW, starSize));

            for (int i = 0; i < count; i++)
            {
                Image star = CreateImage($"Star_{i}", row, AnimeUiSprites.StarIcon, color);
                float x = centered
                    ? (i - (count - 1) * 0.5f) * (starSize + spacing)
                    : i * (starSize + spacing) + starSize * 0.5f;
                Vector2 stAnchor = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
                SetAnchored(star.rectTransform, stAnchor, stAnchor, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(starSize, starSize));
            }
        }

        private void CreateGearIcon(RectTransform parent, float size, Color tint)
        {
            // Crisp procedural vector cog (BurstRing + twin 45°-offset gear teeth + inner hub — zero Unicode tofu!)
            Image teethA = CreateImage("GearTeethA", parent, _sprites.DiamondPip, tint);
            SetAnchored(teethA.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 1.15f, size * 1.15f));

            Image teethB = CreateImage("GearTeethB", parent, _sprites.DiamondPip, tint);
            SetAnchored(teethB.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 1.15f, size * 1.15f));
            teethB.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);

            Image ring = CreateImage("GearRing", parent, _sprites.BurstRing, tint);
            SetAnchored(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.92f, size * 0.92f));

            Image coreHole = CreateImage("GearCore", parent, _sprites.FilledCircle, new Color(0.03f, 0.05f, 0.11f, 1f));
            SetAnchored(coreHole.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.44f, size * 0.44f));
        }

        private static void AddSoftShadow(GameObject go, float x = 1.5f, float y = -2f, float alpha = 0.78f)
        {
            Shadow sh = go.GetComponent<Shadow>();
            if (sh == null) sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.01f, 0.02f, 0.06f, alpha);
            sh.effectDistance = new Vector2(x, y);
        }

        private static void AddSlant(Graphic graphic, float shearX = 0.09f)
        {
            if (graphic == null) return;
            UiSlantEffect slant = graphic.gameObject.GetComponent<UiSlantEffect>();
            if (slant == null) slant = graphic.gameObject.AddComponent<UiSlantEffect>();
            slant.shearX = shearX;
        }

        private static Sprite GetHeroVisualSprite(CharacterDefinitionSO def)
        {
            if (def == null) return null;
            return def.SplashCutoutSprite != null ? def.SplashCutoutSprite : def.PortraitSprite;
        }

        private static string FormatFruitClass(DriftfruitClass cls)
        {
            return cls switch
            {
                DriftfruitClass.ParadoxUtility => "Paradox • Utility",
                DriftfruitClass.ShiftTransform => "Shift • Transform",
                DriftfruitClass.PhaseElemental => "Phase • Elemental",
                _ => cls.ToString()
            };
        }

        private static Color GetElementAccentColor(ElementType element)
        {
            return element switch
            {
                ElementType.Iron => new Color(0.92f, 0.94f, 0.98f, 1f),
                ElementType.Solar => new Color(1.00f, 0.84f, 0.28f, 1f),
                ElementType.Cinder => new Color(1.00f, 0.48f, 0.26f, 1f),
                ElementType.Gale => new Color(0.30f, 0.94f, 0.78f, 1f),
                ElementType.Abyss => new Color(0.32f, 0.80f, 1.00f, 1f),
                _ => ColChampagne
            };
        }

        private static string GetRevealQuote(CharacterDefinitionSO heroDef, DriftfruitSO fruitDef)
        {
            if (fruitDef != null)
            {
                return !string.IsNullOrEmpty(fruitDef.LoreSummary)
                    ? $"“{SanitizeProse(fruitDef.LoreSummary)}”"
                    : "“A singular miracle condensed from the currents of the Three Blues.”";
            }

            if (heroDef != null)
            {
                return heroDef.CharacterId switch
                {
                    "char_soraia_kael" => "“If miracles can be silenced with Null-Brine, then my conviction will be the blade nobody can mute.”",
                    "char_nyx_valen" => "“Every tide leaves a seam in the sky — give me a compass and I'll chart the impossible.”",
                    "char_ren_vance" => "“No stormwall in High Blue outruns a courier with a promise to keep.”",
                    "char_caelum_orin" => "“Three miles down, the pressure teaches one truth: steady steel brings everyone home.”",
                    _ => "“Beyond the Meridian Gate lies a horizon no chart has ever dared to claim.”"
                };
            }

            return "“The Meridian Gate answers only those bold enough to step beyond the blue.”";
        }

        private static string SanitizeProse(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text
                .Replace(" -- ", " — ")
                .Replace("--", "—")
                .Replace("  //  ", "  •  ")
                .Replace(" // ", " • ");
        }

        private static string SanitizeRitualBannerSub(string sub)
        {
            if (string.IsNullOrEmpty(sub)) return "";
            return SanitizeProse(sub)
                .Replace("5*", "5-STAR")
                .Replace("4*", "4-STAR")
                .Replace("3*", "3-STAR");
        }

        private void ClearChildren(RectTransform container)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                GameObject child = container.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private RectTransform CreateRect(string name, Transform parent)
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
                rimImg.color = new Color(1f, 0.96f, 0.85f, 0.85f);
                rimImg.raycastTarget = false;
                StretchFull(rim.GetComponent<RectTransform>());
            }
            return rt;
        }

        private Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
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
            TMP_FontAsset fontOverride = null)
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

        private Button CreateAnchoredButton(
            string name,
            Transform parent,
            string label,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color bg,
            Color textColor,
            float fontSize,
            Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bg, onClick);
            SetAnchored(btn.GetComponent<RectTransform>(), anchorMin, anchorMax, pivot, anchoredPos, size);
            TextMeshProUGUI tmp = CreateTmp("Txt", btn.GetComponent<RectTransform>(), label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, autoSizeMin: Mathf.Max(10f, fontSize - 3f));
            SetAnchored(tmp.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -2f));
            return btn;
        }

        private static void SetAnchored(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
