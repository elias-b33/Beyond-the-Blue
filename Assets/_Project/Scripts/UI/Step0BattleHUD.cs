using System;
using System.Collections.Generic;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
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
    /// Milestone 1A: Self-explanatory Honkai-inspired uGUI Combat HUD (Fresh-Eye audited & hardened).
    /// - 9-sliced SlantedBarMask + Unity Mask clipping (zero bar bleed at any HP/Guard ratio)
    /// - Proper circular BurstBtn nested cleanly inside BurstRing
    /// - InputSystemUIInputModule with AssignDefaultActions() + Frame-1 safe StandaloneInputModule disable
    /// - Live Guard Break & Phase Veil shatter previews with clean restore on hover exit/turn end
    /// - Safe ASCII glyphs only (zero missing Unicode tofu boxes in LegacyRuntime.ttf)
    /// </summary>
    public class Step0BattleHUD : MonoBehaviour
    {
        [SerializeField] private CombatStateMachine battle;
        [SerializeField] private BannerDefinitionSO testBanner;

        // Palette
        private static readonly Color ColBgDark = new Color(0.05f, 0.08f, 0.14f, 0.90f);
        private static readonly Color ColBgCard = new Color(0.08f, 0.13f, 0.22f, 0.93f);
        private static readonly Color ColBgCardActive = new Color(0.11f, 0.20f, 0.34f, 0.96f);
        private static readonly Color ColSkyCyan = new Color(0.22f, 0.78f, 0.98f, 1f);
        private static readonly Color ColGold = new Color(0.98f, 0.70f, 0.16f, 1f);
        private static readonly Color ColMolten = new Color(1.00f, 0.44f, 0.12f, 1f);
        private static readonly Color ColCrimson = new Color(0.92f, 0.24f, 0.26f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.86f, 0.56f, 1f);
        private static readonly Color ColViolet = new Color(0.68f, 0.42f, 1.00f, 1f);
        private static readonly Color ColMuted = new Color(0.58f, 0.68f, 0.80f, 1f);
        private static readonly Color ColPipOff = new Color(0.16f, 0.22f, 0.32f, 0.90f);

        private AnimeUiSprites _sprites;
        private Font _font;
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

        private int _hoveredSkillSlot;
        private float _bossDisplayedHpRatio = 1f;
        private float _bossTrailHpRatio = 1f;

        // Top Boss Panel
        private Text _bossNameText;
        private Text _bossHpText;
        private Text _bossGuardText;
        private Text _bossIntentText;
        private Text _bossStatusText;
        private Text _bossWarningText;
        private Image _bossWarningBg;
        private Image _bossHpFill;
        private Image _bossHpTrail;
        private Image _bossGuardFill;
        private Image _bossGuardPreview;
        private readonly List<Image> _phaseCrystals = new List<Image>();
        private Text _phaseLabelText;

        // Left Turn Strip
        private readonly List<TurnSlotWidget> _turnSlots = new List<TurnSlotWidget>();

        // Bottom-Left Party Cards
        private readonly List<PartyCardWidget> _partyCards = new List<PartyCardWidget>();

        // Bottom-Right Command Deck
        private GameObject _skillPreviewRoot;
        private GameObject _commandRoot;
        private GameObject _waitingBannerRoot;
        private Text _waitingBannerText;
        private Text _activeHeroLabel;
        private readonly List<Image> _spPips = new List<Image>();
        private Button _temperButton;
        private Image _temperButtonBg;
        private Text _temperButtonText;
        private Text _previewTitleText;
        private Text _previewDescText;
        private Text _previewStatsText;
        private readonly SkillCardWidget[] _skillCards = new SkillCardWidget[4];

        // Modals & Overlays
        private GameObject _logPanel;
        private Text _logBodyText;
        private GameObject _fruitModal;
        private RectTransform _fruitModalContent;
        private GameObject _gachaModal;
        private Text _gachaHeaderInfo;
        private Text _gachaResultsText;
        private GameObject _endOverlayRoot;
        private Text _endTitleText;
        private Text _endSubtitleText;

        private class TurnSlotWidget
        {
            public GameObject Root;
            public Image Bg;
            public Image FactionBar;
            public Text TagText;
            public Text NameText;
            public Text AvText;
        }

        private class PartyCardWidget
        {
            public GameObject Root;
            public Image Bg;
            public Image AccentBar;
            public Text NameText;
            public Text PathText;
            public Image HpFill;
            public Text HpText;
            public List<Image> MettlePips;
            public Image EnergyFill;
            public Button BurstButton;
            public Image BurstButtonBg;
            public Image BurstRing;
            public Text BurstButtonText;
        }

        private class SkillCardWidget
        {
            public Button Button;
            public Image Bg;
            public Image AccentTop;
            public Text KeyBadgeText;
            public Text NameText;
            public Text CostText;
            public Text SubTagText;
        }

        private class FloatingPopup
        {
            public RectTransform Rect;
            public Text Label;
            public Vector3 WorldPos;
            public float Age;
            public float Duration;
        }

        public void Configure(CombatStateMachine stateMachine, BannerDefinitionSO banner)
        {
            battle = stateMachine;
            testBanner = banner;
            _bannerSnapshot = testBanner != null ? BannerSnapshotMapper.FromAsset(testBanner) : null;
            BindBattleEvents(battle);
            if (_canvas != null) RefreshAllWidgets();
        }

        private void Awake()
        {
            _gachaEngine = new GachaEngine();
            _economyService = new JsonLocalEconomyService();
            _saveData = _economyService.Load();

            if (battle == null)
                battle = FindAnyObjectByType<CombatStateMachine>();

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
            if (_canvas != null) Destroy(_canvas.gameObject);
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
                || (_endOverlayRoot != null && _endOverlayRoot.activeSelf);
        }

        private void HandleHotkeys()
        {
            if (battle == null) return;

            bool pressedF = false, pressedG = false, pressedL = false;
            bool pressed1 = false, pressed2 = false, pressed3 = false, pressed4 = false, pressedShift = false;
            bool pressedQ = false, pressedE = false, pressedR = false, pressedT = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                pressedF = kb.fKey.wasPressedThisFrame;
                pressedG = kb.gKey.wasPressedThisFrame;
                pressedL = kb.lKey.wasPressedThisFrame;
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

            if (pressedF) ToggleFruitModal();
            if (pressedG) ToggleGachaModal();
            if (pressedL && _logPanel != null) _logPanel.SetActive(!_logPanel.activeSelf);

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
            _endTitleText.text = won ? "VICTORY -- SKY ARENA CLEARED!" : "DEFEAT -- REGROUP & RETRY";
            _endTitleText.color = won ? ColGold : ColCrimson;
            _endSubtitleText.text = won
                ? "Warden Veyr's Rift-Mist Veil was shattered! Test Model-C pulls [G] or play again."
                : "Tip: Use [Shift] Temper on Soraia Kael to shatter the Boss's Phase Veil and Guard.";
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

            var go = new GameObject("Popup", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(_floatingLayer, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360f, 48f);

            var lbl = go.GetComponent<Text>();
            lbl.font = _font;
            lbl.fontSize = 26;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = color;
            lbl.text = text;
            lbl.raycastTarget = false;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(2f, -2f);

            // Position IMMEDIATELY on spawn frame so popup never flashes at (0,0) screen center!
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
            if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, null, out Vector2 local))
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
                float scale = norm < 0.14f ? Mathf.Lerp(0.6f, 1.18f, norm / 0.14f) : Mathf.Lerp(1.18f, 0.95f, (norm - 0.14f) / 0.86f);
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

            // Smooth Boss HP + white catch-up trail (with EnemyUnits[0] fallback so bar always reaches 0 on death!)
            CombatUnitRuntime boss = GetFocusedBoss();
            if (boss != null && _bossHpFill != null)
            {
                float targetHp = (float)boss.CurrentHP / Mathf.Max(1, boss.MaxHP);
                _bossDisplayedHpRatio = Mathf.Lerp(_bossDisplayedHpRatio, targetHp, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
                _bossTrailHpRatio = Mathf.Lerp(_bossTrailHpRatio, targetHp, 1f - Mathf.Exp(-3.2f * Time.unscaledDeltaTime));
                SetBarWidth(_bossHpFill, _bossDisplayedHpRatio);
                SetBarWidth(_bossHpTrail, Mathf.Max(_bossDisplayedHpRatio, _bossTrailHpRatio));
            }

            // Always sync Phase Crystal colors (with clean else restore so crystals never stay stuck gold!)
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
                    gCol.a = Mathf.Lerp(0.45f, 0.95f, pulse);
                    _bossGuardPreview.color = gCol;
                }

                if (_temperButtonBg != null && boss.IsPhased && battle.PendingTemperTier == 0 && active.CurrentMettle > 0)
                    _temperButtonBg.color = Color.Lerp(new Color(0.28f, 0.22f, 0.10f, 0.96f), ColGold, pulse * 0.65f);
            }

            // Pulse ready Burst Cut-In rings cleanly
            bool battleOver = battle.CurrentState == BattleState.Victory || battle.CurrentState == BattleState.Defeat;
            for (int i = 0; i < _partyCards.Count && i < battle.PlayerUnits.Count; i++)
            {
                CombatUnitRuntime ally = battle.PlayerUnits[i];
                PartyCardWidget card = _partyCards[i];
                if (ally.CanTriggerBurst && !battleOver)
                {
                    card.BurstRing.color = Color.Lerp(ColGold, Color.white, pulse);
                    card.BurstRing.transform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1.05f, pulse);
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
                oldMod.enabled = false; // Prevent Frame-1 InvalidOperationException!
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
            _sprites = new AnimeUiSprites();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("BeyondTheBlue_AnimeHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _floatingLayer = CreateRect("FloatingPopups", _canvasRect);
            StretchFull(_floatingLayer);

            BuildTopBossPanel();
            BuildLeftTurnOrderPanel();
            BuildTopRightToolbarAndLog();
            BuildBottomLeftPartyPanel();
            BuildBottomRightCommandDeck();
            BuildFruitSwapperModal();
            BuildGachaModal();
            BuildBattleEndOverlay();
        }

        private void BuildTopBossPanel()
        {
            RectTransform panel = CreatePanel("BossHudPanel", _canvasRect, ColBgDark, new Vector2(760f, 162f));
            AnchorTopCenter(panel, new Vector2(0f, -18f));

            Image topLine = CreateImage("TopStripe", panel, null, ColCrimson);
            topLine.rectTransform.anchorMin = new Vector2(0f, 1f);
            topLine.rectTransform.anchorMax = new Vector2(1f, 1f);
            topLine.rectTransform.pivot = new Vector2(0.5f, 1f);
            topLine.rectTransform.sizeDelta = new Vector2(-24f, 4f);
            topLine.rectTransform.anchoredPosition = Vector2.zero;

            _bossNameText = CreateText("BossName", panel, "WARDEN VEYR", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(_bossNameText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -10f), new Vector2(455f, 28f));

            _phaseLabelText = CreateText("PhaseLabel", panel, "PHASE VEIL:", 14, FontStyle.Bold, ColSkyCyan, TextAnchor.MiddleRight, truncateVertical: true);
            SetAnchored(_phaseLabelText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-132f, -12f), new Vector2(145f, 26f));

            for (int i = 0; i < 3; i++)
            {
                Image crystal = CreateImage($"PhaseCrystal_{i}", panel, _sprites.HexCrystal, ColPipOff);
                SetAnchored(crystal.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f - i * 34f, -10f), new Vector2(30f, 30f));
                _phaseCrystals.Add(crystal);
            }
            _phaseCrystals.Reverse();

            // Slanted 9-sliced Masked HP Bar (zero bleed at any ratio!)
            RectTransform hpTrack = CreateSlantedMaskedBar("BossHpTrack", panel, new Vector2(20f, -46f), new Vector2(720f, 24f), new Color(0.14f, 0.08f, 0.12f, 0.96f));
            _bossHpTrail = CreateSolidBarFill("HpTrail", hpTrack, new Color(1f, 0.92f, 0.85f, 0.72f));
            _bossHpFill = CreateSolidBarFill("HpFill", hpTrack, ColCrimson);
            _bossHpText = CreateText("BossHpText", panel, "11,500 / 11,500", 14, FontStyle.Bold, Color.white, TextAnchor.MiddleRight, truncateVertical: true);
            SetAnchored(_bossHpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -46f), new Vector2(700f, 24f));

            // Slanted 9-sliced Masked Guard Bar + Live Flashing Preview Segment
            RectTransform guardTrack = CreateSlantedMaskedBar("BossGuardTrack", panel, new Vector2(20f, -76f), new Vector2(720f, 16f), new Color(0.10f, 0.14f, 0.20f, 0.96f));
            _bossGuardFill = CreateSolidBarFill("GuardFill", guardTrack, new Color(0.88f, 0.94f, 1f, 1f));
            _bossGuardPreview = CreateSolidBarFill("GuardPreview", guardTrack, ColGold);
            _bossGuardPreview.gameObject.SetActive(false);

            // Non-overlapping Guard (x=22..432) and Intent (x=444..738) labels
            _bossGuardText = CreateText("BossGuardText", panel, "GUARD 80 / 80", 13, FontStyle.Bold, new Color(0.85f, 0.92f, 1f), TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(_bossGuardText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -97f), new Vector2(410f, 22f));

            _bossIntentText = CreateText("BossIntent", panel, "NEXT: Meridian Flood", 13, FontStyle.Bold, ColGold, TextAnchor.MiddleRight, truncateVertical: true);
            SetAnchored(_bossIntentText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -97f), new Vector2(294f, 22f));

            _bossStatusText = CreateText("BossStatuses", panel, "Active Effects: None", 13, FontStyle.Normal, ColMuted, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(_bossStatusText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -124f), new Vector2(716f, 24f));

            // Self-Explanatory Live Callout Banner right under Boss Panel
            RectTransform warnRect = CreatePanel("BossWarningPill", _canvasRect, new Color(0.20f, 0.10f, 0.05f, 0.94f), new Vector2(700f, 36f));
            AnchorTopCenter(warnRect, new Vector2(0f, -186f));
            _bossWarningBg = warnRect.GetComponent<Image>();
            _bossWarningText = CreateText("WarningText", warnRect, "", 15, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter, truncateVertical: true);
            StretchFull(_bossWarningText.rectTransform);
            warnRect.gameObject.SetActive(false);
        }

        private void BuildLeftTurnOrderPanel()
        {
            RectTransform panel = CreatePanel("TurnOrderPanel", _canvasRect, ColBgDark, new Vector2(236f, 290f));
            SetAnchored(panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(236f, 290f));

            Text hdr = CreateText("Hdr", panel, "TURN ORDER", 15, FontStyle.Bold, ColSkyCyan, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(208f, 24f));

            for (int i = 0; i < 5; i++)
            {
                RectTransform row = CreatePanel($"TurnRow_{i}", panel, ColBgCard, new Vector2(212f, 44f));
                SetAnchored(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f - i * 48f), new Vector2(212f, 44f));

                Image stripe = CreateImage("Stripe", row, null, ColSkyCyan);
                SetAnchored(stripe.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(6f, -8f));

                Text tag = CreateText("Tag", row, i == 0 ? "NOW" : $"#{i + 1}", 12, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(tag.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(40f, 24f));

                // Strictly non-overlapping: Name x=[58..154], AV x=[158..202]
                Text name = CreateText("Name", row, "Unit", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(96f, 24f));

                Text av = CreateText("AV", row, "0", 12, FontStyle.Normal, ColMuted, TextAnchor.MiddleRight, truncateVertical: true);
                SetAnchored(av.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(42f, 24f));

                _turnSlots.Add(new TurnSlotWidget { Root = row.gameObject, Bg = row.GetComponent<Image>(), FactionBar = stripe, TagText = tag, NameText = name, AvText = av });
            }
        }

        private void BuildTopRightToolbarAndLog()
        {
            RectTransform bar = CreatePanel("TopRightBar", _canvasRect, ColBgDark, new Vector2(360f, 54f));
            SetAnchored(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(360f, 54f));

            CreateActionButton("BtnFruits", bar, "Fruits [F]", new Vector2(-130f, 0f), new Vector2(82f, 34f), ColBgCardActive, ToggleFruitModal);
            CreateActionButton("BtnGacha", bar, "Gacha [G]", new Vector2(-42f, 0f), new Vector2(82f, 34f), ColBgCardActive, ToggleGachaModal);
            CreateActionButton("BtnLog", bar, "Log [L]", new Vector2(46f, 0f), new Vector2(78f, 34f), ColBgCardActive, () => { if (_logPanel != null) _logPanel.SetActive(!_logPanel.activeSelf); });
            CreateActionButton("BtnReset", bar, "Reset", new Vector2(130f, 0f), new Vector2(74f, 34f), new Color(0.42f, 0.14f, 0.18f, 0.95f), () => { if (battle != null) battle.RestartBattle(); });

            // Clipped Collapsible Combat Log (RectMask2D prevents text spilling outside!)
            RectTransform logRect = CreatePanel("CombatLogPanel", _canvasRect, ColBgDark, new Vector2(420f, 224f));
            SetAnchored(logRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -80f), new Vector2(420f, 224f));
            logRect.gameObject.AddComponent<RectMask2D>();
            _logBodyText = CreateText("LogText", logRect, "", 13, FontStyle.Normal, new Color(0.86f, 0.92f, 0.98f), TextAnchor.UpperLeft, truncateVertical: true);
            SetAnchored(_logBodyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -20f));
            _logPanel = logRect.gameObject;
            _logPanel.SetActive(false);
        }

        private void BuildBottomLeftPartyPanel()
        {
            // Sized cleanly for up to 4 cards (4 * 204 + 3 * 8 = 840px) — never collides with 780px CommandDeck even on 16:10!
            RectTransform container = CreateRect("PartyPanel", _canvasRect);
            SetAnchored(container, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 18f), new Vector2(844f, 186f));

            string[] hotkeys = { "Q", "E", "R", "T" };
            for (int i = 0; i < 4; i++)
            {
                int slotIdx = i;
                RectTransform card = CreatePanel($"PartyCard_{i}", container, ColBgDark, new Vector2(204f, 182f));
                SetAnchored(card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * 212f, 0f), new Vector2(204f, 182f));

                Image accent = CreateImage("Accent", card, null, ColSkyCyan);
                SetAnchored(accent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-14f, 4f));

                Text name = CreateText("Name", card, "Hero", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(name.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -10f), new Vector2(180f, 24f));

                Text path = CreateText("Path", card, "UNBITTEN", 11, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(path.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -34f), new Vector2(180f, 18f));

                // Masked slanted HP bar (x=[12..126], cleanly clear of circular Burst button at x=[132..194]!)
                RectTransform hpTrack = CreateSlantedMaskedBar("HpTrack", card, new Vector2(12f, -60f), new Vector2(114f, 14f), new Color(0.08f, 0.12f, 0.16f, 0.96f));
                Image hpFill = CreateSolidBarFill("HpFill", hpTrack, ColEmerald);
                Text hpText = CreateText("HpText", card, "2800 / 2800", 12, FontStyle.Bold, new Color(0.84f, 0.96f, 0.90f), TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(hpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -78f), new Vector2(116f, 18f));

                Text mtLbl = CreateText("MtLbl", card, "METTLE", 10, FontStyle.Bold, ColMuted, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(mtLbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -104f), new Vector2(60f, 14f));

                var pips = new List<Image>();
                for (int p = 0; p < 5; p++)
                {
                    Image pip = CreateImage($"MtPip_{p}", card, _sprites.DiamondPip, ColPipOff);
                    SetAnchored(pip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f + p * 22f, -122f), new Vector2(19f, 19f));
                    pips.Add(pip);
                }

                RectTransform enTrack = CreateSlantedMaskedBar("EnergyTrack", card, new Vector2(12f, -152f), new Vector2(114f, 10f), new Color(0.10f, 0.12f, 0.18f, 0.96f));
                Image enFill = CreateSolidBarFill("EnergyFill", enTrack, ColGold);

                // Clean Circular Burst Button nestled inside BurstRing (no octagonal corners poking out!)
                RectTransform burstWrap = CreateRect("BurstWrap", card);
                SetAnchored(burstWrap, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, -10f), new Vector2(62f, 62f));

                Button bBtn = CreateCircleButton("BurstBtn", burstWrap, ColBgCard, () =>
                {
                    if (battle != null && slotIdx < battle.PlayerUnits.Count)
                        battle.TryEnqueueBurst(battle.PlayerUnits[slotIdx]);
                });
                SetAnchored(bBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f));

                // Ring sits ON TOP of the circle button (raycastTarget=false) cleanly framing the perimeter!
                Image ring = CreateImage("BurstRing", burstWrap, _sprites.BurstRing, ColPipOff);
                StretchFull(ring.rectTransform);

                Text bTxt = CreateText("BurstTxt", bBtn.GetComponent<RectTransform>(), $"[{hotkeys[i]}]\n40%", 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                StretchFull(bTxt.rectTransform);

                card.gameObject.SetActive(false);
                _partyCards.Add(new PartyCardWidget
                {
                    Root = card.gameObject,
                    Bg = card.GetComponent<Image>(),
                    AccentBar = accent,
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

        private void BuildBottomRightCommandDeck()
        {
            RectTransform deck = CreateRect("CommandDeck", _canvasRect);
            SetAnchored(deck, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(780f, 286f));

            // 1. Live Skill Preview Card (hidden cleanly when not player's turn!)
            RectTransform previewPanel = CreatePanel("SkillPreviewPanel", deck, ColBgDark, new Vector2(780f, 100f));
            SetAnchored(previewPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(780f, 100f));
            previewPanel.gameObject.AddComponent<RectMask2D>();
            _skillPreviewRoot = previewPanel.gameObject;

            _previewTitleText = CreateText("PreviewTitle", previewPanel, "Hover a skill to preview exact damage & Veil/Guard break", 15, FontStyle.Bold, ColSkyCyan, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(_previewTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -6f), new Vector2(-32f, 22f));

            _previewDescText = CreateText("PreviewDesc", previewPanel, "", 13, FontStyle.Normal, new Color(0.88f, 0.93f, 0.99f), TextAnchor.UpperLeft, truncateVertical: true);
            SetAnchored(_previewDescText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(16f, -30f), new Vector2(-32f, 36f));

            _previewStatsText = CreateText("PreviewStats", previewPanel, "", 14, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(_previewStatsText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(16f, 8f), new Vector2(-32f, 22f));

            // 2. Main Interactive Command Panel
            RectTransform cmd = CreatePanel("ActiveCommandPanel", deck, ColBgDark, new Vector2(780f, 178f));
            SetAnchored(cmd, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(780f, 178f));
            _commandRoot = cmd.gameObject;

            _activeHeroLabel = CreateText("ActiveHero", cmd, "ACTIVE: SORAIA KAEL", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(_activeHeroLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(226f, 26f));

            Text spLbl = CreateText("SpLabel", cmd, "SP", 13, FontStyle.Bold, ColSkyCyan, TextAnchor.MiddleRight, truncateVertical: true);
            SetAnchored(spLbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(246f, -13f), new Vector2(30f, 24f));

            for (int i = 0; i < BattleConstants.MaxSquadSP; i++)
            {
                Image spPip = CreateImage($"SpPip_{i}", cmd, _sprites.DiamondPip, ColSkyCyan);
                SetAnchored(spPip.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(284f + i * 25f, -14f), new Vector2(22f, 22f));
                _spPips.Add(spPip);
            }

            // Prominent [SHIFT] TEMPER Power Toggle
            _temperButton = CreatePanelButton("TemperToggleBtn", cmd, ColBgCardActive, () => { if (battle != null) battle.CycleTemperTier(); });
            SetAnchored(_temperButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -8f), new Vector2(336f, 38f));
            _temperButtonBg = _temperButton.GetComponent<Image>();
            _temperButtonText = CreateText("TemperText", _temperButton.GetComponent<RectTransform>(), "[SHIFT] TEMPER: OFF", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, truncateVertical: true);
            StretchFull(_temperButtonText.rectTransform);

            // 4 Skill Cards (4 * 181 + 3 * 8 + 32 = 780px exact fit!)
            string[] slotTags = { "BASIC", "STYLE", "FRUIT / OATH", "BURST" };
            for (int i = 0; i < 4; i++)
            {
                int slotNum = i + 1;
                Button btn = CreatePanelButton($"SkillBtn_{slotNum}", cmd, ColBgCard, () => { if (battle != null) battle.SubmitPlayerSkill(slotNum); });
                RectTransform brt = btn.GetComponent<RectTransform>();
                SetAnchored(brt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f + i * 189f, 14f), new Vector2(181f, 108f));

                Image topAccent = CreateImage("TopAccent", brt, null, i == 3 ? ColGold : ColSkyCyan);
                SetAnchored(topAccent.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-14f, 4f));

                Text keyBadge = CreateText("KeyBadge", brt, $"[{slotNum}] {slotTags[i]}", 11, FontStyle.Bold, ColMuted, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(keyBadge.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(-24f, 18f));

                Text skillName = CreateText("SkillName", brt, "Skill", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(skillName.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 2f), new Vector2(-24f, 40f));

                Text costTxt = CreateText("CostText", brt, "+1 SP", 12, FontStyle.Bold, ColSkyCyan, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(costTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(12f, 8f), new Vector2(-12f, 20f));

                Text subTag = CreateText("SubTag", brt, "", 11, FontStyle.Bold, ColGold, TextAnchor.MiddleRight, truncateVertical: true);
                SetAnchored(subTag.rectTransform, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 8f), new Vector2(-12f, 20f));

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

            RectTransform waitRect = CreatePanel("WaitingBanner", deck, ColBgDark, new Vector2(780f, 90f));
            SetAnchored(waitRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(780f, 90f));
            _waitingBannerText = CreateText("WaitTxt", waitRect, "ENEMY ACTING -- Tap any glowing [Q / E / R] Burst button to cut in!", 16, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter, truncateVertical: true);
            StretchFull(_waitingBannerText.rectTransform);
            _waitingBannerRoot = waitRect.gameObject;
            _waitingBannerRoot.SetActive(false);
        }

        private void BuildFruitSwapperModal()
        {
            // Sized cleanly for up to 4 allies & up to 4 fruits without clipping!
            RectTransform modal = CreatePanel("FruitSwapperModal", _canvasRect, new Color(0.04f, 0.07f, 0.13f, 0.96f), new Vector2(700f, 386f));
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 386f));

            Text hdr = CreateText("Hdr", modal, "MODEL-C LIVE DRIFTFRUIT SWAPPER (Player Turn Only)", 17, FontStyle.Bold, ColSkyCyan, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(-90f, 30f));

            CreateActionButton("CloseFruit", modal, "X", new Vector2(316f, 165f), new Vector2(36f, 32f), ColCrimson, () => _fruitModal.SetActive(false));

            _fruitModalContent = CreateRect("Content", modal);
            SetAnchored(_fruitModalContent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(-32f, -68f));
            _fruitModalContent.gameObject.AddComponent<RectMask2D>();

            _fruitModal = modal.gameObject;
            _fruitModal.SetActive(false);
        }

        private void BuildGachaModal()
        {
            RectTransform modal = CreatePanel("GachaModal", _canvasRect, new Color(0.04f, 0.07f, 0.13f, 0.96f), new Vector2(700f, 470f));
            SetAnchored(modal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 470f));

            Text hdr = CreateText("Hdr", modal, "HORIZON GATE -- MODEL-C DUAL-TRACK GACHA TESTER", 17, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft, truncateVertical: true);
            SetAnchored(hdr.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(-90f, 30f));
            CreateActionButton("CloseGacha", modal, "X", new Vector2(316f, 207f), new Vector2(36f, 32f), ColCrimson, () => _gachaModal.SetActive(false));

            _gachaHeaderInfo = CreateText("GachaInfo", modal, "", 13, FontStyle.Bold, new Color(0.86f, 0.94f, 1f), TextAnchor.UpperLeft, truncateVertical: true);
            SetAnchored(_gachaHeaderInfo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -50f), new Vector2(-40f, 64f));

            CreateActionButton("Pull1", modal, "Pull x1 (160)", new Vector2(-240f, 94f), new Vector2(146f, 38f), ColBgCardActive, () => DoTestPull(1));
            CreateActionButton("Pull10", modal, "Pull x10 (1600)", new Vector2(-80f, 94f), new Vector2(154f, 38f), new Color(0.76f, 0.48f, 0.08f, 0.98f), () => DoTestPull(10));
            CreateActionButton("AddGems", modal, "+16,000 Gems", new Vector2(82f, 94f), new Vector2(146f, 38f), ColBgCardActive, () => { if (_saveData != null) { _saveData.Gems += 16000; _economyService.Save(_saveData); RefreshGachaModal(); } });
            CreateActionButton("ResetSave", modal, "Reset Save", new Vector2(236f, 94f), new Vector2(132f, 38f), new Color(0.42f, 0.14f, 0.18f, 0.95f), () => { _economyService.ResetSave(); _saveData = _economyService.Load(); _lastPullResults.Clear(); RefreshGachaModal(); });

            RectTransform resPanel = CreatePanel("ResultsBg", modal, ColBgCard, new Vector2(660f, 266f));
            SetAnchored(resPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(660f, 266f));
            resPanel.gameObject.AddComponent<RectMask2D>();
            _gachaResultsText = CreateText("ResultsTxt", resPanel, "Hit Pull x10 to test independent 5* Character (70) & non-dupe 5* Fruit (80) pity!", 14, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, truncateVertical: true);
            SetAnchored(_gachaResultsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -20f));

            _gachaModal = modal.gameObject;
            _gachaModal.SetActive(false);
        }

        private void BuildBattleEndOverlay()
        {
            // Full-screen dim raycast blocker so background combat buttons can't be clicked behind end screen!
            var blocker = new GameObject("BattleEndOverlayRoot", typeof(RectTransform), typeof(Image));
            blocker.transform.SetParent(_canvasRect, false);
            var blockerRt = blocker.GetComponent<RectTransform>();
            StretchFull(blockerRt);
            blocker.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.62f);

            RectTransform overlay = CreatePanel("BattleEndCard", blockerRt, new Color(0.04f, 0.06f, 0.12f, 0.96f), new Vector2(580f, 224f));
            SetAnchored(overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 224f));

            _endTitleText = CreateText("EndTitle", overlay, "VICTORY!", 26, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter, truncateVertical: true);
            SetAnchored(_endTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(-32f, 44f));

            _endSubtitleText = CreateText("EndSub", overlay, "", 15, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter, truncateVertical: true);
            SetAnchored(_endSubtitleText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(-40f, 52f));

            CreateActionButton("PlayAgain", overlay, "PLAY AGAIN", new Vector2(0f, -64f), new Vector2(210f, 48f), new Color(0.84f, 0.54f, 0.10f, 0.98f), () =>
            {
                _endOverlayRoot.SetActive(false);
                if (battle != null) battle.RestartBattle();
            });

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

                RectTransform row = CreatePanel($"FruitRow_{r}", _fruitModalContent, ColBgCard, new Vector2(656f, 66f));
                SetAnchored(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - r * 74f), new Vector2(656f, 66f));

                Text name = CreateText("HeroName", row, ally.DisplayName, 14, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, truncateVertical: true);
                SetAnchored(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(124f, 30f));

                if (!ally.CharacterDef.CanEquipFruit)
                {
                    Text locked = CreateText("Locked", row, $"PURE UNBITTEN (Refuses Driftfruits - {ally.MaxMettle} Max MT)", 13, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft, truncateVertical: true);
                    SetAnchored(locked.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(146f, 0f), new Vector2(-160f, 30f));
                }
                else
                {
                    // Dynamic button width fits Unbitten + up to 4 test fruits cleanly inside remaining 502px!
                    int fruitCount = battle.AvailableTestFruits != null ? Mathf.Min(4, battle.AvailableTestFruits.Count) : 0;
                    int totalButtons = 1 + fruitCount;
                    float gap = 8f;
                    float startX = 144f;
                    float availW = 656f - startX - 12f;
                    float btnW = Mathf.Min(110f, (availW - gap * (totalButtons - 1)) / Mathf.Max(1, totalButtons));

                    Button unbBtn = CreateLeftAnchoredButton("BtnUnb", row, "Unbitten", startX, btnW, 38f,
                        ally.IsUnbitten ? ColGold : ColBgCardActive, () => { battle.SwapUnitFruitLive(ally, null); RebuildFruitSwapperRows(); });
                    unbBtn.interactable = canSwap && ally.IsAlive;

                    int col = 0;
                    if (battle.AvailableTestFruits != null)
                    {
                        foreach (DriftfruitSO fruit in battle.AvailableTestFruits)
                        {
                            if (fruit == null || col >= 4) continue;
                            DriftfruitSO captured = fruit;
                            string shortName = string.IsNullOrEmpty(fruit.DisplayName) ? "Fruit" : fruit.DisplayName.Split(' ')[0];
                            bool eq = ally.EquippedFruit == fruit;
                            float bx = startX + (col + 1) * (btnW + gap);
                            Button fBtn = CreateLeftAnchoredButton($"BtnF_{col}", row, shortName, bx, btnW, 38f,
                                eq ? ColSkyCyan : ColBgCardActive, () => { battle.SwapUnitFruitLive(ally, captured); RebuildFruitSwapperRows(); });
                            fBtn.interactable = canSwap && ally.IsAlive;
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
                $"Gems: {_saveData.Gems:N0}   |   Resonance Tokens: {p.PermanentResonanceTokens}   |   Non-Dupe Fruits Owned: {ownedFruits}\n" +
                $"5* Char Pity: {p.FiveStarCharPity}/70 (Guar: {p.FiveStarCharGuaranteedFeatured})   |   5* Fruit Pity: {p.FiveStarFruitPity}/80 (Independent)";

            if (_lastPullResults.Count > 0)
            {
                var lines = new List<string>();
                foreach (PullResult r in _lastPullResults)
                {
                    string stars = r.Rarity == Rarity.FiveStar ? "[5*]" : (r.Rarity == Rarity.FourStar ? "[4*]" : "[3*]");
                    string tag = r.IsDoubleMiracleBonus ? " [DOUBLE MIRACLE!]" : (r.IsNew ? " [NEW!]" : "");
                    lines.Add($"{stars}  [{r.Kind}]  {r.DisplayName}{tag}");
                }
                _gachaResultsText.text = string.Join("\n", lines);
            }
            else
            {
                _gachaResultsText.text = "Save clean. Hit Pull x10 to test independent 5* Character (70) & non-dupe 5* Fruit (80) pity!";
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
                w.FactionBar.color = u.Faction == UnitFaction.Player ? ColSkyCyan : ColCrimson;
                w.TagText.text = isActive ? "NOW" : (i == 1 ? "NEXT" : $"#{i + 1}");
                w.TagText.color = isActive ? ColGold : ColMuted;
                w.NameText.text = u.DisplayName ?? "Unit";
                w.AvText.text = $"{Mathf.RoundToInt(u.ActionValue)}";
            }
        }

        private void RefreshBossPanel()
        {
            CombatUnitRuntime boss = GetFocusedBoss();
            if (boss == null || boss.CharacterDef == null) return;

            string name = boss.DisplayName ?? "Boss";
            string title = string.IsNullOrEmpty(boss.CharacterDef.Title) ? "" : $" -- {boss.CharacterDef.Title.ToUpperInvariant()}";
            _bossNameText.text = $"{name.ToUpperInvariant()}{title}";
            _bossHpText.text = $"{boss.CurrentHP:N0} / {boss.MaxHP:N0}";

            float guardRatio = boss.MaxGuard > 0 ? (float)boss.CurrentGuard / boss.MaxGuard : 0f;
            SetBarWidth(_bossGuardFill, guardRatio);

            string weakList = boss.CharacterDef.Weaknesses != null && boss.CharacterDef.Weaknesses.Length > 0
                ? string.Join(" / ", boss.CharacterDef.Weaknesses).ToUpperInvariant()
                : "NONE";
            _bossGuardText.text = boss.IsGuardBroken
                ? "GUARD BROKEN! (+35% DMG)"
                : $"GUARD {boss.CurrentGuard}/{boss.MaxGuard} | WEAK: {weakList}";
            _bossGuardText.color = boss.IsGuardBroken ? ColMolten : new Color(0.86f, 0.93f, 1f);

            _bossIntentText.text = boss.TelegraphedIntent ?? "";
            _bossStatusText.text = $"Active Effects: {FormatStatuses(boss)}";

            for (int i = 0; i < _phaseCrystals.Count; i++)
            {
                bool activeCrystal = i < boss.PhaseStacks && boss.IsPhased;
                _phaseCrystals[i].color = activeCrystal ? ColSkyCyan : ColPipOff;
            }
            _phaseLabelText.text = boss.IsPhased
                ? $"PHASE VEIL ({boss.PhaseStacks}):"
                : (boss.HasStatus(StatusType.Solidified) ? "SOLIDIFIED (+20%)!" : "VEIL DOWN:");
            _phaseLabelText.color = boss.HasStatus(StatusType.Solidified) ? ColGold : (boss.IsPhased ? ColSkyCyan : ColMuted);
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

                string fruitLabel = !ally.IsUnbitten && ally.EquippedFruit != null && !string.IsNullOrEmpty(ally.EquippedFruit.DisplayName)
                    ? ally.EquippedFruit.DisplayName.ToUpperInvariant()
                    : $"UNBITTEN ({ally.MaxMettle} MT)";
                card.PathText.text = fruitLabel;
                card.PathText.color = ally.IsUnbitten ? ColGold : ColSkyCyan;

                float hpRatio = (float)ally.CurrentHP / Mathf.Max(1, ally.MaxHP);
                SetBarWidth(card.HpFill, hpRatio);
                card.HpFill.color = hpRatio > 0.5f ? ColEmerald : (hpRatio > 0.25f ? ColGold : ColCrimson);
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
                card.BurstButtonBg.color = ready ? new Color(0.86f, 0.54f, 0.08f, 1f) : ColBgCard;
                card.BurstRing.color = ready ? ColGold : ColPipOff;
                card.BurstButtonText.text = ready ? $"[{keys[i]}]\nBURST!" : $"[{keys[i]}]\n{enPct}%";
                card.BurstButtonText.color = ready ? Color.black : ColMuted;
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
                    ? ">>> ULTIMATE CUT-IN EXECUTING! <<<"
                    : "ACTION IN PROGRESS -- Tap any glowing [Q / E / R] Burst button to cut in!";
                return;
            }

            _activeHeroLabel.text = $"ACTIVE: {(active.DisplayName ?? "HERO").ToUpperInvariant()}";

            for (int i = 0; i < _spPips.Count; i++)
                _spPips[i].color = i < battle.SquadSP ? ColSkyCyan : ColPipOff;

            int tier = battle.PendingTemperTier;
            bool hasMettle = active.CurrentMettle > 0;
            _temperButton.interactable = hasMettle;
            if (!hasMettle)
            {
                _temperButtonBg.color = ColPipOff;
                _temperButtonText.text = "[SHIFT] TEMPER (0 MT -- Use Basic)";
                _temperButtonText.color = ColMuted;
            }
            else if (tier == 0)
            {
                _temperButtonBg.color = ColBgCardActive;
                _temperButtonText.text = $"[SHIFT] TEMPER: OFF ({active.CurrentMettle} MT Ready)";
                _temperButtonText.color = Color.white;
            }
            else
            {
                _temperButtonBg.color = tier >= 2 ? ColMolten : ColGold;
                _temperButtonText.text = tier >= 2
                    ? "[SHIFT] TEMPER T2! (-2 MT | Breaks 2 Veil)"
                    : "[SHIFT] TEMPER T1! (-1 MT | Breaks 1 Veil)";
                _temperButtonText.color = Color.black;
            }

            ConfigureSkillCard(0, active.BasicSkill, "+1 SP", active.IsUnbitten ? "+2 MT" : "+1 MT", true, ColSkyCyan);

            int styleCost = active.StyleSkill != null ? active.StyleSkill.SpCost : 1;
            bool canStyle = active.StyleSkill != null && battle.SquadSP >= styleCost;
            ConfigureSkillCard(1, active.StyleSkill, $"-{styleCost} SP", canStyle ? (active.IsUnbitten ? "+1 MT" : "SKILL") : "Need SP", canStyle, ColSkyCyan);

            SkillDefinitionSO btn3 = active.Button3Skill;
            int btn3Cost = btn3 != null ? btn3.SpCost : 1;
            bool silenced = !active.IsUnbitten && !active.CanUseFruitSkill;
            bool canBtn3 = btn3 != null && !silenced && battle.SquadSP >= btn3Cost;
            string btn3Reason = silenced ? "Silenced!" : (battle.SquadSP < btn3Cost ? "Need SP" : (active.IsUnbitten ? "OATH" : "FRUIT"));
            ConfigureSkillCard(2, btn3, btn3Cost == 0 ? "0 SP" : $"-{btn3Cost} SP", btn3Reason, canBtn3, active.IsUnbitten ? ColGold : ColViolet);

            bool canBurst = active.CanTriggerBurst;
            int burstPct = Mathf.RoundToInt(100f * active.CurrentEnergy / Mathf.Max(1, active.MaxEnergy));
            ConfigureSkillCard(3, active.BurstSkill, "0 SP", canBurst ? "CUT-IN!" : $"{burstPct}% E", canBurst, ColGold);
        }

        private void ConfigureSkillCard(int index, SkillDefinitionSO skill, string costStr, string subTag, bool canUse, Color accent)
        {
            SkillCardWidget card = _skillCards[index];
            card.Button.interactable = canUse && skill != null;
            card.Bg.color = canUse ? ColBgCard : new Color(0.05f, 0.07f, 0.11f, 0.72f);
            card.AccentTop.color = canUse ? accent : ColPipOff;
            card.NameText.text = skill != null ? (skill.SkillName ?? "Skill") : "--";
            card.NameText.color = canUse ? Color.white : ColMuted;
            card.CostText.text = costStr;
            card.CostText.color = canUse ? accent : ColMuted;
            card.SubTagText.text = subTag;
            card.SubTagText.color = canUse ? ColGold : ColCrimson;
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

            string slotNote = _hoveredSkillSlot == 0 ? "(Ready Preview)" : $"(Slot [{_hoveredSkillSlot}])";
            _previewTitleText.text = $"{(skill.SkillName ?? "SKILL").ToUpperInvariant()}  {slotNote}";
            _previewDescText.text = !string.IsNullOrEmpty(skill.Description)
                ? skill.Description
                : "Strikes the target and builds Burst Energy.";

            SkillImpactPreview pv = CombatMath.PreviewSkillImpact(active, skill, boss, battle.PendingTemperTier);

            if (!pv.DealsDamage)
            {
                _previewStatsText.text = skill.TargetType == SkillTargetType.AllAllies || skill.TargetType == SkillTargetType.Self
                    ? "Support / Stance Move -- Does not trigger Enemy Phase Backlash."
                    : "Paradox / Debuff Move -- Safely bypasses Phase Backlash!";
                _previewStatsText.color = ColSkyCyan;
                _bossGuardPreview.gameObject.SetActive(false);
                _bossWarningBg.gameObject.SetActive(false);
                return;
            }

            // Update clipped flashing Guard Bar preview overlay (0px bleed!)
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

            var badges = new List<string> { $"Est. ~{pv.EstimatedDamage:N0} DMG", $"Guard -{pv.EstimatedGuardDamage}" };
            if (pv.PhaseStacksStripped > 0) badges.Add($"Strips {pv.PhaseStacksStripped} Veil");
            if (pv.WillSolidify) badges.Add("-> SOLIDIFIED (+20% DMG!)");
            if (pv.WillBreakGuard) badges.Add("-> GUARD BREAK (+35% & DELAY)!");
            _previewStatsText.text = string.Join("   |   ", badges);
            _previewStatsText.color = pv.IsPhasedWarning ? ColCrimson : (pv.WillSolidify || pv.WillBreakGuard ? ColGold : ColEmerald);

            if (pv.IsPhasedWarning)
            {
                _bossWarningBg.gameObject.SetActive(true);
                _bossWarningBg.color = new Color(0.42f, 0.10f, 0.14f, 0.95f);
                _bossWarningText.color = new Color(1f, 0.85f, 0.65f);
                _bossWarningText.text = active.CurrentMettle > 0
                    ? "[!] BOSS PHASE VEIL BLOCKS 80% DMG & GUARD!  Press [SHIFT] Temper to shatter Veil!"
                    : "[!] BOSS PHASE VEIL ACTIVE (-80% DMG)!  Use Basic for Mettle or break with Soraia Kael!";
            }
            else if (pv.WillSolidify || pv.WillBreakGuard)
            {
                _bossWarningBg.gameObject.SetActive(true);
                _bossWarningBg.color = new Color(0.45f, 0.26f, 0.05f, 0.96f);
                _bossWarningText.color = Color.white;
                _bossWarningText.text = pv.WillSolidify && pv.WillBreakGuard
                    ? ">> SHATTERS PHASE VEIL & BREAKS GUARD! <<"
                    : (pv.WillSolidify ? ">> TEMPER PIERCE: SHATTERS PHASE VEIL -> SOLIDIFIED (+20% DMG)! <<" : ">> GUARD BREAK IMMINENT (+35% DMG & TURN DELAY)! <<");
            }
            else if (pv.PhaseStacksStripped > 0)
            {
                _bossWarningBg.gameObject.SetActive(true);
                _bossWarningBg.color = new Color(0.14f, 0.30f, 0.45f, 0.94f);
                _bossWarningText.color = ColGold;
                _bossWarningText.text = $"TEMPER ACTIVE: Ignores 80% Phase DR & strips {pv.PhaseStacksStripped} Phase Veil!";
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

            // Default preview picks an ACTUALLY USABLE skill so players never see break previews for unusable moves!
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

        private RectTransform CreatePanel(string name, Transform parent, Color color, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = color;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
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

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, TextAnchor align, bool truncateVertical = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = truncateVertical ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;

            var shadow = go.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
            return txt;
        }

        private Button CreatePanelButton(string name, Transform parent, Color bgColor, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = _sprites.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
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

        private Button CreateActionButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            SetAnchored(btn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);
            Text txt = CreateText("Label", btn.GetComponent<RectTransform>(), label, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, truncateVertical: true);
            StretchFull(txt.rectTransform);
            return btn;
        }

        private Button CreateLeftAnchoredButton(string name, Transform parent, string label, float leftX, float width, float height, Color bgColor, Action onClick)
        {
            Button btn = CreatePanelButton(name, parent, bgColor, onClick);
            SetAnchored(btn.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(leftX, 0f), new Vector2(width, height));
            Text txt = CreateText("Label", btn.GetComponent<RectTransform>(), label, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, truncateVertical: true);
            StretchFull(txt.rectTransform);
            return btn;
        }

        /// <summary>
        /// 9-sliced slanted parallelogram track with Unity Mask so rectangular inner fills clip cleanly with 0px bleed!
        /// </summary>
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
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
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
                    StatusType.Solidified => "SOLIDIFIED (+20% DMG)",
                    StatusType.SilencedFruit => "FRUIT SILENCED",
                    StatusType.ShiftStance => "SHIFT STANCE",
                    StatusType.EchoMark => "ECHO MARK",
                    _ => kv.Key.ToString()
                };
                list.Add($"{label} ({kv.Value}T)");
            }
            return string.Join(" / ", list);
        }
    }
}
