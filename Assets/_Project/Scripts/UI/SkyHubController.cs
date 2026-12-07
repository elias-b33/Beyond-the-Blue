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
        Overworld = 7
    }

    /// <summary>
    /// Milestone 4: Single-Scene High-Blue Sky Sanctuary Hub + Live Squad/Fruit Loadout + 3D Meridian Gate Pull Ritual.
    /// Shares one persistent PlayerSaveData profile with Step0BattleHUD and orchestrates clean transitions
    /// between Sanctuary Hub <-> Live Combat <-> 3D Horizon Gate Pull Ritual with zero leaked units or dim state.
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

        // Track 4 Celestial Frosted-Glass Anime Palette (rich sapphire glass with WCAG-AAA contrast over sunlit stone!)
        private static readonly Color ColBgDark = new Color(0.04f, 0.08f, 0.17f, 0.86f);
        private static readonly Color ColBgGlass = new Color(0.05f, 0.10f, 0.21f, 0.82f);
        private static readonly Color ColBgCard = new Color(0.07f, 0.13f, 0.25f, 0.90f);
        private static readonly Color ColBgCardActive = new Color(0.13f, 0.26f, 0.46f, 0.95f);
        private static readonly Color ColBgDisabled = new Color(0.05f, 0.08f, 0.15f, 0.76f);
        private static readonly Color ColTextIce = new Color(0.88f, 0.94f, 1.00f, 1f);
        private static readonly Color ColTextSoft = new Color(0.72f, 0.83f, 0.95f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color ColMolten = new Color(0.92f, 0.52f, 0.12f, 1f);
        private static readonly Color ColCrimson = new Color(0.88f, 0.22f, 0.26f, 1f);
        private static readonly Color ColCoralWarn = new Color(1.00f, 0.54f, 0.48f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.90f, 0.56f, 1f);
        private static readonly Color ColViolet = new Color(0.78f, 0.58f, 1.00f, 1f);

        private AnimeUiSprites _sprites;
        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;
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

        // Top Resource Bar (shared across Hub views)
        private GameObject _topResourceBarRoot;
        private TextMeshProUGUI _resGemsText;
        private TextMeshProUGUI _resTokensText;
        private TextMeshProUGUI _resPityText;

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

        // View 2: Squad & Driftfruit Loadout
        private GameObject _loadoutViewRoot;
        private RectTransform _loadoutSlotsContainer;
        private RectTransform _loadoutRosterContainer;
        private RectTransform _loadoutFruitContainer;
        private TextMeshProUGUI _loadoutHeroTitle;
        private TextMeshProUGUI _loadoutHeroStats;
        private TextMeshProUGUI _loadoutPathStatus;

        // View 3: Horizon Gate Banner
        private GameObject _gateViewRoot;
        private TextMeshProUGUI _gatePityDetailText;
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

        // View 5: Pull Results Showcase Grid
        private GameObject _resultsViewRoot;
        private TextMeshProUGUI _resultsHeaderMeta;
        private RectTransform _resultsGridRoot;
        private Button _pullAgain10Btn;

        // View 6: Chronicle & Hero Dream Vignettes
        private GameObject _chronicleViewRoot;
        private RectTransform _chronicleScenesContainer;
        private RectTransform _chronicleDreamsContainer;

        private class HomeSquadPill
        {
            public GameObject Root;
            public Image Accent;
            public Image PortraitImg;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI PathText;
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
            if (focusSlot >= 0 && focusSlot < 3) _selectedSquadSlot = focusSlot;
            _currentView = SkyHubView.SquadLoadout;
            if (_audio != null) _audio.PlayUiClick();
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0.18f);
                atmosphere.ResetKeystoneColor();
            }
            if (battleHud != null)
                battleHud.SetAllGameplayHudVisible(false);

            List<CharacterDefinitionSO> squad = ResolveActiveSquadDefs();
            if (battle != null && (!battle.IsInHubMode || battle.HubPreviewRigs.Count == 0))
                battle.EnterHubMode(squad, showSquadRigs: true);
            else if (battle != null)
                battle.SetHubSquadVisible(true);

            if (battleCamera != null)
                battleCamera.SetCinematicPose(new Vector3(0.0f, 1.95f, -4.8f), new Vector3(0f, 1.4f, 1.6f), 46f, 0f, 7f);

            SetActiveHubPanel(SkyHubView.SquadLoadout);
            RefreshAllHubWidgets();
        }

        public void OpenHorizonGate(bool snapCamera = false)
        {
            EnsureCoreServices();
            SuspendOverworldForMenuOrBattle(hideWorldEntities: true);
            _currentView = SkyHubView.HorizonGate;
            if (_audio != null) _audio.PlayUiClick();
            if (_vfx != null) _vfx.ClearAllActive();
            if (atmosphere != null)
            {
                atmosphere.SetDecreeDomainDim(0.28f);
                atmosphere.ResetKeystoneColor();
            }

            if (battleHud != null)
                battleHud.SetAllGameplayHudVisible(false);

            if (battle != null && !battle.IsInHubMode)
                battle.EnterHubMode(ResolveActiveSquadDefs(), showSquadRigs: false);
            else if (battle != null)
                battle.SetHubSquadVisible(false);

            Vector3 gateCenter = atmosphere != null ? atmosphere.GetMeridianGateCenter() : new Vector3(0f, 5.4f, 7.2f);
            if (battleCamera != null)
            {
                battleCamera.SetCinematicPose(
                    new Vector3(0.0f, 2.45f, -5.8f),
                    gateCenter - Vector3.up * 0.65f,
                    fov: 50f,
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
            if (_isStartingPull || (_ritualDirector != null && _ritualDirector.IsPlaying)) return;
            EnsureCoreServices();
            if (_save == null || _bannerSnap == null) return;

            int cost = count * BattleConstants.GemsPerPull;
            if (_save.Gems < cost)
            {
                if (_gateStatusToast != null)
                    _gateStatusToast.text = $"Need {cost:N0} Gems (have {_save.Gems:N0}). Win a battle or click +16,000 Test Gems!";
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
                        if (_ritualBannerSub != null) { _ritualBannerSub.text = sub; _ritualBannerSub.color = accent; }
                        if (_ritualBannerTitle != null) _ritualBannerTitle.text = title;
                    },
                    destroyCancellationToken);

                _currentView = SkyHubView.PullResults;
                SetActiveHubPanel(SkyHubView.PullResults);
                RefreshAllHubWidgets();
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
            if (previewSlot >= 0 && previewSlot < 3) _selectedSquadSlot = previewSlot;
            if (samplePulls != null)
            {
                _lastPulls.Clear();
                _lastPulls.AddRange(samplePulls);
            }
            _currentView = view;
            SetActiveHubPanel(view);
            if (view == SkyHubView.PullRitual)
            {
                if (_ritualBannerAccent != null) _ritualBannerAccent.color = ColGold;
                if (_ritualBannerSub != null) { _ritualBannerSub.text = "DOUBLE MIRACLE!!  //  5* HERO + 5* DRIFTFRUIT"; _ritualBannerSub.color = ColGold; }
                if (_ritualBannerTitle != null) _ritualBannerTitle.text = "TWIN HORIZON BREAKTHROUGH!";
            }
            RefreshAllHubWidgets();
            Canvas.ForceUpdateCanvases();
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
                if (_gateStatusToast != null)
                    _gateStatusToast.text = $"EXCHANGED! Granted [5*] {granted.DisplayName} via Permanent Resonance Tokens!";
                RefreshAllHubWidgets();
            }
            else
            {
                if (_gateStatusToast != null)
                    _gateStatusToast.text = isCharacter
                        ? $"Need {BattleConstants.DispenserFiveStarCharCost} Resonance Tokens to guarantee Featured 5* Hero."
                        : $"Need {BattleConstants.DispenserFiveStarFruitCost} Tokens (and Fruit must be unowned).";
            }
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

            BuildSharedTopResourceBar();
            BuildSanctuaryHomeView();
            BuildSquadLoadoutView();
            BuildHorizonGateView();
            BuildRitualOverlayView();
            BuildPullResultsView();
            BuildChronicleDreamsView();
        }

        private void BuildSharedTopResourceBar()
        {
            RectTransform bar = CreatePanel("HubTopResourceBar", _canvasRect, ColBgDark, new Vector2(560f, 44f), withGoldFiligree: true);
            SetAnchored(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -12f), new Vector2(560f, 44f));

            Image accent = CreateImage("Accent", bar, null, ColGold);
            SetAnchored(accent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-14f, 3f));

            _resGemsText = CreateTmp("GemsTxt", bar, "GEMS: 16,000", 16.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f, fontOverride: _numericFont);
            SetAnchored(_resGemsText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(146f, 28f));

            _resTokensText = CreateTmp("TokensTxt", bar, "TOKENS: 0", 16f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11.5f, fontOverride: _numericFont);
            SetAnchored(_resTokensText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(164f, 0f), new Vector2(106f, 28f));

            _resPityText = CreateTmp("PityTxt", bar, "5*H: 0/70  |  5*F: 0/80", 15.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f, fontOverride: _numericFont);
            SetAnchored(_resPityText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(274f, 0f), new Vector2(182f, 28f));

            CreateAnchoredButton("BtnTestGems", bar, "+16K GEMS",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(88f, 28f),
                ColBgCardActive, Color.white, 12.5f, () =>
                {
                    if (_save == null) return;
                    _save.Gems += 16000;
                    _economy?.Save(_save);
                    if (_audio != null) _audio.PlayUiClick();
                    RefreshAllHubWidgets();
                });

            _topResourceBarRoot = bar.gameObject;
        }

        private void BuildSanctuaryHomeView()
        {
            RectTransform root = CreateRect("View_SanctuaryHome", _canvasRect);
            StretchFull(root);
            _homeViewRoot = root.gameObject;

            // Top-Left Title Crest (Regal CinzelDecorative engraved title + Gold Filigree!)
            RectTransform crest = CreatePanel("TitleCrest", root, ColBgGlass, new Vector2(414f, 78f), withGoldFiligree: true);
            SetAnchored(crest, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(414f, 78f));

            Image crestBar = CreateImage("CrestBar", crest, null, ColGold);
            SetAnchored(crestBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(6f, -18f));

            TextMeshProUGUI title = CreateTmp("GameTitle", crest, "BEYOND THE BLUE", 27f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 19f, fontOverride: _displayFont);
            SetAnchored(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(-32f, 36f));

            TextMeshProUGUI sub = CreateTmp("GameSub", crest, "HIGH-BLUE SKY SANCTUARY  //  ACT 0", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f);
            SetAnchored(sub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(22f, 10f), new Vector2(-32f, 22f));

            // Compact Semi-Open-World Explore pill button cleanly tucked below Title Crest!
            CreateAnchoredButton("BtnExploreCitadel", root, "EXPLORE CITADEL  [H]",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -98f), new Vector2(224f, 36f),
                new Color(0.08f, 0.34f, 0.56f, 0.96f), ColGold, 14f, () => EnterOverworldMode(snapCamera: false));

            // Right-Side Monumental Navigation Column (4 clean cards + Trial Tier toggle, never hides center Kael!)
            RectTransform navCol = CreateRect("RightNavColumn", root);
            SetAnchored(navCol, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, -16f), new Vector2(360f, 412f));

            // Trial Difficulty Selector Row
            _tier1Btn = CreatePanelButton("BtnTier1", navCol, ColGold, () =>
            {
                _selectedEncounterTier = 0;
                if (_audio != null) _audio.PlayUiClick();
                RefreshAllHubWidgets();
            });
            SetAnchored(_tier1Btn.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(176f, 34f));
            _tier1Bg = _tier1Btn.GetComponent<Image>();
            _tier1Txt = CreateTmp("T1Txt", _tier1Btn.GetComponent<RectTransform>(), "ACT 0: LV.80", 14f, FontStyles.Bold, Color.black, TextAlignmentOptions.Center, autoSizeMin: 11f);
            StretchFull(_tier1Txt.rectTransform);

            _tier2Btn = CreatePanelButton("BtnTier2", navCol, ColBgCard, () =>
            {
                _selectedEncounterTier = 1;
                if (_audio != null) _audio.PlayUiClick();
                RefreshAllHubWidgets();
            });
            SetAnchored(_tier2Btn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(176f, 34f));
            _tier2Bg = _tier2Btn.GetComponent<Image>();
            _tier2Txt = CreateTmp("T2Txt", _tier2Btn.GetComponent<RectTransform>(), "TRIAL II: LV.85", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 11f);
            StretchFull(_tier2Txt.rectTransform);

            // Button 1: DEPLOY TO BATTLE
            Button deployBtn = CreateHubNavCard("BtnDeployBattle", navCol, new Vector2(0f, -42f), new Vector2(360f, 86f),
                new Color(0.76f, 0.44f, 0.08f, 0.97f), ColGold,
                "DEPLOY TO BATTLE", "Act 0: Warden Veyr  |  +1,600 Gems First Clear", out _deploySubtitleText, DeployToBattle);

            // Button 2: HORIZON GATE (3D PULL RITUAL)
            Button gateBtn = CreateHubNavCard("BtnHorizonGate", navCol, new Vector2(0f, -138f), new Vector2(360f, 82f),
                new Color(0.08f, 0.25f, 0.44f, 0.96f), ColSkyCyan,
                "HORIZON GATE  (PULL)", "Echoes of the Meridian Gate  |  3D Ritual", out _gateSubtitleText, () => OpenHorizonGate());

            // Button 3: SQUAD & DRIFTFRUITS
            Button squadBtn = CreateHubNavCard("BtnSquadLoadout", navCol, new Vector2(0f, -230f), new Vector2(360f, 80f),
                ColBgDark, ColViolet,
                "SQUAD & DRIFTFRUITS", "Swap Pulled Heroes & Non-Dupe Fruits", out _squadSubtitleText, () => OpenSquadLoadout());

            // Button 4: CHRONICLE & HERO DREAM VIGNETTES (Milestone 5!)
            Button chronBtn = CreateHubNavCard("BtnChronicleDreams", navCol, new Vector2(0f, -320f), new Vector2(360f, 80f),
                new Color(0.06f, 0.14f, 0.22f, 0.96f), ColEmerald,
                "CHRONICLE & DREAMS", "Act 0 Story Scenes  |  4 Hero Dream Vignettes", out _, OpenChronicleDreams);

            if (deployBtn == null || gateBtn == null || squadBtn == null || chronBtn == null) return;

            // Bottom-Left Active Squad Strip (3 compact clickable hero pills)
            RectTransform strip = CreateRect("HomeSquadStrip", root);
            SetAnchored(strip, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 16f), new Vector2(580f, 98f));

            RectTransform stripHdrBg = CreatePanel("StripHdrBg", strip, new Color(0.04f, 0.06f, 0.12f, 0.86f), new Vector2(356f, 24f));
            SetAnchored(stripHdrBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 2f), new Vector2(356f, 24f));
            TextMeshProUGUI stripHdr = CreateTmp("StripHdr", stripHdrBg, "ACTIVE DEPLOYMENT SQUAD  (Click to customize)", 13f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
            SetAnchored(stripHdr.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(-16f, 0f));

            for (int i = 0; i < 3; i++)
            {
                int slotIdx = i;
                Button pillBtn = CreatePanelButton($"HomeSquadPill_{i}", strip, ColBgDark, () => OpenSquadLoadout(slotIdx));
                RectTransform prt = pillBtn.GetComponent<RectTransform>();
                SetAnchored(prt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 212f, 0f), new Vector2(204f, 70f));

                Image acc = CreateImage("Acc", prt, null, ColGold);
                SetAnchored(acc.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-10f, 4f));

                Image pImg = CreateImage("Portrait", prt, null, Color.white);
                SetAnchored(pImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, -1f), new Vector2(54f, 54f));
                pImg.preserveAspect = true;
                pImg.gameObject.SetActive(false);

                TextMeshProUGUI hName = CreateTmp("Name", prt, "Soraia Kael", 15.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
                SetAnchored(hName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(68f, -8f), new Vector2(-76f, 22f));

                TextMeshProUGUI hPath = CreateTmp("Path", prt, "UNBITTEN (5 MT)", 12.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f);
                SetAnchored(hPath.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(68f, -30f), new Vector2(-76f, 18f));

                TextMeshProUGUI hMeta = CreateTmp("Meta", prt, "5* IRON  |  IMP 0", 11.5f, FontStyles.Normal, ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
                SetAnchored(hMeta.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(68f, 6f), new Vector2(-76f, 16f));

                _homeSquadPills.Add(new HomeSquadPill { Root = prt.gameObject, Accent = acc, PortraitImg = pImg, NameText = hName, PathText = hPath, MetaText = hMeta });
            }
        }

        private void BuildSquadLoadoutView()
        {
            RectTransform root = CreateRect("View_SquadLoadout", _canvasRect);
            StretchFull(root);
            _loadoutViewRoot = root.gameObject;

            RectTransform modal = CreatePanel("LoadoutModal", root, new Color(0.04f, 0.08f, 0.17f, 0.84f), new Vector2(1080f, 560f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(1080f, 560f));

            Image topRule = CreateImage("TopRule", modal, null, ColSkyCyan);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-20f, 4f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "SQUAD & DRIFTFRUIT LOADOUT", 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 16f, fontOverride: _displayFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(-360f, 32f));

            CreateAnchoredButton("BtnLoadoutDeploy", modal, "DEPLOY SQUAD",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-156f, -12f), new Vector2(150f, 34f),
                ColMolten, Color.white, 14f, DeployToBattle);

            CreateAnchoredButton("BtnLoadoutBack", modal, "BACK",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(126f, 34f),
                ColBgCardActive, Color.white, 14f, () => EnterSanctuaryHome());

            // Left Column: Active 3-Hero Slots + Owned Hero Roster
            RectTransform leftCol = CreatePanel("LeftCol", modal, ColBgCard, new Vector2(440f, 476f));
            SetAnchored(leftCol, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(440f, 476f));

            TextMeshProUGUI sHdr = CreateTmp("SlotHdr", leftCol, "ACTIVE DEPLOYMENT SLOTS  (Select a slot)", 14.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft);
            SetAnchored(sHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(-28f, 22f));

            _loadoutSlotsContainer = CreateRect("SlotsList", leftCol);
            SetAnchored(_loadoutSlotsContainer, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(-24f, 196f));

            TextMeshProUGUI rHdr = CreateTmp("RosterHdr", leftCol, "HERO ROSTER  (Click to assign to selected slot)", 14.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft);
            SetAnchored(rHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -242f), new Vector2(-28f, 22f));

            _loadoutRosterContainer = CreateRect("RosterList", leftCol);
            SetAnchored(_loadoutRosterContainer, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(-24f, 192f));
            _loadoutRosterContainer.gameObject.AddComponent<RectMask2D>();

            // Right Column: Selected Hero Details + Driftfruit / Unbitten Oath Selector
            RectTransform rightCol = CreatePanel("RightCol", modal, ColBgCard, new Vector2(586f, 476f));
            SetAnchored(rightCol, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(586f, 476f));

            _loadoutHeroTitle = CreateTmp("HeroTitle", rightCol, "SORAIA KAEL  —  UNBITTEN BREAKER", 21f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 15f);
            SetAnchored(_loadoutHeroTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(-36f, 30f));

            _loadoutHeroStats = CreateTmp("HeroStats", rightCol, "", 14.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
            SetAnchored(_loadoutHeroStats.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -44f), new Vector2(-36f, 24f));

            _loadoutPathStatus = CreateTmp("PathStatus", rightCol, "", 14f, FontStyles.Normal, ColGold, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 12f);
            SetAnchored(_loadoutPathStatus.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -72f), new Vector2(-36f, 42f));

            _loadoutFruitContainer = CreateRect("FruitCards", rightCol);
            SetAnchored(_loadoutFruitContainer, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -56f), new Vector2(-28f, -132f));
            _loadoutFruitContainer.gameObject.AddComponent<RectMask2D>();

            _loadoutViewRoot.SetActive(false);
        }

        private void BuildHorizonGateView()
        {
            RectTransform root = CreateRect("View_HorizonGate", _canvasRect);
            StretchFull(root);
            _gateViewRoot = root.gameObject;

            // Top-Left Back + Banner Title
            CreateAnchoredButton("BtnGateBack", root, "< SKY SANCTUARY",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(190f, 40f),
                ColBgDark, Color.white, 15f, () => EnterSanctuaryHome());

            // Left Featured Banner Info Card (airy celestial glass leaving middle Meridian Gate visible!)
            RectTransform infoCard = CreatePanel("BannerInfoCard", root, ColBgGlass, new Vector2(404f, 420f), withGoldFiligree: true);
            SetAnchored(infoCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, -18f), new Vector2(404f, 420f));

            Image goldLine = CreateImage("GoldLine", infoCard, null, ColGold);
            SetAnchored(goldLine.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-16f, 4f));

            TextMeshProUGUI bTag = CreateTmp("BannerTag", infoCard, "MODEL-C UNIFIED HORIZON GATE", 13f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft);
            SetAnchored(bTag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(-36f, 20f));

            TextMeshProUGUI bName = CreateTmp("BannerName", infoCard, "ECHOES OF THE\nMERIDIAN GATE", 25f, FontStyles.Bold, Color.white, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 18f, fontOverride: _displayFont);
            SetAnchored(bName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -38f), new Vector2(-36f, 64f));

            RectTransform featHero = CreatePanel("FeatHeroBox", infoCard, ColBgCard, new Vector2(368f, 68f), withGoldFiligree: true);
            SetAnchored(featHero, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(368f, 68f));
            CharacterDefinitionSO featHeroDef = activeBanner != null && activeBanner.FeaturedFiveStarCharacter != null
                ? activeBanner.FeaturedFiveStarCharacter
                : ResolveStoryCharacterById("char_soraia_kael");
            if (featHeroDef != null && featHeroDef.PortraitSprite != null)
            {
                Image fhPort = CreateImage("FHPortrait", featHero, featHeroDef.PortraitSprite, Color.white);
                fhPort.preserveAspect = true;
                SetAnchored(fhPort.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(54f, 54f));
            }
            TextMeshProUGUI fhTag = CreateTmp("FHTag", featHero, "[5* FEATURED HERO  |  HARD PITY 70]", 12f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f);
            SetAnchored(fhTag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(70f, -9f), new Vector2(-80f, 18f));
            TextMeshProUGUI fhName = CreateTmp("FHName", featHero, "Soraia Kael — Unbitten Breaker", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12.5f);
            SetAnchored(fhName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(70f, 10f), new Vector2(-80f, 26f));

            RectTransform featFruit = CreatePanel("FeatFruitBox", infoCard, ColBgCard, new Vector2(368f, 68f), withGoldFiligree: true);
            SetAnchored(featFruit, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -188f), new Vector2(368f, 68f));
            if (uiTheme != null && uiTheme.IconRiftMist != null)
            {
                Image ffPort = CreateImage("FFIcon", featFruit, uiTheme.IconRiftMist, Color.white);
                ffPort.preserveAspect = true;
                SetAnchored(ffPort.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(54f, 54f));
            }
            TextMeshProUGUI ffTag = CreateTmp("FFTag", featFruit, "[5* NON-DUPE FRUIT  |  HARD PITY 80]", 12f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f);
            SetAnchored(ffTag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(70f, -9f), new Vector2(-80f, 18f));
            TextMeshProUGUI ffName = CreateTmp("FFName", featFruit, "Rift-Mist Fruit (Phase Elemental)", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12.5f);
            SetAnchored(ffName.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(70f, 10f), new Vector2(-80f, 26f));

            _gatePityDetailText = CreateTmp("PityDetail", infoCard, "", 13.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11.5f);
            SetAnchored(_gatePityDetailText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(18f, 16f), new Vector2(-36f, 134f));

            // Right Summon & Token Exchange Panel
            RectTransform actionCard = CreatePanel("BannerActionCard", root, ColBgGlass, new Vector2(376f, 420f), withGoldFiligree: true);
            SetAnchored(actionCard, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, -18f), new Vector2(376f, 420f));

            TextMeshProUGUI aHdr = CreateTmp("ActHdr", actionCard, "INVOKE THE MERIDIAN GATE", 18.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 14f, fontOverride: _displayFont);
            SetAnchored(aHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-24f, 28f));

            _pull10Btn = CreatePanelButton("BtnPull10", actionCard, ColMolten, () => ExecutePullWithRitual(10));
            SetAnchored(_pull10Btn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(340f, 68f));
            TextMeshProUGUI p10Top = CreateTmp("P10Top", _pull10Btn.GetComponent<RectTransform>(), "PULL x10  (3D RITUAL)", 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            SetAnchored(p10Top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-16f, 28f));
            TextMeshProUGUI p10Sub = CreateTmp("P10Sub", _pull10Btn.GetComponent<RectTransform>(), "1,600 Gems  |  Guaranteed 4*+ & Dual-Track Pity", 13f, FontStyles.Bold, new Color(1f, 0.95f, 0.78f), TextAlignmentOptions.Center, autoSizeMin: 10.5f);
            SetAnchored(p10Sub.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 20f));

            _pull1Btn = CreatePanelButton("BtnPull1", actionCard, new Color(0.10f, 0.34f, 0.56f, 0.98f), () => ExecutePullWithRitual(1));
            SetAnchored(_pull1Btn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(340f, 48f));
            TextMeshProUGUI p1Txt = CreateTmp("P1Txt", _pull1Btn.GetComponent<RectTransform>(), "PULL x1   (160 GEMS)", 16.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(p1Txt.rectTransform);

            TextMeshProUGUI exHdr = CreateTmp("ExHdr", actionCard, "RESONANCE TOKEN DISPENSER (No Expiry)", 13.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.Center);
            SetAnchored(exHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(-24f, 22f));

            _exchangeCharBtn = CreatePanelButton("BtnExChar", actionCard, ColBgCard, () => TryExchangeDispenser(isCharacter: true));
            SetAnchored(_exchangeCharBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(340f, 42f));
            _exchangeCharTxt = CreateTmp("ExCharTxt", _exchangeCharBtn.GetComponent<RectTransform>(), "EXCHANGE 5* SORAIA KAEL (160 TKN)", 13.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 11f);
            StretchFull(_exchangeCharTxt.rectTransform);

            _exchangeFruitBtn = CreatePanelButton("BtnExFruit", actionCard, ColBgCard, () => TryExchangeDispenser(isCharacter: false));
            SetAnchored(_exchangeFruitBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(340f, 42f));
            _exchangeFruitTxt = CreateTmp("ExFruitTxt", _exchangeFruitBtn.GetComponent<RectTransform>(), "EXCHANGE 5* RIFT-MIST FRUIT (120 TKN)", 13.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.Center, autoSizeMin: 11f);
            StretchFull(_exchangeFruitTxt.rectTransform);

            _gateStatusToast = CreateTmp("GateToast", actionCard, "Win battles for +1,600 Gems or pull now to witness the 3D Meridian Gate!", 13f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 11f);
            SetAnchored(_gateStatusToast.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(-28f, 36f));

            CreateAnchoredButton("BtnResetSave", actionCard, "Reset Prototype Save",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(210f, 32f),
                new Color(0.52f, 0.16f, 0.20f, 0.96f), Color.white, 13f, () =>
                {
                    _economy?.ResetSave();
                    _save = _economy?.Load();
                    _lastPulls.Clear();
                    if (_gateStatusToast != null) _gateStatusToast.text = "Profile reset cleanly with 16,000 starter Gems.";
                    RefreshAllHubWidgets();
                });

            _gateViewRoot.SetActive(false);
        }

        private void BuildRitualOverlayView()
        {
            RectTransform root = CreateRect("View_PullRitualOverlay", _canvasRect);
            StretchFull(root);
            _ritualOverlayRoot = root.gameObject;

            CreateAnchoredButton("BtnSkipRitual", root, "SKIP RITUAL  [SPACE]",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -18f), new Vector2(204f, 42f),
                new Color(0.05f, 0.08f, 0.16f, 0.88f), Color.white, 14.5f, () => { if (_ritualDirector != null) _ritualDirector.RequestSkip(); });

            RectTransform banner = CreatePanel("RitualBanner", root, new Color(0.04f, 0.07f, 0.16f, 0.86f), new Vector2(560f, 88f), withGoldFiligree: true);
            SetAnchored(banner, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 40f), new Vector2(560f, 88f));

            _ritualBannerAccent = CreateImage("Acc", banner, null, ColGold);
            SetAnchored(_ritualBannerAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(7f, -18f));

            _ritualBannerSub = CreateTmp("Sub", banner, "HORIZON GATE  //  AWAKENING", 14f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
            SetAnchored(_ritualBannerSub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(-36f, 24f));

            _ritualBannerTitle = CreateTmp("Title", banner, "THE MERIDIAN GATE ANSWERS!", 27f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 18f, fontOverride: _displayFont);
            SetAnchored(_ritualBannerTitle.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(-36f, 44f));

            _ritualOverlayRoot.SetActive(false);
        }

        private void BuildPullResultsView()
        {
            RectTransform root = CreateRect("View_PullResults", _canvasRect);
            StretchFull(root);
            _resultsViewRoot = root.gameObject;

            RectTransform backdrop = CreatePanel("ResultsShell", root, new Color(0.03f, 0.06f, 0.14f, 0.78f), new Vector2(1176f, 592f), withGoldFiligree: true);
            SetAnchored(backdrop, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(1176f, 592f));

            TextMeshProUGUI hdr = CreateTmp("ResHdr", backdrop, "HORIZON GATE  —  RESONANCE RESULTS", 24f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 17f, fontOverride: _displayFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(0f, 34f));

            _resultsHeaderMeta = CreateTmp("ResMeta", backdrop, "", 15.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineRight, autoSizeMin: 12f, fontOverride: _numericFont);
            SetAnchored(_resultsHeaderMeta.rectTransform, new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -14f), new Vector2(0f, 34f));

            _resultsGridRoot = CreateRect("ResultsGrid", backdrop);
            SetAnchored(_resultsGridRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(1132f, 434f));

            // Bottom Action Bar
            _pullAgain10Btn = CreateAnchoredButton("BtnPullAgain10", backdrop, "PULL x10 AGAIN  (1,600 GEMS)",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-240f, 18f), new Vector2(270f, 46f),
                ColMolten, Color.white, 15.5f, () => ExecutePullWithRitual(10));

            CreateAnchoredButton("BtnResEquip", backdrop, "EQUIP IN SQUAD",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(30f, 18f), new Vector2(210f, 46f),
                new Color(0.10f, 0.36f, 0.56f, 0.98f), Color.white, 15.5f, () => OpenSquadLoadout());

            CreateAnchoredButton("BtnResBack", backdrop, "HORIZON GATE",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(265f, 18f), new Vector2(200f, 46f),
                ColBgCardActive, Color.white, 15.5f, () => OpenHorizonGate());

            _resultsViewRoot.SetActive(false);
        }

        private void BuildChronicleDreamsView()
        {
            RectTransform root = CreateRect("View_ChronicleDreams", _canvasRect);
            StretchFull(root);
            _chronicleViewRoot = root.gameObject;

            RectTransform modal = CreatePanel("ChronicleModal", root, new Color(0.04f, 0.08f, 0.17f, 0.84f), new Vector2(1080f, 560f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(1080f, 560f));

            Image topRule = CreateImage("TopRule", modal, null, ColEmerald);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-20f, 4f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "CHRONICLE & HERO DREAM VIGNETTES", 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 16f, fontOverride: _displayFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(-220f, 32f));

            CreateAnchoredButton("BtnChronBack", modal, "BACK TO HUB",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(146f, 34f),
                ColBgCardActive, Color.white, 14f, () => EnterSanctuaryHome());

            // Left Column: Act 0 Story Mini-Arc Replay
            RectTransform leftCol = CreatePanel("Act0Col", modal, ColBgCard, new Vector2(468f, 476f));
            SetAnchored(leftCol, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(468f, 476f));

            TextMeshProUGUI aHdr = CreateTmp("ActHdr", leftCol, "ACT 0 STORY: THE SILENT MERIDIAN", 15f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft);
            SetAnchored(aHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(-32f, 24f));

            _chronicleScenesContainer = CreateRect("ScenesList", leftCol);
            SetAnchored(_chronicleScenesContainer, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(-24f, -52f));

            // Right Column: 4 Unlockable Hero Dream Vignettes (with REAL URP Toon Bust Portraits!)
            RectTransform rightCol = CreatePanel("DreamsCol", modal, ColBgCard, new Vector2(558f, 476f));
            SetAnchored(rightCol, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(558f, 476f));

            TextMeshProUGUI dHdr = CreateTmp("DreamHdr", rightCol, "FOUND-FAMILY DREAM VIGNETTES  (Pull heroes to unlock)", 15f, FontStyles.Bold, ColEmerald, TextAlignmentOptions.MidlineLeft);
            SetAnchored(dHdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(-32f, 24f));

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

            if (_topResourceBarRoot != null) _topResourceBarRoot.SetActive(view != SkyHubView.PullRitual);
            if (_homeViewRoot != null) _homeViewRoot.SetActive(view == SkyHubView.SanctuaryHome);
            if (_loadoutViewRoot != null) _loadoutViewRoot.SetActive(view == SkyHubView.SquadLoadout);
            if (_gateViewRoot != null) _gateViewRoot.SetActive(view == SkyHubView.HorizonGate);
            if (_ritualOverlayRoot != null) _ritualOverlayRoot.SetActive(view == SkyHubView.PullRitual);
            if (_resultsViewRoot != null) _resultsViewRoot.SetActive(view == SkyHubView.PullResults);
            if (_chronicleViewRoot != null) _chronicleViewRoot.SetActive(view == SkyHubView.ChronicleDreams);
        }

        // ==================== Widget Refresh ====================
        private void RefreshAllHubWidgets()
        {
            if (_hubCanvas == null || _save == null || _save.Pity == null) return;
            GachaPityState p = _save.Pity;

            if (_resGemsText != null) _resGemsText.text = $"GEMS: {_save.Gems:N0}";
            if (_resTokensText != null) _resTokensText.text = $"TOKENS: {p.PermanentResonanceTokens}";
            if (_resPityText != null) _resPityText.text = $"5*H: {p.FiveStarCharPity}/70  |  5*F: {p.FiveStarFruitPity}/80";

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
            if (_tier1Bg != null) _tier1Bg.color = !isT2 ? ColGold : ColBgCard;
            if (_tier1Txt != null) _tier1Txt.color = !isT2 ? Color.black : Color.white;
            if (_tier2Bg != null) _tier2Bg.color = isT2 ? ColMolten : ColBgCard;
            if (_tier2Txt != null) _tier2Txt.color = Color.white;

            if (_deploySubtitleText != null)
            {
                if (isT2)
                {
                    string reward = !_save.Tier2FirstClearClaimed ? "+2,400 Gems First Clear!" : "+800 Gems Bounty";
                    _deploySubtitleText.text = $"Sovereign Veyr (Lv.85 • 3 Veil)  |  {reward}";
                }
                else
                {
                    string reward = !_save.Tier1FirstClearClaimed ? "+1,600 Gems First Clear!" : "+480 Gems Bounty";
                    _deploySubtitleText.text = $"Warden Veyr (Lv.80 • 2 Veil)  |  {reward}";
                }
            }

            int pullsAvail = _save.Gems / BattleConstants.GemsPerPull;
            if (_gateSubtitleText != null)
                _gateSubtitleText.text = pullsAvail >= 10
                    ? $"{pullsAvail} Pulls Ready!  |  5*H {_save.Pity.FiveStarCharPity}/70 • 5*F {_save.Pity.FiveStarFruitPity}/80"
                    : $"5*H Pity {_save.Pity.FiveStarCharPity}/70  |  Non-Dupe 5*F {_save.Pity.FiveStarFruitPity}/80";

            int ownedHeroes = _save.OwnedCharacters != null ? _save.OwnedCharacters.Count : 0;
            int ownedFruits = _save.OwnedFruitIds != null ? _save.OwnedFruitIds.Count : 0;
            if (_squadSubtitleText != null)
                _squadSubtitleText.text = $"Heroes Owned: {ownedHeroes}/{Mathf.Max(4, heroCatalog.Count)}  |  Unique Fruits: {ownedFruits}/{Mathf.Max(3, fruitCatalog.Count)}";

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
                if (pill.PortraitImg != null)
                {
                    bool hasSp = h.PortraitSprite != null;
                    pill.PortraitImg.sprite = h.PortraitSprite;
                    pill.PortraitImg.gameObject.SetActive(hasSp);
                }
                pill.NameText.text = h.DisplayName;
                pill.PathText.text = unbitten ? "UNBITTEN OATH (5 MT)" : f.DisplayName.Replace(" Fruit", "").ToUpperInvariant();
                pill.PathText.color = unbitten ? ColGold : ColSkyCyan;
                string rarityStr = h.Rarity == Rarity.FiveStar ? "5*" : "4*";
                int imp = own != null ? own.ImprintLevel : 0;
                pill.MetaText.text = $"{rarityStr} {h.NativeElement.ToString().ToUpperInvariant()}  |  IMPRINT {imp}";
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

            // 1. Active 3 Squad Slot Buttons
            for (int i = 0; i < 3 && i < squad.Count; i++)
            {
                int idx = i;
                CharacterDefinitionSO h = squad[i];
                DriftfruitSO f = i < squadFruits.Count ? squadFruits[i] : null;
                bool sel = i == _selectedSquadSlot;

                Button btn = CreatePanelButton($"SlotBtn_{i}", _loadoutSlotsContainer, sel ? ColBgCardActive : ColBgDark, () =>
                {
                    _selectedSquadSlot = idx;
                    if (_audio != null) _audio.PlayUiClick();
                    RefreshSquadLoadoutView();
                });
                RectTransform brt = btn.GetComponent<RectTransform>();
                SetAnchored(brt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -i * 64f), new Vector2(416f, 58f));

                Image bar = CreateImage("Bar", brt, null, sel ? ColGold : h.SignatureAccentColor);
                SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(5f, -14f));

                string posTag = i == 1 ? "CENTER" : (i == 0 ? "LEFT" : "RIGHT");
                TextMeshProUGUI nTxt = CreateTmp("N", brt, $"[{posTag}]  {h.DisplayName}", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12.5f);
                SetAnchored(nTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, 1f), new Vector2(18f, -6f), new Vector2(-12f, 24f));

                bool unb = !h.CanEquipFruit || f == null;
                TextMeshProUGUI pTxt = CreateTmp("P", brt, unb ? "UNBITTEN OATH (5 MT)" : f.DisplayName, 13f, FontStyles.Bold, unb ? ColGold : ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
                SetAnchored(pTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.75f, 0f), new Vector2(0f, 0f), new Vector2(18f, 6f), new Vector2(-12f, 20f));

                TextMeshProUGUI sTxt = CreateTmp("S", brt, sel ? "EDITING" : "SELECT", 12.5f, FontStyles.Bold, sel ? ColGold : ColTextSoft, TextAlignmentOptions.MidlineRight);
                SetAnchored(sTxt.rectTransform, new Vector2(0.72f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(-8f, 22f));
            }

            // 2. Full Hero Roster List (shows Nyx Valen locked until pulled, then immediately swappable!)
            if (heroCatalog != null)
            {
                for (int r = 0; r < heroCatalog.Count; r++)
                {
                    CharacterDefinitionSO hero = heroCatalog[r];
                    if (hero == null) continue;
                    string capturedId = hero.CharacterId;
                    bool owned = IsHeroOwned(capturedId);
                    bool inSquad = squad.Contains(hero);
                    CharacterOwnership own = GetOwnership(capturedId);

                    Button rBtn = CreatePanelButton($"Roster_{r}", _loadoutRosterContainer,
                        owned ? (inSquad ? new Color(0.10f, 0.22f, 0.34f, 0.96f) : ColBgDark) : ColBgDisabled,
                        () => AssignHeroToSquadSlot(_selectedSquadSlot, capturedId));
                    rBtn.interactable = owned;
                    RectTransform rrt = rBtn.GetComponent<RectTransform>();
                    SetAnchored(rrt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -r * 46f), new Vector2(416f, 41f));

                    string star = hero.Rarity == Rarity.FiveStar ? "[5*]" : "[4*]";
                    TextMeshProUGUI rn = CreateTmp("RN", rrt, $"{star}  {hero.DisplayName}  ({hero.NativeElement})", 14.5f, FontStyles.Bold, owned ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11.5f);
                    SetAnchored(rn.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.65f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(-8f, 24f));

                    string badge = !owned ? "PULL AT GATE" : (inSquad ? $"IN SQUAD (I{own.ImprintLevel})" : $"ASSIGN SLOT {_selectedSquadSlot + 1}");
                    Color bCol = !owned ? ColCoralWarn : (inSquad ? ColEmerald : ColGold);
                    TextMeshProUGUI rb = CreateTmp("RB", rrt, badge, 12.5f, FontStyles.Bold, bCol, TextAlignmentOptions.MidlineRight, autoSizeMin: 10f);
                    SetAnchored(rb.rectTransform, new Vector2(0.58f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(-8f, 22f));
                }
            }

            // 3. Right Panel: Selected Hero Stats + Unbitten Oath / Driftfruit Cards
            CharacterDefinitionSO activeHero = _selectedSquadSlot < squad.Count ? squad[_selectedSquadSlot] : null;
            if (activeHero == null) return;
            DriftfruitSO activeFruit = _selectedSquadSlot < squadFruits.Count ? squadFruits[_selectedSquadSlot] : null;
            bool isHeroUnbitten = !activeHero.CanEquipFruit || activeFruit == null;

            _loadoutHeroTitle.text = $"{activeHero.DisplayName.ToUpperInvariant()}  —  {activeHero.Title.ToUpperInvariant()}";
            int maxMt = isHeroUnbitten ? activeHero.UnbittenMaxMettle : BattleConstants.FruitBoundMaxMettle;
            _loadoutHeroStats.text = $"HP {activeHero.MaxHP:N0}   |   ATK {activeHero.BaseAttack}   |   DEF {activeHero.BaseDefense}   |   SPD {activeHero.BaseSpeed}   |   MAX METTLE {maxMt}";

            if (!activeHero.CanEquipFruit)
            {
                _loadoutPathStatus.text = "PURE UNBITTEN HERO: Refuses Driftfruits. Starts with 5 Max Mettle, +20% Guard Break bonus, and permanent immunity to Null-Brine Fruit Silence!";
                _loadoutPathStatus.color = ColGold;

                RectTransform card = CreatePanel("PureUnbittenBanner", _loadoutFruitContainer, new Color(0.24f, 0.17f, 0.05f, 0.96f), new Vector2(552f, 118f));
                SetAnchored(card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(552f, 118f));
                TextMeshProUGUI t1 = CreateTmp("U1", card, "UNBITTEN OATH ACTIVE  —  5 MAX METTLE", 18f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft);
                SetAnchored(t1.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(-36f, 26f));
                string oathDesc = activeHero.UnbittenOathSkill != null ? $"{activeHero.UnbittenOathSkill.SkillName}: {activeHero.UnbittenOathSkill.Description}" : "Channels raw Temper Mettle without any Fruit backlash.";
                TextMeshProUGUI t2 = CreateTmp("U2", card, oathDesc, 14f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 12f);
                SetAnchored(t2.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(18f, 14f), new Vector2(-36f, 62f));
                return;
            }

            _loadoutPathStatus.text = isHeroUnbitten
                ? "CURRENT PATH: Unbitten Oath (5 Max Mettle, Silence-Immune). Or bind any owned unique Driftfruit below!"
                : $"EQUIPPED FRUIT: {activeFruit.DisplayName} ({activeFruit.FruitClass}) — 3 Max Mettle + Unique Fruit Power!";
            _loadoutPathStatus.color = isHeroUnbitten ? ColGold : ColSkyCyan;

            // Card 0: Unbitten Oath Option
            CreateFruitOptionRow(
                _loadoutFruitContainer,
                0,
                "UNBITTEN OATH  (No Driftfruit)",
                "5 Max Mettle • Immune to Null-Brine Fruit Silence • Uses Hero Oath Skill",
                isEquipped: isHeroUnbitten,
                isOwned: true,
                holderName: null,
                accent: ColGold,
                onClick: () => EquipFruitOnHero(activeHero.CharacterId, ""));

            // Cards 1..N: Finite Non-Dupe Driftfruit Catalog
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

                    string rarityTag = fruit.Rarity == Rarity.FiveStar ? "[5*]" : "[4*]";
                    CreateFruitOptionRow(
                        _loadoutFruitContainer,
                        rowIdx++,
                        $"{rarityTag}  {fruit.DisplayName}  ({fruit.FruitClass})",
                        fruit.LoreSummary,
                        isEquipped: equippedHere,
                        isOwned: owned,
                        holderName: holder,
                        accent: fruit.Rarity == Rarity.FiveStar ? ColSkyCyan : ColViolet,
                        onClick: () => EquipFruitOnHero(activeHero.CharacterId, fId),
                        iconSprite: uiTheme != null ? uiTheme.ResolveRelicIcon(fId) : null);
                }
            }
        }

        private void CreateFruitOptionRow(
            RectTransform parent,
            int rowIndex,
            string title,
            string desc,
            bool isEquipped,
            bool isOwned,
            string holderName,
            Color accent,
            Action onClick,
            Sprite iconSprite = null)
        {
            Color bg = !isOwned ? ColBgDisabled : (isEquipped ? ColBgCardActive : ColBgDark);
            Button btn = CreatePanelButton($"FruitOpt_{rowIndex}", parent, bg, onClick);
            btn.interactable = isOwned;
            RectTransform rt = btn.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - rowIndex * 82f), new Vector2(552f, 74f));

            Image bar = CreateImage("Bar", rt, null, isOwned ? accent : ColCrimson);
            SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(5f, -16f));

            float textLeft = 18f;
            if (iconSprite != null)
            {
                Image ic = CreateImage("FruitIcon", rt, iconSprite, isOwned ? Color.white : new Color(0.55f, 0.55f, 0.65f, 0.85f));
                ic.preserveAspect = true;
                SetAnchored(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(52f, 52f));
                textLeft = 76f;
            }

            TextMeshProUGUI tTxt = CreateTmp("T", rt, title, 15f, FontStyles.Bold, isOwned ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
            SetAnchored(tTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0.76f, 1f), new Vector2(0f, 1f), new Vector2(textLeft, -8f), new Vector2(-textLeft + 4f, 24f));

            TextMeshProUGUI dTxt = CreateTmp("D", rt, desc, 12.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 10.5f);
            dTxt.maxVisibleLines = 2;
            SetAnchored(dTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.76f, 0f), new Vector2(0f, 0f), new Vector2(textLeft, 6f), new Vector2(-textLeft + 4f, 36f));

            string status = !isOwned
                ? "LOCKED\n(PULL GATE)"
                : (isEquipped ? "EQUIPPED" : (!string.IsNullOrEmpty(holderName) ? $"MOVE FROM\n{holderName.Split(' ')[0].ToUpperInvariant()}" : "EQUIP"));
            Color sCol = !isOwned ? ColCoralWarn : (isEquipped ? ColEmerald : ColGold);
            TextMeshProUGUI sTxt = CreateTmp("S", rt, status, 13f, FontStyles.Bold, sCol, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 10.5f);
            SetAnchored(sTxt.rectTransform, new Vector2(0.76f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(-8f, 44f));
        }

        private void RefreshHorizonGateView()
        {
            if (_gatePityDetailText == null || _save == null || _save.Pity == null) return;
            GachaPityState p = _save.Pity;
            int ownedFruits = _save.OwnedFruitIds != null ? _save.OwnedFruitIds.Count : 0;
            int totalFruits = fruitCatalog != null ? fruitCatalog.Count : 3;

            string featGuar = p.FiveStarCharGuaranteedFeatured ? "GUARANTEED FEATURED!" : "50/50 Active";
            _gatePityDetailText.text =
                $"5* Hero Pity:  <color=#FFD24C>{p.FiveStarCharPity} / 70</color>  ({featGuar})\n" +
                $"5* Non-Dupe Fruit Pity:  <color=#4CE4FF>{p.FiveStarFruitPity} / 80</color>\n" +
                $"Unique Fruits Owned:  <color=#3EE68F>{ownedFruits} / {totalFruits}</color>  (Zero Duplicates!)\n" +
                $"Lifetime Pulls: {p.TotalPulls}   |   Resonance Tokens: {p.PermanentResonanceTokens}\n" +
                $"5* Fruits NEVER reset 5* Hero pity (Double Miracle possible!).";

            if (_pull1Btn != null) _pull1Btn.interactable = _save.Gems >= BattleConstants.GemsPerPull;
            if (_pull10Btn != null) _pull10Btn.interactable = _save.Gems >= BattleConstants.GemsPerPull * 10;

            bool canExChar = p.PermanentResonanceTokens >= BattleConstants.DispenserFiveStarCharCost;
            bool fruitOwned = activeBanner != null && activeBanner.FeaturedFiveStarFruit != null && IsFruitOwned(activeBanner.FeaturedFiveStarFruit.FruitId);
            bool canExFruit = !fruitOwned && p.PermanentResonanceTokens >= BattleConstants.DispenserFiveStarFruitCost;

            if (_exchangeCharBtn != null) _exchangeCharBtn.interactable = canExChar;
            if (_exchangeCharTxt != null) _exchangeCharTxt.text = $"EXCHANGE 5* SORAIA KAEL  ({p.PermanentResonanceTokens}/{BattleConstants.DispenserFiveStarCharCost} TKN)";
            if (_exchangeFruitBtn != null) _exchangeFruitBtn.interactable = canExFruit;
            if (_exchangeFruitTxt != null) _exchangeFruitTxt.text = fruitOwned
                ? "5* RIFT-MIST FRUIT  (ALREADY OWNED!)"
                : $"EXCHANGE 5* RIFT-MIST FRUIT  ({p.PermanentResonanceTokens}/{BattleConstants.DispenserFiveStarFruitCost} TKN)";
        }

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
                SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - i * 136f), new Vector2(442f, 124f));

                Image bar = CreateImage("Bar", rt, null, i == 1 ? ColSkyCyan : ColGold);
                SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(5f, -18f));

                TextMeshProUGUI tag = CreateTmp("Tag", rt, sc.ChapterTag, 12.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft);
                SetAnchored(tag.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(-34f, 18f));

                TextMeshProUGUI title = CreateTmp("Title", rt, sc.SceneTitle, 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f);
                SetAnchored(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -30f), new Vector2(-34f, 24f));

                TextMeshProUGUI sum = CreateTmp("Sum", rt, sc.Summary, 13f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11f);
                sum.maxVisibleLines = 2;
                SetAnchored(sum.rectTransform, new Vector2(0f, 0f), new Vector2(0.74f, 0f), new Vector2(0f, 0f), new Vector2(20f, 12f), new Vector2(-16f, 44f));

                TextMeshProUGUI playLbl = CreateTmp("Play", rt, "WATCH >", 13.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight);
                SetAnchored(playLbl.rectTransform, new Vector2(0.72f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 18f), new Vector2(-8f, 24f));
            }

            // 2. Hero Dream Vignettes (with REAL URP Toon Bust Portraits!)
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
                SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - d * 104f), new Vector2(532f, 96f));

                Image bar = CreateImage("Bar", rt, null, unlocked ? accent : ColCoralWarn);
                SetAnchored(bar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(5f, -16f));

                // Portrait Bust Thumbnail (76x76)
                RectTransform pBox = CreatePanel("PortBox", rt, ColBgCard, new Vector2(76f, 76f));
                SetAnchored(pBox, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(76f, 76f));
                if (heroDef != null && heroDef.PortraitSprite != null)
                {
                    Image pImg = CreateImage("PortImg", pBox, heroDef.PortraitSprite, unlocked ? Color.white : new Color(0.55f, 0.55f, 0.65f, 0.85f));
                    pImg.preserveAspect = true;
                    SetAnchored(pImg.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
                }

                TextMeshProUGUI hName = CreateTmp("HName", rt, $"{dv.HeroName.ToUpperInvariant()}  --  {dv.DreamTitle}", 15.5f, FontStyles.Bold, unlocked ? Color.white : ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
                SetAnchored(hName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(104f, -12f), new Vector2(322f, 24f));

                TextMeshProUGUI desc = CreateTmp("Desc", rt, dv.Scene.Summary, 13f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11f);
                desc.maxVisibleLines = 2;
                SetAnchored(desc.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(104f, 10f), new Vector2(322f, 44f));

                string statusStr = unlocked ? "WATCH\nDREAM >" : "PULL AT\nGATE";
                TextMeshProUGUI st = CreateTmp("St", rt, statusStr, 13f, FontStyles.Bold, unlocked ? ColEmerald : ColCoralWarn, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 10.5f);
                SetAnchored(st.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(88f, 48f));
            }
        }

        private void RefreshPullResultsGrid()
        {
            if (_resultsGridRoot == null) return;
            ClearChildren(_resultsGridRoot);

            if (_resultsHeaderMeta != null && _save != null && _save.Pity != null)
                _resultsHeaderMeta.text = $"Gems: {_save.Gems:N0}   |   5*H Pity: {_save.Pity.FiveStarCharPity}/70   |   5*F Pity: {_save.Pity.FiveStarFruitPity}/80";

            if (_pullAgain10Btn != null)
                _pullAgain10Btn.interactable = _save != null && _save.Gems >= BattleConstants.GemsPerPull * 10;

            if (_lastPulls.Count == 0) return;

            // Sort ALL pulls BEFORE slicing so a 5* Double Miracle Driftfruit at index 10 is NEVER truncated!
            var sorted = _lastPulls
                .Where(r => r != null)
                .OrderByDescending(r => (int)r.Rarity)
                .ThenByDescending(r => r.IsDoubleMiracleBonus ? 1 : 0)
                .ThenBy(r => (int)r.Kind)
                .Take(12)
                .ToList();

            if (sorted.Count == 0) return;

            if (sorted.Count == 1)
            {
                BuildPullResultCard(_resultsGridRoot, sorted[0], Vector2.zero, new Vector2(320f, 260f));
                return;
            }

            // Dynamic centered 1- or 2-row layout (handles 2-card single-pull Double Miracles AND 11-12 card 10-pull Miracles!)
            int rowCount = sorted.Count <= 5 ? 1 : 2;
            int topCols = rowCount == 1 ? sorted.Count : Mathf.CeilToInt(sorted.Count * 0.5f);
            int botCols = sorted.Count - topCols;
            int maxCols = Mathf.Max(topCols, botCols);
            float cardW = maxCols >= 6 ? 176f : 214f;
            float cardH = rowCount == 1 ? 268f : 204f;
            float gapX = maxCols >= 6 ? 12f : 14f;
            float gapY = 14f;

            for (int i = 0; i < sorted.Count; i++)
            {
                int row = i < topCols ? 0 : 1;
                int col = row == 0 ? i : (i - topCols);
                int colsInThisRow = row == 0 ? topCols : botCols;
                float x = (col - (colsInThisRow - 1) * 0.5f) * (cardW + gapX);
                float y = rowCount == 1 ? 0f : ((row == 0 ? 1f : -1f) * (cardH * 0.5f + gapY * 0.5f));
                BuildPullResultCard(_resultsGridRoot, sorted[i], new Vector2(x, y), new Vector2(cardW, cardH));
            }
        }

        private void BuildPullResultCard(RectTransform parent, PullResult r, Vector2 centerPos, Vector2 size)
        {
            Color accent;
            Color bg;
            Material holoMat = null;
            if (r.Rarity == Rarity.FiveStar)
            {
                accent = r.Kind == PullItemKind.Driftfruit ? ColSkyCyan : ColGold;
                bg = r.Kind == PullItemKind.Driftfruit
                    ? new Color(0.08f, 0.25f, 0.40f, 0.96f)
                    : new Color(0.28f, 0.19f, 0.06f, 0.96f);
                holoMat = uiTheme != null ? uiTheme.HoloGoldCardMat : null;
            }
            else if (r.Rarity == Rarity.FourStar)
            {
                accent = ColViolet;
                bg = new Color(0.16f, 0.11f, 0.30f, 0.94f);
                holoMat = uiTheme != null ? uiTheme.HoloVioletCardMat : null;
            }
            else
            {
                accent = new Color(0.45f, 0.76f, 0.98f, 1f);
                bg = ColBgCard;
            }

            RectTransform card = CreatePanel("PullCard", parent, bg, size, withGoldFiligree: r.Rarity >= Rarity.FourStar);
            card.gameObject.AddComponent<UiHoverPulse>();
            SetAnchored(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), centerPos, size);

            // Apply 2.5D Iridescent Holographic Foil Shader onto 5* & 4* Pull Result Splash Cards!
            if (holoMat != null)
                card.GetComponent<Image>().material = holoMat;

            Image topBar = CreateImage("TopBar", card, null, accent);
            SetAnchored(topBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-12f, 5f));

            // Crisp row of Glowing Rarity Star-Gems (5 / 4 / 3 gleaming diamond pips — zero missing Unicode glyphs!)
            int starCount = r.Rarity == Rarity.FiveStar ? 5 : (r.Rarity == Rarity.FourStar ? 4 : 3);
            for (int s = 0; s < starCount; s++)
            {
                Image gem = CreateImage($"StarGem_{s}", card, _sprites.DiamondPip, accent);
                SetAnchored(gem.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f + s * 13f, -13f), new Vector2(12f, 12f));
            }

            string kindStr = r.Kind switch
            {
                PullItemKind.Character => "HERO",
                PullItemKind.Driftfruit => "DRIFTFRUIT",
                PullItemKind.MythicEssence => "ESSENCE",
                _ => "SCROLL"
            };
            TextMeshProUGUI kindTxt = CreateTmp("Kind", card, kindStr, 11.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineRight);
            SetAnchored(kindTxt.rectTransform, new Vector2(0.38f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -9f), new Vector2(0f, 22f));

            // Center Artwork Medallion: Real Hero Bust Portrait OR Bespoke Painted Driftfruit / Scroll Relic Icon!
            Sprite artSprite = null;
            if (r.Kind == PullItemKind.Character)
            {
                CharacterDefinitionSO hDef = ResolveStoryCharacterById(r.ItemId);
                if (hDef != null) artSprite = hDef.PortraitSprite;
            }
            if (artSprite == null && uiTheme != null)
                artSprite = uiTheme.ResolveRelicIcon(r.ItemId);

            float artSz = Mathf.Min(size.x - 42f, size.y * 0.44f);
            if (artSprite != null)
            {
                RectTransform artFrame = CreatePanel("ArtFrame", card, new Color(0.04f, 0.07f, 0.15f, 0.88f), new Vector2(artSz + 6f, artSz + 6f), withGoldFiligree: r.Rarity >= Rarity.FourStar);
                SetAnchored(artFrame, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -33f), new Vector2(artSz + 6f, artSz + 6f));
                Image artImg = CreateImage("ArtImg", artFrame, artSprite, Color.white);
                artImg.preserveAspect = true;
                SetAnchored(artImg.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
                if (holoMat != null && r.Rarity == Rarity.FiveStar)
                {
                    // Ultra-delicate prismatic glaze so 5* portraits stay 100% vivid & razor-crisp!
                    Image foilOverlay = CreateImage("HoloOverlay", artFrame, null, new Color(1f, 0.96f, 0.85f, 0.06f));
                    foilOverlay.material = holoMat;
                    StretchFull(foilOverlay.rectTransform);
                }
            }

            TextMeshProUGUI nameTxt = CreateTmp("ItemName", card, r.DisplayName ?? r.ItemId, 15.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 11.5f);
            nameTxt.maxVisibleLines = 2;
            SetAnchored(nameTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 41f), new Vector2(-16f, 34f));

            string badgeText = r.IsDoubleMiracleBonus
                ? "DOUBLE MIRACLE!!"
                : (r.IsNew ? "NEW UNLOCK!" : (r.Kind == PullItemKind.Character ? $"+1 IMPRINT (+{r.BonusTokensGranted} TKN)" : "+1 RESONANCE TKN"));
            Color badgeBgCol = r.IsDoubleMiracleBonus
                ? ColGold
                : (r.IsNew ? ColEmerald : new Color(0.12f, 0.18f, 0.30f, 0.94f));
            Color badgeTxtCol = (r.IsDoubleMiracleBonus || r.IsNew) ? Color.black : ColTextSoft;

            RectTransform badge = CreatePanel("Badge", card, badgeBgCol, new Vector2(size.x - 20f, 26f));
            SetAnchored(badge, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(size.x - 20f, 26f));
            TextMeshProUGUI bTxt = CreateTmp("BadgeTxt", badge, badgeText, 12f, FontStyles.Bold, badgeTxtCol, TextAlignmentOptions.Center, autoSizeMin: 9.5f);
            StretchFull(bTxt.rectTransform);
        }

        // ==================== UI Factory Helpers ====================
        private Button CreateHubNavCard(
            string name,
            RectTransform parent,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color accentColor,
            string title,
            string subtitle,
            out TextMeshProUGUI subtitleOut,
            Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            RectTransform rt = btn.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), anchoredPos, size);

            Image leftBar = CreateImage("LeftBar", rt, null, accentColor);
            SetAnchored(leftBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(6f, -18f));

            TextMeshProUGUI tTxt = CreateTmp("Title", rt, title, 21f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 16f);
            SetAnchored(tTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(-34f, 30f));

            subtitleOut = CreateTmp("Sub", rt, subtitle, 13f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
            SetAnchored(subtitleOut.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(22f, 14f), new Vector2(-30f, 22f));

            return btn;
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
