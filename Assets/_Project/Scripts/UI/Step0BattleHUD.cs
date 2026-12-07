using System.Collections.Generic;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.Gacha;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Zero-dependency Step 0 playable prototype HUD.
    /// Non-overlapping drawers, deferred restart outside OnGUI, Unity 6 FindAnyObjectByType, and full Double Miracle pull listing.
    /// </summary>
    public class Step0BattleHUD : MonoBehaviour
    {
        [SerializeField] private CombatStateMachine battle;
        [SerializeField] private BannerDefinitionSO testBanner;

        private readonly List<string> _combatLog = new List<string>();
        private readonly List<FloatingTextItem> _floatingTexts = new List<FloatingTextItem>();
        private readonly List<PullResult> _lastPullResults = new List<PullResult>();
        private readonly List<CombatUnitRuntime> _orderedQueueBuffer = new List<CombatUnitRuntime>();

        private GachaEngine _gachaEngine;
        private IEconomyService _economyService;
        private PlayerSaveData _saveData;
        private BannerPoolSnapshot _bannerSnapshot;

        private bool _showGachaDrawer;
        private bool _showFruitSwapper;
        private bool _pendingRestart;
        private Vector2 _gachaScrollPos;

        private GUIStyle _panelStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _burstReadyStyle;
        private GUIStyle _floatingStyle;
        private Texture2D _darkTex;
        private Texture2D _goldTex;
        private Texture2D _cyanTex;

        private class FloatingTextItem
        {
            public Vector3 WorldPos;
            public string Text;
            public Color Color;
            public float Timer;
        }

        public void Configure(CombatStateMachine stateMachine, BannerDefinitionSO banner)
        {
            battle = stateMachine;
            testBanner = banner;
        }

        private void Awake()
        {
            _gachaEngine = new GachaEngine();
            _economyService = new JsonLocalEconomyService();
            _saveData = _economyService.Load();

            if (battle == null)
                battle = FindAnyObjectByType<CombatStateMachine>();
            if (battle != null)
            {
                battle.OnLogMessage += HandleLog;
                battle.OnFloatingText += HandleFloatingText;
            }
        }

        private void Start()
        {
            if (testBanner != null)
                _bannerSnapshot = BannerSnapshotMapper.FromAsset(testBanner);
        }

        private void OnDestroy()
        {
            if (battle != null)
            {
                battle.OnLogMessage -= HandleLog;
                battle.OnFloatingText -= HandleFloatingText;
            }
            if (_darkTex != null) Destroy(_darkTex);
            if (_goldTex != null) Destroy(_goldTex);
            if (_cyanTex != null) Destroy(_cyanTex);
        }

        private void Update()
        {
            if (_pendingRestart && battle != null)
            {
                _pendingRestart = false;
                battle.RestartBattle();
            }

            for (int i = _floatingTexts.Count - 1; i >= 0; i--)
            {
                _floatingTexts[i].Timer -= Time.unscaledDeltaTime;
                _floatingTexts[i].WorldPos += Vector3.up * (Time.unscaledDeltaTime * 1.15f);
                if (_floatingTexts[i].Timer <= 0f) _floatingTexts.RemoveAt(i);
            }

            HandleHotkeys();
        }

        private void HandleHotkeys()
        {
            if (battle == null) return;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.digit1Key.wasPressedThisFrame) battle.SubmitPlayerSkill(1);
            if (kb.digit2Key.wasPressedThisFrame) battle.SubmitPlayerSkill(2);
            if (kb.digit3Key.wasPressedThisFrame) battle.SubmitPlayerSkill(3);
            if (kb.digit4Key.wasPressedThisFrame) battle.SubmitPlayerSkill(4);
            if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) battle.CycleTemperTier();
            if (kb.gKey.wasPressedThisFrame) { _showGachaDrawer = !_showGachaDrawer; if (_showGachaDrawer) _showFruitSwapper = false; }
            if (kb.fKey.wasPressedThisFrame) { _showFruitSwapper = !_showFruitSwapper; if (_showFruitSwapper) _showGachaDrawer = false; }

            if (kb.qKey.wasPressedThisFrame && battle.PlayerUnits.Count > 0) battle.TryEnqueueBurst(battle.PlayerUnits[0]);
            if (kb.eKey.wasPressedThisFrame && battle.PlayerUnits.Count > 1) battle.TryEnqueueBurst(battle.PlayerUnits[1]);
            if (kb.rKey.wasPressedThisFrame && battle.PlayerUnits.Count > 2) battle.TryEnqueueBurst(battle.PlayerUnits[2]);
            if (kb.tKey.wasPressedThisFrame && battle.PlayerUnits.Count > 3) battle.TryEnqueueBurst(battle.PlayerUnits[3]);
#endif
        }

        private void HandleLog(string msg)
        {
            _combatLog.Add(msg);
            if (_combatLog.Count > 8) _combatLog.RemoveAt(0);
        }

        private void HandleFloatingText(CombatUnitRuntime unit, string text, Color color)
        {
            Vector3 worldPos = unit != null && unit.InstanceRoot != null
                ? unit.InstanceRoot.transform.position + Vector3.up * 2.4f + Random.insideUnitSphere * 0.25f
                : Vector3.up * 2f;
            _floatingTexts.Add(new FloatingTextItem { WorldPos = worldPos, Text = text, Color = color, Timer = 1.35f });
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null) return;

            _darkTex = MakeColorTex(new Color(0.05f, 0.08f, 0.14f, 0.88f));
            _goldTex = MakeColorTex(new Color(0.84f, 0.54f, 0.10f, 0.95f));
            _cyanTex = MakeColorTex(new Color(0.10f, 0.45f, 0.68f, 0.92f));

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _darkTex, textColor = Color.white },
                fontSize = 13,
                padding = new RectOffset(10, 10, 8, 8)
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.65f, 0.90f, 1.0f) }
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { background = _cyanTex, textColor = Color.white }
            };

            _burstReadyStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { background = _goldTex, textColor = Color.black }
            };

            _floatingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        private void OnGUI()
        {
            if (battle == null) return;
            EnsureStyles();

            DrawFloatingTexts();
            DrawTurnQueueLeft();
            DrawEnemyHeaderTop();
            DrawTopRightToolbar();
            DrawCombatLogMidRight();
            DrawPartyAndControlsBottom();

            if (_showFruitSwapper) DrawFruitSwapperWindow();
            if (_showGachaDrawer) DrawGachaSimulatorWindow();
            if (battle.CurrentState == BattleState.Victory || battle.CurrentState == BattleState.Defeat)
                DrawBattleEndBanner();
        }

        private void DrawFloatingTexts()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            foreach (FloatingTextItem item in _floatingTexts)
            {
                Vector3 sp = cam.WorldToScreenPoint(item.WorldPos);
                if (sp.z <= 0f) continue;

                float x = sp.x - 120f;
                float y = Screen.height - sp.y - 20f;
                _floatingStyle.normal.textColor = Color.black;
                GUI.Label(new Rect(x + 2, y + 2, 240, 32), item.Text, _floatingStyle);
                _floatingStyle.normal.textColor = item.Color;
                GUI.Label(new Rect(x, y, 240, 32), item.Text, _floatingStyle);
            }
        }

        private void DrawTurnQueueLeft()
        {
            GUILayout.BeginArea(new Rect(14, 14, 210, 260), _panelStyle);
            GUILayout.Label("TURN ORDER (AV)", _headerStyle);
            battle.Queue.FillOrderedAliveUnits(_orderedQueueBuffer);
            for (int i = 0; i < _orderedQueueBuffer.Count; i++)
            {
                CombatUnitRuntime u = _orderedQueueBuffer[i];
                string prefix = u == battle.ActiveUnit ? "▶ " : $"{i + 1}. ";
                string side = u.Faction == UnitFaction.Player ? "[ALLY]" : "[FOE]";
                GUILayout.Label($"{prefix}{side} {u.DisplayName}  AV:{Mathf.RoundToInt(u.ActionValue)}");
            }
            GUILayout.EndArea();
        }

        private void DrawEnemyHeaderTop()
        {
            float width = Mathf.Min(480f, Screen.width - 520f);
            if (width < 280f) width = 280f;
            float height = Mathf.Clamp(30f + battle.EnemyUnits.Count * 88f, 118f, 290f);

            GUILayout.BeginArea(new Rect((Screen.width - width) * 0.5f, 14, width, height), _panelStyle);
            foreach (CombatUnitRuntime enemy in battle.EnemyUnits)
            {
                string sel = enemy == battle.SelectedEnemyTarget ? "★ " : "";
                string phaseText = enemy.IsPhased
                    ? $"[PHASE VEIL: {enemy.PhaseStacks} | -80% Uncoated]"
                    : (enemy.HasStatus(StatusType.Solidified) ? "[SOLIDIFIED! +20% DMG]" : "[NO VEIL]");
                string guardText = enemy.IsGuardBroken
                    ? "GUARD BROKEN (+35% DMG!)"
                    : $"Guard: {enemy.CurrentGuard}/{enemy.MaxGuard}";

                if (GUILayout.Button($"{sel}{enemy.DisplayName}  HP {enemy.CurrentHP}/{enemy.MaxHP}", _buttonStyle, GUILayout.Height(26)))
                    battle.SelectEnemyTarget(enemy);

                GUILayout.Label($"{guardText}   |   {phaseText}");
                GUILayout.Label($"Intent: {enemy.TelegraphedIntent}   |   Statuses: {FormatStatuses(enemy)}");
            }
            GUILayout.EndArea();
        }

        private void DrawTopRightToolbar()
        {
            GUILayout.BeginArea(new Rect(Screen.width - 274, 14, 260, 80), _panelStyle);
            GUILayout.Label("BEYOND THE BLUE — STEP 0", _headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Fruits [F]", _showFruitSwapper ? _burstReadyStyle : _buttonStyle))
            {
                _showFruitSwapper = !_showFruitSwapper;
                if (_showFruitSwapper) _showGachaDrawer = false;
            }
            if (GUILayout.Button("Gacha [G]", _showGachaDrawer ? _burstReadyStyle : _buttonStyle))
            {
                _showGachaDrawer = !_showGachaDrawer;
                if (_showGachaDrawer) _showFruitSwapper = false;
            }
            if (GUILayout.Button("Reset", _buttonStyle)) _pendingRestart = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawCombatLogMidRight()
        {
            GUILayout.BeginArea(new Rect(Screen.width - 356, 104, 342, 200), _panelStyle);
            GUILayout.Label("COMBAT FEED", _headerStyle);
            foreach (string line in _combatLog)
                GUILayout.Label(line);
            GUILayout.EndArea();
        }

        private void DrawPartyAndControlsBottom()
        {
            float half = Mathf.Max(320f, (Screen.width - 42f) * 0.49f);
            float leftW = Mathf.Min(530f, half);
            float rightW = Mathf.Min(540f, half);

            // Left Bottom: Party Cards + Out-of-Turn Burst Cut-In Buttons
            GUILayout.BeginArea(new Rect(14, Screen.height - 196, leftW, 182), _panelStyle);
            GUILayout.Label($"SQUAD SP: {battle.SquadSP}/{BattleConstants.MaxSquadSP}  |  Cut-In Bursts: [Q/E/R]", _headerStyle);
            GUILayout.BeginHorizontal();
            string[] keys = { "Q", "E", "R", "T" };
            int count = Mathf.Max(1, battle.PlayerUnits.Count);
            float cardW = (leftW - 28f) / count;

            for (int i = 0; i < battle.PlayerUnits.Count; i++)
            {
                CombatUnitRuntime ally = battle.PlayerUnits[i];
                int energyPct = Mathf.RoundToInt(100f * ally.CurrentEnergy / ally.MaxEnergy);
                string path = ally.IsUnbitten ? "UNBITTEN" : ally.EquippedFruit.DisplayName;

                GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(cardW));
                GUILayout.Label(ally.DisplayName);
                GUILayout.Label($"HP {ally.CurrentHP}/{ally.MaxHP}");
                GUILayout.Label($"MT {ally.CurrentMettle}/{ally.MaxMettle} | E {energyPct}%");
                GUILayout.Label(path);

                GUI.enabled = ally.CanTriggerBurst && battle.CurrentState != BattleState.Victory && battle.CurrentState != BattleState.Defeat;
                string keyHint = i < keys.Length ? $"[{keys[i]}] " : "";
                if (GUILayout.Button($"{keyHint}BURST", ally.CanTriggerBurst ? _burstReadyStyle : _buttonStyle, GUILayout.Height(28)))
                    battle.TryEnqueueBurst(ally);
                GUI.enabled = true;
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Right Bottom: Active Unit 4-Button Kit + Temper Toggle
            GUILayout.BeginArea(new Rect(Screen.width - rightW - 14, Screen.height - 196, rightW, 182), _panelStyle);
            CombatUnitRuntime active = battle.ActiveUnit;
            bool playerTurn = battle.CurrentState == BattleState.AwaitPlayerInput && active != null && active.Faction == UnitFaction.Player;

            if (playerTurn)
            {
                string temperLabel = battle.PendingTemperTier == 0
                    ? "[Shift] Temper: OFF (0 MT)"
                    : $"[Shift] TEMPER T{battle.PendingTemperTier} (-{battle.PendingTemperTier} MT)";

                GUILayout.BeginHorizontal();
                GUILayout.Label($"ACTIVE: {active.DisplayName} (MT {active.CurrentMettle}/{active.MaxMettle})", _headerStyle);
                if (GUILayout.Button(temperLabel, battle.PendingTemperTier > 0 ? _burstReadyStyle : _buttonStyle, GUILayout.Width(215), GUILayout.Height(28)))
                    battle.CycleTemperTier();
                GUILayout.EndHorizontal();

                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                DrawSkillButton(1, active.BasicSkill, "+1 SP", true);

                int styleCost = active.StyleSkill != null ? active.StyleSkill.SpCost : 1;
                DrawSkillButton(2, active.StyleSkill, $"-{styleCost} SP", battle.SquadSP >= styleCost);

                int btn3CostVal = active.Button3Skill != null ? active.Button3Skill.SpCost : 1;
                bool canBtn3 = active.Button3Skill != null
                    && (active.IsUnbitten || active.CanUseFruitSkill)
                    && battle.SquadSP >= btn3CostVal;
                string btn3Cost = btn3CostVal == 0 ? "0 SP" : $"-{btn3CostVal} SP";
                DrawSkillButton(3, active.Button3Skill, btn3Cost, canBtn3);

                DrawSkillButton(4, active.BurstSkill, "100% E", active.CanTriggerBurst);
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label($"STATE: {battle.CurrentState}", _headerStyle);
                GUILayout.Label("Tip: Tap any glowing [BURST] button on the left mid-enemy turn to cut in!");
            }
            GUILayout.EndArea();
        }

        private void DrawSkillButton(int idx, SkillDefinitionSO skill, string costTag, bool interactable)
        {
            GUI.enabled = interactable && skill != null;
            string label = skill != null ? $"[{idx}] {skill.SkillName}\n({costTag})" : $"[{idx}] —";
            if (GUILayout.Button(label, idx == 4 && interactable ? _burstReadyStyle : _buttonStyle, GUILayout.Height(84)))
                battle.SubmitPlayerSkill(idx);
            GUI.enabled = true;
        }

        private void DrawFruitSwapperWindow()
        {
            GUILayout.BeginArea(new Rect(235, 145, 440, 240), _panelStyle);
            GUILayout.Label("LIVE MODEL-C FRUIT SWAPPER (Player Turn Only)", _headerStyle);
            foreach (CombatUnitRuntime ally in battle.PlayerUnits)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(ally.DisplayName, GUILayout.Width(100));
                if (!ally.CharacterDef.CanEquipFruit)
                {
                    GUILayout.Label("Locked PURE UNBITTEN");
                }
                else
                {
                    GUI.enabled = battle.CurrentState == BattleState.AwaitPlayerInput && ally.IsAlive;
                    if (GUILayout.Button("Unbitten", ally.IsUnbitten ? _burstReadyStyle : _buttonStyle))
                        battle.SwapUnitFruitLive(ally, null);

                    foreach (DriftfruitSO fruit in battle.AvailableTestFruits)
                    {
                        if (fruit == null) continue;
                        string shortName = string.IsNullOrEmpty(fruit.DisplayName) ? "Fruit" : fruit.DisplayName.Split(' ')[0];
                        bool equipped = ally.EquippedFruit == fruit;
                        if (GUILayout.Button(shortName, equipped ? _burstReadyStyle : _buttonStyle))
                            battle.SwapUnitFruitLive(ally, fruit);
                    }
                    GUI.enabled = true;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndArea();
        }

        private void DrawGachaSimulatorWindow()
        {
            GUILayout.BeginArea(new Rect(235, 145, 490, 350), _panelStyle);
            GUILayout.Label("MODEL-C DUAL-TRACK GACHA TESTER (Local JSON Save)", _headerStyle);
            GachaPityState p = _saveData.Pity;
            GUILayout.Label($"Gems: {_saveData.Gems} | Tokens: {p.PermanentResonanceTokens} | Owned Non-Dupe Fruits: {_saveData.OwnedFruitIds.Count}");
            GUILayout.Label($"5* Char Pity: {p.FiveStarCharPity}/70 (50/50 Guar: {p.FiveStarCharGuaranteedFeatured})  |  5* Fruit Pity: {p.FiveStarFruitPity}/80");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Pull x1 (160)", _buttonStyle)) DoTestPull(1);
            if (GUILayout.Button("Pull x10 (1600)", _burstReadyStyle)) DoTestPull(10);
            if (GUILayout.Button("+16k Gems", _buttonStyle)) { _saveData.Gems += 16000; _economyService.Save(_saveData); }
            if (GUILayout.Button("Reset Save", _buttonStyle)) { _economyService.ResetSave(); _saveData = _economyService.Load(); _lastPullResults.Clear(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label($"Latest Pull Results ({_lastPullResults.Count}):");
            _gachaScrollPos = GUILayout.BeginScrollView(_gachaScrollPos, GUILayout.Height(195));
            foreach (PullResult r in _lastPullResults)
            {
                string star = $"{(int)r.Rarity}★";
                string extra = r.IsDoubleMiracleBonus ? " [DOUBLE MIRACLE!]" : (r.IsNew ? " [NEW!]" : "");
                GUILayout.Label($"• {star} [{r.Kind}] {r.DisplayName}{extra}");
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DoTestPull(int count)
        {
            if (_bannerSnapshot == null && testBanner != null)
                _bannerSnapshot = BannerSnapshotMapper.FromAsset(testBanner);
            if (_bannerSnapshot == null) return;

            var results = _gachaEngine.ExecutePulls(_saveData, _bannerSnapshot, count, spendGems: true);
            if (results.Count > 0)
            {
                _lastPullResults.Clear();
                _lastPullResults.AddRange(results);
                _economyService.Save(_saveData);
            }
        }

        private void DrawBattleEndBanner()
        {
            float w = 360f;
            GUILayout.BeginArea(new Rect((Screen.width - w) * 0.5f, (Screen.height - 130f) * 0.5f, w, 130f), _panelStyle);
            GUILayout.Label(battle.CurrentState == BattleState.Victory ? "VICTORY — PHASE BOSS SHATTERED!" : "DEFEAT — RETRY THE DUEL", _headerStyle);
            if (GUILayout.Button("Play Again", _burstReadyStyle, GUILayout.Height(46)))
                _pendingRestart = true;
            GUILayout.EndArea();
        }

        private static string FormatStatuses(CombatUnitRuntime u)
        {
            if (u.ActiveStatuses.Count == 0) return "None";
            var list = new List<string>();
            foreach (var kv in u.ActiveStatuses) list.Add($"{kv.Key}({kv.Value}T)");
            return string.Join(", ", list);
        }

        private static Texture2D MakeColorTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
