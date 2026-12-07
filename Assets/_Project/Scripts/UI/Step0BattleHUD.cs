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
    /// Milestone 1A (v2 — High-Legibility SDF Overhaul):
    /// - GPU Signed Distance Field TextMeshProUGUI (LiberationSans SDF) — razor sharp at every Game View size
    /// - 1280x720 height-matched CanvasScaler (matchWidthOrHeight = 1.0) so fonts stay 2.2x larger even in docked Editor panes
    /// - WCAG-AAA contrast palette (pure white / ice-white / bright coral / radiant gold on deep obsidian-navy)
    /// - 9-sliced SlantedBarMask + Unity Mask clipping, circular Burst buttons, live Veil & Guard break previews
    /// </summary>
    public class Step0BattleHUD : MonoBehaviour
    {
        [SerializeField] private CombatStateMachine battle;
        [SerializeField] private BannerDefinitionSO testBanner;
        [SerializeField] private UiThemeAssets uiTheme;

        // Track 4 Celestial Frosted-Glass Anime Palette (rich sapphire glass with WCAG-AAA contrast over sunlit stone!)
        private static readonly Color ColBgDark = new Color(0.04f, 0.08f, 0.17f, 0.87f);
        private static readonly Color ColBgCard = new Color(0.07f, 0.13f, 0.24f, 0.90f);
        private static readonly Color ColBgCardActive = new Color(0.13f, 0.26f, 0.46f, 0.95f);
        private static readonly Color ColBgDisabled = new Color(0.05f, 0.08f, 0.14f, 0.78f);
        private static readonly Color ColTextIce = new Color(0.88f, 0.94f, 1.00f, 1f);
        private static readonly Color ColTextSoft = new Color(0.74f, 0.84f, 0.95f, 1f);
        private static readonly Color ColSkyCyan = new Color(0.30f, 0.88f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color ColMolten = new Color(1.00f, 0.54f, 0.16f, 1f);
        private static readonly Color ColCoralWarn = new Color(1.00f, 0.52f, 0.48f, 1f);
        private static readonly Color ColCrimsonBar = new Color(0.92f, 0.22f, 0.26f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.90f, 0.56f, 1f);
        private static readonly Color ColVioletBright = new Color(0.78f, 0.58f, 1.00f, 1f);
        private static readonly Color ColPipOff = new Color(0.20f, 0.28f, 0.40f, 0.92f);

        private AnimeUiSprites _sprites;
        private TMP_FontAsset _font;
        private TMP_FontAsset _displayFont;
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
        private bool _gameplayHudVisible = true;

        // Top Boss Panel
        private TextMeshProUGUI _bossNameText;
        private TextMeshProUGUI _bossHpText;
        private TextMeshProUGUI _bossGuardText;
        private TextMeshProUGUI _bossIntentText;
        private TextMeshProUGUI _bossStatusText;
        private TextMeshProUGUI _bossWarningText;
        private Image _bossWarningBg;
        private Image _bossHpFill;
        private Image _bossHpTrail;
        private Image _bossGuardFill;
        private Image _bossGuardPreview;
        private readonly List<Image> _phaseCrystals = new List<Image>();
        private TextMeshProUGUI _phaseLabelText;

        // Left Turn Strip
        private readonly List<TurnSlotWidget> _turnSlots = new List<TurnSlotWidget>();

        // Bottom-Left Party Cards
        private readonly List<PartyCardWidget> _partyCards = new List<PartyCardWidget>();

        // Bottom-Right Command Deck
        private GameObject _skillPreviewRoot;
        private Image _previewAccentBar;
        private GameObject _commandRoot;
        private GameObject _waitingBannerRoot;
        private TextMeshProUGUI _waitingBannerText;
        private TextMeshProUGUI _activeHeroLabel;
        private readonly List<Image> _spPips = new List<Image>();
        private Button _temperButton;
        private Image _temperButtonBg;
        private TextMeshProUGUI _temperButtonText;
        private TextMeshProUGUI _previewTitleText;
        private TextMeshProUGUI _previewStatsText;
        private TextMeshProUGUI _previewDescText;
        private readonly SkillCardWidget[] _skillCards = new SkillCardWidget[4];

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

        private class TurnSlotWidget
        {
            public GameObject Root;
            public Image Bg;
            public Image FactionBar;
            public TextMeshProUGUI TagText;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI AvText;
        }

        private class PartyCardWidget
        {
            public GameObject Root;
            public Image Bg;
            public Image AccentBar;
            public Image PortraitImg;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI PathText;
            public Image HpFill;
            public TextMeshProUGUI HpText;
            public List<Image> MettlePips;
            public Image EnergyFill;
            public Button BurstButton;
            public Image BurstButtonBg;
            public Image BurstRing;
            public TextMeshProUGUI BurstButtonText;
        }

        private class SkillCardWidget
        {
            public Button Button;
            public Image Bg;
            public Image AccentTop;
            public TextMeshProUGUI KeyBadgeText;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI CostText;
            public TextMeshProUGUI SubTagText;
        }

        private class FloatingPopup
        {
            public RectTransform Rect;
            public TextMeshProUGUI Label;
            public Vector3 WorldPos;
            public float Age;
            public float Duration;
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
                if (_cutInBannerRoot != null) _cutInBannerRoot.SetActive(false);
                if (_fruitModal != null) _fruitModal.SetActive(false);
                if (_gachaModal != null) _gachaModal.SetActive(false);
                if (_endOverlayRoot != null) _endOverlayRoot.SetActive(false);
                ClearFloatingPopups();
            }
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
                    _hubController.EnterSanctuaryHome();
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

        private void HandleFloatingText(CombatUnitRuntime unit, string text, Color color)
        {
            if (_floatingLayer == null || _canvasRect == null) return;
            Vector3 worldPos = unit != null && unit.InstanceRoot != null
                ? unit.InstanceRoot.transform.position + Vector3.up * 2.15f + UnityEngine.Random.insideUnitSphere * 0.25f
                : Vector3.up * 2f;

            var go = new GameObject("Popup", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_floatingLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(340f, 44f);

            var lbl = go.GetComponent<TextMeshProUGUI>();
            ApplyTmpStyle(lbl, text, 26f, FontStyles.Bold, color, TextAlignmentOptions.Center, autoSizeMin: 18f);
            lbl.outlineWidth = 0.22f;
            lbl.outlineColor = new Color32(8, 12, 22, 240);

            PositionPopupOnScreen(rt, worldPos);
            _popups.Add(new FloatingPopup { Rect = rt, Label = lbl, WorldPos = worldPos, Age = 0f, Duration = 1.35f });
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
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = _popups[i];
                p.Age += Time.unscaledDeltaTime;
                if (p.Age >= p.Duration || p.Rect == null)
                {
                    if (p.Rect != null) Destroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }

                p.WorldPos += Vector3.up * (Time.unscaledDeltaTime * 0.95f);
                float norm = p.Age / p.Duration;
                float scale = norm < 0.14f ? Mathf.Lerp(0.65f, 1.18f, norm / 0.14f) : Mathf.Lerp(1.18f, 0.96f, (norm - 0.14f) / 0.86f);
                p.Rect.localScale = Vector3.one * scale;

                Color c = p.Label.color;
                c.a = norm > 0.65f ? Mathf.Lerp(1f, 0f, (norm - 0.65f) / 0.35f) : 1f;
                p.Label.color = c;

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
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);

            CombatUnitRuntime boss = GetFocusedBoss();
            if (boss != null && _bossHpFill != null)
            {
                float targetHp = (float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP);
                _bossDisplayedHpRatio = Mathf.Lerp(_bossDisplayedHpRatio, targetHp, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
                _bossTrailHpRatio = Mathf.Lerp(_bossTrailHpRatio, targetHp, 1f - Mathf.Exp(-3.2f * Time.unscaledDeltaTime));
                SetBarWidth(_bossHpFill, _bossDisplayedHpRatio);
                SetBarWidth(_bossHpTrail, Mathf.Max(_bossDisplayedHpRatio, _bossTrailHpRatio));
            }

            CombatUnitRuntime active = battle.ActiveUnit;
            bool isPlayerTurn = battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;
            SkillDefinitionSO previewSkill = isPlayerTurn ? ResolvePreviewSkill(active) : null;
            SkillImpactPreview pv = (isPlayerTurn && boss != null && boss.IsAlive && previewSkill != null)
                ? CombatMath.PreviewSkillImpact(active, previewSkill, boss, battle.PendingTemperTier)
                : default;

            if (boss != null)
            {
                for (int i = 0; i < _phaseCrystals.Count; i++)
                {
                    bool intact = i < boss.PhaseStacks && boss.IsPhased;
                    bool willStrip = isPlayerTurn && intact && i >= (boss.PhaseStacks - pv.PhaseStacksStripped);
                    if (willStrip)
                        _phaseCrystals[i].color = Color.Lerp(ColGold, Color.white, pulse);
                    else
                        _phaseCrystals[i].color = intact ? ColSkyCyan : ColPipOff;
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

                if (_temperButtonBg != null && boss.IsPhased && battle.PendingTemperTier == 0 && active.CurrentMettle > 0)
                {
                    _temperButtonBg.color = Color.Lerp(new Color(0.50f, 0.34f, 0.06f, 0.98f), ColGold, pulse * 0.85f);
                    _temperButtonText.color = Color.Lerp(Color.white, Color.black, pulse * 0.75f);
                }
            }

            bool battleOver = battle.CurrentState == BattleState.Victory || battle.CurrentState == BattleState.Defeat;
            for (int i = 0; i < _partyCards.Count && i < battle.PlayerUnits.Count; i++)
            {
                CombatUnitRuntime ally = battle.PlayerUnits[i];
                PartyCardWidget card = _partyCards[i];
                if (ally.CanTriggerBurst && !battleOver)
                {
                    card.BurstRing.color = Color.Lerp(ColGold, Color.white, pulse);
                    card.BurstRing.transform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1.06f, pulse);
                }
                else
                {
                    card.BurstRing.transform.localScale = Vector3.one;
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
            TMP_FontAsset fallbackFont = TMP_Settings.defaultFontAsset != null
                ? TMP_Settings.defaultFontAsset
                : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            _font = (uiTheme != null && uiTheme.BodyFont != null) ? uiTheme.BodyFont : fallbackFont;
            _displayFont = (uiTheme != null && uiTheme.DisplayFont != null) ? uiTheme.DisplayFont : _font;
            _numericFont = (uiTheme != null && uiTheme.NumericFont != null) ? uiTheme.NumericFont : _font;

            var canvasGo = new GameObject("BeyondTheBlue_AnimeHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            // 1280x720 height-matched scaling keeps SDF typography ~2.2x larger and razor sharp even in docked Editor panes!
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

            _cutInBannerAccent = CreateImage("CutInAccent", root, null, ColGold);
            SetAnchored(_cutInBannerAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(7f, -18f));

            Image topRule = CreateImage("CutInTopRule", root, null, ColGold);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-20f, 3f));

            _cutInHeroLabel = CreateTmp("CutInHero", root, "UNBITTEN DECREE  //  SORAIA KAEL", 14.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
            SetAnchored(_cutInHeroLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(-36f, 24f));

            _cutInSkillLabel = CreateTmp("CutInSkill", root, "DECREE: GATEBREAKER", 29f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 20f, fontOverride: _displayFont);
            _cutInSkillLabel.outlineWidth = 0.18f;
            _cutInSkillLabel.outlineColor = new Color32(14, 18, 34, 240);
            SetAnchored(_cutInSkillLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(24f, 10f), new Vector2(-36f, 46f));

            _cutInBannerRoot = root.gameObject;
            _cutInBannerRoot.SetActive(false);
        }

        private void BuildTopBossPanel(RectTransform parent)
        {
            RectTransform panel = CreatePanel("BossHudPanel", parent, ColBgDark, new Vector2(540f, 132f), withGoldFiligree: true);
            AnchorTopCenter(panel, new Vector2(0f, -10f));

            Image topLine = CreateImage("TopStripe", panel, null, ColCrimsonBar);
            SetAnchored(topLine.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-18f, 4f));

            // Row 1: Regal Engraved Boss Name (CinzelDecorative!) + Phase Veil crystals
            _bossNameText = CreateTmp("BossName", panel, "WARDEN VEYR", 22f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 16f, fontOverride: _displayFont);
            SetAnchored(_bossNameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(290f, 26f));

            _phaseLabelText = CreateTmp("PhaseLabel", panel, "VEIL (2)", 15f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight, autoSizeMin: 12f, fontOverride: _numericFont);
            SetAnchored(_phaseLabelText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-108f, -9f), new Vector2(124f, 24f));

            for (int i = 0; i < 3; i++)
            {
                Image crystal = CreateImage($"PhaseCrystal_{i}", panel, _sprites.HexCrystal, ColPipOff);
                SetAnchored(crystal.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f - i * 30f, -8f), new Vector2(26f, 26f));
                _phaseCrystals.Add(crystal);
            }
            _phaseCrystals.Reverse();

            // Row 2: Thick Slanted HP Bar with big crisp Rajdhani HP numbers
            RectTransform hpTrack = CreateSlantedMaskedBar("BossHpTrack", panel, new Vector2(16f, -38f), new Vector2(508f, 24f), new Color(0.16f, 0.08f, 0.13f, 0.94f));
            _bossHpTrail = CreateSolidBarFill("HpTrail", hpTrack, new Color(1f, 0.93f, 0.85f, 0.78f));
            _bossHpFill = CreateSolidBarFill("HpFill", hpTrack, ColCrimsonBar);

            _bossHpText = CreateTmp("BossHpText", panel, "11,500 / 11,500", 17.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineRight, autoSizeMin: 13f, fontOverride: _numericFont);
            _bossHpText.outlineWidth = 0.24f;
            _bossHpText.outlineColor = new Color32(10, 12, 20, 245);
            SetAnchored(_bossHpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -38f), new Vector2(492f, 24f));

            // Row 3: Slanted Guard Bar + Live Flashing Preview Segment
            RectTransform guardTrack = CreateSlantedMaskedBar("BossGuardTrack", panel, new Vector2(16f, -66f), new Vector2(508f, 14f), new Color(0.11f, 0.16f, 0.24f, 0.98f));
            _bossGuardFill = CreateSolidBarFill("GuardFill", guardTrack, new Color(0.92f, 0.96f, 1f, 1f));
            _bossGuardPreview = CreateSolidBarFill("GuardPreview", guardTrack, ColGold);
            _bossGuardPreview.gameObject.SetActive(false);

            // Row 4: Guard + Weaknesses on left (x=16..296), clean 20px gap, Next Intent on right (x=316..524)
            _bossGuardText = CreateTmp("BossGuardText", panel, "GUARD 80/80  |  IRON / SOLAR / GALE", 14f, FontStyles.Bold, ColTextIce, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
            SetAnchored(_bossGuardText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -84f), new Vector2(280f, 22f));

            _bossIntentText = CreateTmp("BossIntent", panel, "NEXT: Meridian Flood", 14f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineRight, autoSizeMin: 11f);
            SetAnchored(_bossIntentText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -84f), new Vector2(208f, 22f));

            // Row 5: Bright High-Contrast Active Status Badges
            _bossStatusText = CreateTmp("BossStatuses", panel, "STATUS: None", 13.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
            SetAnchored(_bossStatusText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -106f), new Vector2(508f, 22f));

            // High-Contrast Callout Pill right under Boss Panel
            RectTransform warnRect = CreatePanel("BossWarningPill", parent, new Color(0.68f, 0.12f, 0.16f, 0.97f), new Vector2(540f, 34f));
            AnchorTopCenter(warnRect, new Vector2(0f, -148f));
            _bossWarningBg = warnRect.GetComponent<Image>();
            _bossWarningText = CreateTmp("WarningText", warnRect, "", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 12f);
            SetAnchored(_bossWarningText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -4f));
            warnRect.gameObject.SetActive(false);
        }

        private void BuildLeftTurnOrderPanel(RectTransform parent)
        {
            RectTransform panel = CreatePanel("TurnOrderPanel", parent, ColBgDark, new Vector2(216f, 218f));
            SetAnchored(panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -10f), new Vector2(216f, 218f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", panel, "TURN ORDER", 15f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -6f), new Vector2(192f, 24f));

            for (int i = 0; i < 4; i++)
            {
                RectTransform row = CreatePanel($"TurnRow_{i}", panel, ColBgCard, new Vector2(196f, 40f));
                SetAnchored(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f - i * 44f), new Vector2(196f, 40f));

                Image stripe = CreateImage("Stripe", row, null, ColSkyCyan);
                SetAnchored(stripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4f, -14f));

                TextMeshProUGUI tag = CreateTmp("Tag", row, i == 0 ? "NOW" : $"#{i + 1}", 13f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
                SetAnchored(tag.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(44f, 24f));

                TextMeshProUGUI name = CreateTmp("Name", row, "Unit", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
                SetAnchored(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(102f, 24f));

                TextMeshProUGUI av = CreateTmp("AV", row, "0", 13.5f, FontStyles.Bold, ColTextSoft, TextAlignmentOptions.MidlineRight, autoSizeMin: 11f);
                SetAnchored(av.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(30f, 24f));

                _turnSlots.Add(new TurnSlotWidget { Root = row.gameObject, Bg = row.GetComponent<Image>(), FactionBar = stripe, TagText = tag, NameText = name, AvText = av });
            }
        }

        private void BuildTopRightToolbarAndLog(RectTransform parent)
        {
            RectTransform bar = CreatePanel("TopRightBar", parent, ColBgDark, new Vector2(356f, 44f));
            SetAnchored(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(356f, 44f));

            CreateActionButton("BtnHub", bar, "Hub [H]", new Vector2(-138f, 0f), new Vector2(66f, 30f), new Color(0.14f, 0.34f, 0.56f, 0.98f), () =>
            {
                if (_hubController != null)
                {
                    if (_hubController.ShouldReturnToOverworld) _hubController.ReturnToOverworldAfterBattle(false);
                    else _hubController.EnterSanctuaryHome();
                }
            }, 13f);
            CreateActionButton("BtnFruits", bar, "Fruits [F]", new Vector2(-66f, 0f), new Vector2(70f, 30f), ColBgCardActive, ToggleFruitModal, 13f);
            CreateActionButton("BtnGacha", bar, "Gate [G]", new Vector2(6f, 0f), new Vector2(68f, 30f), new Color(0.68f, 0.44f, 0.08f, 0.98f), () =>
            {
                if (_hubController != null) _hubController.OpenHorizonGate();
                else ToggleGachaModal();
            }, 13f);
            CreateActionButton("BtnLog", bar, "Log [L]", new Vector2(76f, 0f), new Vector2(62f, 30f), ColBgCardActive, () => { if (_logPanel != null) _logPanel.SetActive(!_logPanel.activeSelf); }, 13f);
            CreateActionButton("BtnReset", bar, "Reset", new Vector2(142f, 0f), new Vector2(58f, 30f), new Color(0.58f, 0.16f, 0.20f, 0.98f), () => { if (battle != null) battle.RestartBattle(); }, 13f);

            RectTransform logRect = CreatePanel("CombatLogPanel", parent, ColBgDark, new Vector2(360f, 210f));
            SetAnchored(logRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -60f), new Vector2(360f, 210f));
            logRect.gameObject.AddComponent<RectMask2D>();
            _logBodyText = CreateTmp("LogText", logRect, "", 13.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true);
            SetAnchored(_logBodyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -16f));
            _logPanel = logRect.gameObject;
            _logPanel.SetActive(false);
        }

        private void BuildBottomLeftPartyPanel(RectTransform parent)
        {
            // 3 cards x 184px + 14px gaps = 566px (fits cleanly alongside 566px CommandDeck with framed Bust Mini-Portraits!)
            RectTransform container = CreateRect("PartyPanel", parent);
            SetAnchored(container, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), new Vector2(760f, 134f));

            string[] hotkeys = { "Q", "E", "R", "T" };
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                RectTransform card = CreatePanel($"PartyCard_{i}", container, ColBgDark, new Vector2(184f, 128f), withGoldFiligree: true);
                SetAnchored(card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 191f, 0f), new Vector2(184f, 128f));

                Image accent = CreateImage("Accent", card, null, ColSkyCyan);
                SetAnchored(accent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-12f, 4f));

                // Framed Mini Studio Bust Portrait (40x40) on top-left of every Battle Party Card!
                RectTransform pBox = CreatePanel("PortraitBox", card, ColBgCard, new Vector2(40f, 40f), withGoldFiligree: true);
                SetAnchored(pBox, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -9f), new Vector2(40f, 40f));
                Image pImg = CreateImage("PortraitImg", pBox, null, Color.white);
                pImg.preserveAspect = true;
                SetAnchored(pImg.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
                pImg.gameObject.SetActive(false);

                TextMeshProUGUI name = CreateTmp("Name", card, "Hero", 15.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 12f);
                SetAnchored(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -8f), new Vector2(122f, 22f));

                TextMeshProUGUI path = CreateTmp("Path", card, "UNBITTEN", 11.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 9.5f);
                SetAnchored(path.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -30f), new Vector2(120f, 18f));

                RectTransform hpTrack = CreateSlantedMaskedBar("HpTrack", card, new Vector2(10f, -55f), new Vector2(106f, 14f), new Color(0.10f, 0.15f, 0.22f, 0.94f));
                Image hpFill = CreateSolidBarFill("HpFill", hpTrack, ColEmerald);

                TextMeshProUGUI hpText = CreateTmp("HpText", card, "2,800 / 2,800", 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f, fontOverride: _numericFont);
                SetAnchored(hpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -71f), new Vector2(110f, 18f));

                var pips = new List<Image>();
                for (int p = 0; p < 5; p++)
                {
                    Image pip = CreateImage($"MtPip_{p}", card, _sprites.DiamondPip, ColPipOff);
                    SetAnchored(pip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f + p * 20f, -93f), new Vector2(17f, 17f));
                    pips.Add(pip);
                }

                RectTransform enTrack = CreateSlantedMaskedBar("EnergyTrack", card, new Vector2(10f, -114f), new Vector2(106f, 8f), new Color(0.12f, 0.14f, 0.22f, 0.94f));
                Image enFill = CreateSolidBarFill("EnergyFill", enTrack, ColGold);

                // Big crisp circular Burst button nestled cleanly inside BurstRing
                RectTransform burstWrap = CreateRect("BurstWrap", card);
                SetAnchored(burstWrap, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 14f), new Vector2(56f, 56f));

                Button bBtn = CreateCircleButton("BurstBtn", burstWrap, ColBgCard, () =>
                {
                    if (IsModalBlockingCombatInput()) return;
                    if (battle != null && slotIdx < battle.PlayerUnits.Count)
                        battle.TryEnqueueBurst(battle.PlayerUnits[slotIdx]);
                });
                SetAnchored(bBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));

                Image ring = CreateImage("BurstRing", burstWrap, _sprites.BurstRing, ColPipOff);
                StretchFull(ring.rectTransform);

                TextMeshProUGUI bTxt = CreateTmp("BurstTxt", bBtn.GetComponent<RectTransform>(), $"{hotkeys[i]}\n50%", 14.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, wrap: true, autoSizeMin: 10.5f, fontOverride: _numericFont);
                bTxt.lineSpacing = -4f;
                SetAnchored(bTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -6f));

                card.gameObject.SetActive(false);
                _partyCards.Add(new PartyCardWidget
                {
                    Root = card.gameObject,
                    Bg = card.GetComponent<Image>(),
                    AccentBar = accent,
                    PortraitImg = pImg,
                    NameText = name,
                    PathText = path,
                    HpFill = hpFill,
                    HpText = hpText,
                    MettlePips = pips,
                    EnergyFill = enFill,
                    BurstButton = bBtn,
                    BurstButtonBg = bBtn.GetComponent<Image>(),
                    BurstRing = ring,
                    BurstButtonText = bTxt
                });
            }
        }

        private void BuildBottomRightCommandDeck(RectTransform parent)
        {
            RectTransform deck = CreateRect("CommandDeck", parent);
            SetAnchored(deck, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(566f, 208f));

            // 1. Sleek High-Contrast Skill Preview Strip (66px tall, crisp 2-row readout)
            RectTransform previewPanel = CreatePanel("SkillPreviewPanel", deck, ColBgDark, new Vector2(566f, 66f));
            SetAnchored(previewPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(566f, 66f));
            previewPanel.gameObject.AddComponent<RectMask2D>();
            _skillPreviewRoot = previewPanel.gameObject;

            _previewAccentBar = CreateImage("PreviewStripe", previewPanel, null, ColSkyCyan);
            SetAnchored(_previewAccentBar.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(4f, -18f));

            _previewTitleText = CreateTmp("PreviewTitle", previewPanel, "MERIDIAN CLEAVER", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f);
            SetAnchored(_previewTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -6f), new Vector2(236f, 24f));

            _previewStatsText = CreateTmp("PreviewStats", previewPanel, "", 15f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineRight, autoSizeMin: 11.5f);
            SetAnchored(_previewStatsText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -6f), new Vector2(300f, 24f));

            _previewDescText = CreateTmp("PreviewDesc", previewPanel, "", 13.5f, FontStyles.Normal, ColTextIce, TextAlignmentOptions.TopLeft, wrap: true, autoSizeMin: 11.5f);
            _previewDescText.maxVisibleLines = 2;
            SetAnchored(_previewDescText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(14f, -31f), new Vector2(-26f, 32f));

            // 2. Main Interactive Command Panel (136px tall)
            RectTransform cmd = CreatePanel("ActiveCommandPanel", deck, ColBgDark, new Vector2(566f, 136f));
            SetAnchored(cmd, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(566f, 136f));
            _commandRoot = cmd.gameObject;

            _activeHeroLabel = CreateTmp("ActiveHero", cmd, "SORAIA KAEL", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f);
            SetAnchored(_activeHeroLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(138f, 26f));

            TextMeshProUGUI spLbl = CreateTmp("SpLabel", cmd, "SP", 14f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineRight);
            SetAnchored(spLbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -9f), new Vector2(26f, 24f));

            for (int i = 0; i < BattleConstants.MaxSquadSP; i++)
            {
                Image spPip = CreateImage($"SpPip_{i}", cmd, _sprites.DiamondPip, ColSkyCyan);
                SetAnchored(spPip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(182f + i * 21f, -11f), new Vector2(19f, 19f));
                _spPips.Add(spPip);
            }

            // Prominent [SHIFT] TEMPER Power Toggle
            _temperButton = CreatePanelButton("TemperToggleBtn", cmd, ColBgCardActive, () =>
            {
                if (IsModalBlockingCombatInput()) return;
                if (battle != null) battle.CycleTemperTier();
            });
            SetAnchored(_temperButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(262f, 32f));
            _temperButtonBg = _temperButton.GetComponent<Image>();
            _temperButtonText = CreateTmp("TemperText", _temperButton.GetComponent<RectTransform>(), "[SHIFT] TEMPER: OFF", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, autoSizeMin: 11f);
            SetAnchored(_temperButtonText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -2f));

            // 4 Skill Cards (4 * 132 + 3 * 6 + 20 = 566px exact!)
            string[] slotTags = { "BASIC", "STYLE", "FRUIT", "BURST" };
            for (int i = 0; i < 4; i++)
            {
                int slotNum = i + 1;
                Button btn = CreatePanelButton($"SkillBtn_{slotNum}", cmd, ColBgCard, () =>
                {
                    if (IsModalBlockingCombatInput()) return;
                    if (battle != null) battle.SubmitPlayerSkill(slotNum);
                });
                RectTransform brt = btn.GetComponent<RectTransform>();
                SetAnchored(brt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f + i * 138f, 10f), new Vector2(132f, 84f));

                Image topAccent = CreateImage("TopAccent", brt, null, i == 3 ? ColGold : ColSkyCyan);
                SetAnchored(topAccent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-10f, 4f));

                TextMeshProUGUI keyBadge = CreateTmp("KeyBadge", brt, $"[{slotNum}] {slotTags[i]}", 12.5f, FontStyles.Bold, ColTextSoft, TextAlignmentOptions.MidlineLeft, autoSizeMin: 10.5f);
                SetAnchored(keyBadge.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(8f, -6f), new Vector2(-16f, 18f));

                TextMeshProUGUI skillName = CreateTmp("SkillName", brt, "Skill", 15.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, wrap: true, autoSizeMin: 12f);
                skillName.maxVisibleLines = 2;
                skillName.lineSpacing = -6f;
                SetAnchored(skillName.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(-16f, 36f));

                TextMeshProUGUI costTxt = CreateTmp("CostText", brt, "+1 SP", 13.5f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 11f);
                SetAnchored(costTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.52f, 0f), new Vector2(0f, 0f), new Vector2(8f, 5f), new Vector2(-8f, 18f));

                TextMeshProUGUI subTag = CreateTmp("SubTag", brt, "", 12.5f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineRight, autoSizeMin: 10.5f);
                SetAnchored(subTag.rectTransform, new Vector2(0.48f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 5f), new Vector2(-8f, 18f));

                var hover = btn.gameObject.AddComponent<UiHoverRelay>();
                hover.OnHoverEnter += () => { _hoveredSkillSlot = slotNum; RefreshLivePreview(); };
                hover.OnHoverExit += () => { if (_hoveredSkillSlot == slotNum) { _hoveredSkillSlot = 0; RefreshLivePreview(); } };

                _skillCards[i] = new SkillCardWidget
                {
                    Button = btn,
                    Bg = btn.GetComponent<Image>(),
                    AccentTop = topAccent,
                    KeyBadgeText = keyBadge,
                    NameText = skillName,
                    CostText = costTxt,
                    SubTagText = subTag
                };
            }

            RectTransform waitRect = CreatePanel("WaitingBanner", deck, ColBgDark, new Vector2(566f, 64f));
            SetAnchored(waitRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(566f, 64f));
            _waitingBannerText = CreateTmp("WaitTxt", waitRect, "ACTION IN PROGRESS — Press glowing [Q / E / R] to Cut-In!", 16f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 13f);
            SetAnchored(_waitingBannerText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20f, -8f));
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

            RectTransform modal = CreatePanel("FruitSwapperModal", scrimRt, new Color(0.04f, 0.07f, 0.13f, 0.97f), new Vector2(640f, 360f));
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 360f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "DRIFTFRUIT SWAPPER (Player Turn • Owned Fruits)", 18f, FontStyles.Bold, ColSkyCyan, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f);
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

            RectTransform modal = CreatePanel("GachaModal", scrimRt, new Color(0.04f, 0.07f, 0.13f, 0.97f), new Vector2(650f, 440f));
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(650f, 440f));

            TextMeshProUGUI hdr = CreateTmp("Hdr", modal, "HORIZON GATE — MODEL-C GACHA TESTER", 18f, FontStyles.Bold, ColGold, TextAlignmentOptions.MidlineLeft, autoSizeMin: 14f);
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

            RectTransform overlay = CreatePanel("BattleEndCard", blockerRt, new Color(0.04f, 0.06f, 0.12f, 0.98f), new Vector2(660f, 256f));
            SetAnchored(overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(660f, 256f));

            Image topRule = CreateImage("EndRule", overlay, null, ColGold);
            SetAnchored(topRule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-20f, 4f));

            _endTitleText = CreateTmp("EndTitle", overlay, "VICTORY!", 28f, FontStyles.Bold, ColGold, TextAlignmentOptions.Center, autoSizeMin: 20f);
            SetAnchored(_endTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-36f, 38f));

            _endRewardText = CreateTmp("EndReward", overlay, "", 16f, FontStyles.Bold, ColEmerald, TextAlignmentOptions.Center, autoSizeMin: 12f);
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

                TextMeshProUGUI name = CreateTmp("HeroName", row, ally.DisplayName, 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, autoSizeMin: 13f);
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
                w.Bg.color = isActive ? ColBgCardActive : ColBgCard;
                w.FactionBar.color = u.Faction == UnitFaction.Player ? ColSkyCyan : ColCrimsonBar;
                w.TagText.text = isActive ? "NOW" : (i == 1 ? "NEXT" : $"#{i + 1}");
                w.TagText.color = isActive ? ColGold : ColTextSoft;
                w.NameText.text = u.DisplayName ?? "Unit";
                w.AvText.text = $"{Mathf.RoundToInt(u.ActionValue)}";
            }
        }

        private void RefreshBossPanel()
        {
            CombatUnitRuntime boss = GetFocusedBoss();
            if (boss == null || boss.CharacterDef == null) return;

            _bossNameText.text = (boss.DisplayName ?? "BOSS").ToUpperInvariant();
            _bossHpText.text = $"{boss.CurrentHP:N0} / {boss.MaxHP:N0}";

            float hpRatio = (float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP);
            if (!Application.isPlaying || _lastFocusedBoss != boss)
            {
                _lastFocusedBoss = boss;
                _bossDisplayedHpRatio = hpRatio;
                _bossTrailHpRatio = hpRatio;
                SetBarWidth(_bossHpFill, hpRatio);
                SetBarWidth(_bossHpTrail, hpRatio);
            }

            float guardRatio = boss.MaxGuard > 0 ? (float)boss.CurrentGuard / boss.MaxGuard : 0f;
            SetBarWidth(_bossGuardFill, guardRatio);

            string weakList = boss.CharacterDef.Weaknesses != null && boss.CharacterDef.Weaknesses.Length > 0
                ? string.Join(" / ", boss.CharacterDef.Weaknesses).ToUpperInvariant()
                : "NONE";
            _bossGuardText.text = boss.IsGuardBroken
                ? "GUARD BROKEN! (+35% DMG)"
                : $"GUARD {boss.CurrentGuard}/{boss.MaxGuard}  |  {weakList}";
            _bossGuardText.color = boss.IsGuardBroken ? ColMolten : ColTextIce;

            _bossIntentText.text = boss.TelegraphedIntent ?? "";
            string st = FormatStatuses(boss);
            _bossStatusText.text = st == "None" ? "EFFECTS: None" : $"EFFECTS: {st}";
            _bossStatusText.color = st == "None" ? ColTextSoft : ColSkyCyan;

            for (int i = 0; i < _phaseCrystals.Count; i++)
            {
                bool activeCrystal = i < boss.PhaseStacks && boss.IsPhased;
                _phaseCrystals[i].color = activeCrystal ? ColSkyCyan : ColPipOff;
            }
            _phaseLabelText.text = boss.IsPhased
                ? $"VEIL ({boss.PhaseStacks})"
                : (boss.HasStatus(StatusType.Solidified) ? "SOLIDIFIED!" : "VEIL DOWN");
            _phaseLabelText.color = boss.HasStatus(StatusType.Solidified) ? ColGold : (boss.IsPhased ? ColSkyCyan : ColTextSoft);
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
                card.Bg.color = isTurn ? ColBgCardActive : ColBgDark;
                card.AccentBar.color = isTurn ? ColGold : ally.CharacterDef.SignatureAccentColor;
                card.NameText.text = ally.DisplayName ?? "Hero";
                if (card.PortraitImg != null)
                {
                    Sprite pSp = ally.CharacterDef.PortraitSprite;
                    card.PortraitImg.sprite = pSp;
                    card.PortraitImg.gameObject.SetActive(pSp != null);
                }

                string fruitLabel = !ally.IsUnbitten && ally.EquippedFruit != null && !string.IsNullOrEmpty(ally.EquippedFruit.DisplayName)
                    ? ally.EquippedFruit.DisplayName.Replace(" Fruit", "").ToUpperInvariant()
                    : "UNBITTEN";
                card.PathText.text = fruitLabel;
                card.PathText.color = ally.IsUnbitten ? ColGold : ColSkyCyan;

                float hpRatio = (float)ally.CurrentHP / Mathf.Max(1, ally.MaxHP);
                SetBarWidth(card.HpFill, hpRatio);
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
                SetBarWidth(card.EnergyFill, enRatio);
                int enPct = Mathf.RoundToInt(enRatio * 100f);

                bool ready = ally.CanTriggerBurst && !battleOver;
                card.BurstButton.interactable = ready;
                card.BurstButtonBg.color = ready ? ColGold : ColBgCard;
                card.BurstRing.color = ready ? ColGold : ColSkyCyan * new Color(0.55f, 0.55f, 0.55f, 0.7f);
                card.BurstButtonText.text = ready ? $"{keys[i]}\nULT!" : $"{keys[i]}\n{enPct}%";
                card.BurstButtonText.color = ready ? Color.black : Color.white;
            }
        }

        private void RefreshCommandDeck()
        {
            CombatUnitRuntime active = battle.ActiveUnit;
            bool isPlayerTurn = battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;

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

            for (int i = 0; i < _spPips.Count; i++)
                _spPips[i].color = i < battle.SquadSP ? ColSkyCyan : ColPipOff;

            int tier = battle.PendingTemperTier;
            bool hasMettle = active.CurrentMettle > 0;
            _temperButton.interactable = hasMettle;
            if (!hasMettle)
            {
                _temperButtonBg.color = ColPipOff;
                _temperButtonText.text = "[SHIFT] TEMPER (0 MT)";
                _temperButtonText.color = ColTextSoft;
            }
            else if (tier == 0)
            {
                _temperButtonBg.color = ColBgCardActive;
                _temperButtonText.text = $"[SHIFT] TEMPER: OFF ({active.CurrentMettle} MT)";
                _temperButtonText.color = Color.white;
            }
            else
            {
                _temperButtonBg.color = tier >= 2 ? ColMolten : ColGold;
                _temperButtonText.text = tier >= 2
                    ? "[SHIFT] TEMPER T2! (Breaks 2 Veil)"
                    : "[SHIFT] TEMPER T1! (Breaks 1 Veil)";
                _temperButtonText.color = Color.black;
            }

            ConfigureSkillCard(0, "[1] BASIC", active.BasicSkill, "+1 SP", active.IsUnbitten ? "+2 MT" : "+1 MT", true, ColSkyCyan);

            int styleCost = active.StyleSkill != null ? active.StyleSkill.SpCost : 1;
            bool canStyle = active.StyleSkill != null && battle.SquadSP >= styleCost;
            ConfigureSkillCard(1, "[2] STYLE", active.StyleSkill, $"-{styleCost} SP", canStyle ? (active.IsUnbitten ? "+1 MT" : "SKILL") : "NO SP", canStyle, ColSkyCyan);

            SkillDefinitionSO btn3 = active.Button3Skill;
            int btn3Cost = btn3 != null ? btn3.SpCost : 1;
            bool silenced = !active.IsUnbitten && !active.CanUseFruitSkill;
            bool canBtn3 = btn3 != null && !silenced && battle.SquadSP >= btn3Cost;
            string btn3Header = active.IsUnbitten ? "[3] OATH" : "[3] FRUIT";
            string btn3Reason = silenced ? "SILENCED" : (battle.SquadSP < btn3Cost ? "NO SP" : (active.IsUnbitten ? "OATH" : "FRUIT"));
            ConfigureSkillCard(2, btn3Header, btn3, btn3Cost == 0 ? "0 SP" : $"-{btn3Cost} SP", btn3Reason, canBtn3, active.IsUnbitten ? ColGold : ColVioletBright);

            bool canBurst = active.CanTriggerBurst;
            int burstPct = Mathf.RoundToInt(100f * active.CurrentEnergy / Mathf.Max(1, active.MaxEnergy));
            ConfigureSkillCard(3, "[4] BURST", active.BurstSkill, "0 SP", canBurst ? "READY!" : $"{burstPct}%", canBurst, ColGold, isChargingTag: !canBurst);
        }

        private void ConfigureSkillCard(int index, string headerTag, SkillDefinitionSO skill, string costStr, string subTag, bool canUse, Color accent, bool isChargingTag = false)
        {
            SkillCardWidget card = _skillCards[index];
            card.Button.interactable = canUse && skill != null;
            card.Bg.color = canUse ? ColBgCard : ColBgDisabled;
            card.AccentTop.color = canUse ? accent : ColPipOff;
            card.KeyBadgeText.text = headerTag;
            card.KeyBadgeText.color = canUse ? accent : ColTextSoft;
            card.NameText.text = skill != null ? (skill.SkillName ?? "Skill") : "--";
            card.NameText.color = canUse ? Color.white : ColTextSoft;
            card.CostText.text = costStr;
            card.CostText.color = canUse ? ColSkyCyan : ColTextSoft;
            card.SubTagText.text = subTag;
            card.SubTagText.color = canUse ? ColGold : (isChargingTag ? ColTextIce : ColCoralWarn);
        }

        private void RefreshLivePreview()
        {
            CombatUnitRuntime active = battle != null ? battle.ActiveUnit : null;
            CombatUnitRuntime boss = GetFocusedBoss();
            bool isPlayerTurn = battle != null && battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;

            if (!isPlayerTurn || boss == null || !boss.IsAlive)
            {
                if (_bossGuardPreview != null) _bossGuardPreview.gameObject.SetActive(false);
                if (_bossWarningBg != null) _bossWarningBg.gameObject.SetActive(false);
                return;
            }

            SkillDefinitionSO skill = ResolvePreviewSkill(active);
            if (skill == null) return;

            _previewTitleText.text = (skill.SkillName ?? "SKILL").ToUpperInvariant();
            _previewDescText.text = !string.IsNullOrEmpty(skill.Description)
                ? skill.Description
                : "Strikes the target and builds Burst Energy.";

            SkillImpactPreview pv = CombatMath.PreviewSkillImpact(active, skill, boss, battle.PendingTemperTier);

            if (!pv.DealsDamage)
            {
                _previewStatsText.text = "SAFE SUPPORT / DEBUFF (No Backlash)";
                _previewStatsText.color = ColSkyCyan;
                _previewAccentBar.color = ColSkyCyan;
                _bossGuardPreview.gameObject.SetActive(false);
                _bossWarningBg.gameObject.SetActive(false);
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
                _bossGuardPreview.gameObject.SetActive(true);
            }
            else
            {
                _bossGuardPreview.gameObject.SetActive(false);
            }

            // Crisp high-contrast outcome badge (never dark red on dark navy!)
            if (pv.IsPhasedWarning)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG  (BLOCKED -80%)";
                _previewStatsText.color = ColCoralWarn;
                _previewAccentBar.color = ColCoralWarn;
            }
            else if (pv.WillSolidify && pv.WillBreakGuard)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG  |  SHATTERS VEIL + GUARD!";
                _previewStatsText.color = ColGold;
                _previewAccentBar.color = ColGold;
            }
            else if (pv.WillSolidify)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG  |  SHATTERS VEIL!";
                _previewStatsText.color = ColGold;
                _previewAccentBar.color = ColGold;
            }
            else if (pv.WillBreakGuard)
            {
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG  |  BREAKS GUARD!";
                _previewStatsText.color = ColMolten;
                _previewAccentBar.color = ColMolten;
            }
            else
            {
                string stripNote = pv.PhaseStacksStripped > 0 ? $"  |  -{pv.PhaseStacksStripped} VEIL" : "";
                _previewStatsText.text = $"~{pv.EstimatedDamage:N0} DMG  |  GUARD -{pv.EstimatedGuardDamage}{stripNote}";
                _previewStatsText.color = ColEmerald;
                _previewAccentBar.color = ColEmerald;
            }

            if (pv.IsPhasedWarning)
            {
                _bossWarningBg.gameObject.SetActive(true);
                _bossWarningBg.color = new Color(0.68f, 0.12f, 0.16f, 0.97f);
                _bossWarningText.color = Color.white;
                _bossWarningText.text = active.CurrentMettle > 0
                    ? "VEIL BLOCKS 80% DMG  —  PRESS [SHIFT] TEMPER!"
                    : "VEIL BLOCKS 80% DMG  —  USE BASIC FOR METTLE!";
            }
            else if (pv.WillSolidify || pv.WillBreakGuard)
            {
                _bossWarningBg.gameObject.SetActive(true);
                _bossWarningBg.color = ColGold;
                _bossWarningText.color = Color.black;
                _bossWarningText.text = pv.WillSolidify && pv.WillBreakGuard
                    ? "SHATTERS PHASE VEIL & BREAKS GUARD!"
                    : (pv.WillSolidify ? "TEMPER PIERCE: SHATTERS VEIL (+20% DMG)!" : "GUARD BREAK IMMINENT (+35% DMG & DELAY)!");
            }
            else if (pv.PhaseStacksStripped > 0)
            {
                _bossWarningBg.gameObject.SetActive(true);
                _bossWarningBg.color = new Color(0.10f, 0.36f, 0.56f, 0.97f);
                _bossWarningText.color = Color.white;
                _bossWarningText.text = $"TEMPER READY: PIERCES VEIL & STRIPS {pv.PhaseStacksStripped} STACKS!";
            }
            else
            {
                _bossWarningBg.gameObject.SetActive(false);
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

        // ==================== UI Factory Helpers ====================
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

        private Image CreateSolidBarFill(string name, RectTransform track, Color color)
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

        private static string FormatStatuses(CombatUnitRuntime u)
        {
            if (u == null || u.ActiveStatuses == null || u.ActiveStatuses.Count == 0) return "None";
            var list = new List<string>();
            foreach (var kv in u.ActiveStatuses)
            {
                string label = kv.Key switch
                {
                    StatusType.DefShred => "DEF -30%",
                    StatusType.AtkUp => "ATK +25%",
                    StatusType.Solidified => "SOLIDIFIED +20%",
                    StatusType.SilencedFruit => "FRUIT SILENCED",
                    StatusType.ShiftStance => "SHIFT STANCE",
                    StatusType.EchoMark => "ECHO MARK",
                    _ => kv.Key.ToString()
                };
                list.Add($"[{label} {kv.Value}T]");
            }
            return string.Join("  ", list);
        }
    }
}
