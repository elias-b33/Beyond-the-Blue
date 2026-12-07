using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BeyondTheBlue.Audio;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using BeyondTheBlue.UI;
using BeyondTheBlue.VFX;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    public enum BattleState
    {
        Init,
        AdvancingAV,
        AwaitPlayerInput,
        ExecutingSkill,
        ExecutingBurstInterrupt,
        Victory,
        Defeat
    }

    public struct PlayerActionChoice
    {
        public SkillDefinitionSO Skill;
        public CombatUnitRuntime PrimaryTarget;
        public int TemperTier;
    }

    public struct QueuedBurstRequest
    {
        public CombatUnitRuntime Caster;
        public int TemperTier;
    }

    public class BattleEncounterConfig
    {
        public string EncounterId;
        public string EncounterTitle;
        public List<CharacterDefinitionSO> Enemies;
        public int EncounterTier;
        public bool IsBossEncounter = true;
        public bool PlayerAmbushBonus;
        public int VictoryGemReward = 240;
        public int VictoryTokenReward = 2;
        public bool ReturnToOverworldOnExit;
    }

    /// <summary>
    /// Core Step 0 Combat State Machine built on Unity 6 native Awaitable with cancellation-safe lifecycle.
    /// Supports Action-Value turn order, Squad SP, Temper Phase-Bypass, Guard Break, and Out-of-Turn Burst Interrupts.
    /// </summary>
    public class CombatStateMachine : MonoBehaviour
    {
        [Header("Encounter Roster Setup")]
        [SerializeField] private List<CharacterDefinitionSO> playerPartyDefs = new List<CharacterDefinitionSO>();
        [SerializeField] private List<DriftfruitSO> playerStartingFruits = new List<DriftfruitSO>();
        [SerializeField] private List<CharacterDefinitionSO> enemyDefs = new List<CharacterDefinitionSO>();
        [SerializeField] private List<DriftfruitSO> availableTestFruits = new List<DriftfruitSO>();

        [Header("Scene References")]
        [SerializeField] private Transform[] playerSpawnPoints;
        [SerializeField] private Transform[] enemySpawnPoints;
        [SerializeField] private BattleCameraController battleCamera;
        [SerializeField] private bool autoStartBattleOnPlay = false;

        public BattleState CurrentState { get; private set; } = BattleState.Init;
        public int SquadSP { get; private set; } = BattleConstants.StartingSquadSP;
        public CombatUnitRuntime ActiveUnit { get; private set; }
        public CombatUnitRuntime SelectedEnemyTarget { get; private set; }
        public int PendingTemperTier { get; private set; }
        public int ActiveEncounterTier { get; private set; }
        public bool IsInHubMode { get; private set; }

        public ActionQueueManager Queue { get; } = new ActionQueueManager();
        public List<CombatUnitRuntime> PlayerUnits { get; } = new List<CombatUnitRuntime>();
        public List<CombatUnitRuntime> EnemyUnits { get; } = new List<CombatUnitRuntime>();
        public IReadOnlyList<DriftfruitSO> AvailableTestFruits => availableTestFruits;
        public IReadOnlyList<CharacterDefinitionSO> ConfiguredPlayerParty => playerPartyDefs;

        public event Action OnBattleStateChanged;
        public event Action<string> OnLogMessage;
        public event Action<CombatUnitRuntime, string, Color> OnFloatingText;
        public event Action<bool> OnBattleEnded;
        public Func<CombatUnitRuntime, CancellationToken, Awaitable> BossHalfHpDialogueHandler { get; set; }

        private readonly Queue<QueuedBurstRequest> _burstInterruptQueue = new Queue<QueuedBurstRequest>();
        private readonly HashSet<CombatUnitRuntime> _queuedBurstCasters = new HashSet<CombatUnitRuntime>();
        private readonly List<GameObject> _hubPreviewRigs = new List<GameObject>();
        private List<CharacterDefinitionSO> _defaultEnemyDefs;
        private BattleEncounterConfig _activeEncounter;
        private bool _bossHalfHpTriggered;
        private int _previewedSkillSlot;

        private CancellationTokenSource _battleCts;
        private CancellationTokenSource _inputPreemptCts;
        private TaskCompletionSource<PlayerActionChoice> _playerInputTcs;
        private int _battleGeneration;
        private CombatVfxController _vfx;
        private CombatAudioService _audio;
        private UltimateDirector _ultDirector;
        private SkyArenaAtmosphereController _atmosphere;
        private Step0BattleHUD _hud;

        public void ConfigureEncounter(
            List<CharacterDefinitionSO> players,
            List<DriftfruitSO> fruits,
            List<CharacterDefinitionSO> enemies,
            List<DriftfruitSO> testFruits,
            Transform[] pSpawns,
            Transform[] eSpawns,
            BattleCameraController cam,
            bool autoStartOnPlay = false)
        {
            playerPartyDefs = players;
            playerStartingFruits = fruits;
            enemyDefs = enemies;
            availableTestFruits = testFruits;
            playerSpawnPoints = pSpawns;
            enemySpawnPoints = eSpawns;
            battleCamera = cam;
            autoStartBattleOnPlay = autoStartOnPlay;
        }

        public void SetPartyAndEncounter(List<CharacterDefinitionSO> heroes, List<DriftfruitSO> fruits, int encounterTier)
        {
            if (_defaultEnemyDefs == null && enemyDefs != null)
                _defaultEnemyDefs = new List<CharacterDefinitionSO>(enemyDefs);
            if (_defaultEnemyDefs != null && _defaultEnemyDefs.Count > 0)
                enemyDefs = new List<CharacterDefinitionSO>(_defaultEnemyDefs);
            _activeEncounter = null;
            if (heroes != null && heroes.Count > 0)
                playerPartyDefs = new List<CharacterDefinitionSO>(heroes);
            if (fruits != null)
                playerStartingFruits = new List<DriftfruitSO>(fruits);
            ActiveEncounterTier = Mathf.Clamp(encounterTier, 0, 1);
        }

        public void ConfigureOverworldEncounter(List<CharacterDefinitionSO> heroes, List<DriftfruitSO> fruits, BattleEncounterConfig config)
        {
            if (_defaultEnemyDefs == null && enemyDefs != null)
                _defaultEnemyDefs = new List<CharacterDefinitionSO>(enemyDefs);
            if (heroes != null && heroes.Count > 0)
                playerPartyDefs = new List<CharacterDefinitionSO>(heroes);
            if (fruits != null)
                playerStartingFruits = new List<DriftfruitSO>(fruits);
            _activeEncounter = config;
            if (config != null && config.Enemies != null && config.Enemies.Count > 0)
                enemyDefs = new List<CharacterDefinitionSO>(config.Enemies);
            else if (_defaultEnemyDefs != null && _defaultEnemyDefs.Count > 0)
                enemyDefs = new List<CharacterDefinitionSO>(_defaultEnemyDefs);
            ActiveEncounterTier = config != null ? Mathf.Clamp(config.EncounterTier, 0, 1) : 0;
        }

        public BattleEncounterConfig ActiveEncounter => _activeEncounter;

        public void EnterHubMode(List<CharacterDefinitionSO> previewSquad = null, bool showSquadRigs = true)
        {
            CancelCurrentBattle();
            Time.timeScale = 1f;
            IsInHubMode = true;
            CleanupSpawnedUnits();
            CleanupHubPreviewRigs();
            PlayerUnits.Clear();
            EnemyUnits.Clear();
            _burstInterruptQueue.Clear();
            _queuedBurstCasters.Clear();
            Queue.Initialize(PlayerUnits);
            ActiveUnit = null;
            SelectedEnemyTarget = null;
            CurrentState = BattleState.Init;

            if (showSquadRigs)
                SpawnHubSquadPreview(previewSquad ?? playerPartyDefs);

            OnBattleStateChanged?.Invoke();
        }

        public void SetHubSquadVisible(bool visible)
        {
            foreach (GameObject rig in _hubPreviewRigs)
                if (rig != null) rig.SetActive(visible);
        }

        public IReadOnlyList<GameObject> HubPreviewRigs => _hubPreviewRigs;

        public void SpawnHubSquadPreview(List<CharacterDefinitionSO> squad)
        {
            CleanupHubPreviewRigs();
            if (squad == null || squad.Count == 0) return;

            // Heroic triangle formation facing camera (-Z) with the monumental Meridian Gate rising directly behind them!
            // Center slot = index 1 (Kael by default) stepped slightly forward so the centerpiece hero owns the frame!
            Vector3[] hubPos =
            {
                new Vector3(-1.95f, 0f, 1.35f),
                new Vector3(0.05f, 0f, 0.55f),
                new Vector3(1.95f, 0f, 1.35f)
            };
            float[] hubYaw = { 164f, 178f, 196f };

            for (int i = 0; i < squad.Count && i < hubPos.Length; i++)
            {
                CharacterDefinitionSO def = squad[i];
                if (def == null) continue;
                Quaternion rot = Quaternion.Euler(0f, hubYaw[i], 0f);
                GameObject rig = def.CharacterPrefab != null
                    ? Instantiate(def.CharacterPrefab, hubPos[i], rot)
                    : CreateProceduralFighterRig(new CombatUnitRuntime($"hub_{i}", UnitFaction.Player, def, null, true), hubPos[i], rot);

                rig.name = $"HubHero_{i}_{def.DisplayName}";
                var vis = rig.GetComponent<UnitVisualController>();
                if (vis != null)
                {
                    vis.SetActiveTurnHighlight(false);
                    vis.SetTemperCoating(0);
                }
                _hubPreviewRigs.Add(rig);
            }
        }

        /// <summary>
        /// Places a featured 5-star hero solo on the Meridian Gate dais facing the camera in heroic stance
        /// for the Live-3D Horizon Gate Banner showcase. Managed by CleanupHubPreviewRigs automatically.
        /// </summary>
        public GameObject SpawnBannerShowcaseHero(CharacterDefinitionSO heroDef)
        {
            CleanupHubPreviewRigs();
            if (heroDef == null) return null;

            Vector3 daisPos = new Vector3(0.38f, 0f, 1.85f);
            Quaternion heroicRot = Quaternion.Euler(0f, 174f, 0f);
            GameObject rig = heroDef.CharacterPrefab != null
                ? Instantiate(heroDef.CharacterPrefab, daisPos, heroicRot)
                : CreateProceduralFighterRig(new CombatUnitRuntime($"banner_{heroDef.CharacterId}", UnitFaction.Player, heroDef, null, true), daisPos, heroicRot);

            rig.name = $"BannerShowcaseHero_{heroDef.DisplayName}";

            Animator anim = rig.GetComponentInChildren<Animator>(true);
            if (anim != null)
                anim.applyRootMotion = false;

            UnitVisualController vis = rig.GetComponent<UnitVisualController>();
            if (vis != null)
            {
                vis.SetActiveTurnHighlight(false);
                vis.SetTemperCoating(0);
            }

            _hubPreviewRigs.Add(rig);
            return rig;
        }

        private void CleanupHubPreviewRigs()
        {
            foreach (GameObject rig in _hubPreviewRigs)
            {
                if (rig == null) continue;
                if (Application.isPlaying) Destroy(rig);
                else DestroyImmediate(rig);
            }
            _hubPreviewRigs.Clear();
        }

        private void Awake()
        {
            if (_defaultEnemyDefs == null && enemyDefs != null)
                _defaultEnemyDefs = new List<CharacterDefinitionSO>(enemyDefs);
            EnsurePresentationServices();
        }

        private void EnsurePresentationServices()
        {
            if (_vfx == null)
            {
                _vfx = GetComponent<CombatVfxController>();
                if (_vfx == null) _vfx = gameObject.AddComponent<CombatVfxController>();
            }
            if (_audio == null)
            {
                _audio = GetComponent<CombatAudioService>();
                if (_audio == null) _audio = gameObject.AddComponent<CombatAudioService>();
            }
            if (_ultDirector == null)
            {
                _ultDirector = GetComponent<UltimateDirector>();
                if (_ultDirector == null) _ultDirector = gameObject.AddComponent<UltimateDirector>();
            }
            if (_atmosphere == null) _atmosphere = FindAnyObjectByType<SkyArenaAtmosphereController>();
            if (_hud == null) _hud = FindAnyObjectByType<Step0BattleHUD>();
        }

        private async void Start()
        {
            if (!autoStartBattleOnPlay) return;
            try
            {
                await StartNewBattleAsync();
            }
            catch (OperationCanceledException)
            {
                // Expected on scene unload / Stop Play Mode / Restart
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            CancelCurrentBattle();
            CleanupHubPreviewRigs();
        }

        public void RestartBattle()
        {
            _ = RestartBattleSafeAsync();
        }

        private async Awaitable RestartBattleSafeAsync()
        {
            try
            {
                await StartNewBattleAsync();
            }
            catch (OperationCanceledException)
            {
                // Expected if restarted again or destroyed
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private void CancelCurrentBattle()
        {
            _battleGeneration++;
            // Only Cancel _inputPreemptCts (never Dispose it out from under HandlePlayerTurnWithPreemptAsync's using block!)
            try { _inputPreemptCts?.Cancel(); } catch (ObjectDisposedException) { }
            _inputPreemptCts = null;

            _playerInputTcs?.TrySetCanceled();
            _playerInputTcs = null;

            _battleCts?.Cancel();
            _battleCts?.Dispose();
            _battleCts = null;
        }

        public async Awaitable StartNewBattleAsync()
        {
            CancelCurrentBattle();
            int myGeneration = _battleGeneration;
            _battleCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            CancellationToken ct = _battleCts.Token;

            // Yield one frame so any canceled prior loop exits cleanly before we spawn fresh rigs
            await Awaitable.NextFrameAsync(ct);
            if (myGeneration != _battleGeneration) return;

            CleanupHubPreviewRigs();
            CleanupSpawnedUnits();
            IsInHubMode = false;
            _bossHalfHpTriggered = false;
            PlayerUnits.Clear();
            EnemyUnits.Clear();
            _burstInterruptQueue.Clear();
            _queuedBurstCasters.Clear();
            SquadSP = BattleConstants.StartingSquadSP;
            PendingTemperTier = 0;

            SpawnTeam(playerPartyDefs, playerStartingFruits, UnitFaction.Player, playerSpawnPoints, PlayerUnits);
            SpawnTeam(enemyDefs, null, UnitFaction.Enemy, enemySpawnPoints, EnemyUnits);

            // Apply Escalated Meridian Trial II Boss Scaling if selected!
            if (ActiveEncounterTier >= 1)
            {
                foreach (CombatUnitRuntime enemy in EnemyUnits)
                {
                    if (enemy != null && enemy.CharacterDef != null && enemy.CharacterDef.IsBoss)
                    {
                        enemy.ApplyEncounterDifficultyScale(
                            "Sovereign Veyr (Trial II)",
                            levelBonus: 5,
                            hpMult: 1.46f,
                            atkMult: 1.22f,
                            bonusGuard: 20,
                            bonusPhaseStacks: 1);
                    }
                }
            }

            var all = new List<CombatUnitRuntime>();
            all.AddRange(PlayerUnits);
            all.AddRange(EnemyUnits);
            Queue.Initialize(all);

            // Honkai: Star Rail-style Overworld Ambush Advantage!
            if (_activeEncounter != null && _activeEncounter.PlayerAmbushBonus)
            {
                SquadSP = Mathf.Min(BattleConstants.MaxSquadSP, SquadSP + 1);
                foreach (CombatUnitRuntime p in PlayerUnits)
                {
                    if (p == null) continue;
                    p.GainEnergy(20);
                    p.GainMettle(1);
                    OnFloatingText?.Invoke(p, "AMBUSH! +20 EN", new Color(1f, 0.88f, 0.34f));
                }
                foreach (CombatUnitRuntime e in EnemyUnits)
                {
                    if (e == null) continue;
                    int guardShred = Mathf.Max(10, Mathf.RoundToInt(e.MaxGuard * 0.25f));
                    e.ApplyGuardDamage(guardShred);
                    e.ApplyStatus(StatusType.DefShred, 1);
                    if (e.PhaseStacks > 0) e.StripPhaseStacks(1);
                    OnFloatingText?.Invoke(e, $"-{guardShred} GUARD & DEF DOWN", new Color(0.35f, 0.90f, 1f));
                }
                Log("AMBUSH ADVANTAGE! (+1 SP, +20 EN, +1 Mettle, -25% Enemy Guard & DEF Shred 1T)");
            }

            SelectedEnemyTarget = EnemyUnits.FirstOrDefault(e => e.IsAlive);
            UpdateEnemyTelegraphs();

            Log("=== BEYOND THE BLUE — STEP 0 COMBAT START ===");
            Log("Tip: Press [Shift] to Temper-coat attacks and shatter the Boss's Phase Veil!");
            SetState(BattleState.AdvancingAV);

            await RunBattleLoopAsync(myGeneration, ct);
        }

        public void SelectEnemyTarget(CombatUnitRuntime enemy)
        {
            if (enemy != null && enemy.IsAlive && enemy.Faction == UnitFaction.Enemy)
            {
                SelectedEnemyTarget = enemy;
                if (CurrentState == BattleState.AwaitPlayerInput)
                    RefreshPlayerAimCamera();
                OnBattleStateChanged?.Invoke();
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Populates an active player-turn battle snapshot in Editor for automated HUD screenshot verification.
        /// </summary>
        public void SetupEditorPreviewSnapshot(int temperTier = 0, bool addEchoMark = true)
        {
            CleanupHubPreviewRigs();
            CleanupSpawnedUnits();
            IsInHubMode = false;
            PlayerUnits.Clear();
            EnemyUnits.Clear();
            SquadSP = 3;
            SpawnTeam(playerPartyDefs, playerStartingFruits, UnitFaction.Player, playerSpawnPoints, PlayerUnits);
            SpawnTeam(enemyDefs, null, UnitFaction.Enemy, enemySpawnPoints, EnemyUnits);

            var all = new List<CombatUnitRuntime>();
            all.AddRange(PlayerUnits);
            all.AddRange(EnemyUnits);
            Queue.Initialize(all);

            // Pick Soraia Kael (index 1) as ActiveUnit with 2 Mettle & 50% Energy, matching real turn 1!
            ActiveUnit = PlayerUnits.Count > 1 ? PlayerUnits[1] : (PlayerUnits.Count > 0 ? PlayerUnits[0] : null);
            if (ActiveUnit != null)
            {
                ActiveUnit.GainMettle(2);
                ActiveUnit.GainEnergy(50);
                if (ActiveUnit.Visuals != null) ActiveUnit.Visuals.SetActiveTurnHighlight(true);
            }
            if (PlayerUnits.Count > 0) PlayerUnits[0].GainEnergy(100); // Show a ready [Q] ULT! button too
            SelectedEnemyTarget = EnemyUnits.Count > 0 ? EnemyUnits[0] : null;
            if (SelectedEnemyTarget != null && addEchoMark)
                SelectedEnemyTarget.ApplyStatus(StatusType.EchoMark, 2);

            UpdateEnemyTelegraphs();
            PendingTemperTier = Mathf.Clamp(temperTier, 0, 2);
            CurrentState = BattleState.AwaitPlayerInput;
            OnBattleStateChanged?.Invoke();
        }
#endif

        public void PreviewPlayerSkillAim(int buttonIndex)
        {
            _previewedSkillSlot = buttonIndex;
            if (ActiveUnit == null || CurrentState != BattleState.AwaitPlayerInput) return;
            RefreshPlayerAimCamera();
        }

        public void PreviewPlayerSkillAim(SkillDefinitionSO skill)
        {
            if (ActiveUnit == null || CurrentState != BattleState.AwaitPlayerInput || battleCamera == null) return;
            SkillDefinitionSO resolved = skill != null ? skill : ActiveUnit.BasicSkill;
            SkillTargetType targetType = resolved != null ? resolved.TargetType : SkillTargetType.SingleEnemy;
            CombatUnitRuntime target = resolved != null ? ResolveDefaultTarget(ActiveUnit, resolved) : SelectedEnemyTarget;
            bool temperCharged = PendingTemperTier > 0 && (resolved == null || SkillDealsDamage(resolved));
            battleCamera.FocusSkillAim(ActiveUnit, target, targetType, temperCharged);
        }

        private void RefreshPlayerAimCamera()
        {
            if (battleCamera == null || ActiveUnit == null) return;
            SkillDefinitionSO previewSkill = ResolveSkillByButtonIndex(ActiveUnit, _previewedSkillSlot) ?? ActiveUnit.BasicSkill;
            SkillTargetType targetType = previewSkill != null ? previewSkill.TargetType : SkillTargetType.SingleEnemy;
            CombatUnitRuntime target = previewSkill != null ? ResolveDefaultTarget(ActiveUnit, previewSkill) : SelectedEnemyTarget;
            bool temperCharged = PendingTemperTier > 0 && (previewSkill == null || SkillDealsDamage(previewSkill));
            battleCamera.FocusSkillAim(ActiveUnit, target, targetType, temperCharged);
        }

        private static SkillDefinitionSO ResolveSkillByButtonIndex(CombatUnitRuntime unit, int buttonIndex)
        {
            if (unit == null) return null;
            return buttonIndex switch
            {
                1 => unit.BasicSkill,
                2 => unit.StyleSkill,
                3 => unit.Button3Skill,
                4 => unit.BurstSkill,
                _ => null
            };
        }

        public void CycleTemperTier()
        {
            if (ActiveUnit == null || CurrentState != BattleState.AwaitPlayerInput) return;
            int maxAllowed = Mathf.Min(2, ActiveUnit.CurrentMettle);
            PendingTemperTier = maxAllowed <= 0 ? 0 : (PendingTemperTier + 1) % (maxAllowed + 1);

            if (ActiveUnit.Visuals != null)
                ActiveUnit.Visuals.SetTemperCoating(PendingTemperTier);
            if (_audio != null) _audio.PlayTemperCharge(PendingTemperTier);
            RefreshPlayerAimCamera();
            OnBattleStateChanged?.Invoke();
        }

        public void SubmitPlayerSkill(int buttonIndex)
        {
            if (CurrentState != BattleState.AwaitPlayerInput || ActiveUnit == null || _playerInputTcs == null) return;

            SkillDefinitionSO chosen = buttonIndex switch
            {
                1 => ActiveUnit.BasicSkill,
                2 => ActiveUnit.StyleSkill,
                3 => ActiveUnit.Button3Skill,
                4 => ActiveUnit.BurstSkill,
                _ => null
            };

            if (chosen == null) return;

            if (buttonIndex == 4 || chosen.IsBurst)
            {
                if (!ActiveUnit.CanTriggerBurst) return;
                int burstTemper = SkillDealsDamage(chosen) ? Mathf.Min(PendingTemperTier, ActiveUnit.CurrentMettle) : 0;
                if (TryEnqueueBurst(ActiveUnit, burstTemper))
                {
                    PendingTemperTier = 0;
                    if (ActiveUnit.Visuals != null) ActiveUnit.Visuals.SetTemperCoating(0);
                }
                return;
            }

            if (buttonIndex == 3 && !ActiveUnit.IsUnbitten && !ActiveUnit.CanUseFruitSkill)
            {
                Log($"{ActiveUnit.DisplayName}'s Driftfruit is [Silenced]!");
                return;
            }

            int requiredSp = chosen.IsBasicAttack ? 0 : Mathf.Max(0, chosen.SpCost);
            if (requiredSp > SquadSP)
            {
                Log($"Not enough Squad SP! Need {requiredSp} SP.");
                return;
            }

            // Never waste Temper Mettle on pure utility/heal skills with no DamageEffectSO!
            int appliedTemper = SkillDealsDamage(chosen) ? Mathf.Min(PendingTemperTier, ActiveUnit.CurrentMettle) : 0;
            CombatUnitRuntime target = ResolveDefaultTarget(ActiveUnit, chosen);
            _previewedSkillSlot = buttonIndex;
            if (battleCamera != null)
                battleCamera.FocusSkillAim(ActiveUnit, target, chosen.TargetType, appliedTemper > 0);

            _playerInputTcs.TrySetResult(new PlayerActionChoice
            {
                Skill = chosen,
                PrimaryTarget = target,
                TemperTier = appliedTemper
            });
        }

        /// <summary>
        /// Out-of-Turn Ultimate Cut-In! Works during ANY ally or enemy turn, blocked once battle ends.
        /// </summary>
        public bool TryEnqueueBurst(CombatUnitRuntime unit, int temperTier = -1)
        {
            if (CurrentState == BattleState.Init || CurrentState == BattleState.Victory || CurrentState == BattleState.Defeat)
                return false;
            if (unit == null || unit.Faction != UnitFaction.Player || !unit.CanTriggerBurst)
                return false;
            if (_queuedBurstCasters.Contains(unit))
                return false;

            int resolvedTemper = 0;
            if (SkillDealsDamage(unit.BurstSkill))
            {
                if (temperTier >= 0)
                    resolvedTemper = Mathf.Clamp(temperTier, 0, Mathf.Min(2, unit.CurrentMettle));
                else if (unit == ActiveUnit && CurrentState == BattleState.AwaitPlayerInput)
                    resolvedTemper = Mathf.Clamp(PendingTemperTier, 0, Mathf.Min(2, unit.CurrentMettle));
            }

            unit.ConsumeAllEnergy();
            _queuedBurstCasters.Add(unit);
            _burstInterruptQueue.Enqueue(new QueuedBurstRequest { Caster = unit, TemperTier = resolvedTemper });
            Log($">>> BURST CUT-IN QUEUED: {unit.DisplayName} ({unit.BurstSkill.SkillName})!");

            // Preempt immediately if currently waiting for player input
            if (CurrentState == BattleState.AwaitPlayerInput && _inputPreemptCts != null && !_inputPreemptCts.IsCancellationRequested)
            {
                if (ActiveUnit != null && ActiveUnit.Visuals != null)
                    ActiveUnit.Visuals.SetTemperCoating(0);
                PendingTemperTier = 0;
                _inputPreemptCts.Cancel();
            }

            OnBattleStateChanged?.Invoke();
            return true;
        }

        public void SwapUnitFruitLive(CombatUnitRuntime unit, DriftfruitSO fruit)
        {
            if (unit == null) return;
            if (CurrentState != BattleState.AwaitPlayerInput)
            {
                Log("Swap Fruits during your turn (AwaitPlayerInput).");
                return;
            }
            if (!unit.IsAlive) return;

            if (!unit.CharacterDef.CanEquipFruit)
            {
                Log($"{unit.DisplayName} is Pure Unbitten and refuses Driftfruits!");
                return;
            }

            if (unit.EquippedFruit == fruit) return;

            // Enforce strict 1-of-1 unique equip across squad (never duplicate a Fruit held by a fallen ally!)
            if (fruit != null)
            {
                foreach (CombatUnitRuntime ally in PlayerUnits)
                {
                    if (ally != unit && ally.EquippedFruit == fruit)
                    {
                        if (!ally.IsAlive)
                        {
                            Log($"Cannot move {fruit.DisplayName} from fallen ally {ally.DisplayName} during battle!");
                            return;
                        }
                        if (!ally.TrySwapFruit(null))
                            return;
                    }
                }
            }

            if (unit.TrySwapFruit(fruit))
            {
                string mode = unit.IsUnbitten ? $"UNBITTEN OATH ({unit.MaxMettle} MT)" : fruit.DisplayName;
                Log($"[Model C Swap] {unit.DisplayName} -> {mode}");
                OnBattleStateChanged?.Invoke();
            }
        }

        private async Awaitable RunBattleLoopAsync(int generation, CancellationToken ct)
        {
            while (generation == _battleGeneration && !ct.IsCancellationRequested && HasAlive(PlayerUnits) && HasAlive(EnemyUnits))
            {
                await DrainBurstInterruptsAsync(ct);
                if (!HasAlive(PlayerUnits) || !HasAlive(EnemyUnits)) break;

                SetState(BattleState.AdvancingAV);
                ActiveUnit = Queue.AdvanceToNextTurn();
                if (ActiveUnit == null) break;

                ActiveUnit.OnTurnStartRecoverGuard();
                if (ActiveUnit.Visuals != null) ActiveUnit.Visuals.SetActiveTurnHighlight(true);

                if (ActiveUnit.Faction == UnitFaction.Player)
                    await HandlePlayerTurnWithPreemptAsync(ActiveUnit, ct);
                else
                    await ExecuteEnemyTurnAsync(ActiveUnit, ct);

                if (ActiveUnit.Visuals != null)
                {
                    ActiveUnit.Visuals.SetActiveTurnHighlight(false);
                    ActiveUnit.Visuals.SetTemperCoating(0);
                }

                ActiveUnit.TickStatusesOnTurnEnd();
                Queue.ResetUnitTurnAV(ActiveUnit);
                await CheckBossMidFightPhaseShiftAsync(ct);
                UpdateEnemyTelegraphs();

                await DrainBurstInterruptsAsync(ct);
            }

            if (generation != _battleGeneration || ct.IsCancellationRequested) return;

            bool won = HasAlive(PlayerUnits) && !HasAlive(EnemyUnits);
            SetState(won ? BattleState.Victory : BattleState.Defeat);
            if (battleCamera != null) battleCamera.FocusOverview();
            Log(won ? "=== VICTORY! THE SKY ARENA IS YOURS! ===" : "=== DEFEAT! TRY AGAIN ===");
            OnBattleEnded?.Invoke(won);
        }

        private async Awaitable HandlePlayerTurnWithPreemptAsync(CombatUnitRuntime unit, CancellationToken battleCt)
        {
            while (unit.IsAlive && HasAlive(EnemyUnits))
            {
                battleCt.ThrowIfCancellationRequested();

                if (SelectedEnemyTarget == null || !SelectedEnemyTarget.IsAlive)
                    SelectedEnemyTarget = EnemyUnits.FirstOrDefault(e => e.IsAlive);

                PendingTemperTier = 0;
                _previewedSkillSlot = 0;
                if (unit.Visuals != null) unit.Visuals.SetTemperCoating(0);
                RefreshPlayerAimCamera();
                SetState(BattleState.AwaitPlayerInput);
                battleCt.ThrowIfCancellationRequested();

                var localTcs = new TaskCompletionSource<PlayerActionChoice>(TaskCreationOptions.RunContinuationsAsynchronously);
                _playerInputTcs = localTcs;

                using (var localPreemptCts = CancellationTokenSource.CreateLinkedTokenSource(battleCt))
                {
                    _inputPreemptCts = localPreemptCts;
                    using (localPreemptCts.Token.Register(() => localTcs.TrySetCanceled()))
                    {
                        PlayerActionChoice choice;
                        try
                        {
                            choice = await localTcs.Task;
                        }
                        catch (OperationCanceledException)
                        {
                            if (_inputPreemptCts == localPreemptCts) _inputPreemptCts = null;
                            if (_playerInputTcs == localTcs) _playerInputTcs = null;

                            // Distinguish genuine Battle Abort from Burst Cut-In Preempt!
                            battleCt.ThrowIfCancellationRequested();

                            await DrainBurstInterruptsAsync(battleCt);
                            continue;
                        }

                        if (_inputPreemptCts == localPreemptCts) _inputPreemptCts = null;
                        if (_playerInputTcs == localTcs) _playerInputTcs = null;
                        battleCt.ThrowIfCancellationRequested();
                        await ExecuteSkillAsync(unit, choice.Skill, choice.PrimaryTarget, choice.TemperTier, isInterruptBurst: false, battleCt);
                        return;
                    }
                }
            }
        }

        private async Awaitable DrainBurstInterruptsAsync(CancellationToken ct)
        {
            while (_burstInterruptQueue.Count > 0 && HasAlive(PlayerUnits) && HasAlive(EnemyUnits))
            {
                ct.ThrowIfCancellationRequested();
                QueuedBurstRequest req = _burstInterruptQueue.Dequeue();
                _queuedBurstCasters.Remove(req.Caster);
                if (req.Caster == null || !req.Caster.IsAlive || req.Caster.BurstSkill == null) continue;

                CombatUnitRuntime target = ResolveDefaultTarget(req.Caster, req.Caster.BurstSkill);
                await ExecuteSkillAsync(req.Caster, req.Caster.BurstSkill, target, req.TemperTier, isInterruptBurst: true, ct);
                await CheckBossMidFightPhaseShiftAsync(ct);
            }
        }

        private async Awaitable ExecuteEnemyTurnAsync(CombatUnitRuntime enemy, CancellationToken ct)
        {
            if (battleCamera != null) battleCamera.FocusOverview();
            await Awaitable.WaitForSecondsAsync(0.35f, ct);

            SkillDefinitionSO chosen = enemy.PlannedEnemySkill != null ? enemy.PlannedEnemySkill : ChooseEnemySkill(enemy);
            // Re-validate Silence in case enemy was silenced right before its turn!
            if (chosen != null && chosen.IsFruitPower && enemy.HasStatus(StatusType.SilencedFruit))
                chosen = enemy.BasicSkill;

            CombatUnitRuntime target = ResolveDefaultTarget(enemy, chosen);
            await ExecuteSkillAsync(enemy, chosen, target, temperTier: 0, isInterruptBurst: false, ct);
        }

        private async Awaitable ExecuteSkillAsync(
            CombatUnitRuntime caster,
            SkillDefinitionSO skill,
            CombatUnitRuntime primaryTarget,
            int temperTier,
            bool isInterruptBurst,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (skill == null || caster == null || !caster.IsAlive) return;
            SetState(isInterruptBurst ? BattleState.ExecutingBurstInterrupt : BattleState.ExecutingSkill);

            // 1. Spend Temper FIRST so Mettle earned by this action is NEVER clipped at cap!
            int validTemper = SkillDealsDamage(skill) ? Mathf.Clamp(temperTier, 0, Mathf.Min(2, caster.CurrentMettle)) : 0;
            if (validTemper > 0)
            {
                caster.TrySpendMettle(validTemper);
                if (caster.Visuals != null) caster.Visuals.SetTemperCoating(validTemper);
            }

            // 2. Spend / Generate Squad SP and Mettle per spec
            if (!isInterruptBurst && caster.Faction == UnitFaction.Player)
            {
                if (skill.IsBasicAttack)
                {
                    SquadSP = Mathf.Clamp(SquadSP + 1, 0, BattleConstants.MaxSquadSP);
                    caster.GainMettle(caster.IsUnbitten ? 2 : 1);
                }
                else
                {
                    SquadSP = Mathf.Clamp(SquadSP - Mathf.Max(0, skill.SpCost), 0, BattleConstants.MaxSquadSP);
                    if (caster.IsUnbitten && skill == caster.StyleSkill)
                        caster.GainMettle(1);
                }
            }

            if (!isInterruptBurst)
                caster.GainEnergy(skill.EnergyGain);

            List<CombatUnitRuntime> resolvedTargets = ResolveTargetList(caster, skill, primaryTarget);
            CombatUnitRuntime focusTarget = primaryTarget ?? resolvedTargets.FirstOrDefault();
            bool dealsDamage = SkillDealsDamage(skill);
            bool heavyMove = isInterruptBurst || skill.CastArchetype == CastArchetype.WeaponSweep || skill.CastArchetype == CastArchetype.GroundSlam || validTemper >= 2;

            if (isInterruptBurst || skill.IsBurst)
            {
                EnsurePresentationServices();
                Log($"*** 5-STAR ULTIMATE: {caster.DisplayName} unleashes {skill.SkillName}! ***");

                var ultCtx = new SkillExecutionContext
                {
                    Caster = caster,
                    Targets = resolvedTargets,
                    Skill = skill,
                    TemperTier = validTemper,
                    IsInterruptBurst = isInterruptBurst,
                    Queue = Queue,
                    LogEvent = Log,
                    SpawnFloatingText = (u, txt, col) => OnFloatingText?.Invoke(u, txt, col),
                    OnHitImpact = (u, tTier, crit, phased) =>
                    {
                        if (u != null && u.InstanceRoot != null && _vfx != null)
                            _vfx.SpawnHitFlare(u.InstanceRoot.transform.position, tTier, crit, phased);
                        if (_audio != null) _audio.PlayHitImpact(tTier, crit, phased);
                    },
                    OnVeilShattered = (u) =>
                    {
                        if (u != null && u.InstanceRoot != null && _vfx != null)
                            _vfx.SpawnVeilShatter(u.InstanceRoot.transform.position);
                        if (_audio != null) _audio.PlayVeilShatter();
                    },
                    OnGuardBroken = (u) =>
                    {
                        if (u != null && u.InstanceRoot != null && _vfx != null)
                            _vfx.SpawnGuardBreak(u.InstanceRoot.transform.position);
                        if (_audio != null) _audio.PlayGuardBreak();
                    }
                };

                await _ultDirector.PlayUltimateSequenceAsync(
                    caster,
                    focusTarget,
                    skill,
                    dealsDamage,
                    battleCamera,
                    _atmosphere,
                    _vfx,
                    _audio,
                    _hud,
                    onImpactExecuteEffects: () =>
                    {
                        if (skill.Effects != null)
                        {
                            foreach (SkillEffectSO effect in skill.Effects)
                            {
                                if (!caster.IsAlive) break;
                                if (effect != null) effect.Execute(ultCtx);
                            }
                        }
                        foreach (CombatUnitRuntime t in resolvedTargets)
                        {
                            if (t == null) continue;
                            if (t != caster && t.Faction != caster.Faction && t.IsAlive && t.Visuals != null)
                                _ = TriggerHitReactSafeAsync(t.Visuals, t.IsPhased && validTemper == 0, ct);
                            if (t.Visuals != null) t.Visuals.RefreshStateVisuals(t);
                        }
                    },
                    ct);

                if (caster.Visuals != null)
                {
                    caster.Visuals.SetTemperCoating(0);
                    caster.Visuals.RefreshStateVisuals(caster);
                }
                if (battleCamera != null) battleCamera.FocusOverview();
                OnBattleStateChanged?.Invoke();
                return;
            }

            if (battleCamera != null && caster.InstanceRoot != null)
            {
                if (dealsDamage && focusTarget != null && focusTarget.InstanceRoot != null && focusTarget != caster)
                {
                    battleCamera.FocusAttackStrike(
                        caster.InstanceRoot.transform.position,
                        focusTarget.InstanceRoot.transform.position,
                        heavyMove || validTemper > 0);
                }
                else if (!dealsDamage)
                {
                    battleCamera.FocusSkillAim(caster, focusTarget, skill.TargetType, isTemperCharged: false);
                }
            }

            if (caster.Visuals != null && focusTarget != null && focusTarget.InstanceRoot != null && focusTarget != caster)
            {
                await caster.Visuals.PlayAttackDashAsync(
                    focusTarget.InstanceRoot.transform.position,
                    skill.CastDurationSeconds,
                    skill.IsNonContact,
                    ct);
            }

            string casterCharId = caster.CharacterDef != null ? caster.CharacterDef.CharacterId : null;
            if (!isInterruptBurst && caster.Visuals != null)
            {
                caster.Visuals.TriggerCastAnimation(skill.CastArchetype);
                if (dealsDamage && _audio != null)
                {
                    _audio.PlaySlashWhoosh(heavyMove);
                    _audio.PlayWeaponFoley(casterCharId, heavyMove || validTemper > 0);
                }
                await Awaitable.WaitForSecondsAsync(0.22f, ct);
            }
            else if (dealsDamage && _audio != null)
            {
                _audio.PlaySlashWhoosh(heavy: true);
                _audio.PlayWeaponFoley(casterCharId, heavy: true);
            }

            // Spawn Non-Ink Luminous 3D Slash Arc right on the strike frame!
            if (dealsDamage && caster.InstanceRoot != null && focusTarget != null && focusTarget.InstanceRoot != null)
            {
                ElementType atkElem = skill.SkillElement != ElementType.None
                    ? skill.SkillElement
                    : caster.ResolveAttackElement(skill.IsFruitPower);
                if (_vfx != null) _vfx.SpawnSlashArc(caster.InstanceRoot.transform.position, focusTarget.InstanceRoot.transform.position, validTemper, atkElem, heavyMove);
            }
            else if (!dealsDamage)
            {
                if (_audio != null) _audio.PlaySupportChime();
                Color pulseCol = skill.VfxAccentColor != Color.white ? skill.VfxAccentColor : new Color(0.25f, 0.92f, 0.65f);
                foreach (CombatUnitRuntime t in resolvedTargets)
                    if (t != null && t.InstanceRoot != null && _vfx != null)
                        _vfx.SpawnSupportPulse(t.InstanceRoot.transform.position, pulseCol);
            }

            bool majorImpactHitstop = isInterruptBurst && dealsDamage;
            bool veilShatteredAny = false;
            bool guardBrokenAny = false;
            bool directionalRecoilTriggered = false;

            Vector3 primaryImpactDir = Vector3.forward;
            if (caster.InstanceRoot != null && focusTarget != null && focusTarget.InstanceRoot != null && focusTarget != caster)
            {
                Vector3 strikeDelta = focusTarget.InstanceRoot.transform.position - caster.InstanceRoot.transform.position;
                strikeDelta.y = 0f;
                if (strikeDelta.sqrMagnitude > 1e-4f)
                    primaryImpactDir = strikeDelta.normalized;
            }

            var ctx = new SkillExecutionContext
            {
                Caster = caster,
                Targets = resolvedTargets,
                Skill = skill,
                TemperTier = validTemper,
                IsInterruptBurst = isInterruptBurst,
                Queue = Queue,
                LogEvent = Log,
                SpawnFloatingText = (u, txt, col) => OnFloatingText?.Invoke(u, txt, col),
                OnHitImpact = (u, tTier, crit, phased) =>
                {
                    if (u != null && u.InstanceRoot != null && _vfx != null)
                        _vfx.SpawnHitFlare(u.InstanceRoot.transform.position, tTier, crit, phased);
                    if (_audio != null) _audio.PlayHitImpact(tTier, crit, phased);
                    if (battleCamera != null && !phased)
                    {
                        Vector3 hitDir = primaryImpactDir;
                        if (u != null && u.InstanceRoot != null && caster.InstanceRoot != null)
                        {
                            Vector3 d = u.InstanceRoot.transform.position - caster.InstanceRoot.transform.position;
                            d.y = 0f;
                            if (d.sqrMagnitude > 1e-4f) hitDir = d.normalized;
                        }
                        float recoilAmp = (tTier >= 2 || crit) ? 0.28f : (tTier >= 1 || heavyMove ? 0.22f : 0.15f);
                        battleCamera.TriggerDirectionalRecoil(hitDir, recoilAmp, 0.22f);
                        directionalRecoilTriggered = true;
                    }
                },
                OnVeilShattered = (u) =>
                {
                    veilShatteredAny = true;
                    majorImpactHitstop = true;
                    if (u != null && u.InstanceRoot != null && _vfx != null)
                        _vfx.SpawnVeilShatter(u.InstanceRoot.transform.position);
                    if (_audio != null) _audio.PlayVeilShatter();
                },
                OnGuardBroken = (u) =>
                {
                    guardBrokenAny = true;
                    majorImpactHitstop = true;
                    if (u != null && u.InstanceRoot != null && _vfx != null)
                        _vfx.SpawnGuardBreak(u.InstanceRoot.transform.position);
                    if (_audio != null) _audio.PlayGuardBreak();
                }
            };

            if (skill.Effects != null)
            {
                foreach (SkillEffectSO effect in skill.Effects)
                {
                    if (!caster.IsAlive) break; // Stop executing effects if backlash killed caster!
                    if (effect != null) effect.Execute(ctx);
                }
            }

            if (battleCamera != null)
            {
                if (veilShatteredAny || guardBrokenAny || isInterruptBurst)
                {
                    battleCamera.TriggerDirectionalRecoil(primaryImpactDir, 0.34f, majorImpactHitstop ? 0.26f : 0.22f);
                }
                else if (!directionalRecoilTriggered && dealsDamage)
                {
                    battleCamera.TriggerDirectionalRecoil(primaryImpactDir, validTemper > 0 ? 0.18f : 0.10f, 0.18f);
                }
            }

            foreach (CombatUnitRuntime t in resolvedTargets)
            {
                if (t == null) continue;
                if (t != caster && t.Faction != caster.Faction && t.IsAlive && t.Visuals != null)
                    _ = TriggerHitReactSafeAsync(t.Visuals, t.IsPhased && validTemper == 0, ct);
                if (t.Visuals != null) t.Visuals.RefreshStateVisuals(t);
            }

            // Crisp 48ms real-time Hitstop on Veil Shatter, Guard Break, or Ultimate strike (never stalls or leaks timeScale!)
            if (majorImpactHitstop)
                await PlaySafeHitstopAsync(guardBrokenAny ? 0.055f : 0.045f, ct);

            await Awaitable.WaitForSecondsAsync(0.28f, ct);

            if (caster.Visuals != null)
            {
                caster.Visuals.SetTemperCoating(0);
                caster.Visuals.RefreshStateVisuals(caster);
                if (caster.IsAlive)
                    await caster.Visuals.ReturnHomeAsync(0.20f, ct);
            }

            if (battleCamera != null) battleCamera.FocusOverview();
            OnBattleStateChanged?.Invoke();
        }

        private static async Awaitable PlaySafeHitstopAsync(float realtimeSeconds, CancellationToken ct)
        {
            float prevScale = Time.timeScale;
            Time.timeScale = 0.08f;
            float endTime = Time.realtimeSinceStartup + Mathf.Clamp(realtimeSeconds, 0.015f, 0.08f);
            try
            {
                while (Time.realtimeSinceStartup < endTime)
                {
                    ct.ThrowIfCancellationRequested();
                    await Awaitable.NextFrameAsync(ct);
                }
            }
            finally
            {
                Time.timeScale = prevScale > 0.01f ? prevScale : 1f;
            }
        }

        private SkillDefinitionSO ChooseEnemySkill(CombatUnitRuntime enemy)
        {
            bool fruitSilenced = enemy.HasStatus(StatusType.SilencedFruit);

            if (!enemy.IsUnbitten
                && !fruitSilenced
                && enemy.EquippedFruit.FruitClass == DriftfruitClass.PhaseElemental
                && enemy.PhaseStacks == 0
                && !enemy.HasStatus(StatusType.Solidified)
                && enemy.Button3Skill != null)
            {
                return enemy.Button3Skill;
            }

            if (enemy.StyleSkill != null
                && !(enemy.StyleSkill.IsFruitPower && fruitSilenced)
                && UnityEngine.Random.value < 0.55f)
            {
                return enemy.StyleSkill;
            }

            return enemy.BasicSkill;
        }

        private static async Awaitable TriggerHitReactSafeAsync(UnitVisualController visuals, bool phased, CancellationToken ct)
        {
            if (visuals == null || ct.IsCancellationRequested) return;
            try
            {
                await visuals.PlayHitReactAsync(phased, ct);
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
        }

        private async Awaitable CheckBossMidFightPhaseShiftAsync(CancellationToken ct)
        {
            if (_bossHalfHpTriggered || ct.IsCancellationRequested) return;
            foreach (CombatUnitRuntime enemy in EnemyUnits)
            {
                if (enemy != null && enemy.IsAlive && enemy.CharacterDef != null && enemy.CharacterDef.IsBoss)
                {
                    if ((float)enemy.CurrentHP / Mathf.Max(1, enemy.MaxHP) <= 0.50f)
                    {
                        _bossHalfHpTriggered = true;
                        enemy.RemoveStatus(StatusType.Solidified);
                        enemy.AddPhaseStacks(2, 3);
                        if (enemy.InstanceRoot != null && _vfx != null)
                            _vfx.SpawnUltimateCutIn(enemy.InstanceRoot.transform.position, new Color(0.25f, 0.72f, 1.0f));
                        if (_audio != null) _audio.PlayBurstCutIn();
                        Log($"=== SOVEREIGN DECREE: {enemy.DisplayName} surges back into Rift-Mist (+2 Phase Veil)! ===");
                        OnFloatingText?.Invoke(enemy, "SOVEREIGN VEIL +2!", new Color(0.35f, 0.90f, 1.0f));
                        OnBattleStateChanged?.Invoke();

                        if (BossHalfHpDialogueHandler != null)
                            await BossHalfHpDialogueHandler(enemy, ct);
                        break;
                    }
                }
            }
        }

        private void UpdateEnemyTelegraphs()
        {
            foreach (CombatUnitRuntime enemy in EnemyUnits)
            {
                if (!enemy.IsAlive)
                {
                    enemy.PlannedEnemySkill = null;
                    enemy.TelegraphedIntent = "Defeated";
                    continue;
                }

                // Pre-select the EXACT skill the enemy will execute next so the telegraph never lies!
                enemy.PlannedEnemySkill = ChooseEnemySkill(enemy);
                enemy.TelegraphedIntent = enemy.PlannedEnemySkill != null
                    ? $"NEXT: {enemy.PlannedEnemySkill.SkillName}"
                    : "NEXT: Strike";
            }
        }

        private static bool SkillDealsDamage(SkillDefinitionSO skill)
        {
            if (skill == null || skill.Effects == null) return false;
            foreach (SkillEffectSO eff in skill.Effects)
            {
                if (eff is DamageEffectSO) return true;
            }
            return false;
        }

        private CombatUnitRuntime ResolveDefaultTarget(CombatUnitRuntime caster, SkillDefinitionSO skill)
        {
            if (skill == null) return null;
            List<CombatUnitRuntime> foes = caster.Faction == UnitFaction.Player ? EnemyUnits : PlayerUnits;
            List<CombatUnitRuntime> allies = caster.Faction == UnitFaction.Player ? PlayerUnits : EnemyUnits;

            return skill.TargetType switch
            {
                SkillTargetType.Self => caster,
                SkillTargetType.SingleAlly => allies.Where(a => a.IsAlive).OrderBy(a => (float)a.CurrentHP / a.MaxHP).FirstOrDefault(),
                SkillTargetType.AllAllies => caster,
                _ => caster.Faction == UnitFaction.Player && SelectedEnemyTarget != null && SelectedEnemyTarget.IsAlive
                    ? SelectedEnemyTarget
                    : foes.FirstOrDefault(f => f.IsAlive)
            };
        }

        private List<CombatUnitRuntime> ResolveTargetList(CombatUnitRuntime caster, SkillDefinitionSO skill, CombatUnitRuntime primary)
        {
            List<CombatUnitRuntime> foes = caster.Faction == UnitFaction.Player ? EnemyUnits : PlayerUnits;
            List<CombatUnitRuntime> allies = caster.Faction == UnitFaction.Player ? PlayerUnits : EnemyUnits;

            return skill.TargetType switch
            {
                SkillTargetType.Self => new List<CombatUnitRuntime> { caster },
                SkillTargetType.AllEnemies => foes.Where(f => f.IsAlive).ToList(),
                SkillTargetType.AllAllies => allies.Where(a => a.IsAlive).ToList(),
                _ => primary != null ? new List<CombatUnitRuntime> { primary } : new List<CombatUnitRuntime>()
            };
        }

        private void SpawnTeam(
            List<CharacterDefinitionSO> defs,
            List<DriftfruitSO> fruits,
            UnitFaction faction,
            Transform[] spawns,
            List<CombatUnitRuntime> targetList)
        {
            if (defs == null) return;
            var usedFruits = new HashSet<DriftfruitSO>();

            for (int i = 0; i < defs.Count; i++)
            {
                CharacterDefinitionSO def = defs[i];
                if (def == null) continue;

                bool hasExplicitFruitSlot = fruits != null && i < fruits.Count;
                DriftfruitSO fruit = hasExplicitFruitSlot ? fruits[i] : def.DefaultEquippedFruit;

                // Enforce 1-of-1 fruit uniqueness within a squad at spawn
                if (faction == UnitFaction.Player && fruit != null && !usedFruits.Add(fruit))
                    fruit = null;

                var runtime = new CombatUnitRuntime(
                    $"{faction}_{i}_{def.CharacterId}",
                    faction,
                    def,
                    fruit,
                    explicitFruitOverride: hasExplicitFruitSlot);

                Vector3 spawnPos = (spawns != null && i < spawns.Length && spawns[i] != null)
                    ? spawns[i].position
                    : new Vector3((i - 1) * 2.4f, 0f, faction == UnitFaction.Player ? -3.0f : 3.5f);

                Quaternion spawnRot = Quaternion.LookRotation(
                    faction == UnitFaction.Player ? Vector3.forward : Vector3.back,
                    Vector3.up);

                GameObject root = def.CharacterPrefab != null
                    ? Instantiate(def.CharacterPrefab, spawnPos, spawnRot)
                    : CreateProceduralFighterRig(runtime, spawnPos, spawnRot);

                runtime.InstanceRoot = root;
                runtime.Visuals = root.GetComponent<UnitVisualController>();
                if (runtime.Visuals != null) runtime.Visuals.RefreshStateVisuals(runtime);
                targetList.Add(runtime);
            }
        }

        private static void StripColliderSafe(GameObject go)
        {
            if (go == null) return;
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private GameObject CreateProceduralFighterRig(CombatUnitRuntime unit, Vector3 pos, Quaternion rot)
        {
            bool isBoss = unit.CharacterDef.IsBoss;
            float scale = isBoss ? 1.35f : 1.0f;
            var createdMats = new List<Material>();

            var root = new GameObject($"Unit_{unit.DisplayName}");
            root.transform.SetPositionAndRotation(pos, rot);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Sprites/Default");

            // Body capsule
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            StripColliderSafe(body);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1.0f * scale, 0f);
            body.transform.localScale = new Vector3(0.75f * scale, 1.0f * scale, 0.75f * scale);
            var bodyMat = CreateLitMat(lit, unit.CharacterDef.SignatureAccentColor, Color.black, createdMats);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Stylized Head
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            StripColliderSafe(head);
            head.name = "HeadSocket";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 2.05f * scale, 0f);
            head.transform.localScale = Vector3.one * (0.55f * scale);
            head.GetComponent<Renderer>().sharedMaterial = CreateLitMat(lit, Color.Lerp(unit.CharacterDef.SignatureAccentColor, Color.white, 0.55f), Color.black, createdMats);

            // Weapon blade / halberd
            GameObject weapon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            StripColliderSafe(weapon);
            weapon.name = "Weapon";
            weapon.transform.SetParent(root.transform, false);
            weapon.transform.localPosition = new Vector3(0.62f * scale, 1.15f * scale, 0.45f * scale);
            weapon.transform.localRotation = Quaternion.Euler(22f, 0f, -12f);
            weapon.transform.localScale = new Vector3(0.14f * scale, 1.45f * scale, 0.20f * scale);
            weapon.GetComponent<Renderer>().sharedMaterial = CreateLitMat(lit, new Color(0.78f, 0.84f, 0.92f), Color.black, createdMats);

            // Phase Veil translucent shell (URP 17 properly configured transparent material)
            GameObject phaseShell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            StripColliderSafe(phaseShell);
            phaseShell.name = "PhaseVeilShell";
            phaseShell.transform.SetParent(root.transform, false);
            phaseShell.transform.localPosition = new Vector3(0f, 1.2f * scale, 0f);
            phaseShell.transform.localScale = Vector3.one * (1.75f * scale);
            var phaseMat = new Material(lit);
            ConfigureUrpTransparentMaterial(phaseMat, new Color(0.15f, 0.62f, 1.0f, 0.32f), new Color(0.2f, 0.7f, 1.4f));
            createdMats.Add(phaseMat);
            phaseShell.GetComponent<Renderer>().sharedMaterial = phaseMat;
            phaseShell.SetActive(false);

            // Shift-Class modular wing blades (1 shared material for both wings)
            GameObject shiftWings = new GameObject("ShiftWings");
            shiftWings.transform.SetParent(root.transform, false);
            shiftWings.transform.localPosition = new Vector3(0f, 1.35f * scale, -0.35f * scale);
            var wingMat = CreateLitMat(lit, new Color(0.12f, 0.08f, 0.22f), new Color(0.75f, 0.20f, 1.0f) * 1.4f, createdMats);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                StripColliderSafe(wing);
                wing.transform.SetParent(shiftWings.transform, false);
                wing.transform.localPosition = new Vector3(side * 0.85f * scale, 0.25f * scale, -0.15f * scale);
                wing.transform.localRotation = Quaternion.Euler(0f, side * -22f, side * 32f);
                wing.transform.localScale = new Vector3(1.2f * scale, 0.16f * scale, 0.45f * scale);
                wing.GetComponent<Renderer>().sharedMaterial = wingMat;
            }
            shiftWings.SetActive(false);

            // Temper molten-gold aura ring
            GameObject temperAura = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            StripColliderSafe(temperAura);
            temperAura.name = "TemperAura";
            temperAura.transform.SetParent(root.transform, false);
            temperAura.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            temperAura.transform.localScale = new Vector3(1.7f * scale, 0.04f, 1.7f * scale);
            temperAura.GetComponent<Renderer>().sharedMaterial = CreateLitMat(lit, new Color(1.0f, 0.65f, 0.12f), new Color(1.0f, 0.55f, 0.10f) * 2.2f, createdMats);
            temperAura.SetActive(false);

            // Turn highlight ring
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            StripColliderSafe(ring);
            ring.name = "TurnRing";
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ring.transform.localScale = new Vector3(1.45f * scale, 0.02f, 1.45f * scale);
            ring.GetComponent<Renderer>().sharedMaterial = CreateLitMat(lit, new Color(0.25f, 0.92f, 1.0f), new Color(0.15f, 0.85f, 1.0f) * 1.5f, createdMats);
            ring.SetActive(false);

            var visual = root.AddComponent<UnitVisualController>();
            visual.RegisterOwnedMaterials(createdMats);
            visual.ConfigurePrototypeParts(
                body.GetComponent<Renderer>(),
                weapon.GetComponent<Renderer>(),
                phaseShell,
                shiftWings,
                temperAura,
                ring,
                head.transform,
                body.transform,
                weapon.transform);

            return root;
        }

        private static Material CreateLitMat(Shader shader, Color baseColor, Color emission, List<Material> tracker)
        {
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (emission.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            tracker.Add(mat);
            return mat;
        }

        private static void ConfigureUrpTransparentMaterial(Material mat, Color rgba, Color emission)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", rgba);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
        }

        private void CleanupSpawnedUnits()
        {
            foreach (CombatUnitRuntime u in PlayerUnits)
            {
                if (u != null && u.InstanceRoot != null)
                {
                    if (Application.isPlaying) Destroy(u.InstanceRoot);
                    else DestroyImmediate(u.InstanceRoot);
                }
            }
            foreach (CombatUnitRuntime u in EnemyUnits)
            {
                if (u != null && u.InstanceRoot != null)
                {
                    if (Application.isPlaying) Destroy(u.InstanceRoot);
                    else DestroyImmediate(u.InstanceRoot);
                }
            }
        }

        private static bool HasAlive(List<CombatUnitRuntime> list) => list.Any(u => u != null && u.IsAlive);

        private void SetState(BattleState next)
        {
            CurrentState = next;
            OnBattleStateChanged?.Invoke();
        }

        private void Log(string msg)
        {
            Debug.Log($"[BeyondTheBlue] {msg}");
            OnLogMessage?.Invoke(msg);
        }
    }
}
