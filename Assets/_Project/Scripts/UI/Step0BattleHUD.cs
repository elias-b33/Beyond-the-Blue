using System;
using System.Collections.Generic;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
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
    /// <summary>
    /// Phase 4 Honkai: Star Rail Curved Radial Battle HUD & Combat Juice Controller:
    /// - Borderless curved radial command cluster (bottom-right) with 4 sculpted circular medallions,
    ///   curved SP diamond arc with live spend/gain pulse, slanted [SHIFT] TEMPER overdrive pill,
    ///   slim 420x44 floating skill preview ribbon, and direct hover-to-aim camera integration
    /// - Borderless floating Boss HUD (~74px height) with tapered scrim, elemental weakness vector chips,
    ///   3 glowing Hex Veil crystals, 7px ivory Guard bar kissing a 16px slanted crimson HP bar,
    ///   floating status chips, and high contextual callout ribbon (uncovering the Meridian Gate Keystone)
    /// - Slanted HSR Turn Rail with transparent mini-busts and +14px active jut
    /// - Pop-out cutout Party Strip (172x90) with +10px hero busts and 54px Radial360 Burst medallions
    /// - Typed AAA floating damage popups (CRIT 38pt starburst overshoot + ballistic arc, element-tinted
    ///   normal, muted icy-blue PHASED) and non-blocking 0.85s kinetic Veil Shatter / Weakness Break banner
    /// </summary>
    public class Step0BattleHUD : MonoBehaviour
    {
        [SerializeField] private CombatStateMachine battle;
        [SerializeField] private BannerDefinitionSO testBanner;
        [SerializeField] private UiThemeAssets uiTheme;

        // Phase 4 Celestial HSR Frosted-Glass Palette (high contrast over sunlit Sky Arena)
        private static readonly Color ColBgDark = new Color(0.04f, 0.08f, 0.16f, 0.82f);
        private static readonly Color ColBgCard = new Color(0.06f, 0.12f, 0.22f, 0.86f);
        private static readonly Color ColBgCardActive = new Color(0.11f, 0.23f, 0.42f, 0.92f);
        private static readonly Color ColBgDisabled = new Color(0.05f, 0.08f, 0.14f, 0.72f);
        private static readonly Color ColGlassStrip = new Color(0.04f, 0.09f, 0.18f, 0.76f);
        private static readonly Color ColGlassStripActive = new Color(0.11f, 0.22f, 0.40f, 0.90f);
        private static readonly Color ColTextIce = new Color(0.90f, 0.95f, 1.00f, 1f);
        private static readonly Color ColTextSoft = new Color(0.74f, 0.84f, 0.95f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.82f, 0.24f, 1f);
        private static readonly Color ColAntiqueGold = new Color(0.95f, 0.78f, 0.36f, 1f);
        private static readonly Color ColMolten = new Color(1.00f, 0.54f, 0.16f, 1f);
        private static readonly Color ColCoralWarn = new Color(1.00f, 0.52f, 0.48f, 1f);
        private static readonly Color ColCrimsonBar = new Color(0.90f, 0.20f, 0.25f, 1f);
        private static readonly Color ColIvoryGuard = new Color(0.95f, 0.97f, 1.00f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.90f, 0.56f, 1f);
        private static readonly Color ColVioletBright = new Color(0.78f, 0.58f, 1.00f, 1f);
        private static readonly Color ColPhasedIce = new Color(0.58f, 0.80f, 1.00f, 1f);
        private static readonly Color ColPipOff = new Color(0.20f, 0.28f, 0.40f, 0.88f);
        private static readonly Color32 ColOutlineNavy = new Color32(8, 12, 24, 245);

        private AnimeUiSprites _sprites;
        private readonly List<Texture2D> _localTextures = new List<Texture2D>();
        private readonly List<Sprite> _localSprites = new List<Sprite>();
        private Sprite _whiteSprite;
        private Sprite _taperedHScrimSprite;
        private Sprite _reloadIconSprite;

        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;
        private TMP_FontAsset _subheaderFont;
        private TMP_FontAsset _numericFont;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RectTransform _floatingLayer;
        private CombatStateMachine _subscribedBattle;

        private readonly List<string> _combatLog = new List<string>();
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();
        private readonly List<CombatUnitRuntime> _orderedQueue = new List<CombatUnitRuntime>();
        private readonly List<PullResult> _lastPullResults = new List<PullResult>();

        private GachaEngine _gachaEngine;
        private IEconomyService _economyService;
        private PlayerSaveData _saveData;
        private BannerPoolSnapshot _bannerSnapshot;
        private SkyHubController _hubController;
        private StoryDialogueOverlay _storyOverlay;
        private string _victoryRewardSummary;

        private int _hoveredSkillSlot;
        private float _bossDisplayedHpRatio = 1f;
        private float _bossTrailHpRatio = 1f;
        private CombatUnitRuntime _lastFocusedBoss;
        private bool _trackedBossWasPhased;
        private bool _trackedBossWasGuardBroken;
        private bool _gameplayHudVisible = true;

        // Top Borderless Floating Boss Bar
        private GameObject _bossHudRoot;
        private GameObject _bossWarningRoot;
        private TextMeshProUGUI _bossNameText;
        private TextMeshProUGUI _bossHpText;
        private TextMeshProUGUI _bossIntentText;
        private TextMeshProUGUI _bossWarningText;
        private Image _bossWarningBg;
        private Image _bossWarningRuleTop;
        private Image _bossHpFill;
        private Image _bossHpTrail;
        private Image _bossGuardFill;
        private Image _bossGuardPreview;
        private TextMeshProUGUI _phaseLabelText;
        private readonly List<Image> _phaseCrystals = new List<Image>();
        private readonly List<Image> _phaseCrystalGlows = new List<Image>();
        private readonly List<WeaknessChipWidget> _weaknessChips = new List<WeaknessChipWidget>();
        private readonly List<StatusChipWidget> _statusChips = new List<StatusChipWidget>();

        // Kinetic Break Banner (0.85s non-blocking upper-center)
        private GameObject _breakBannerRoot;
        private RectTransform _breakBannerRect;
        private CanvasGroup _breakBannerGroup;
        private Image _breakBannerRuleTop;
        private Image _breakBannerRuleBottom;
        private Image _breakBannerGlow;
        private Image _breakBannerStar;
        private TextMeshProUGUI _breakBannerText;
        private float _breakBannerTimer = -1f;
        private const float BreakBannerDuration = 0.85f;
        private float _lastVeilBannerTime = -10f;
        private float _lastGuardBannerTime = -10f;
        private Color _breakBannerAccent = ColGold;

        // Top-Left Slanted HSR Turn Rail
        private readonly List<TurnSlotWidget> _turnSlots = new List<TurnSlotWidget>();

        // Bottom-Left Pop-Out Cutout Party Strip
        private readonly List<PartyCardWidget> _partyCards = new List<PartyCardWidget>();

        // Bottom-Right HSR Curved Radial Command Cluster
        private GameObject _cornerScrimRoot;
        private GameObject _skillPreviewRoot;
        private Image _previewAccentBar;
        private TextMeshProUGUI _activeHeroLabel;
        private TextMeshProUGUI _previewTitleText;
        private TextMeshProUGUI _previewStatsText;
        private TextMeshProUGUI _previewDescText;
        private GameObject _commandRoot;
        private GameObject _waitingBannerRoot;
        private TextMeshProUGUI _waitingBannerText;
        private TextMeshProUGUI _spCountText;
        private readonly List<SpPipWidget> _spPips = new List<SpPipWidget>();
        private Button _temperButton;
        private Image _temperButtonBg;
        private Image _temperEdgeBar;
        private Image _temperBackGlow;
        private readonly Image[] _temperTierDiamonds = new Image[2];
        private TextMeshProUGUI _temperButtonText;
        private readonly SkillMedallionWidget[] _skillMedallions = new SkillMedallionWidget[4];

        // Cinematic Cut-In Overlay (hides gameplay HUD cleanly during 5-Star Ultimate!)
        private GameObject _gameplayHudGroup;
        private GameObject _cutInBannerRoot;
        private Image _cutInBannerAccent;
        private TextMeshProUGUI _cutInHeroLabel;
        private TextMeshProUGUI _cutInSkillLabel;

        // Modals & Overlays
        private GameObject _logPanel;
        private TextMeshProUGUI _logBodyText;
        private GameObject _fruitModal;
        private RectTransform _fruitModalContent;
        private GameObject _gachaModal;
        private TextMeshProUGUI _gachaHeaderInfo;
        private TextMeshProUGUI _gachaResultsText;
        private GameObject _endOverlayRoot;
        private TextMeshProUGUI _endTitleText;
        private TextMeshProUGUI _endSubtitleText;
        private TextMeshProUGUI _endRewardText;
        private GameObject _endHorizonBtnGo;

        private enum PopupKind
        {
            Normal,
            Crit,
            Phased,
            Callout
        }

        private class WeaknessChipWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Image Ring;
            public Image Icon;
            public ElementType Element;
        }

        private class StatusChipWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Image Accent;
            public TextMeshProUGUI Label;
        }

        private class TurnSlotWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Image FactionBar;
            public Image TopTrim;
            public Image PortraitGlow;
            public Image PortraitImg;
            public Image FallbackIcon;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI TagText;
            public TextMeshProUGUI AvText;
            public float TargetX;
            public float CurrentX;
            public float BaseY;
        }

        private class PartyCardWidget
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public Image AccentBar;
            public Image BustGlow;
            public Image PortraitImg;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI PathText;
            public Image HpFill;
            public TextMeshProUGUI HpText;
            public List<Image> MettlePips;
            public Image BurstHalo;
            public Image BurstSunburst;
            public Image BurstRadialFill;
            public Image BurstTrackRing;
            public Button BurstButton;
            public Image BurstButtonBg;
            public TextMeshProUGUI BurstButtonText;
            public float BaseX;
            public float TargetY;
            public float CurrentY;
        }

        private class SpPipWidget
        {
            public RectTransform Root;
            public Image Glow;
            public Image Pip;
        }

        private class SkillMedallionWidget
        {
            public RectTransform Root;
            public Button Button;
            public Image BackGlow;
            public Image BurstSunburst;
            public Image OuterRing;
            public Image InnerHaloRing;
            public Image RadialFillRing;
            public Image DiscBg;
            public Image IconImg;
            public Image KeycapBg;
            public TextMeshProUGUI KeycapText;
            public Image CostPillBg;
            public TextMeshProUGUI CostText;
            public TextMeshProUGUI TagText;
            public bool IsBurstSlot;
            public bool IsStyleSlot;
            public bool CanUse;
            public bool IsBurstReady;
        }

        private class FloatingPopup
        {
            public RectTransform Rect;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI EyebrowLabel;
            public Image StarburstImg;
            public Vector3 WorldPos;
            public Vector3 Velocity;
            public float Gravity;
            public float Age;
            public float Duration;
            public PopupKind Kind;
            public Color BaseColor;
        }

        public Canvas HudCanvas => _canvas;

        public void Configure(CombatStateMachine stateMachine, BannerDefinitionSO banner, UiThemeAssets theme = null)
        {
            battle = stateMachine;
            testBanner = banner;
            if (theme != null) uiTheme = theme;
            _bannerSnapshot = testBanner != null ? BannerSnapshotMapper.FromAsset(testBanner) : null;
            BindBattleEvents(battle);
            if (_canvas != null) RefreshAllWidgets();
        }

        public void SetCinematicCutInOverlay(bool active, string heroSubtitle = "", string skillTitle = "", Color? accentColor = null)
        {
            if (_gameplayHudGroup != null)
                _gameplayHudGroup.SetActive(!active && _gameplayHudVisible);
            if (active && _breakBannerRoot != null)
            {
                _breakBannerTimer = -1f;
                _breakBannerRoot.SetActive(false);
            }
            if (_cutInBannerRoot != null)
            {
                _cutInBannerRoot.SetActive(active && !string.IsNullOrEmpty(skillTitle));
                if (active)
                {
                    Color acc = accentColor ?? ColGold;
                    if (_cutInBannerAccent != null) _cutInBannerAccent.color = acc;
                    if (_cutInHeroLabel != null) { _cutInHeroLabel.text = heroSubtitle; _cutInHeroLabel.color = acc; }
                    if (_cutInSkillLabel != null) _cutInSkillLabel.text = skillTitle;
                }
            }
        }

        public void HideCutInBannerOnly()
        {
            if (_cutInBannerRoot != null)
                _cutInBannerRoot.SetActive(false);
        }

        public void SetAllGameplayHudVisible(bool visible)
        {
            _gameplayHudVisible = visible;
            if (_gameplayHudGroup != null)
                _gameplayHudGroup.SetActive(visible);
            if (!visible)
            {
                _victoryRewardSummary = "";
                _breakBannerTimer = -1f;
                if (_breakBannerRoot != null) _breakBannerRoot.SetActive(false);
                if (_cutInBannerRoot != null) _cutInBannerRoot.SetActive(false);
                if (_fruitModal != null) _fruitModal.SetActive(false);
                if (_gachaModal != null) _gachaModal.SetActive(false);
                if (_endOverlayRoot != null) _endOverlayRoot.SetActive(false);
                ClearFloatingPopups();
            }
        }

        public void TriggerKineticBreakBanner(string title, Color accentColor)
        {
            if (_breakBannerRoot == null || _breakBannerText == null || !_gameplayHudVisible) return;
            _breakBannerAccent = accentColor;
            _breakBannerText.text = title;
            if (_breakBannerRuleTop != null) _breakBannerRuleTop.color = accentColor;
            if (_breakBannerRuleBottom != null) _breakBannerRuleBottom.color = accentColor;
            if (_breakBannerGlow != null) _breakBannerGlow.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.42f);
            if (_breakBannerStar != null) _breakBannerStar.color = Color.Lerp(accentColor, Color.white, 0.35f);
            _breakBannerTimer = 0f;
            _breakBannerRoot.SetActive(true);
            ApplyKineticBannerFrame(0f);
        }

        private void ClearFloatingPopups()
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                if (_popups[i].Rect != null)
                {
                    if (Application.isPlaying) Destroy(_popups[i].Rect.gameObject);
                    else DestroyImmediate(_popups[i].Rect.gameObject);
                }
            }
            _popups.Clear();
        }

        public void SetHubController(SkyHubController hub)
        {
            _hubController = hub;
            if (_hubController != null && _hubController.SaveData != null)
                SyncExternalSaveData(_hubController.SaveData, _hubController.EconomyService);
        }

        public void SyncExternalSaveData(PlayerSaveData save, IEconomyService econ)
        {
            if (save != null) _saveData = save;
            if (econ != null) _economyService = econ;
        }

        public void SetVictoryRewardSummary(string summary)
        {
            _victoryRewardSummary = summary;
            if (_endRewardText != null && _endOverlayRoot != null && _endOverlayRoot.activeSelf)
            {
                _endRewardText.text = summary ?? "";
                _endRewardText.gameObject.SetActive(!string.IsNullOrEmpty(summary));
            }
        }

        /// <summary>
        /// Allows headless/batchmode screenshot verification to initialize & refresh HUD cleanly in Editor.
        /// </summary>
        public void InitializeForPreviewCapture()
        {
            if (_canvas == null)
            {
                if (battle == null) battle = FindAnyObjectByType<CombatStateMachine>();
                if (_gachaEngine == null) _gachaEngine = new GachaEngine();
                if (_economyService == null) _economyService = new JsonLocalEconomyService();
                if (_saveData == null) _saveData = _economyService.Load();
                if (testBanner != null && _bannerSnapshot == null)
                    _bannerSnapshot = BannerSnapshotMapper.FromAsset(testBanner);
                BuildHudHierarchy();
            }
            RefreshAllWidgets();
            Canvas.ForceUpdateCanvases();
        }

        private void Awake()
        {
            _gachaEngine = new GachaEngine();
            _economyService = new JsonLocalEconomyService();
            _saveData = _economyService.Load();

            if (battle == null)
                battle = FindAnyObjectByType<CombatStateMachine>();
            _storyOverlay = GetComponent<StoryDialogueOverlay>();
            if (_storyOverlay == null) _storyOverlay = FindAnyObjectByType<StoryDialogueOverlay>();

            BindBattleEvents(battle);
        }

        private void Start()
        {
            if (testBanner != null)
                _bannerSnapshot = BannerSnapshotMapper.FromAsset(testBanner);

            EnsureEventSystem();
            BuildHudHierarchy();
            if (_logBodyText != null && _combatLog.Count > 0)
                _logBodyText.text = string.Join("\n", _combatLog);
            RefreshAllWidgets();
        }

        private void OnDestroy()
        {
            BindBattleEvents(null);
            ClearFloatingPopups();
            if (_canvas != null)
            {
                if (Application.isPlaying) Destroy(_canvas.gameObject);
                else DestroyImmediate(_canvas.gameObject);
                _canvas = null;
            }
            _sprites?.Dispose();
            _sprites = null;
            DisposeLocalSprites();
        }

        private void BindBattleEvents(CombatStateMachine target)
        {
            if (_subscribedBattle == target) return;

            if (_subscribedBattle != null)
            {
                _subscribedBattle.OnBattleStateChanged -= HandleBattleChanged;
                _subscribedBattle.OnLogMessage -= HandleLog;
                _subscribedBattle.OnFloatingText -= HandleFloatingText;
                _subscribedBattle.OnBattleEnded -= HandleBattleEnded;
            }

            _subscribedBattle = target;
            if (_subscribedBattle != null)
            {
                _subscribedBattle.OnBattleStateChanged += HandleBattleChanged;
                _subscribedBattle.OnLogMessage += HandleLog;
                _subscribedBattle.OnFloatingText += HandleFloatingText;
                _subscribedBattle.OnBattleEnded += HandleBattleEnded;
            }
        }

        private void Update()
        {
            HandleHotkeys();
            UpdateAnimatedVisuals();
            UpdateFloatingPopups();
        }

        private bool IsModalBlockingCombatInput()
        {
            return (_fruitModal != null && _fruitModal.activeSelf)
                || (_gachaModal != null && _gachaModal.activeSelf)
                || (_endOverlayRoot != null && _endOverlayRoot.activeSelf)
                || (_storyOverlay != null && _storyOverlay.IsPlaying);
        }

        private void HandleHotkeys()
        {
            if (battle == null) return;
            if (_hubController != null && _hubController.IsHubBlockingBattleInput) return;

            bool pressedF = false, pressedG = false, pressedL = false, pressedH = false;
            bool pressed1 = false, pressed2 = false, pressed3 = false, pressed4 = false, pressedShift = false;
            bool pressedQ = false, pressedE = false, pressedR = false, pressedT = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                pressedF = kb.fKey.wasPressedThisFrame;
                pressedG = kb.gKey.wasPressedThisFrame;
                pressedL = kb.lKey.wasPressedThisFrame;
                pressedH = kb.hKey.wasPressedThisFrame;
                pressed1 = kb.digit1Key.wasPressedThisFrame;
                pressed2 = kb.digit2Key.wasPressedThisFrame;
                pressed3 = kb.digit3Key.wasPressedThisFrame;
                pressed4 = kb.digit4Key.wasPressedThisFrame;
                pressedShift = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
                pressedQ = kb.qKey.wasPressedThisFrame;
                pressedE = kb.eKey.wasPressedThisFrame;
                pressedR = kb.rKey.wasPressedThisFrame;
                pressedT = kb.tKey.wasPressedThisFrame;
            }
#else
            pressedF = Input.GetKeyDown(KeyCode.F);
            pressedG = Input.GetKeyDown(KeyCode.G);
            pressedL = Input.GetKeyDown(KeyCode.L);
            pressedH = Input.GetKeyDown(KeyCode.H);
            pressed1 = Input.GetKeyDown(KeyCode.Alpha1);
            pressed2 = Input.GetKeyDown(KeyCode.Alpha2);
            pressed3 = Input.GetKeyDown(KeyCode.Alpha3);
            pressed4 = Input.GetKeyDown(KeyCode.Alpha4);
            pressedShift = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            pressedQ = Input.GetKeyDown(KeyCode.Q);
            pressedE = Input.GetKeyDown(KeyCode.E);
            pressedR = Input.GetKeyDown(KeyCode.R);
            pressedT = Input.GetKeyDown(KeyCode.T);
#endif

            bool isCinematicBurst = battle.CurrentState == BattleState.ExecutingBurstInterrupt;
            bool isBattleOver = battle.CurrentState == BattleState.Victory || battle.CurrentState == BattleState.Defeat;
            if (isCinematicBurst) return;

            if (_storyOverlay != null && _storyOverlay.IsPlaying) return;

            if (!isBattleOver)
            {
                if (pressedH && _hubController != null)
                {
                    if (_hubController.ShouldReturnToOverworld) _hubController.ReturnToOverworldAfterBattle(false);
                    else _hubController.EnterSanctuaryHome();
                    return;
                }
                if (pressedF) { ToggleFruitModal(); return; }
                if (pressedG)
                {
                    if (_hubController != null) { _hubController.OpenHorizonGate(); return; }
                    ToggleGachaModal();
                    return;
                }
                if (pressedL && _logPanel != null) _logPanel.SetActive(!_logPanel.activeSelf);
            }

            if (IsModalBlockingCombatInput()) return;

            if (pressed1) battle.SubmitPlayerSkill(1);
            if (pressed2) battle.SubmitPlayerSkill(2);
            if (pressed3) battle.SubmitPlayerSkill(3);
            if (pressed4) battle.SubmitPlayerSkill(4);
            if (pressedShift) battle.CycleTemperTier();

            if (pressedQ && battle.PlayerUnits.Count > 0) battle.TryEnqueueBurst(battle.PlayerUnits[0]);
            if (pressedE && battle.PlayerUnits.Count > 1) battle.TryEnqueueBurst(battle.PlayerUnits[1]);
            if (pressedR && battle.PlayerUnits.Count > 2) battle.TryEnqueueBurst(battle.PlayerUnits[2]);
            if (pressedT && battle.PlayerUnits.Count > 3) battle.TryEnqueueBurst(battle.PlayerUnits[3]);
        }

        private void HandleBattleChanged()
        {
            if (battle != null && battle.CurrentState != BattleState.AwaitPlayerInput)
                _hoveredSkillSlot = 0;
            RefreshAllWidgets();
        }

        private void HandleBattleEnded(bool won)
        {
            if (_endOverlayRoot == null) return;
            _endOverlayRoot.SetActive(true);
            _endTitleText.text = won ? "VICTORY — SKY ARENA CLEARED!" : "DEFEAT — REGROUP & RETRY";
            _endTitleText.color = won ? ColGold : ColCoralWarn;
            _endSubtitleText.text = won
                ? "Warden Veyr's Rift-Mist Veil was shattered! Spend your Gems at the 3D Horizon Gate!"
                : "Tip: Press [SHIFT] Temper on Soraia Kael to shatter the Boss's Phase Veil and Guard.";
            if (_endRewardText != null)
            {
                bool showReward = won && !string.IsNullOrEmpty(_victoryRewardSummary);
                _endRewardText.text = showReward ? _victoryRewardSummary : "";
                _endRewardText.gameObject.SetActive(showReward);
            }
            if (_endHorizonBtnGo != null)
                _endHorizonBtnGo.SetActive(_hubController != null);
        }

        private void HandleLog(string msg)
        {
            _combatLog.Add(msg);
            if (_combatLog.Count > 8) _combatLog.RemoveAt(0);
            if (_logBodyText != null)
                _logBodyText.text = string.Join("\n", _combatLog);
        }

        // ==================== Section 4: AAA Typed Floating Damage Numbers & Kinetic Break Banner ====================
        private void HandleFloatingText(CombatUnitRuntime unit, string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;

            string upper = text.ToUpperInvariant();
            float now = Time.unscaledTime;

            // Detect real Veil Shatter / Weakness Break events fired on impact by DamageEffectSO
            bool isVeilShatter = upper.Contains("SOLIDIFIED");
            bool isGuardBreak = upper.Contains("GUARD BROKEN");
            if (isVeilShatter)
            {
                _lastVeilBannerTime = now;
                if (now - _lastGuardBannerTime < 0.12f)
                    TriggerKineticBreakBanner("VEIL SHATTERED  •  WEAKNESS BREAK!", ColGold);
                else
                    TriggerKineticBreakBanner("VEIL SHATTERED  •  SOLIDIFIED +20%", ColGold);
            }
            else if (isGuardBreak)
            {
                _lastGuardBannerTime = now;
                if (now - _lastVeilBannerTime < 0.12f)
                    TriggerKineticBreakBanner("VEIL SHATTERED  •  WEAKNESS BREAK!", ColGold);
                else
                    TriggerKineticBreakBanner("WEAKNESS BREAK  •  DELAYED +25%", ColMolten);
            }

            if (_floatingLayer == null || _canvasRect == null) return;

            PopupKind kind = ClassifyPopup(upper);
            Vector3 basePos = unit != null && unit.InstanceRoot != null
                ? unit.InstanceRoot.transform.position + Vector3.up * 2.05f
                : Vector3.up * 2f;

            // Scatter slightly horizontally so multi-hit numbers never stack on the same pixel
            float sideSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector3 worldPos = basePos + new Vector3(
                UnityEngine.Random.Range(-0.32f, 0.32f),
                kind == PopupKind.Callout ? 0.42f : UnityEngine.Random.Range(-0.10f, 0.24f),
                UnityEngine.Random.Range(-0.16f, 0.16f));

            var go = new GameObject($"Popup_{kind}", typeof(RectTransform));
            go.transform.SetParent(_floatingLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = kind == PopupKind.Crit ? new Vector2(360f, 74f) : new Vector2(340f, 52f);

            Image starburst = null;
            TextMeshProUGUI eyebrow = null;
            string formattedText = text;
            float fontSize = 26f;
            Color finalColor = color;
            TMP_FontAsset chosenFont = _numericFont != null ? _numericFont : _font;
            float duration = 1.25f;
            Vector3 velocity;
            float gravity;

            if (kind == PopupKind.Crit)
            {
                // CRIT: 38pt bold gold-white Rajdhani + CritStarburstIcon flash + ballistic scatter
                starburst = CreateImage("CritStarburst", rt, AnimeUiSprites.CritStarburstIcon, new Color(1.0f, 0.88f, 0.36f, 0.94f));
                SetAnchored(starburst.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));

                eyebrow = CreateTmp("CritEyebrow", rt, "CRIT", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, fontOverride: _subheaderFont);
                eyebrow.outlineWidth = 0.26f;
                eyebrow.outlineColor = ColOutlineNavy;
                SetAnchored(eyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(140f, 18f));

                formattedText = FormatCritNumber(text);
                fontSize = 38f;
                finalColor = new Color(1.00f, 0.94f, 0.62f, 1f);
                duration = 1.38f;
                velocity = new Vector3(sideSign * UnityEngine.Random.Range(0.45f, 0.92f), UnityEngine.Random.Range(1.85f, 2.30f), 0f);
                gravity = -3.4f;
            }
            else if (kind == PopupKind.Phased)
            {
                // PHASED: muted icy-blue 22pt ("240  BLOCKED -80%")
                formattedText = FormatPhasedText(text);
                fontSize = 22f;
                finalColor = ColPhasedIce;
                duration = 1.20f;
                velocity = new Vector3(sideSign * UnityEngine.Random.Range(0.14f, 0.32f), 1.05f, 0f);
                gravity = -0.9f;
            }
            else if (kind == PopupKind.Callout)
            {
                fontSize = 23f;
                chosenFont = _subheaderFont != null ? _subheaderFont : _font;
                duration = 1.25f;
                velocity = new Vector3(0f, 1.15f, 0f);
                gravity = -0.5f;
            }
            else
            {
                // Normal damage: element-tinted crisp 26pt bold Rajdhani + dark outline + light parabolic arc
                formattedText = FormatNumericIfPureInt(text);
                fontSize = 26f;
                if (IsNearWhite(color))
                {
                    ElementType elem = ResolveActiveAttackElement();
                    finalColor = Color.Lerp(Color.white, GetElementColor(elem), 0.36f);
                }
                duration = 1.18f;
                velocity = new Vector3(sideSign * UnityEngine.Random.Range(0.26f, 0.62f), UnityEngine.Random.Range(1.45f, 1.85f), 0f);
                gravity = -2.4f;
            }

            var lbl = CreateTmp("Value", rt, formattedText, fontSize, FontStyles.Bold, finalColor, TextAlignmentOptions.Center, autoSizeMin: 16f, fontOverride: chosenFont);
            lbl.outlineWidth = kind == PopupKind.Crit ? 0.28f : 0.24f;
            lbl.outlineColor = ColOutlineNavy;
            SetAnchored(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                kind == PopupKind.Crit ? new Vector2(0f, -6f) : Vector2.zero, Vector2.zero);

            PositionPopupOnScreen(rt, worldPos);
            _popups.Add(new FloatingPopup
            {
                Rect = rt,
                Label = lbl,
                EyebrowLabel = eyebrow,
                StarburstImg = starburst,
                WorldPos = worldPos,
                Velocity = velocity,
                Gravity = gravity,
                Age = 0f,
                Duration = duration,
                Kind = kind,
                BaseColor = finalColor
            });
        }

        private static PopupKind ClassifyPopup(string upper)
        {
            if (upper.Contains("CRIT")) return PopupKind.Crit;
            if (upper.Contains("PHASED")) return PopupKind.Phased;
            if (upper.Contains("SOLIDIFIED") || upper.Contains("GUARD BROKEN") || upper.Contains("SOVEREIGN") || upper.Contains("AMBUSH") || upper.Contains("BACKLASH"))
                return PopupKind.Callout;
            return PopupKind.Normal;
        }

        private static string FormatCritNumber(string raw)
        {
            string digits = raw.Replace("CRIT", "").Replace("crit", "").Replace("!", "").Trim();
            if (int.TryParse(digits, out int val))
                return $"{val:N0}!";
            return string.IsNullOrEmpty(digits) ? raw : $"{digits}!";
        }

        private static string FormatPhasedText(string raw)
        {
            int l = raw.IndexOf('(');
            int r = raw.IndexOf(')');
            if (l >= 0 && r > l)
            {
                string inner = raw.Substring(l + 1, r - l - 1).Trim();
                if (int.TryParse(inner, out int dmg))
                    return $"{dmg:N0}  BLOCKED -80%";
            }
            return $"{raw}  (-80%)";
        }

        private static string FormatNumericIfPureInt(string raw)
        {
            if (int.TryParse(raw.Trim(), out int val))
                return $"{val:N0}";
            return raw;
        }

        private static bool IsNearWhite(Color c)
        {
            return c.r > 0.92f && c.g > 0.92f && c.b > 0.92f;
        }

        private ElementType ResolveActiveAttackElement()
        {
            if (battle == null || battle.ActiveUnit == null || battle.ActiveUnit.CharacterDef == null)
                return ElementType.Iron;
            return battle.ActiveUnit.CharacterDef.NativeElement;
        }

        private void PositionPopupOnScreen(RectTransform rt, Vector3 worldPos)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                rt.gameObject.SetActive(false);
                return;
            }
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            bool visible = sp.z > 0f;
            rt.gameObject.SetActive(visible);
            Camera uiCam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, uiCam, out Vector2 local))
                rt.anchoredPosition = local;
        }

        private void UpdateFloatingPopups()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = _popups[i];
                p.Age += dt;
                if (p.Age >= p.Duration || p.Rect == null)
                {
                    if (p.Rect != null) Destroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }

                // Ballistic parabolic motion with gentle air damping
                p.Velocity.y += p.Gravity * dt;
                p.Velocity.x *= Mathf.Exp(-1.6f * dt);
                p.WorldPos += p.Velocity * dt;

                float norm = p.Age / p.Duration;
                float scale;
                if (p.Kind == PopupKind.Crit)
                {
                    // Punchy HSR CRIT overshoot: 0.40 -> 1.45 -> 1.05 in 0.12s!
                    if (p.Age < 0.065f)
                        scale = Mathf.Lerp(0.40f, 1.45f, p.Age / 0.065f);
                    else if (p.Age < 0.12f)
                        scale = Mathf.Lerp(1.45f, 1.05f, (p.Age - 0.065f) / 0.055f);
                    else
                        scale = Mathf.Lerp(1.05f, 0.96f, Mathf.Clamp01((p.Age - 0.12f) / (p.Duration - 0.12f)));

                    if (p.StarburstImg != null)
                    {
                        float burstNorm = Mathf.Clamp01(p.Age / 0.36f);
                        float burstScale = Mathf.Lerp(0.45f, 1.45f, 1f - Mathf.Pow(1f - burstNorm, 2f));
                        p.StarburstImg.rectTransform.localScale = Vector3.one * burstScale;
                        p.StarburstImg.rectTransform.Rotate(0f, 0f, -140f * dt);
                        Color sc = p.StarburstImg.color;
                        sc.a = Mathf.Lerp(0.95f, 0f, burstNorm * burstNorm);
                        p.StarburstImg.color = sc;
                    }
                }
                else
                {
                    scale = norm < 0.12f
                        ? Mathf.Lerp(0.65f, 1.16f, norm / 0.12f)
                        : Mathf.Lerp(1.16f, 0.95f, (norm - 0.12f) / 0.88f);
                }

                p.Rect.localScale = Vector3.one * scale;

                float alpha = norm > 0.66f ? Mathf.Lerp(1f, 0f, (norm - 0.66f) / 0.34f) : 1f;
                Color c = p.BaseColor;
                c.a = alpha;
                p.Label.color = c;
                if (p.EyebrowLabel != null)
                {
                    Color ec = ColGold;
                    ec.a = alpha;
                    p.EyebrowLabel.color = ec;
                }

                PositionPopupOnScreen(p.Rect, p.WorldPos);
            }
        }

        private CombatUnitRuntime GetFocusedBoss()
        {
            if (battle == null) return null;
            if (battle.SelectedEnemyTarget != null) return battle.SelectedEnemyTarget;
            return battle.EnemyUnits != null && battle.EnemyUnits.Count > 0 ? battle.EnemyUnits[0] : null;
        }

        private void UpdateAnimatedVisuals()
        {
            if (battle == null || _canvas == null) return;
            float dt = Time.unscaledDeltaTime;
            float tNow = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(tNow * 6.5f);

            // 1. Kinetic Break Banner 0.85s animation
            if (_breakBannerTimer >= 0f && _breakBannerRoot != null)
            {
                _breakBannerTimer += dt;
                if (_breakBannerTimer >= BreakBannerDuration)
                {
                    _breakBannerTimer = -1f;
                    _breakBannerRoot.SetActive(false);
                }
                else
                {
                    ApplyKineticBannerFrame(_breakBannerTimer);
                }
            }

            // 2. Boss HP smooth fill + white damage-drain ghost
            CombatUnitRuntime boss = GetFocusedBoss();
            if (boss != null && _bossHpFill != null)
            {
                float targetHp = (float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP);
                _bossDisplayedHpRatio = Mathf.Lerp(_bossDisplayedHpRatio, targetHp, 1f - Mathf.Exp(-10f * dt));
                _bossTrailHpRatio = Mathf.Lerp(_bossTrailHpRatio, targetHp, 1f - Mathf.Exp(-3.2f * dt));
                SetFilledBar(_bossHpFill, _bossDisplayedHpRatio);
                SetFilledBar(_bossHpTrail, Mathf.Max(_bossDisplayedHpRatio, _bossTrailHpRatio));
            }

            // 3. Smooth Turn Rail +14px active jut & Party Card active lift
            float slideLerp = 1f - Mathf.Exp(-14f * dt);
            for (int i = 0; i < _turnSlots.Count; i++)
            {
                TurnSlotWidget w = _turnSlots[i];
                if (!w.Root.activeSelf) continue;
                w.CurrentX = Mathf.Lerp(w.CurrentX, w.TargetX, slideLerp);
                w.Rect.anchoredPosition = new Vector2(w.CurrentX, w.BaseY);
            }

            for (int i = 0; i < _partyCards.Count; i++)
            {
                PartyCardWidget c = _partyCards[i];
                if (!c.Root.activeSelf) continue;
                c.CurrentY = Mathf.Lerp(c.CurrentY, c.TargetY, slideLerp);
                c.Rect.anchoredPosition = new Vector2(c.BaseX, c.CurrentY);
            }

            CombatUnitRuntime active = battle.ActiveUnit;
            bool isPlayerTurn = battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;
            SkillDefinitionSO previewSkill = isPlayerTurn ? ResolvePreviewSkill(active) : null;
            SkillImpactPreview pv = (isPlayerTurn && boss != null && boss.IsAlive && previewSkill != null)
                ? CombatMath.PreviewSkillImpact(active, previewSkill, boss, battle.PendingTemperTier)
                : default;

            // 4. Boss Veil crystals + weakness match highlight + Guard preview pulse
            if (boss != null)
            {
                for (int i = 0; i < _phaseCrystals.Count; i++)
                {
                    bool intact = i < boss.PhaseStacks && boss.IsPhased;
                    bool willStrip = isPlayerTurn && intact && i >= (boss.PhaseStacks - pv.PhaseStacksStripped);
                    if (willStrip)
                    {
                        _phaseCrystals[i].color = Color.Lerp(ColGold, Color.white, pulse);
                        _phaseCrystalGlows[i].color = new Color(1f, 0.82f, 0.25f, Mathf.Lerp(0.32f, 0.72f, pulse));
                    }
                    else if (intact)
                    {
                        _phaseCrystals[i].color = ColSkyCyan;
                        _phaseCrystalGlows[i].color = new Color(0.30f, 0.88f, 1f, 0.28f + 0.14f * pulse);
                    }
                    else
                    {
                        _phaseCrystals[i].color = ColPipOff;
                        _phaseCrystalGlows[i].color = Color.clear;
                    }
                }

                for (int i = 0; i < _weaknessChips.Count; i++)
                {
                    WeaknessChipWidget chip = _weaknessChips[i];
                    if (!chip.Root.activeSelf) continue;
                    bool matched = isPlayerTurn && pv.DealsDamage && pv.AttackElement != ElementType.None && chip.Element == pv.AttackElement;
                    chip.Rect.localScale = Vector3.one * (matched ? Mathf.Lerp(1.04f, 1.18f, pulse) : 1f);
                }
            }

            if (isPlayerTurn && boss != null && boss.IsAlive && previewSkill != null)
            {
                if (_bossGuardPreview != null && _bossGuardPreview.gameObject.activeSelf)
                {
                    Color gCol = pv.WillBreakGuard ? ColMolten : ColGold;
                    gCol.a = Mathf.Lerp(0.55f, 0.98f, pulse);
                    _bossGuardPreview.color = gCol;
                }

                // Temper Overdrive Pill recommended pulse when Boss is Phased & player has Mettle
                if (_temperButtonBg != null && boss.IsPhased && battle.PendingTemperTier == 0 && active.CurrentMettle > 0)
                {
                    _temperButtonBg.color = Color.Lerp(new Color(0.38f, 0.24f, 0.05f, 0.92f), ColGold, pulse * 0.80f);
                    _temperButtonText.color = Color.Lerp(Color.white, Color.black, pulse * 0.72f);
                    if (_temperBackGlow != null)
                        _temperBackGlow.color = new Color(1f, 0.72f, 0.18f, Mathf.Lerp(0.18f, 0.48f, pulse));
                }
            }

            // 5. Curved SP Diamond Row live spend / gain pulse!
            if (isPlayerTurn)
            {
                UpdateSpPipsVisual(previewSkill, pulse);
            }

            // 6. [4] BURST Medallion rotating CritStarburstIcon + RadialGlowHalo flare when 100% ready!
            SkillMedallionWidget burstMed = _skillMedallions[3];
            if (burstMed != null && _commandRoot != null && _commandRoot.activeSelf)
            {
                if (burstMed.IsBurstReady)
                {
                    if (burstMed.BurstSunburst != null)
                    {
                        burstMed.BurstSunburst.gameObject.SetActive(true);
                        burstMed.BurstSunburst.rectTransform.Rotate(0f, 0f, -52f * dt);
                        burstMed.BurstSunburst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.12f, pulse);
                        burstMed.BurstSunburst.color = Color.Lerp(ColGold, Color.white, pulse * 0.45f);
                    }
                    if (burstMed.BackGlow != null)
                        burstMed.BackGlow.color = new Color(1f, 0.80f, 0.24f, Mathf.Lerp(0.34f, 0.62f, pulse));
                    if (burstMed.RadialFillRing != null)
                        burstMed.RadialFillRing.color = Color.Lerp(ColGold, Color.white, pulse * 0.5f);
                }
                else
                {
                    if (burstMed.BurstSunburst != null) burstMed.BurstSunburst.gameObject.SetActive(false);
                }
            }

            // 7. Party Strip 54px Radial360 Ult Medallion sunburst flare when ready!
            bool battleOver = battle.CurrentState == BattleState.Victory || battle.CurrentState == BattleState.Defeat;
            for (int i = 0; i < _partyCards.Count && i < battle.PlayerUnits.Count; i++)
            {
                CombatUnitRuntime ally = battle.PlayerUnits[i];
                PartyCardWidget card = _partyCards[i];
                bool ready = ally.CanTriggerBurst && !battleOver;
                if (ready)
                {
                    card.BurstRadialFill.color = Color.Lerp(ColGold, Color.white, pulse * 0.55f);
                    if (card.BurstHalo != null)
                        card.BurstHalo.color = new Color(1f, 0.80f, 0.24f, Mathf.Lerp(0.30f, 0.62f, pulse));
                    if (card.BurstSunburst != null)
                    {
                        card.BurstSunburst.gameObject.SetActive(true);
                        card.BurstSunburst.rectTransform.Rotate(0f, 0f, -64f * dt);
                        card.BurstSunburst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.10f, pulse);
                    }
                }
                else
                {
                    if (card.BurstHalo != null) card.BurstHalo.color = Color.clear;
                    if (card.BurstSunburst != null) card.BurstSunburst.gameObject.SetActive(false);
                }
            }
        }

        private void ApplyKineticBannerFrame(float t)
        {
            if (_breakBannerRect == null || _breakBannerGroup == null) return;
            float xOffset;
            float scaleX;
            float scaleY;
            float alpha;

            if (t < 0.10f)
            {
                float u = t / 0.10f;
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                xOffset = Mathf.Lerp(-76f, 0f, ease);
                scaleX = Mathf.Lerp(1.24f, 1.0f, ease);
                scaleY = Mathf.Lerp(0.70f, 1.0f, ease);
                alpha = Mathf.Clamp01(u * 1.4f);
            }
            else if (t < 0.65f)
            {
                float u = (t - 0.10f) / 0.55f;
                xOffset = Mathf.Lerp(0f, 10f, u);
                scaleX = 1f;
                scaleY = 1f;
                alpha = 1f;
            }
            else
            {
                float u = Mathf.Clamp01((t - 0.65f) / 0.20f);
                float ease = u * u;
                xOffset = Mathf.Lerp(10f, 68f, ease);
                scaleX = Mathf.Lerp(1.0f, 1.08f, ease);
                scaleY = Mathf.Lerp(1.0f, 0.82f, ease);
                alpha = 1f - u;
            }

            _breakBannerRect.anchoredPosition = new Vector2(xOffset, -134f);
            _breakBannerRect.localScale = new Vector3(scaleX, scaleY, 1f);
            _breakBannerGroup.alpha = alpha;

            if (_breakBannerGlow != null)
            {
                float glowPulse = 0.28f + 0.26f * Mathf.Sin(t * 18f);
                _breakBannerGlow.color = new Color(_breakBannerAccent.r, _breakBannerAccent.g, _breakBannerAccent.b, glowPulse);
            }
            if (_breakBannerStar != null)
                _breakBannerStar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 140f);
        }

        private void UpdateSpPipsVisual(SkillDefinitionSO previewSkill, float pulse)
        {
            int sp = battle != null ? battle.SquadSP : 0;
            bool willGainSp = previewSkill != null && previewSkill.IsBasicAttack && sp < BattleConstants.MaxSquadSP;
            int spSpend = (previewSkill != null && !previewSkill.IsBasicAttack && !previewSkill.IsBurst)
                ? Mathf.Max(0, previewSkill.SpCost)
                : 0;

            for (int i = 0; i < _spPips.Count; i++)
            {
                SpPipWidget w = _spPips[i];
                bool filled = i < sp;
                bool willSpendThis = filled && spSpend > 0 && i >= (sp - spSpend);
                bool willGainThis = !filled && willGainSp && i == sp;

                if (willSpendThis)
                {
                    w.Pip.color = Color.Lerp(ColSkyCyan, ColGold, 0.35f + 0.65f * pulse);
                    w.Glow.color = new Color(1f, 0.84f, 0.28f, Mathf.Lerp(0.30f, 0.72f, pulse));
                    w.Root.localScale = Vector3.one * Mathf.Lerp(0.98f, 1.20f, pulse);
                }
                else if (willGainThis)
                {
                    w.Pip.color = Color.Lerp(ColPipOff, ColSkyCyan, 0.35f + 0.65f * pulse);
                    w.Glow.color = new Color(0.30f, 0.90f, 1f, Mathf.Lerp(0.18f, 0.62f, pulse));
                    w.Root.localScale = Vector3.one * Mathf.Lerp(0.94f, 1.16f, pulse);
                }
                else if (filled)
                {
                    w.Pip.color = ColSkyCyan;
                    w.Glow.color = new Color(0.30f, 0.88f, 1f, 0.34f);
                    w.Root.localScale = Vector3.one;
                }
                else
                {
                    w.Pip.color = ColPipOff;
                    w.Glow.color = Color.clear;
                    w.Root.localScale = Vector3.one * 0.88f;
                }
            }
        }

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
            if (oldMod != null)
            {
                oldMod.enabled = false;
                Destroy(oldMod);
            }
            InputSystemUIInputModule uiMod = es.GetComponent<InputSystemUIInputModule>();
            if (uiMod == null)
                uiMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (uiMod.actionsAsset == null)
                uiMod.AssignDefaultActions();
#else
            if (es.GetComponent<StandaloneInputModule>() == null)
                es.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildHudHierarchy()
        {
            if (_canvas != null) return;
            _sprites = new AnimeUiSprites();
            BuildLocalProceduralSprites();

            TMP_FontAsset fallbackFont = TMP_Settings.defaultFontAsset != null
                ? TMP_Settings.defaultFontAsset
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            _font = (uiTheme != null && uiTheme.BodyFont != null) ? uiTheme.BodyFont : fallbackFont;
            _displayFont = (uiTheme != null && uiTheme.DisplayFont != null) ? uiTheme.DisplayFont : _font;
            _subheaderFont = (uiTheme != null && uiTheme.SubheaderFont != null) ? uiTheme.SubheaderFont : (_font != null ? _font : _displayFont);
            _numericFont = (uiTheme != null && uiTheme.NumericFont != null) ? uiTheme.NumericFont : _font;

            var canvasGo = new GameObject("BeyondTheBlue_AnimeHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            // 1280x720 height-matched scaling preserves crisp SDF typography at 1280x720 and 1024x458!
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1.0f;

            _floatingLayer = CreateRect("FloatingPopups", _canvasRect);
            StretchFull(_floatingLayer);

            // Group all gameplay HUD panels so 5-Star Ultimate Cut-Ins & Sky Hub can hide them cleanly in 1 call!
            RectTransform gameplayGroup = CreateRect("GameplayHudGroup", _canvasRect);
            StretchFull(gameplayGroup);
            _gameplayHudGroup = gameplayGroup.gameObject;
            _gameplayHudGroup.SetActive(_gameplayHudVisible);

            BuildTopBossPanel(gameplayGroup);
            BuildKineticBreakBanner(gameplayGroup);
            BuildLeftTurnOrderPanel(gameplayGroup);
            BuildTopRightToolbarAndLog(gameplayGroup);
            BuildBottomLeftPartyPanel(gameplayGroup);
            BuildBottomRightCommandDeck(gameplayGroup);
            BuildCinematicCutInBanner();
            BuildFruitSwapperModal();
            BuildGachaModal();
            BuildBattleEndOverlay();
        }

        private void BuildCinematicCutInBanner()
        {
            RectTransform root = CreatePanel("UltimateCutInBanner", _canvasRect, new Color(0.04f, 0.07f, 0.16f, 0.88f), new Vector2(490f, 92f), withGoldFiligree: true);
            SetAnchored(root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 44f), new Vector2(490f, 92f));

            _cutInBannerAccent = CreateImage("CutInAccent", root, _whiteSprite, ColGold);
            AddSlant(_cutInBannerAccent.gameObject, 0.11f);
            SetAnchored(_cutInBannerAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(7f, -18f));

            Image topRule = CreateImage("CutInTopRule", root, _whiteSprite, ColGold);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-20f, 3f));

            _cutInHeroLabel = CreateTmp("CutInHero", root, "UNBITTEN DECREE  //  SORAIA KAEL", 14.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f, fontOverride: _subheaderFont);
            SetAnchored(_cutInHeroLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(-36f, 24f));

            _cutInSkillLabel = CreateTmp("CutInSkill", root, "DECREE: GATEBREAKER", 29f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 20f, fontOverride: _displayFont);
            _cutInSkillLabel.outlineWidth = 0.18f;
            _cutInSkillLabel.outlineColor = ColOutlineNavy;
            SetAnchored(_cutInSkillLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(-36f, 46f));

            _cutInBannerRoot = root.gameObject;
            _cutInBannerRoot.SetActive(false);
        }

        // ==================== Section 2: Borderless Floating Boss Bar (~74px height!) ====================
        private void BuildTopBossPanel(RectTransform parent)
        {
            RectTransform root = CreateRect("BossHudRoot", parent);
            AnchorTopCenter(root, new Vector2(0f, -6f));
            root.sizeDelta = new Vector2(480f, 76f);
            _bossHudRoot = root.gameObject;

            // Borderless horizontal tapered dark gradient scrim (alpha 0.72 center -> 0.0 edges)
            Image scrim = CreateImage("BossTaperedScrim", root, _taperedHScrimSprite, new Color(0.02f, 0.05f, 0.11f, 0.72f));
            AnchorTopCenter(scrim.rectTransform, new Vector2(0f, 4f));
            scrim.rectTransform.sizeDelta = new Vector2(600f, 84f);

            // Delicate top antique-gold hairline accent (fades out at left/right edges)
            Image topRule = CreateImage("BossTopHairline", root, _taperedHScrimSprite, new Color(ColAntiqueGold.r, ColAntiqueGold.g, ColAntiqueGold.b, 0.58f));
            AnchorTopCenter(topRule.rectTransform, new Vector2(0f, 0f));
            topRule.rectTransform.sizeDelta = new Vector2(476f, 1.5f);

            // Row 1 (y = -5): Boss Name (DisplayFont 20pt + dark-navy SDF outline) | Elemental Weakness Vector Chips | 3 Glowing Hex Veil Crystals
            _bossNameText = CreateTmp("BossName", root, "WARDEN VEYR", 20f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f, fontOverride: _displayFont);
            _bossNameText.outlineWidth = 0.24f;
            _bossNameText.outlineColor = ColOutlineNavy;
            SetAnchored(_bossNameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -5f), new Vector2(214f, 24f));

            // Elemental Weakness Vector Icon Chips (up to 4)
            for (int i = 0; i < 4; i++)
            {
                RectTransform chipRt = CreateRect($"WeakChip_{i}", root);
                SetAnchored(chipRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(238f + i * 25f, -17f), new Vector2(22f, 22f));

                Image chipBg = CreateImage("Bg", chipRt, _sprites.FilledCircle, new Color(0.06f, 0.10f, 0.19f, 0.90f));
                StretchFull(chipBg.rectTransform);

                Image chipRing = CreateImage("Ring", chipRt, _sprites.BurstRing, ColGold);
                StretchFull(chipRing.rectTransform);

                Image chipIcon = CreateImage("Icon", chipRt, AnimeUiSprites.IconElementIron, Color.white);
                chipIcon.preserveAspect = true;
                SetAnchored(chipIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13f, 13f));

                chipRt.gameObject.SetActive(false);
                _weaknessChips.Add(new WeaknessChipWidget
                {
                    Root = chipRt.gameObject,
                    Rect = chipRt,
                    Bg = chipBg,
                    Ring = chipRing,
                    Icon = chipIcon,
                    Element = ElementType.None
                });
            }

            // Veil Label + 3 Glowing Hex Veil Crystals (far right of Row 1)
            _phaseLabelText = CreateTmp("PhaseLabel", root, "VEIL", 11.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight, autoSizeMin: 9.5f, fontOverride: _numericFont);
            _phaseLabelText.outlineWidth = 0.22f;
            _phaseLabelText.outlineColor = ColOutlineNavy;
            SetAnchored(_phaseLabelText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -7f), new Vector2(74f, 20f));

            for (int i = 0; i < 3; i++)
            {
                float cx = -18f - i * 23f;
                Image glow = CreateImage($"VeilGlow_{i}", root, AnimeUiSprites.RadialGlowHalo, new Color(0.30f, 0.88f, 1f, 0.34f));
                SetAnchored(glow.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(cx, -17f), new Vector2(34f, 34f));
                _phaseCrystalGlows.Add(glow);

                Image crystal = CreateImage($"PhaseCrystal_{i}", root, _sprites.HexCrystal, ColPipOff);
                SetAnchored(crystal.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(cx, -17f), new Vector2(21f, 21f));
                _phaseCrystals.Add(crystal);
            }
            _phaseCrystals.Reverse();
            _phaseCrystalGlows.Reverse();

            // Middle Row: Razor-crisp 7px ivory Guard bar kissing a 16px slanted crimson HP bar (460px wide!)
            RectTransform guardTrack = CreateSlantedFilledTrack("BossGuardTrack", root, new Vector2(10f, -32f), new Vector2(460f, 7f), new Color(0.08f, 0.12f, 0.20f, 0.90f), 0.14f);
            _bossGuardFill = CreateSlantedFilledFill("GuardFill", guardTrack, ColIvoryGuard, 0.14f);
            _bossGuardPreview = CreateImage("GuardPreview", guardTrack, _whiteSprite, ColGold);
            AddSlant(_bossGuardPreview.gameObject, 0.14f);
            _bossGuardPreview.gameObject.SetActive(false);

            RectTransform hpTrack = CreateSlantedFilledTrack("BossHpTrack", root, new Vector2(10f, -41f), new Vector2(460f, 16f), new Color(0.14f, 0.06f, 0.10f, 0.92f), 0.14f);
            _bossHpTrail = CreateSlantedFilledFill("HpTrail", hpTrack, new Color(1f, 0.94f, 0.88f, 0.82f), 0.14f);
            _bossHpFill = CreateSlantedFilledFill("HpFill", hpTrack, ColCrimsonBar, 0.14f);

            Image hpSheen = CreateImage("HpSheen", hpTrack, _whiteSprite, new Color(1f, 1f, 1f, 0.18f));
            AddSlant(hpSheen.gameObject, 0.14f);
            SetAnchored(hpSheen.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));

            _bossHpText = CreateTmp("BossHpText", root, "11,500 / 11,500", 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineRight, autoSizeMin: 11f, fontOverride: _numericFont);
            _bossHpText.outlineWidth = 0.24f;
            _bossHpText.outlineColor = ColOutlineNavy;
            SetAnchored(_bossHpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -40f), new Vector2(452f, 18f));

            // Bottom Row (y = -60): Compact floating status chips on left + slim intent tag on right
            for (int i = 0; i < 4; i++)
            {
                RectTransform chip = CreateRect($"BossStatusChip_{i}", root);
                SetAnchored(chip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f + i * 94f, -60f), new Vector2(90f, 18f));

                Image bg = CreateImage("Bg", chip, _whiteSprite, new Color(0.06f, 0.12f, 0.22f, 0.86f));
                AddSlant(bg.gameObject, 0.12f);
                StretchFull(bg.rectTransform);

                Image edge = CreateImage("Edge", chip, _whiteSprite, ColSkyCyan);
                AddSlant(edge.gameObject, 0.12f);
                SetAnchored(edge.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(3f, 0f));

                TextMeshProUGUI lbl = CreateTmp("Label", chip, "ECHO MARK 2T", 10.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.5f, fontOverride: _numericFont);
                SetAnchored(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(3f, 0f), new Vector2(-10f, 0f));

                chip.gameObject.SetActive(false);
                _statusChips.Add(new StatusChipWidget { Root = chip.gameObject, Rect = chip, Bg = bg, Accent = edge, Label = lbl });
            }

            _bossIntentText = CreateTmp("BossIntent", root, "NEXT: Meridian Flood", 12.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineRight, autoSizeMin: 10f, fontOverride: _subheaderFont);
            _bossIntentText.outlineWidth = 0.22f;
            _bossIntentText.outlineColor = ColOutlineNavy;
            SetAnchored(_bossIntentText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -60f), new Vector2(180f, 18f));

            // Slim Contextual Callout Ribbon sitting high at y = -88px (uncovers golden Meridian Gate rings below!)
            RectTransform warnRect = CreateRect("BossWarningRibbon", parent);
            AnchorTopCenter(warnRect, new Vector2(0f, -88f));
            warnRect.sizeDelta = new Vector2(440f, 24f);
            _bossWarningRoot = warnRect.gameObject;

            _bossWarningBg = CreateImage("Bg", warnRect, _taperedHScrimSprite, new Color(0.68f, 0.12f, 0.16f, 0.90f));
            AddSlant(_bossWarningBg.gameObject, 0.14f);
            StretchFull(_bossWarningBg.rectTransform);

            _bossWarningRuleTop = CreateImage("TopRule", warnRect, _taperedHScrimSprite, ColGold);
            SetAnchored(_bossWarningRuleTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-40f, 1.5f));

            _bossWarningText = CreateTmp("WarningText", warnRect, "", 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 10.5f, fontOverride: _numericFont);
            _bossWarningText.outlineWidth = 0.20f;
            _bossWarningText.outlineColor = ColOutlineNavy;
            SetAnchored(_bossWarningText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -2f));
            warnRect.gameObject.SetActive(false);
        }

        private void BuildKineticBreakBanner(RectTransform parent)
        {
            var go = new GameObject("KineticBreakBanner", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            _breakBannerRect = go.GetComponent<RectTransform>();
            AnchorTopCenter(_breakBannerRect, new Vector2(0f, -134f));
            _breakBannerRect.sizeDelta = new Vector2(520f, 42f);

            _breakBannerGroup = go.GetComponent<CanvasGroup>();
            _breakBannerGroup.blocksRaycasts = false;
            _breakBannerGroup.interactable = false;

            Image bg = CreateImage("Bg", _breakBannerRect, _taperedHScrimSprite, new Color(0.03f, 0.06f, 0.14f, 0.88f));
            AddSlant(bg.gameObject, 0.16f);
            StretchFull(bg.rectTransform);

            _breakBannerGlow = CreateImage("CenterGlow", _breakBannerRect, AnimeUiSprites.RadialGlowHalo, new Color(1f, 0.82f, 0.24f, 0.42f));
            SetAnchored(_breakBannerGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280f, 84f));

            _breakBannerRuleTop = CreateImage("TopRule", _breakBannerRect, _taperedHScrimSprite, ColGold);
            AddSlant(_breakBannerRuleTop.gameObject, 0.16f);
            SetAnchored(_breakBannerRuleTop.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-24f, 2.5f));

            _breakBannerRuleBottom = CreateImage("BottomRule", _breakBannerRect, _taperedHScrimSprite, ColGold);
            AddSlant(_breakBannerRuleBottom.gameObject, 0.16f);
            SetAnchored(_breakBannerRuleBottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-24f, 2.5f));

            _breakBannerStar = CreateImage("StarAccent", _breakBannerRect, AnimeUiSprites.CritStarburstIcon, ColGold);
            SetAnchored(_breakBannerStar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(56f, 0f), new Vector2(36f, 36f));

            _breakBannerText = CreateTmp("BannerText", _breakBannerRect, "VEIL SHATTERED  •  SOLIDIFIED +20%", 19.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 14f, fontOverride: _displayFont);
            _breakBannerText.outlineWidth = 0.24f;
            _breakBannerText.outlineColor = ColOutlineNavy;
            SetAnchored(_breakBannerText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-40f, -4f));

            _breakBannerRoot = go;
            _breakBannerRoot.SetActive(false);
        }

        // ==================== Section 3A: Slanted HSR Turn Rail (Top-Left, ZERO outer box!) ====================
        private void BuildLeftTurnOrderPanel(RectTransform parent)
        {
            RectTransform rail = CreateRect("TurnOrderRail", parent);
            SetAnchored(rail, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(230f, 200f));

            TextMeshProUGUI hdr = CreateTmp("RailHeader", rail, "ACTION ORDER", 10.5f, FontStyles.Bold, ColTextSoft, TextAlignmentOptions.MidlineLeft, fontOverride: _subheaderFont);
            hdr.outlineWidth = 0.22f;
            hdr.outlineColor = ColOutlineNavy;
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(160f, 16f));

            for (int i = 0; i < 4; i++)
            {
                float baseY = -26f - i * 41f;
                RectTransform row = CreateRect($"TurnStrip_{i}", rail);
                SetAnchored(row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, baseY), new Vector2(186f, 36f));

                // Subtle dark legibility backing underneath the tinted horizontal gradient strip
                Image bgCore = CreateImage("BgCore", row, _whiteSprite, new Color(0.03f, 0.06f, 0.13f, 0.48f));
                AddSlant(bgCore.gameObject, 0.11f);
                StretchFull(bgCore.rectTransform);

                // Slanted translucent strip (fades softly toward right edge!)
                Image bg = CreateImage("Bg", row, AnimeUiSprites.SoftHorizontalGradient, ColGlassStrip);
                AddSlant(bg.gameObject, 0.11f);
                StretchFull(bg.rectTransform);

                Image stripe = CreateImage("FactionTrim", row, _whiteSprite, ColSkyCyan);
                AddSlant(stripe.gameObject, 0.11f);
                SetAnchored(stripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4.5f, 0f));

                Image topTrim = CreateImage("ActiveTrim", row, AnimeUiSprites.SoftHorizontalGradient, ColAntiqueGold);
                AddSlant(topTrim.gameObject, 0.11f);
                SetAnchored(topTrim.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f));
                topTrim.gameObject.SetActive(false);

                Image pGlow = CreateImage("PortraitGlow", row, AnimeUiSprites.RadialGlowHalo, new Color(ColAntiqueGold.r, ColAntiqueGold.g, ColAntiqueGold.b, 0.35f));
                SetAnchored(pGlow.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(44f, 44f));
                pGlow.gameObject.SetActive(false);

                // Transparent mini-portrait bust (30x34px) on the left edge!
                Image portrait = CreateImage("MiniBust", row, null, Color.white);
                portrait.preserveAspect = true;
                SetAnchored(portrait.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 1f), new Vector2(30f, 34f));
                portrait.gameObject.SetActive(false);

                // Clean element icon fallback if unit has no portrait sprite
                Image fallbackIcon = CreateImage("FallbackIcon", row, AnimeUiSprites.IconElementAbyss, ColCrimsonBar);
                fallbackIcon.preserveAspect = true;
                SetAnchored(fallbackIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(20f, 20f));
                fallbackIcon.gameObject.SetActive(false);

                TextMeshProUGUI name = CreateTmp("Name", row, "Unit", 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f, fontOverride: _subheaderFont);
                name.outlineWidth = 0.20f;
                name.outlineColor = ColOutlineNavy;
                SetAnchored(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(42f, -3f), new Vector2(106f, 17f));

                TextMeshProUGUI tag = CreateTmp("Tag", row, i == 0 ? "NOW" : $"#{i + 1}", 10f, FontStyles.Bold, ColAntiqueGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8.5f, fontOverride: _numericFont);
                SetAnchored(tag.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 3f), new Vector2(88f, 13f));

                TextMeshProUGUI av = CreateTmp("AV", row, "0", 14.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineRight, autoSizeMin: 11f, fontOverride: _numericFont);
                av.outlineWidth = 0.20f;
                av.outlineColor = ColOutlineNavy;
                SetAnchored(av.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(34f, 24f));

                _turnSlots.Add(new TurnSlotWidget
                {
                    Root = row.gameObject,
                    Rect = row,
                    Bg = bg,
                    FactionBar = stripe,
                    TopTrim = topTrim,
                    PortraitGlow = pGlow,
                    PortraitImg = portrait,
                    FallbackIcon = fallbackIcon,
                    NameText = name,
                    TagText = tag,
                    AvText = av,
                    TargetX = 14f,
                    CurrentX = 14f,
                    BaseY = baseY
                });
            }
        }

        // ==================== Section 3C: Clean Minimal Top-Right Utility Bar ====================
        private void BuildTopRightToolbarAndLog(RectTransform parent)
        {
            RectTransform bar = CreateRect("TopRightUtilityBar", parent);
            SetAnchored(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(286f, 32f));

            // 4 sleek floating glass pills (right-to-left: Reset icon chip, Log [L], Loadout [F], Hub [H])
            Button resetBtn = CreateGlassPillButton("BtnReset", bar, "", new Vector2(-17f, 0f), new Vector2(34f, 28f), new Color(0.32f, 0.10f, 0.14f, 0.80f), ColCrimsonBar,
                () => { if (battle != null) battle.RestartBattle(); }, 12f);
            Image reloadIcon = CreateImage("ReloadIcon", resetBtn.GetComponent<RectTransform>(), _reloadIconSprite, new Color(1f, 0.86f, 0.86f, 0.96f));
            SetAnchored(reloadIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(17f, 17f));

            CreateGlassPillButton("BtnLog", bar, "Log [L]", new Vector2(-72f, 0f), new Vector2(64f, 28f), new Color(0.05f, 0.10f, 0.20f, 0.78f), ColTextSoft,
                () => { if (_logPanel != null) _logPanel.SetActive(!_logPanel.activeSelf); }, 12f);

            CreateGlassPillButton("BtnLoadout", bar, "Loadout [F]", new Vector2(-156f, 0f), new Vector2(92f, 28f), new Color(0.06f, 0.12f, 0.24f, 0.80f), ColSkyCyan,
                ToggleFruitModal, 12f);

            CreateGlassPillButton("BtnHub", bar, "Hub [H]", new Vector2(-244f, 0f), new Vector2(72f, 28f), new Color(0.08f, 0.20f, 0.36f, 0.84f), ColAntiqueGold, () =>
            {
                if (_hubController != null)
                {
                    if (_hubController.ShouldReturnToOverworld) _hubController.ReturnToOverworldAfterBattle(false);
                    else _hubController.EnterSanctuaryHome();
                }
            }, 12f);

            // Combat Log dropdown directly beneath utility bar
            RectTransform logRect = CreatePanel("CombatLogPanel", parent, new Color(0.03f, 0.07f, 0.15f, 0.90f), new Vector2(360f, 210f));
            SetAnchored(logRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -48f), new Vector2(360f, 210f));
            logRect.gameObject.AddComponent<RectMask2D>();
            _logBodyText = CreateTmp("LogText", logRect, "", 13f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true);
            SetAnchored(_logBodyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -16f));
            _logPanel = logRect.gameObject;
            _logPanel.SetActive(false);
        }

        // ==================== Section 3B: Pop-Out Cutout Party Strip (Bottom-Left, 172x90px cards) ====================
        private void BuildBottomLeftPartyPanel(RectTransform parent)
        {
            RectTransform container = CreateRect("PartyPanel", parent);
            SetAnchored(container, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 14f), new Vector2(730f, 114f));

            string[] hotkeys = { "Q", "E", "R", "T" };
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                float baseX = i * 182f;

                RectTransform card = CreateRect($"PartyCard_{i}", container);
                SetAnchored(card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(baseX, 0f), new Vector2(172f, 90f));

                // Crisp deep sapphire-navy slanted HSR glass card backing (NO CelestialGlass warm-tan tint washout!)
                Image bg = CreateImage("CardBg", card, _whiteSprite, new Color(0.035f, 0.072f, 0.155f, 0.90f));
                AddSlant(bg.gameObject, 0.06f);
                StretchFull(bg.rectTransform);

                // Top luminous accent trim
                Image accent = CreateImage("AccentTrim", card, _whiteSprite, ColSkyCyan);
                AddSlant(accent.gameObject, 0.06f);
                SetAnchored(accent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));

                // Soft hero-tinted radial glow behind the pop-out bust
                Image bustGlow = CreateImage("BustGlow", card, AnimeUiSprites.RadialGlowHalo, new Color(ColSkyCyan.r, ColSkyCyan.g, ColSkyCyan.b, 0.30f));
                SetAnchored(bustGlow.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(32f, 56f), new Vector2(74f, 74f));

                // Pop-out transparent cutout hero bust (58x72px, popping +10px above top card edge: y = 28..100!)
                Image pImg = CreateImage("HeroBust", card, null, Color.white);
                pImg.preserveAspect = true;
                SetAnchored(pImg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(2f, 28f), new Vector2(58f, 72f));
                pImg.gameObject.SetActive(false);

                // Solid obsidian-navy lower waist shelf grounding HP digits & bar cleanly IN FRONT of character legs!
                Image waistFade = CreateImage("WaistScrim", card, AnimeUiSprites.SoftVerticalGradient, new Color(0.020f, 0.045f, 0.115f, 0.96f));
                AddSlant(waistFade.gameObject, 0.06f);
                SetAnchored(waistFade.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(172f, 52f));

                // Crisp dark solid lower bar (bottom 38px) so HP digits have 100% contrast over white outfits
                Image hpBand = CreateImage("HpSolidBand", card, _whiteSprite, new Color(0.025f, 0.055f, 0.130f, 0.92f));
                AddSlant(hpBand.gameObject, 0.06f);
                SetAnchored(hpBand.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(118f, 44f));

                // Hero Name across top-right (clear of bust & clear of 54px Ult medallion)
                TextMeshProUGUI name = CreateTmp("Name", card, "SORAIA KAEL", 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _subheaderFont);
                name.outlineWidth = 0.20f;
                name.outlineColor = ColOutlineNavy;
                SetAnchored(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -5f), new Vector2(104f, 20f));

                // Compact Path / Driftfruit tag directly under Name
                TextMeshProUGUI path = CreateTmp("Path", card, "UNBITTEN", 9.5f, FontStyles.Bold, ColAntiqueGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 8f, fontOverride: _numericFont);
                SetAnchored(path.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -24f), new Vector2(52f, 15f));

                // HP Numerals (Rajdhani) above HP bar
                TextMeshProUGUI hpText = CreateTmp("HpText", card, "2,800 / 2,800", 12.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _numericFont);
                hpText.outlineWidth = 0.22f;
                hpText.outlineColor = ColOutlineNavy;
                SetAnchored(hpText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(8f, 29f), new Vector2(102f, 16f));

                // Sleek Slanted HP Bar (102x9px)
                RectTransform hpTrack = CreateSlantedFilledTrackBottom("HpTrack", card, new Vector2(8f, 19f), new Vector2(102f, 9f), new Color(0.09f, 0.14f, 0.22f, 0.94f), 0.14f);
                Image hpFill = CreateSlantedFilledFill("HpFill", hpTrack, ColEmerald, 0.14f);

                // Glowing Mettle Diamond Pips along bottom edge
                var pips = new List<Image>();
                for (int p = 0; p < 5; p++)
                {
                    Image pip = CreateImage($"MtPip_{p}", card, _sprites.DiamondPip, ColPipOff);
                    SetAnchored(pip.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(8f + p * 17f, 4f), new Vector2(13f, 13f));
                    pips.Add(pip);
                }

                // 54px Radial360 Ult Charge Medallion (Q / E / R / T) with golden sunburst flare when ready!
                RectTransform burstWrap = CreateRect("BurstMedallion", card);
                SetAnchored(burstWrap, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-4f, 6f), new Vector2(54f, 54f));

                Image burstHalo = CreateImage("BurstHalo", burstWrap, AnimeUiSprites.RadialGlowHalo, Color.clear);
                SetAnchored(burstHalo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));

                Image burstStar = CreateImage("BurstSunburst", burstWrap, AnimeUiSprites.CritStarburstIcon, ColGold);
                SetAnchored(burstStar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));
                burstStar.gameObject.SetActive(false);

                Image trackRing = CreateImage("TrackRing", burstWrap, _sprites.BurstRing, new Color(0.16f, 0.22f, 0.34f, 0.88f));
                StretchFull(trackRing.rectTransform);

                Image radialFill = CreateImage("RadialFill", burstWrap, _sprites.BurstRing, ColSkyCyan);
                radialFill.type = Image.Type.Filled;
                radialFill.fillMethod = Image.FillMethod.Radial360;
                radialFill.fillOrigin = (int)Image.Origin360.Top;
                radialFill.fillClockwise = true;
                radialFill.fillAmount = 0.5f;
                StretchFull(radialFill.rectTransform);

                Button bBtn = CreateCircleButton("BurstBtn", burstWrap, new Color(0.05f, 0.09f, 0.18f, 0.94f), () =>
                {
                    if (IsModalBlockingCombatInput()) return;
                    if (battle != null && slotIdx < battle.PlayerUnits.Count)
                        battle.TryEnqueueBurst(battle.PlayerUnits[slotIdx]);
                });
                SetAnchored(bBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));

                TextMeshProUGUI bTxt = CreateTmp("BurstTxt", bBtn.GetComponent<RectTransform>(), $"{hotkeys[i]}\n50%", 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 9.5f, fontOverride: _numericFont);
                bTxt.lineSpacing = -4f;
                SetAnchored(bTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -4f));

                card.gameObject.SetActive(false);
                _partyCards.Add(new PartyCardWidget
                {
                    Root = card.gameObject,
                    Rect = card,
                    Bg = bg,
                    AccentBar = accent,
                    BustGlow = bustGlow,
                    PortraitImg = pImg,
                    NameText = name,
                    PathText = path,
                    HpFill = hpFill,
                    HpText = hpText,
                    MettlePips = pips,
                    BurstHalo = burstHalo,
                    BurstSunburst = burstStar,
                    BurstRadialFill = radialFill,
                    BurstTrackRing = trackRing,
                    BurstButton = bBtn,
                    BurstButtonBg = bBtn.GetComponent<Image>(),
                    BurstButtonText = bTxt,
                    BaseX = baseX,
                    TargetY = 0f,
                    CurrentY = 0f
                });
            }
        }

        // ==================== Section 1: HSR Curved Radial Command Cluster (Bottom-Right, ZERO Outer Box!) ====================
        private void BuildBottomRightCommandDeck(RectTransform parent)
        {
            RectTransform deck = CreateRect("CommandCluster", parent);
            SetAnchored(deck, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(560f, 260f));

            // Subtle radial corner scrim (alpha 0.44 -> 0) anchored bottom-right so Caelum Orin stays completely uncovered!
            Image cornerScrim = CreateImage("RadialCornerScrim", deck, AnimeUiSprites.RadialGlowHalo, new Color(0.02f, 0.04f, 0.10f, 0.44f));
            SetAnchored(cornerScrim.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-145f, 52f), new Vector2(640f, 350f));
            _cornerScrimRoot = cornerScrim.gameObject;

            // 1. Slim Floating Skill Preview Ribbon (358x44px borderless slanted bar lifted cleanly above Burst orb & right of Caelum!)
            RectTransform previewRibbon = CreateRect("SkillPreviewRibbon", deck);
            SetAnchored(previewRibbon, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 206f), new Vector2(358f, 44f));
            _skillPreviewRoot = previewRibbon.gameObject;

            Image prevBg = CreateImage("RibbonBg", previewRibbon, _whiteSprite, new Color(0.025f, 0.060f, 0.145f, 0.88f));
            AddSlant(prevBg.gameObject, 0.12f);
            StretchFull(prevBg.rectTransform);

            Image prevTopRule = CreateImage("RibbonTopRule", previewRibbon, _taperedHScrimSprite, new Color(ColSkyCyan.r, ColSkyCyan.g, ColSkyCyan.b, 0.56f));
            AddSlant(prevTopRule.gameObject, 0.12f);
            SetAnchored(prevTopRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-16f, 1.5f));

            _previewAccentBar = CreateImage("PreviewStripe", previewRibbon, _whiteSprite, ColSkyCyan);
            AddSlant(_previewAccentBar.gameObject, 0.12f);
            SetAnchored(_previewAccentBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(3.5f, -10f));

            // Sleek active hero eyebrow tucked right above the left edge of the ribbon
            _activeHeroLabel = CreateTmp("ActiveHeroTag", previewRibbon, "SORAIA KAEL", 11f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f, fontOverride: _subheaderFont);
            _activeHeroLabel.outlineWidth = 0.25f;
            _activeHeroLabel.outlineColor = ColOutlineNavy;
            SetAnchored(_activeHeroLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(14f, 2f), new Vector2(170f, 16f));

            _previewTitleText = CreateTmp("PreviewTitle", previewRibbon, "MERIDIAN CLEAVER", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f, fontOverride: _subheaderFont);
            _previewTitleText.outlineWidth = 0.20f;
            _previewTitleText.outlineColor = ColOutlineNavy;
            SetAnchored(_previewTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -3f), new Vector2(154f, 20f));

            _previewStatsText = CreateTmp("PreviewStats", previewRibbon, "~2,014 DMG • SHATTERS VEIL", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineRight, autoSizeMin: 10f, fontOverride: _numericFont);
            _previewStatsText.outlineWidth = 0.20f;
            _previewStatsText.outlineColor = ColOutlineNavy;
            SetAnchored(_previewStatsText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -3f), new Vector2(194f, 20f));

            _previewDescText = CreateTmp("PreviewDesc", previewRibbon, "", 11f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.MidlineLeft, wrap: false, autoSizeMin: 9.5f);
            _previewDescText.overflowMode = TextOverflowModes.Ellipsis;
            SetAnchored(_previewDescText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(18f, 3f), new Vector2(-28f, 17f));

            // 2. Active Radial Command Cluster Root (borderless container)
            RectTransform cmd = CreateRect("ActiveCommandCluster", deck);
            StretchFull(cmd);
            _commandRoot = cmd.gameObject;

            // Curved SP Diamond Row: 5 glowing 22px diamond pips + soft RadialGlowHalo along lower-left of medallions
            Vector2[] spArcPos =
            {
                new Vector2(-476f, 38f),
                new Vector2(-446f, 31f),
                new Vector2(-416f, 27f),
                new Vector2(-386f, 28f),
                new Vector2(-356f, 33f)
            };

            _spCountText = CreateTmp("SpCount", cmd, "SP 3", 13.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight, autoSizeMin: 11f, fontOverride: _numericFont);
            _spCountText.outlineWidth = 0.24f;
            _spCountText.outlineColor = ColOutlineNavy;
            SetAnchored(_spCountText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-494f, 38f), new Vector2(48f, 22f));

            for (int i = 0; i < BattleConstants.MaxSquadSP && i < spArcPos.Length; i++)
            {
                RectTransform pipRoot = CreateRect($"SpPip_{i}", cmd);
                SetAnchored(pipRoot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), spArcPos[i], new Vector2(22f, 22f));

                Image glow = CreateImage("Glow", pipRoot, AnimeUiSprites.RadialGlowHalo, new Color(0.30f, 0.88f, 1f, 0.34f));
                SetAnchored(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));

                Image pip = CreateImage("Diamond", pipRoot, _sprites.DiamondPip, ColSkyCyan);
                StretchFull(pip.rectTransform);

                _spPips.Add(new SpPipWidget { Root = pipRoot, Glow = glow, Pip = pip });
            }

            // Slanted [SHIFT] TEMPER Overdrive Pill (UiSlantEffect shearX = 0.14f) tucked beside the arc!
            RectTransform temperWrap = CreateRect("TemperOverdrivePill", cmd);
            SetAnchored(temperWrap, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-344f, 68f), new Vector2(198f, 36f));

            _temperBackGlow = CreateImage("TemperGlow", temperWrap, AnimeUiSprites.RadialGlowHalo, Color.clear);
            SetAnchored(_temperBackGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236f, 68f));

            var temperGo = new GameObject("TemperBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            temperGo.transform.SetParent(temperWrap, false);
            RectTransform temperRt = temperGo.GetComponent<RectTransform>();
            StretchFull(temperRt);
            _temperButtonBg = temperGo.GetComponent<Image>();
            _temperButtonBg.sprite = _whiteSprite;
            _temperButtonBg.color = ColBgCardActive;
            AddSlant(temperGo, 0.14f);

            _temperButton = temperGo.GetComponent<Button>();
            _temperButton.targetGraphic = _temperButtonBg;
            _temperButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _temperButton.onClick.AddListener(() =>
            {
                if (IsModalBlockingCombatInput()) return;
                if (battle != null) battle.CycleTemperTier();
            });

            _temperEdgeBar = CreateImage("TemperEdge", temperRt, _whiteSprite, ColGold);
            AddSlant(_temperEdgeBar.gameObject, 0.14f);
            SetAnchored(_temperEdgeBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4.5f, 0f));

            // Lit Molten-Gold Tier I / II Diamonds inside the Temper Pill
            for (int d = 0; d < 2; d++)
            {
                Image td = CreateImage($"TemperTier_{d + 1}", temperRt, _sprites.DiamondPip, ColPipOff);
                SetAnchored(td.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f + d * 17f, 0f), new Vector2(15f, 15f));
                _temperTierDiamonds[d] = td;
            }

            _temperButtonText = CreateTmp("TemperText", temperRt, "[SHIFT] TEMPER • OFF", 12.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10f, fontOverride: _numericFont);
            SetAnchored(_temperButtonText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(-54f, -2f));

            // 4 Sculpted Circular Skill Medallions along a rising diagonal HSR arc!
            Vector2[] arcCenters =
            {
                new Vector2(-292f, 74f),  // [1] BASIC (72px)
                new Vector2(-198f, 84f),  // [2] STYLE (88px focal primary)
                new Vector2(-108f, 110f), // [3] OATH / FRUIT (74px)
                new Vector2(-48f, 178f)   // [4] BURST (80px upper-right of arc)
            };
            float[] diameters = { 72f, 88f, 74f, 80f };
            string[] defaultTags = { "BASIC", "STYLE", "OATH", "BURST" };
            Sprite[] defaultIcons =
            {
                AnimeUiSprites.IconSword,
                AnimeUiSprites.IconSkillCrescent,
                AnimeUiSprites.IconOathShield,
                AnimeUiSprites.IconBurstStar
            };
            Color[] defaultRings = { ColSkyCyan, ColGold, ColGold, ColGold };

            for (int i = 0; i < 4; i++)
            {
                int slotNum = i + 1;
                float dia = diameters[i];
                bool isStyle = i == 1;
                bool isBurst = i == 3;

                RectTransform root = CreateRect($"SkillMedallion_{slotNum}", cmd);
                SetAnchored(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), arcCenters[i], new Vector2(dia, dia));

                // Soft ambient radial halo behind medallion
                Image backGlow = CreateImage("BackGlow", root, AnimeUiSprites.RadialGlowHalo,
                    new Color(defaultRings[i].r, defaultRings[i].g, defaultRings[i].b, isStyle ? 0.34f : 0.22f));
                SetAnchored(backGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(dia * 1.48f, dia * 1.48f));

                // Rotating CritStarburstIcon sunburst flare on [4] BURST when 100% ready!
                Image sunburst = null;
                if (isBurst)
                {
                    sunburst = CreateImage("BurstSunburst", root, AnimeUiSprites.CritStarburstIcon, ColGold);
                    SetAnchored(sunburst.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(dia * 1.38f, dia * 1.38f));
                    sunburst.gameObject.SetActive(false);
                }

                // Interactive circular button disc
                Button btn = CreateCircleButton($"Btn_{slotNum}", root, new Color(0.05f, 0.10f, 0.20f, 0.90f), () =>
                {
                    if (IsModalBlockingCombatInput()) return;
                    if (battle != null) battle.SubmitPlayerSkill(slotNum);
                });
                btn.gameObject.AddComponent<UiHoverPulse>();
                RectTransform btnRt = btn.GetComponent<RectTransform>();
                SetAnchored(btnRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(dia - 6f, dia - 6f));
                Image discBg = btn.GetComponent<Image>();

                // Metallic outer ring / double halo on [2] STYLE / Radial360 ring on [4] BURST (inside btnRt so whole coin pulses together!)
                Image outerRing = CreateImage("OuterRing", btnRt, _sprites.BurstRing, isBurst ? new Color(0.18f, 0.24f, 0.34f, 0.88f) : defaultRings[i]);
                SetAnchored(outerRing.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    isStyle ? new Vector2(dia + 7f, dia + 7f) : new Vector2(dia, dia));

                Image innerHalo = null;
                Image radialFill = null;
                if (isStyle)
                {
                    // Luminous cyan-gold double halo ring on focal [2] STYLE!
                    innerHalo = CreateImage("InnerHaloRing", btnRt, _sprites.BurstRing, ColSkyCyan);
                    SetAnchored(innerHalo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(dia - 2f, dia - 2f));
                }
                else if (isBurst)
                {
                    radialFill = CreateImage("RadialEnergyRing", btnRt, _sprites.BurstRing, ColGold);
                    radialFill.type = Image.Type.Filled;
                    radialFill.fillMethod = Image.FillMethod.Radial360;
                    radialFill.fillOrigin = (int)Image.Origin360.Top;
                    radialFill.fillClockwise = true;
                    radialFill.fillAmount = 0.5f;
                    SetAnchored(radialFill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(dia, dia));
                }

                // Vector skill glyph centered slightly high inside circle
                float iconSize = isStyle ? 38f : 32f;
                Image iconImg = CreateImage("GlyphIcon", btnRt, defaultIcons[i], Color.white);
                iconImg.preserveAspect = true;
                SetAnchored(iconImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(iconSize, iconSize));

                // Compact uppercase micro-tag inside lower rim
                TextMeshProUGUI tagTxt = CreateTmp("SlotTag", btnRt, defaultTags[i], isStyle ? 10.5f : 9.5f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, autoSizeMin: 8f, fontOverride: _numericFont);
                tagTxt.outlineWidth = 0.22f;
                tagTxt.outlineColor = ColOutlineNavy;
                SetAnchored(tagTxt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(dia - 14f, 15f));

                // Crisp [1]/[2]/[3]/[4] Keycap badge on upper-left rim
                float keyR = dia * 0.34f;
                Image keycapBg = CreateImage("KeycapBg", btnRt, _sprites.FilledCircle, new Color(0.04f, 0.08f, 0.16f, 0.96f));
                SetAnchored(keycapBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-keyR, keyR), new Vector2(22f, 22f));
                Image keycapRing = CreateImage("KeycapRing", keycapBg.rectTransform, _sprites.BurstRing, ColAntiqueGold);
                StretchFull(keycapRing.rectTransform);
                TextMeshProUGUI keycapTxt = CreateTmp("KeycapNum", keycapBg.rectTransform, $"{slotNum}", 12f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, fontOverride: _numericFont);
                StretchFull(keycapTxt.rectTransform);

                // Compact Cost / Charge Pill tucked cleanly underneath the circle
                Image costBg = CreateImage("CostPillBg", root, _whiteSprite, new Color(0.04f, 0.08f, 0.17f, 0.92f));
                AddSlant(costBg.gameObject, 0.12f);
                SetAnchored(costBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(56f, 17f));
                TextMeshProUGUI costTxt = CreateTmp("CostTxt", costBg.rectTransform, "+1 SP", 11f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.Center, autoSizeMin: 9f, fontOverride: _numericFont);
                StretchFull(costTxt.rectTransform);

                // Wire pointer hover directly to battle.PreviewPlayerSkillAim(slotNum) for HSR over-the-shoulder aiming camera!
                var hover = btn.gameObject.AddComponent<UiHoverRelay>();
                hover.OnHoverEnter += () =>
                {
                    _hoveredSkillSlot = slotNum;
                    if (battle != null) battle.PreviewPlayerSkillAim(slotNum);
                    RefreshLivePreview();
                };
                hover.OnHoverExit += () =>
                {
                    if (_hoveredSkillSlot == slotNum)
                    {
                        _hoveredSkillSlot = 0;
                        if (battle != null) battle.PreviewPlayerSkillAim(0);
                        RefreshLivePreview();
                    }
                };

                _skillMedallions[i] = new SkillMedallionWidget
                {
                    Root = root,
                    Button = btn,
                    BackGlow = backGlow,
                    BurstSunburst = sunburst,
                    OuterRing = outerRing,
                    InnerHaloRing = innerHalo,
                    RadialFillRing = radialFill,
                    DiscBg = discBg,
                    IconImg = iconImg,
                    KeycapBg = keycapBg,
                    KeycapText = keycapTxt,
                    CostPillBg = costBg,
                    CostText = costTxt,
                    TagText = tagTxt,
                    IsBurstSlot = isBurst,
                    IsStyleSlot = isStyle
                };
            }

            // Sleek minimal slanted waiting ribbon (replaces clunky 566x64 opaque wall during animations!)
            RectTransform waitRect = CreateRect("WaitingRibbon", deck);
            SetAnchored(waitRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 24f), new Vector2(360f, 34f));
            Image waitBg = CreateImage("WaitBg", waitRect, _taperedHScrimSprite, new Color(0.03f, 0.07f, 0.16f, 0.80f));
            AddSlant(waitBg.gameObject, 0.12f);
            StretchFull(waitBg.rectTransform);
            _waitingBannerText = CreateTmp("WaitTxt", waitRect, "ACTION IN PROGRESS — Tap glowing [Q / E / R] to Cut-In!", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 10.5f, fontOverride: _subheaderFont);
            _waitingBannerText.outlineWidth = 0.20f;
            _waitingBannerText.outlineColor = ColOutlineNavy;
            SetAnchored(_waitingBannerText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -4f));
            _waitingBannerRoot = waitRect.gameObject;
            _waitingBannerRoot.SetActive(false);
        }

        private void BuildFruitSwapperModal()
        {
            var scrim = new GameObject("FruitSwapperScrim", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(_canvasRect, false);
            RectTransform scrimRt = scrim.GetComponent<RectTransform>();
            StretchFull(scrimRt);
            scrim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.58f);

            RectTransform modal = CreatePanel("FruitSwapperModal", scrimRt, new Color(0.04f, 0.07f, 0.13f, 0.97f), new Vector2(640f, 360f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 360f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "DRIFTFRUIT LOADOUT (Player Turn • Owned Fruits)", 18f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f, fontOverride: _subheaderFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(-72f, 28f));

            CreateActionButton("CloseFruit", modal, "X", new Vector2(292f, 154f), new Vector2(34f, 30f), ColCrimsonBar, () => _fruitModal.SetActive(false), 15f);

            _fruitModalContent = CreateRect("Content", modal);
            SetAnchored(_fruitModalContent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(-28f, -62f));
            _fruitModalContent.gameObject.AddComponent<RectMask2D>();

            _fruitModal = scrim;
            _fruitModal.SetActive(false);
        }

        private void BuildGachaModal()
        {
            var scrim = new GameObject("GachaModalScrim", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(_canvasRect, false);
            RectTransform scrimRt = scrim.GetComponent<RectTransform>();
            StretchFull(scrimRt);
            scrim.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.58f);

            RectTransform modal = CreatePanel("GachaModal", scrimRt, new Color(0.04f, 0.07f, 0.13f, 0.97f), new Vector2(650f, 440f), withGoldFiligree: true);
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(650f, 440f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "HORIZON GATE — MODEL-C GACHA TESTER", 18f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f, fontOverride: _subheaderFont);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(-72f, 28f));
            CreateActionButton("CloseGacha", modal, "X", new Vector2(297f, 194f), new Vector2(34f, 30f), ColCrimsonBar, () => _gachaModal.SetActive(false), 15f);

            _gachaHeaderInfo = CreateTmp("GachaInfo", modal, "", 14f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 12f);
            SetAnchored(_gachaHeaderInfo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(18f, -46f), new Vector2(-36f, 54f));

            CreateActionButton("Pull1", modal, "Pull x1 (160)", new Vector2(-228f, 94f), new Vector2(138f, 36f), ColBgCardActive, () => DoTestPull(1), 14f);
            CreateActionButton("Pull10", modal, "Pull x10 (1600)", new Vector2(-76f, 94f), new Vector2(146f, 36f), new Color(0.80f, 0.50f, 0.08f, 0.98f), () => DoTestPull(10), 14f);
            CreateActionButton("AddGems", modal, "+16,000 Gems", new Vector2(78f, 94f), new Vector2(140f, 36f), ColBgCardActive, () => { if (_saveData != null) { _saveData.Gems += 16000; _economyService.Save(_saveData); RefreshGachaModal(); } }, 14f);
            CreateActionButton("ResetSave", modal, "Reset Save", new Vector2(224f, 94f), new Vector2(126f, 36f), new Color(0.56f, 0.16f, 0.20f, 0.98f), () => { _economyService.ResetSave(); _saveData = _economyService.Load(); _lastPullResults.Clear(); RefreshGachaModal(); }, 14f);

            RectTransform resPanel = CreatePanel("ResultsBg", modal, ColBgCard, new Vector2(614f, 250f));
            SetAnchored(resPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(614f, 250f));
            resPanel.gameObject.AddComponent<RectMask2D>();
            _gachaResultsText = CreateTmp("ResultsTxt", resPanel, "Hit Pull x10 to test independent 5* Hero (70) & non-dupe 5* Fruit (80) pity!", 14.5f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft, wrap: true);
            SetAnchored(_gachaResultsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -18f));

            _gachaModal = scrim;
            _gachaModal.SetActive(false);
        }

        private void BuildBattleEndOverlay()
        {
            var blocker = new GameObject("BattleEndOverlayRoot", typeof(RectTransform), typeof(Image));
            blocker.transform.SetParent(_canvasRect, false);
            var blockerRt = blocker.GetComponent<RectTransform>();
            StretchFull(blockerRt);
            blocker.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.72f);

            RectTransform overlay = CreatePanel("BattleEndCard", blockerRt, new Color(0.04f, 0.06f, 0.12f, 0.98f), new Vector2(660f, 256f), withGoldFiligree: true);
            SetAnchored(overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 256f));

            Image topRule = CreateImage("EndRule", overlay, _whiteSprite, ColGold);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-20f, 4f));

            _endTitleText = CreateTmp("EndTitle", overlay, "VICTORY!", 28f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 20f, fontOverride: _displayFont);
            SetAnchored(_endTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-36f, 38f));

            _endRewardText = CreateTmp("EndReward", overlay, "", 16f, FontStyles.Bold, ColEmerald, TextAlignmentOptions.Center, autoSizeMin: 12f, fontOverride: _numericFont);
            SetAnchored(_endRewardText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(-36f, 28f));

            _endSubtitleText = CreateTmp("EndSub", overlay, "", 15.5f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 12.5f);
            SetAnchored(_endSubtitleText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(-44f, 52f));

            Button gateBtn = CreateActionButton("VisitGate", overlay, "HORIZON GATE (PULL)", new Vector2(-204f, -84f), new Vector2(210f, 44f), new Color(0.86f, 0.54f, 0.10f, 0.98f), () =>
            {
                _victoryRewardSummary = "";
                _endOverlayRoot.SetActive(false);
                if (_hubController != null) _hubController.OpenHorizonGate();
            }, 15f);
            _endHorizonBtnGo = gateBtn.gameObject;

            CreateActionButton("PlayAgain", overlay, "FIGHT AGAIN", new Vector2(10f, -84f), new Vector2(180f, 44f), new Color(0.10f, 0.36f, 0.56f, 0.98f), () =>
            {
                _victoryRewardSummary = "";
                _endOverlayRoot.SetActive(false);
                if (battle != null) battle.RestartBattle();
            }, 15.5f);

            CreateActionButton("BackHub", overlay, "WORLD / HUB", new Vector2(204f, -84f), new Vector2(170f, 44f), ColBgCardActive, () =>
            {
                _victoryRewardSummary = "";
                _endOverlayRoot.SetActive(false);
                if (_hubController != null)
                {
                    if (_hubController.ShouldReturnToOverworld)
                        _hubController.ReturnToOverworldAfterBattle(battle != null && battle.CurrentState == BattleState.Victory);
                    else
                        _hubController.EnterSanctuaryHome();
                }
            }, 15.5f);

            _endOverlayRoot = blocker;
            _endOverlayRoot.SetActive(false);
        }

        private void ToggleFruitModal()
        {
            if (_fruitModal == null) return;
            bool next = !_fruitModal.activeSelf;
            _fruitModal.SetActive(next);
            if (next)
            {
                if (_gachaModal != null) _gachaModal.SetActive(false);
                RebuildFruitSwapperRows();
            }
        }

        private void ToggleGachaModal()
        {
            if (_gachaModal == null) return;
            bool next = !_gachaModal.activeSelf;
            _gachaModal.SetActive(next);
            if (next)
            {
                if (_fruitModal != null) _fruitModal.SetActive(false);
                RefreshGachaModal();
            }
        }

        private void RebuildFruitSwapperRows()
        {
            if (_fruitModalContent == null || battle == null) return;
            for (int i = _fruitModalContent.childCount - 1; i >= 0; i--)
                Destroy(_fruitModalContent.GetChild(i).gameObject);

            bool canSwap = battle.CurrentState == BattleState.AwaitPlayerInput;
            for (int r = 0; r < battle.PlayerUnits.Count && r < 4; r++)
            {
                CombatUnitRuntime ally = battle.PlayerUnits[r];
                if (ally == null || ally.CharacterDef == null) continue;

                RectTransform row = CreatePanel($"FruitRow_{r}", _fruitModalContent, ColBgCard, new Vector2(604f, 64f));
                SetAnchored(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - r * 70f), new Vector2(604f, 64f));

                TextMeshProUGUI name = CreateTmp("HeroName", row, ally.DisplayName, 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f, fontOverride: _subheaderFont);
                SetAnchored(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(126f, 28f));

                if (!ally.CharacterDef.CanEquipFruit)
                {
                    TextMeshProUGUI locked = CreateTmp("Locked", row, $"PURE UNBITTEN (Refuses Fruits • {ally.MaxMettle} Max MT)", 14.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
                    SetAnchored(locked.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(144f, 0f), new Vector2(-156f, 28f));
                }
                else
                {
                    int fruitCount = battle.AvailableTestFruits != null ? Mathf.Min(4, battle.AvailableTestFruits.Count) : 0;
                    int totalButtons = 1 + fruitCount;
                    float gap = 6f;
                    float startX = 144f;
                    float availW = 604f - startX - 10f;
                    float btnW = Mathf.Min(108f, (availW - gap * (totalButtons - 1)) / Mathf.Max(1, totalButtons));

                    Button unbBtn = CreateLeftAnchoredButton("BtnUnb", row, "Unbitten", startX, btnW, 38f,
                        ally.IsUnbitten ? ColGold : ColBgCardActive, ally.IsUnbitten ? Color.black : Color.white,
                        () => { battle.SwapUnitFruitLive(ally, null); RebuildFruitSwapperRows(); });
                    unbBtn.interactable = canSwap && ally.IsAlive;

                    int col = 0;
                    if (battle.AvailableTestFruits != null)
                    {
                        foreach (DriftfruitSO fruit in battle.AvailableTestFruits)
                        {
                            if (fruit == null || col >= 4) continue;
                            DriftfruitSO captured = fruit;
                            bool owned = _hubController == null || (_saveData != null && _saveData.OwnedFruitIds != null && _saveData.OwnedFruitIds.Contains(fruit.FruitId));
                            string shortName = string.IsNullOrEmpty(fruit.DisplayName) ? "Fruit" : fruit.DisplayName.Split(' ')[0];
                            if (!owned) shortName += " [LOCK]";
                            bool eq = ally.EquippedFruit == fruit;
                            float bx = startX + (col + 1) * (btnW + gap);
                            Button fBtn = CreateLeftAnchoredButton($"BtnF_{col}", row, shortName, bx, btnW, 38f,
                                !owned ? ColBgDisabled : (eq ? ColSkyCyan : ColBgCardActive),
                                !owned ? ColTextSoft : (eq ? Color.black : Color.white),
                                () => { battle.SwapUnitFruitLive(ally, captured); RebuildFruitSwapperRows(); });
                            fBtn.interactable = owned && canSwap && ally.IsAlive;
                            col++;
                        }
                    }
                }
            }
        }

        private void RefreshGachaModal()
        {
            if (_gachaHeaderInfo == null || _saveData == null || _saveData.Pity == null) return;
            GachaPityState p = _saveData.Pity;
            int ownedFruits = _saveData.OwnedFruitIds != null ? _saveData.OwnedFruitIds.Count : 0;
            _gachaHeaderInfo.text =
                $"Gems: {_saveData.Gems:N0}   |   Tokens: {p.PermanentResonanceTokens}   |   Non-Dupe Fruits Owned: {ownedFruits}\n" +
                $"5* Hero Pity: {p.FiveStarCharPity}/70 (Guar: {p.FiveStarCharGuaranteedFeatured})   |   5* Fruit Pity: {p.FiveStarFruitPity}/80";

            if (_lastPullResults.Count > 0)
            {
                var lines = new List<string>();
                foreach (PullResult r in _lastPullResults)
                {
                    string stars = r.Rarity == Rarity.FiveStar ? "<color=#FFD24C>[5*]</color>" : (r.Rarity == Rarity.FourStar ? "<color=#C794FF>[4*]</color>" : "<color=#A8C0D8>[3*]</color>");
                    string tag = r.IsDoubleMiracleBonus ? " <color=#FF9848>[DOUBLE MIRACLE!]</color>" : (r.IsNew ? " <color=#4CE4FF>[NEW!]</color>" : "");
                    lines.Add($"{stars}  [{r.Kind}]  {r.DisplayName}{tag}");
                }
                _gachaResultsText.text = string.Join("\n", lines);
            }
            else
            {
                _gachaResultsText.text = "Save clean. Hit Pull x10 to test independent 5* Hero (70) & non-dupe 5* Fruit (80) pity!";
            }
        }

        private void DoTestPull(int count)
        {
            if (_saveData == null) return;
            if (_bannerSnapshot == null && testBanner != null)
                _bannerSnapshot = BannerSnapshotMapper.FromAsset(testBanner);
            if (_bannerSnapshot == null) return;

            var results = _gachaEngine.ExecutePulls(_saveData, _bannerSnapshot, count, spendGems: true);
            if (results.Count > 0)
            {
                _lastPullResults.Clear();
                _lastPullResults.AddRange(results);
                _economyService.Save(_saveData);
                RefreshGachaModal();
            }
        }

        // ==================== Widget Refresh Pipeline ====================
        private void RefreshAllWidgets()
        {
            if (battle == null || _canvas == null) return;
            if (battle.CurrentState != BattleState.Victory && battle.CurrentState != BattleState.Defeat && _endOverlayRoot != null)
                _endOverlayRoot.SetActive(false);

            RefreshTurnStrip();
            RefreshBossPanel();
            RefreshPartyCards();
            RefreshCommandDeck();
            RefreshLivePreview();

            if (_fruitModal != null && _fruitModal.activeSelf)
                RebuildFruitSwapperRows();
        }

        private void RefreshTurnStrip()
        {
            if (battle.Queue == null) return;
            battle.Queue.FillOrderedAliveUnits(_orderedQueue);
            for (int i = 0; i < _turnSlots.Count; i++)
            {
                TurnSlotWidget w = _turnSlots[i];
                if (i >= _orderedQueue.Count)
                {
                    w.Root.SetActive(false);
                    continue;
                }

                w.Root.SetActive(true);
                CombatUnitRuntime u = _orderedQueue[i];
                bool isActive = u == battle.ActiveUnit;
                bool isEnemy = u.Faction == UnitFaction.Enemy;

                // Active unit juts +14px right with glowing antique-gold trim; enemies trimmed crimson!
                w.TargetX = isActive ? 28f : 14f;
                if (!Application.isPlaying)
                {
                    w.CurrentX = w.TargetX;
                    w.Rect.anchoredPosition = new Vector2(w.CurrentX, w.BaseY);
                }

                w.Bg.color = isActive ? ColGlassStripActive : (isEnemy ? new Color(0.14f, 0.05f, 0.09f, 0.80f) : ColGlassStrip);
                w.FactionBar.color = isActive ? ColAntiqueGold : (isEnemy ? ColCrimsonBar : ColSkyCyan);
                w.TopTrim.gameObject.SetActive(isActive || isEnemy);
                w.TopTrim.color = isActive ? ColAntiqueGold : new Color(ColCrimsonBar.r, ColCrimsonBar.g, ColCrimsonBar.b, 0.65f);
                w.PortraitGlow.gameObject.SetActive(isActive);

                Sprite bust = u.CharacterDef != null
                    ? (u.CharacterDef.PortraitSprite != null ? u.CharacterDef.PortraitSprite : u.CharacterDef.SplashCutoutSprite)
                    : null;
                if (bust != null)
                {
                    w.PortraitImg.sprite = bust;
                    w.PortraitImg.gameObject.SetActive(true);
                    w.FallbackIcon.gameObject.SetActive(false);
                }
                else
                {
                    w.PortraitImg.gameObject.SetActive(false);
                    w.FallbackIcon.gameObject.SetActive(true);
                    ElementType elem = u.CharacterDef != null ? u.CharacterDef.NativeElement : ElementType.Abyss;
                    w.FallbackIcon.sprite = AnimeUiSprites.GetElementIcon(elem);
                    w.FallbackIcon.color = isEnemy ? ColCrimsonBar : GetElementColor(elem);
                }

                w.NameText.text = u.DisplayName ?? "Unit";
                w.TagText.text = isActive ? "NOW" : (i == 1 ? "NEXT" : $"#{i + 1}");
                w.TagText.color = isActive ? ColGold : (isEnemy ? ColCoralWarn : ColTextSoft);
                w.AvText.text = $"{Mathf.RoundToInt(u.ActionValue)}";
                w.AvText.color = isActive ? ColGold : ColTextIce;
            }
        }

        private void RefreshBossPanel()
        {
            CombatUnitRuntime boss = GetFocusedBoss();
            if (boss == null || boss.CharacterDef == null)
            {
                if (_bossHudRoot != null) _bossHudRoot.SetActive(false);
                return;
            }
            if (_bossHudRoot != null) _bossHudRoot.SetActive(true);

            // Fallback break-banner detection if Veil/Guard transitions outside DamageEffectSO during Play Mode
            bool sameBoss = _lastFocusedBoss == boss;
            if (Application.isPlaying && sameBoss)
            {
                float now = Time.unscaledTime;
                if (_trackedBossWasPhased && !boss.IsPhased && boss.HasStatus(StatusType.Solidified) && (now - _lastVeilBannerTime > 0.35f))
                {
                    _lastVeilBannerTime = now;
                    TriggerKineticBreakBanner("VEIL SHATTERED  •  SOLIDIFIED +20%", ColGold);
                }
                if (!_trackedBossWasGuardBroken && boss.IsGuardBroken && (now - _lastGuardBannerTime > 0.35f))
                {
                    _lastGuardBannerTime = now;
                    TriggerKineticBreakBanner("WEAKNESS BREAK  •  DELAYED +25%", ColMolten);
                }
            }
            _trackedBossWasPhased = boss.IsPhased;
            _trackedBossWasGuardBroken = boss.IsGuardBroken;

            _bossNameText.text = (boss.DisplayName ?? "BOSS").ToUpperInvariant();
            _bossHpText.text = $"{boss.CurrentHP:N0} / {boss.MaxHP:N0}";

            float hpRatio = (float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP);
            if (!Application.isPlaying || !sameBoss)
            {
                _lastFocusedBoss = boss;
                _bossDisplayedHpRatio = hpRatio;
                _bossTrailHpRatio = hpRatio;
                SetFilledBar(_bossHpFill, hpRatio);
                SetFilledBar(_bossHpTrail, hpRatio);
            }

            float guardRatio = boss.MaxGuard > 0 ? (float)boss.CurrentGuard / boss.MaxGuard : 0f;
            SetFilledBar(_bossGuardFill, guardRatio);

            // Elemental Weakness Vector Icon Chips
            ElementType[] weaks = boss.CharacterDef.Weaknesses;
            int weakCount = weaks != null ? Mathf.Min(weaks.Length, _weaknessChips.Count) : 0;
            for (int i = 0; i < _weaknessChips.Count; i++)
            {
                WeaknessChipWidget chip = _weaknessChips[i];
                if (i >= weakCount)
                {
                    chip.Root.SetActive(false);
                    chip.Element = ElementType.None;
                    continue;
                }
                ElementType elem = weaks[i];
                Color eCol = GetElementColor(elem);
                chip.Root.SetActive(true);
                chip.Element = elem;
                chip.Icon.sprite = AnimeUiSprites.GetElementIcon(elem);
                chip.Icon.color = Color.white;
                chip.Ring.color = eCol;
                chip.Bg.color = Color.Lerp(new Color(0.05f, 0.08f, 0.16f, 0.90f), eCol, 0.24f);
            }

            // 3 Glowing Hex Veil Crystals
            for (int i = 0; i < _phaseCrystals.Count; i++)
            {
                bool activeCrystal = i < boss.PhaseStacks && boss.IsPhased;
                _phaseCrystals[i].color = activeCrystal ? ColSkyCyan : ColPipOff;
                _phaseCrystalGlows[i].color = activeCrystal ? new Color(0.30f, 0.88f, 1f, 0.34f) : Color.clear;
            }
            _phaseLabelText.text = boss.IsPhased
                ? $"VEIL {boss.PhaseStacks}"
                : (boss.HasStatus(StatusType.Solidified) ? "SOLIDIFIED!" : "VEIL DOWN");
            _phaseLabelText.color = boss.HasStatus(StatusType.Solidified) ? ColGold : (boss.IsPhased ? ColSkyCyan : ColTextSoft);

            // Compact Floating Status Chips (ECHO MARK 2T, GUARD BROKEN, DEF -30%, SOLIDIFIED, etc.)
            RefreshBossStatusChips(boss);

            _bossIntentText.text = boss.TelegraphedIntent ?? "";
        }

        private void RefreshBossStatusChips(CombatUnitRuntime boss)
        {
            var entries = new List<(string label, Color accent)>();
            if (boss.IsGuardBroken)
                entries.Add(("GUARD BROKEN +35%", ColMolten));

            if (boss.ActiveStatuses != null)
            {
                foreach (var kv in boss.ActiveStatuses)
                {
                    (string text, Color col) = kv.Key switch
                    {
                        StatusType.EchoMark => ($"ECHO MARK {kv.Value}T", ColSkyCyan),
                        StatusType.DefShred => ($"DEF -30% {kv.Value}T", ColCoralWarn),
                        StatusType.Solidified => ($"SOLIDIFIED +20% {kv.Value}T", ColGold),
                        StatusType.AtkUp => ($"ATK +25% {kv.Value}T", ColMolten),
                        StatusType.SilencedFruit => ($"SILENCED {kv.Value}T", ColVioletBright),
                        StatusType.ShiftStance => ($"SHIFT {kv.Value}T", ColVioletBright),
                        _ => ($"{kv.Key.ToString().ToUpperInvariant()} {kv.Value}T", ColSkyCyan)
                    };
                    entries.Add((text, col));
                }
            }

            if (entries.Count == 0 && boss.MaxGuard > 0)
                entries.Add(($"GUARD {boss.CurrentGuard}/{boss.MaxGuard}", ColTextSoft));

            float cursorX = 10f;
            for (int i = 0; i < _statusChips.Count; i++)
            {
                StatusChipWidget chip = _statusChips[i];
                if (i >= entries.Count || cursorX > 256f)
                {
                    chip.Root.SetActive(false);
                    continue;
                }

                (string label, Color accent) = entries[i];
                float width = Mathf.Clamp(label.Length * 6.4f + 16f, 68f, 134f);
                if (cursorX + width > 286f)
                    width = Mathf.Max(60f, 286f - cursorX);

                chip.Root.SetActive(true);
                chip.Rect.anchoredPosition = new Vector2(cursorX, -60f);
                chip.Rect.sizeDelta = new Vector2(width, 18f);
                chip.Accent.color = accent;
                chip.Bg.color = Color.Lerp(new Color(0.05f, 0.09f, 0.17f, 0.86f), accent, 0.14f);
                chip.Label.text = label;
                chip.Label.color = Color.Lerp(Color.white, accent, 0.35f);
                cursorX += width + 6f;
            }
        }

        private void RefreshPartyCards()
        {
            string[] keys = { "Q", "E", "R", "T" };
            bool battleOver = battle.CurrentState == BattleState.Victory || battle.CurrentState == BattleState.Defeat;

            for (int i = 0; i < _partyCards.Count; i++)
            {
                PartyCardWidget card = _partyCards[i];
                if (i >= battle.PlayerUnits.Count)
                {
                    card.Root.SetActive(false);
                    continue;
                }

                card.Root.SetActive(true);
                CombatUnitRuntime ally = battle.PlayerUnits[i];
                if (ally == null || ally.CharacterDef == null) continue;

                bool isTurn = ally == battle.ActiveUnit && battle.CurrentState == BattleState.AwaitPlayerInput;
                card.TargetY = isTurn ? 7f : 0f;
                if (!Application.isPlaying)
                {
                    card.CurrentY = card.TargetY;
                    card.Rect.anchoredPosition = new Vector2(card.BaseX, card.CurrentY);
                }

                Color heroAccent = ally.CharacterDef.SignatureAccentColor;
                card.Bg.color = isTurn ? ColBgCardActive : ColBgDark;
                card.AccentBar.color = isTurn ? ColAntiqueGold : heroAccent;
                card.BustGlow.color = isTurn
                    ? new Color(ColGold.r, ColGold.g, ColGold.b, 0.42f)
                    : new Color(heroAccent.r, heroAccent.g, heroAccent.b, 0.28f);

                card.NameText.text = (ally.DisplayName ?? "Hero").ToUpperInvariant();
                if (card.PortraitImg != null)
                {
                    Sprite bust = ally.CharacterDef.PortraitSprite != null
                        ? ally.CharacterDef.PortraitSprite
                        : ally.CharacterDef.SplashCutoutSprite;
                    card.PortraitImg.sprite = bust;
                    card.PortraitImg.gameObject.SetActive(bust != null);
                }

                string fruitLabel = !ally.IsUnbitten && ally.EquippedFruit != null && !string.IsNullOrEmpty(ally.EquippedFruit.DisplayName)
                    ? ally.EquippedFruit.DisplayName.Replace(" Fruit", "").ToUpperInvariant()
                    : "UNBITTEN";
                card.PathText.text = fruitLabel;
                card.PathText.color = ally.IsUnbitten ? ColAntiqueGold : ColSkyCyan;

                float hpRatio = (float)ally.CurrentHP / Mathf.Max(1, ally.MaxHP);
                SetFilledBar(card.HpFill, hpRatio);
                card.HpFill.color = hpRatio > 0.5f ? ColEmerald : (hpRatio > 0.25f ? ColGold : ColCrimsonBar);
                card.HpText.text = $"{ally.CurrentHP:N0} / {ally.MaxHP:N0}";

                for (int p = 0; p < card.MettlePips.Count; p++)
                {
                    bool unlocked = p < ally.MaxMettle;
                    card.MettlePips[p].gameObject.SetActive(unlocked);
                    if (unlocked)
                        card.MettlePips[p].color = p < ally.CurrentMettle ? ColGold : ColPipOff;
                }

                float enRatio = (float)ally.CurrentEnergy / Mathf.Max(1, ally.MaxEnergy);
                int enPct = Mathf.RoundToInt(enRatio * 100f);
                bool ready = ally.CanTriggerBurst && !battleOver;

                card.BurstRadialFill.fillAmount = Mathf.Clamp01(enRatio);
                card.BurstRadialFill.color = ready ? ColGold : ColSkyCyan;
                card.BurstButton.interactable = ready;
                card.BurstButtonBg.color = ready ? ColGold : new Color(0.05f, 0.09f, 0.18f, 0.94f);
                card.BurstButtonText.text = ready ? $"{keys[i]}\nULT!" : $"{keys[i]}\n{enPct}%";
                card.BurstButtonText.color = ready ? Color.black : Color.white;
                if (card.BurstHalo != null)
                    card.BurstHalo.color = ready ? new Color(1f, 0.82f, 0.24f, 0.48f) : Color.clear;
                if (card.BurstSunburst != null)
                    card.BurstSunburst.gameObject.SetActive(ready);
            }
        }

        private void RefreshCommandDeck()
        {
            CombatUnitRuntime active = battle.ActiveUnit;
            bool isPlayerTurn = battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;

            if (_cornerScrimRoot != null) _cornerScrimRoot.SetActive(isPlayerTurn);
            _commandRoot.SetActive(isPlayerTurn);
            _skillPreviewRoot.SetActive(isPlayerTurn);
            _waitingBannerRoot.SetActive(!isPlayerTurn);
            if (!isPlayerTurn)
            {
                _waitingBannerText.text = battle.CurrentState == BattleState.ExecutingBurstInterrupt
                    ? "ULTIMATE CUT-IN EXECUTING!"
                    : "ACTION IN PROGRESS — Tap glowing [Q / E / R] Burst to Cut-In!";
                return;
            }

            _activeHeroLabel.text = (active.DisplayName ?? "HERO").ToUpperInvariant();
            if (_spCountText != null) _spCountText.text = $"SP {battle.SquadSP}";

            // Slanted [SHIFT] TEMPER Overdrive Pill + Molten-Gold Tier I / II Diamonds
            int tier = battle.PendingTemperTier;
            bool hasMettle = active.CurrentMettle > 0;
            _temperButton.interactable = hasMettle;
            _temperTierDiamonds[0].color = tier >= 1 ? ColMolten : (hasMettle ? new Color(0.55f, 0.45f, 0.22f, 0.9f) : ColPipOff);
            _temperTierDiamonds[1].color = tier >= 2 ? ColMolten : (active.CurrentMettle >= 2 ? new Color(0.55f, 0.45f, 0.22f, 0.9f) : ColPipOff);

            if (!hasMettle)
            {
                _temperButtonBg.color = ColBgDisabled;
                _temperEdgeBar.color = ColPipOff;
                _temperButtonText.text = "[SHIFT] TEMPER • 0 MT";
                _temperButtonText.color = ColTextSoft;
                _temperBackGlow.color = Color.clear;
            }
            else if (tier == 0)
            {
                _temperButtonBg.color = new Color(0.08f, 0.15f, 0.28f, 0.88f);
                _temperEdgeBar.color = ColAntiqueGold;
                _temperButtonText.text = $"[SHIFT] TEMPER • {active.CurrentMettle} MT";
                _temperButtonText.color = Color.white;
                _temperBackGlow.color = Color.clear;
            }
            else
            {
                _temperButtonBg.color = tier >= 2 ? ColMolten : ColGold;
                _temperEdgeBar.color = Color.white;
                _temperTierDiamonds[0].color = Color.white;
                if (tier >= 2) _temperTierDiamonds[1].color = Color.white;
                _temperButtonText.text = tier >= 2 ? "TEMPER T2  •  -2 VEIL" : "TEMPER T1  •  -1 VEIL";
                _temperButtonText.color = Color.black;
                _temperBackGlow.color = tier >= 2
                    ? new Color(1.0f, 0.56f, 0.16f, 0.48f)
                    : new Color(1.0f, 0.82f, 0.24f, 0.36f);
            }

            // [1] BASIC (72px): IconSword, sky-cyan metallic ring, +1 SP pill
            ConfigureSkillMedallion(
                index: 0,
                skill: active.BasicSkill,
                icon: AnimeUiSprites.IconSword,
                isPaintedRelicIcon: false,
                tag: "BASIC",
                costStr: "+1 SP",
                canUse: active.BasicSkill != null,
                ringColor: ColSkyCyan,
                costColor: ColSkyCyan);

            // [2] STYLE (88px focal primary): IconSkillCrescent, cyan-gold double halo ring, -1 SP pill
            int styleCost = active.StyleSkill != null ? active.StyleSkill.SpCost : 1;
            bool canStyle = active.StyleSkill != null && battle.SquadSP >= styleCost;
            ConfigureSkillMedallion(
                index: 1,
                skill: active.StyleSkill,
                icon: AnimeUiSprites.IconSkillCrescent,
                isPaintedRelicIcon: false,
                tag: "STYLE",
                costStr: canStyle ? $"-{styleCost} SP" : "NO SP",
                canUse: canStyle,
                ringColor: ColGold,
                costColor: canStyle ? ColGold : ColCoralWarn);

            // [3] OATH / FRUIT (74px): IconOathShield OR transparent Driftfruit icon if equipped!
            SkillDefinitionSO btn3 = active.Button3Skill;
            int btn3Cost = btn3 != null ? btn3.SpCost : 1;
            bool silenced = !active.IsUnbitten && !active.CanUseFruitSkill;
            bool canBtn3 = btn3 != null && !silenced && battle.SquadSP >= btn3Cost;
            Sprite btn3Icon = AnimeUiSprites.IconOathShield;
            bool isFruitArt = false;
            if (!active.IsUnbitten && active.EquippedFruit != null)
            {
                Sprite relic = uiTheme != null ? uiTheme.ResolveRelicIcon(active.EquippedFruit.FruitId) : null;
                if (relic != null)
                {
                    btn3Icon = relic;
                    isFruitArt = true;
                }
                else
                {
                    btn3Icon = AnimeUiSprites.GetElementIcon(active.EquippedFruit.FruitElement);
                }
            }
            string btn3CostStr = silenced ? "SILENCED" : (battle.SquadSP < btn3Cost ? "NO SP" : (btn3Cost == 0 ? "0 SP" : $"-{btn3Cost} SP"));
            ConfigureSkillMedallion(
                index: 2,
                skill: btn3,
                icon: btn3Icon,
                isPaintedRelicIcon: isFruitArt,
                tag: active.IsUnbitten ? "OATH" : "FRUIT",
                costStr: btn3CostStr,
                canUse: canBtn3,
                ringColor: active.IsUnbitten ? ColGold : ColVioletBright,
                costColor: canBtn3 ? (active.IsUnbitten ? ColGold : ColVioletBright) : ColCoralWarn);

            // [4] BURST (80px): Radial360 golden energy ring + rotating CritStarburstIcon + RadialGlowHalo at 100%!
            bool canBurst = active.CanTriggerBurst;
            float enRatio = (float)active.CurrentEnergy / Mathf.Max(1, active.MaxEnergy);
            int burstPct = Mathf.RoundToInt(enRatio * 100f);
            ConfigureSkillMedallion(
                index: 3,
                skill: active.BurstSkill,
                icon: AnimeUiSprites.IconBurstStar,
                isPaintedRelicIcon: false,
                tag: "BURST",
                costStr: canBurst ? "READY!" : $"{burstPct}%",
                canUse: canBurst,
                ringColor: ColGold,
                costColor: canBurst ? Color.black : ColTextIce,
                energyRatio: enRatio);
        }

        private void ConfigureSkillMedallion(
            int index,
            SkillDefinitionSO skill,
            Sprite icon,
            bool isPaintedRelicIcon,
            string tag,
            string costStr,
            bool canUse,
            Color ringColor,
            Color costColor,
            float energyRatio = 1f)
        {
            SkillMedallionWidget m = _skillMedallions[index];
            m.CanUse = canUse && skill != null;
            m.IsBurstReady = m.IsBurstSlot && m.CanUse;
            m.Button.interactable = m.CanUse;

            m.IconImg.sprite = icon;
            float iconDim = isPaintedRelicIcon ? 42f : (m.IsStyleSlot ? 38f : 32f);
            m.IconImg.rectTransform.sizeDelta = new Vector2(iconDim, iconDim);
            m.IconImg.color = m.CanUse
                ? (isPaintedRelicIcon ? Color.white : Color.Lerp(Color.white, ringColor, 0.25f))
                : new Color(0.54f, 0.60f, 0.70f, 0.60f);

            m.TagText.text = tag;
            m.TagText.color = m.CanUse ? Color.white : ColTextSoft;

            m.CostText.text = costStr;
            m.CostText.color = costColor;
            m.CostPillBg.color = (m.IsBurstSlot && m.IsBurstReady)
                ? ColGold
                : new Color(0.04f, 0.08f, 0.17f, m.CanUse ? 0.94f : 0.72f);

            m.DiscBg.color = m.IsBurstReady
                ? new Color(0.24f, 0.17f, 0.04f, 0.96f)
                : (m.CanUse ? new Color(0.06f, 0.12f, 0.24f, 0.92f) : ColBgDisabled);

            if (m.IsBurstSlot)
            {
                if (m.RadialFillRing != null)
                {
                    m.RadialFillRing.fillAmount = Mathf.Clamp01(energyRatio);
                    m.RadialFillRing.color = m.IsBurstReady ? ColGold : new Color(0.95f, 0.76f, 0.28f, 0.78f);
                }
                if (m.BurstSunburst != null)
                    m.BurstSunburst.gameObject.SetActive(m.IsBurstReady);
                m.BackGlow.color = m.IsBurstReady
                    ? new Color(1f, 0.80f, 0.24f, 0.50f)
                    : new Color(0.95f, 0.76f, 0.28f, 0.12f);
            }
            else
            {
                m.OuterRing.color = m.CanUse ? ringColor : ColPipOff;
                if (m.InnerHaloRing != null)
                    m.InnerHaloRing.color = m.CanUse ? ColSkyCyan : ColPipOff;
                m.BackGlow.color = m.CanUse
                    ? new Color(ringColor.r, ringColor.g, ringColor.b, m.IsStyleSlot ? 0.34f : 0.22f)
                    : Color.clear;
            }
        }

        private void RefreshLivePreview()
        {
            CombatUnitRuntime active = battle != null ? battle.ActiveUnit : null;
            CombatUnitRuntime boss = GetFocusedBoss();
            bool isPlayerTurn = battle != null && battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;

            if (!isPlayerTurn || boss == null || !boss.IsAlive)
            {
                if (_bossGuardPreview != null) _bossGuardPreview.gameObject.SetActive(false);
                if (_bossWarningRoot != null) _bossWarningRoot.SetActive(false);
                return;
            }

            SkillDefinitionSO skill = ResolvePreviewSkill(active);
            if (skill == null) return;

            // Update static SP highlight immediately (for Editor preview capture & instant hover feedback!)
            UpdateSpPipsVisual(skill, 0.75f);

            _previewTitleText.text = (skill.SkillName ?? "SKILL").ToUpperInvariant();
            _previewDescText.text = !string.IsNullOrEmpty(skill.Description)
                ? skill.Description
                : "Strikes the target and builds Burst Energy.";

            SkillImpactPreview pv = CombatMath.PreviewSkillImpact(active, skill, boss, battle.PendingTemperTier);

            // Highlight Veil crystals that will be stripped immediately (critical for non-Play preview capture!)
            for (int i = 0; i < _phaseCrystals.Count; i++)
            {
                bool intact = i < boss.PhaseStacks && boss.IsPhased;
                bool willStrip = intact && i >= (boss.PhaseStacks - pv.PhaseStacksStripped);
                if (willStrip)
                {
                    _phaseCrystals[i].color = ColGold;
                    _phaseCrystalGlows[i].color = new Color(1f, 0.84f, 0.28f, 0.62f);
                }
                else if (intact)
                {
                    _phaseCrystals[i].color = ColSkyCyan;
                    _phaseCrystalGlows[i].color = new Color(0.30f, 0.88f, 1f, 0.34f);
                }
                else
                {
                    _phaseCrystals[i].color = ColPipOff;
                    _phaseCrystalGlows[i].color = Color.clear;
                }
            }

            if (!pv.DealsDamage)
            {
                _previewStatsText.text = "SUPPORT • SAFE CAST";
                _previewStatsText.color = ColSkyCyan;
                _previewAccentBar.color = ColSkyCyan;
                _bossGuardPreview.gameObject.SetActive(false);
                if (_bossWarningRoot != null) _bossWarningRoot.SetActive(false);
                return;
            }

            if (boss.MaxGuard > 0 && !boss.IsGuardBroken && pv.EstimatedGuardDamage > 0)
            {
                float currentRatio = (float)boss.CurrentGuard / boss.MaxGuard;
                float afterRatio = Mathf.Max(0f, (float)(boss.CurrentGuard - pv.EstimatedGuardDamage) / boss.MaxGuard);
                RectTransform prt = _bossGuardPreview.rectTransform;
                prt.anchorMin = new Vector2(afterRatio, 0f);
                prt.anchorMax = new Vector2(currentRatio, 1f);
                prt.offsetMin = Vector2.zero;
                prt.offsetMax = Vector2.zero;
                _bossGuardPreview.color = pv.WillBreakGuard ? ColMolten : ColGold;
                _bossGuardPreview.gameObject.SetActive(true);
            }
            else
            {
                _bossGuardPreview.gameObject.SetActive(false);
            }

            if (pv.IsPhasedWarning)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG • BLOCKED -80%";
                _previewStatsText.color = ColCoralWarn;
                _previewAccentBar.color = ColCoralWarn;
            }
            else if (pv.WillSolidify && pv.WillBreakGuard)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG • SHATTERS VEIL + GUARD";
                _previewStatsText.color = ColGold;
                _previewAccentBar.color = ColGold;
            }
            else if (pv.WillSolidify)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG • SHATTERS VEIL";
                _previewStatsText.color = ColGold;
                _previewAccentBar.color = ColGold;
            }
            else if (pv.WillBreakGuard)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG • BREAKS GUARD";
                _previewStatsText.color = ColMolten;
                _previewAccentBar.color = ColMolten;
            }
            else
            {
                string stripNote = pv.PhaseStacksStripped > 0 ? $" • -{pv.PhaseStacksStripped} VEIL" : "";
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG • GUARD -{pv.EstimatedGuardDamage}{stripNote}";
                _previewStatsText.color = ColEmerald;
                _previewAccentBar.color = ColEmerald;
            }

            if (_bossWarningRoot == null) return;
            if (pv.IsPhasedWarning)
            {
                _bossWarningRoot.SetActive(true);
                _bossWarningBg.color = new Color(0.62f, 0.10f, 0.14f, 0.88f);
                _bossWarningRuleTop.color = ColCoralWarn;
                _bossWarningText.color = Color.white;
                _bossWarningText.text = active.CurrentMettle > 0
                    ? "VEIL BLOCKS 80% DMG  •  PRESS [SHIFT] TEMPER!"
                    : "VEIL BLOCKS 80% DMG  •  USE BASIC FOR METTLE!";
            }
            else if (pv.WillSolidify || pv.WillBreakGuard)
            {
                _bossWarningRoot.SetActive(true);
                _bossWarningBg.color = new Color(0.56f, 0.36f, 0.05f, 0.90f);
                _bossWarningRuleTop.color = ColGold;
                _bossWarningText.color = new Color(1f, 0.96f, 0.80f, 1f);
                _bossWarningText.text = pv.WillSolidify && pv.WillBreakGuard
                    ? "SHATTERS PHASE VEIL & BREAKS GUARD!"
                    : (pv.WillSolidify ? "TEMPER PIERCE: SHATTERS VEIL (+20% DMG)" : "GUARD BREAK IMMINENT (+35% DMG & DELAY)");
            }
            else if (pv.PhaseStacksStripped > 0)
            {
                _bossWarningRoot.SetActive(true);
                _bossWarningBg.color = new Color(0.08f, 0.28f, 0.46f, 0.88f);
                _bossWarningRuleTop.color = ColSkyCyan;
                _bossWarningText.color = Color.white;
                _bossWarningText.text = $"TEMPER READY: PIERCES VEIL (-{pv.PhaseStacksStripped} STACKS)";
            }
            else
            {
                _bossWarningRoot.SetActive(false);
            }
        }

        private SkillDefinitionSO ResolvePreviewSkill(CombatUnitRuntime active)
        {
            if (active == null) return null;
            if (_hoveredSkillSlot == 1) return active.BasicSkill;
            if (_hoveredSkillSlot == 2 && active.StyleSkill != null && battle.SquadSP >= active.StyleSkill.SpCost) return active.StyleSkill;
            if (_hoveredSkillSlot == 3 && active.Button3Skill != null && (active.IsUnbitten || active.CanUseFruitSkill) && battle.SquadSP >= active.Button3Skill.SpCost) return active.Button3Skill;
            if (_hoveredSkillSlot == 4 && active.CanTriggerBurst) return active.BurstSkill;

            if (active.StyleSkill != null && battle.SquadSP >= active.StyleSkill.SpCost)
                return active.StyleSkill;
            return active.BasicSkill;
        }

        // ==================== Local Procedural Helper Sprites ====================
        private void BuildLocalProceduralSprites()
        {
            if (_whiteSprite == null)
            {
                var tex = CreateLocalTex(4, 4);
                var cols = new Color[16];
                for (int i = 0; i < 16; i++) cols[i] = Color.white;
                tex.SetPixels(cols);
                tex.Apply();
                _whiteSprite = RegisterLocalSprite(tex);
            }

            if (_taperedHScrimSprite == null)
            {
                const int w = 128;
                const int h = 8;
                var tex = CreateLocalTex(w, h);
                var cols = new Color[w * h];
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w; // 0..1
                    float edgeDist = Mathf.Min(nx, 1f - nx); // 0 at edges, 0.5 at center
                    float t = Mathf.Clamp01(edgeDist / 0.24f);
                    float a = t * t * (3f - 2f * t);
                    if (x == 0 || x == w - 1) a = 0f;
                    Color c = new Color(1f, 1f, 1f, a);
                    for (int y = 0; y < h; y++)
                        cols[y * w + x] = c;
                }
                tex.SetPixels(cols);
                tex.Apply();
                _taperedHScrimSprite = RegisterLocalSprite(tex);
            }

            if (_reloadIconSprite == null)
            {
                const int size = 48;
                var tex = CreateLocalTex(size, size);
                var cols = new Color[size * size];
                float invHalf = 2f / size;

                for (int y = 0; y < size; y++)
                {
                    float py = (y + 0.5f) * invHalf - 1f;
                    for (int x = 0; x < size; x++)
                    {
                        float px = (x + 0.5f) * invHalf - 1f;
                        float r = Mathf.Sqrt(px * px + py * py);
                        float ang = Mathf.Atan2(py, px) * Mathf.Rad2Deg; // -180..180
                        if (ang < 0f) ang += 360f;

                        // Open circular arc from 55 deg to 345 deg
                        bool inArc = ang >= 55f && ang <= 345f;
                        float dRing = Mathf.Abs(r - 0.56f) - 0.105f;
                        float arcAlpha = inArc ? Mathf.Clamp01(0.5f - dRing * (size * 0.45f)) : 0f;

                        // Crisp triangular arrowhead pointing clockwise at ~42 deg
                        Vector2 tip = new Vector2(0.60f, 0.26f);
                        Vector2 b1 = new Vector2(0.24f, 0.42f);
                        Vector2 b2 = new Vector2(0.64f, 0.68f);
                        float dTri = SdTriangle(new Vector2(px, py), tip, b1, b2);
                        float arrowAlpha = Mathf.Clamp01(0.5f - dTri * (size * 0.45f));

                        float alpha = Mathf.Clamp01(Mathf.Max(arcAlpha, arrowAlpha));
                        cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }
                tex.SetPixels(cols);
                tex.Apply();
                _reloadIconSprite = RegisterLocalSprite(tex);
            }
        }

        private static float SdTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
            Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(1e-5f, Vector2.Dot(e0, e0)));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(1e-5f, Vector2.Dot(e1, e1)));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(1e-5f, Vector2.Dot(e2, e2)));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d0 = new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x));
            Vector2 d1 = new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x));
            Vector2 d2 = new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x));
            float minSq = Mathf.Min(d0.x, Mathf.Min(d1.x, d2.x));
            float minSide = Mathf.Min(d0.y, Mathf.Min(d1.y, d2.y));
            return -Mathf.Sqrt(minSq) * Mathf.Sign(minSide);
        }

        private Texture2D CreateLocalTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _localTextures.Add(t);
            return t;
        }

        private Sprite RegisterLocalSprite(Texture2D tex)
        {
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            _localSprites.Add(sp);
            return sp;
        }

        private void DisposeLocalSprites()
        {
            foreach (Sprite s in _localSprites)
            {
                if (s == null) continue;
                if (Application.isPlaying) Destroy(s);
                else DestroyImmediate(s);
            }
            foreach (Texture2D t in _localTextures)
            {
                if (t == null) continue;
                if (Application.isPlaying) Destroy(t);
                else DestroyImmediate(t);
            }
            _localSprites.Clear();
            _localTextures.Clear();
            _whiteSprite = null;
            _taperedHScrimSprite = null;
            _reloadIconSprite = null;
        }

        // ==================== UI Factory Helpers ====================
        private static Color GetElementColor(ElementType element)
        {
            return element switch
            {
                ElementType.Iron => new Color(0.84f, 0.90f, 0.98f, 1f),
                ElementType.Solar => new Color(1.00f, 0.84f, 0.30f, 1f),
                ElementType.Gale => new Color(0.28f, 0.94f, 0.74f, 1f),
                ElementType.Abyss => new Color(0.32f, 0.76f, 1.00f, 1f),
                ElementType.Cinder => new Color(1.00f, 0.48f, 0.24f, 1f),
                _ => ColTextIce
            };
        }

        private static UiSlantEffect AddSlant(GameObject go, float shearX)
        {
            var slant = go.AddComponent<UiSlantEffect>();
            slant.shearX = shearX;
            return slant;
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
            if (uiTheme != null && uiTheme.CelestialGlassMat != null && color.r < 0.35f && color.g < 0.40f)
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
                rimImg.color = new Color(1f, 0.96f, 0.85f, 0.82f);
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
            ApplyTmpStyle(tmp, content, fontSize, style, color, align, wrap, autoSizeMin, fontOverride);
            return tmp;
        }

        private void ApplyTmpStyle(
            TextMeshProUGUI tmp,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            bool wrap = false,
            float autoSizeMin = 0f,
            TMP_FontAsset fontOverride = null)
        {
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
        }

        private Button CreateGlassPillButton(string name, Transform parent, string label, Vector2 rightOffset, Vector2 size, Color bgColor, Color trimColor, Action onClick, float fontSize = 12f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UiHoverPulse));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = bgColor;
            AddSlant(go, 0.10f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => onClick?.Invoke());

            RectTransform rt = go.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), rightOffset, size);

            Image trim = CreateImage("Trim", rt, _whiteSprite, new Color(trimColor.r, trimColor.g, trimColor.b, 0.78f));
            AddSlant(trim.gameObject, 0.10f);
            SetAnchored(trim.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f));

            if (!string.IsNullOrEmpty(label))
            {
                TextMeshProUGUI txt = CreateTmp("Label", rt, label, fontSize, FontStyles.Bold, ColTextIce, TextAlignmentOptions.Center, autoSizeMin: 10f, fontOverride: _numericFont);
                txt.outlineWidth = 0.18f;
                txt.outlineColor = ColOutlineNavy;
                SetAnchored(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -2f));
            }
            return btn;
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
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private Button CreateCircleButton(string name, Transform parent, Color bgColor, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _sprites.FilledCircle;
            img.color = bgColor;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private Button CreateActionButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Action onClick, float fontSize = 14f)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            SetAnchored(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
            TextMeshProUGUI txt = CreateTmp("Label", btn.GetComponent<RectTransform>(), label, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 11f);
            SetAnchored(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -2f));
            return btn;
        }

        private Button CreateLeftAnchoredButton(string name, Transform parent, string label, float leftX, float width, float height, Color bgColor, Color textColor, Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            SetAnchored(btn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftX, 0f), new Vector2(width, height));
            TextMeshProUGUI txt = CreateTmp("Label", btn.GetComponent<RectTransform>(), label, 13.5f, FontStyles.Bold, textColor, TextAlignmentOptions.Center, autoSizeMin: 10.5f);
            SetAnchored(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -2f));
            return btn;
        }

        private RectTransform CreateSlantedFilledTrack(string name, Transform parent, Vector2 topLeftPos, Vector2 size, Color bgColor, float shearX)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = bgColor;
            img.raycastTarget = false;
            AddSlant(go, shearX);

            var rt = go.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, size);
            return rt;
        }

        private RectTransform CreateSlantedFilledTrackBottom(string name, Transform parent, Vector2 bottomLeftPos, Vector2 size, Color bgColor, float shearX)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = bgColor;
            img.raycastTarget = false;
            AddSlant(go, shearX);

            var rt = go.GetComponent<RectTransform>();
            SetAnchored(rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), bottomLeftPos, size);
            return rt;
        }

        private Image CreateSlantedFilledFill(string name, RectTransform track, Color color, float shearX)
        {
            Image fill = CreateImage(name, track, _whiteSprite, color);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            AddSlant(fill.gameObject, shearX);
            StretchFull(fill.rectTransform);
            return fill;
        }

        private static void SetFilledBar(Image fill, float ratio)
        {
            if (fill == null) return;
            float safe = float.IsNaN(ratio) || float.IsInfinity(ratio) ? 0f : Mathf.Clamp01(ratio);
            fill.fillAmount = safe;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void AnchorTopCenter(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
        }

        private static void SetAnchored(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
