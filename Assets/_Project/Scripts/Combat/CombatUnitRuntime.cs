using System;
using System.Collections.Generic;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Mutable live combat state composing CharacterDefinitionSO + optional DriftfruitSO (or null = Unbitten).
    /// Avoids C# ?./?? on UnityEngine.Object to respect Unity fake-null semantics.
    /// </summary>
    public class CombatUnitRuntime
    {
        public string RuntimeId { get; }
        public UnitFaction Faction { get; }
        public CharacterDefinitionSO CharacterDef { get; }
        public DriftfruitSO EquippedFruit { get; private set; }

        private string _displayNameOverride;
        private int _levelBonus;
        private int _maxHpOverride;
        private int _maxGuardOverride;
        private float _attackScale = 1f;

        public bool IsUnbitten => !CharacterDef.CanEquipFruit || EquippedFruit == null;
        public string DisplayName => string.IsNullOrEmpty(_displayNameOverride) ? CharacterDef.DisplayName : _displayNameOverride;
        public int Level => CharacterDef.Level + _levelBonus;
        public int MaxHP => _maxHpOverride > 0 ? _maxHpOverride : Mathf.Max(1, CharacterDef.MaxHP);
        public int MaxEnergy => Mathf.Max(1, CharacterDef.MaxEnergy);
        public int MaxGuard => Faction == UnitFaction.Enemy ? (_maxGuardOverride > 0 ? _maxGuardOverride : Mathf.Max(0, CharacterDef.MaxGuard)) : 0;
        public int MaxMettle => IsUnbitten ? CharacterDef.UnbittenMaxMettle : BattleConstants.FruitBoundMaxMettle;

        // Mutable battle state
        public int CurrentHP { get; private set; }
        public int CurrentEnergy { get; private set; }
        public int CurrentMettle { get; private set; }
        public int CurrentGuard { get; private set; }
        public bool IsGuardBroken { get; private set; }
        public int PhaseStacks { get; private set; }
        public float ActionValue { get; set; }

        public bool IsAlive => CurrentHP > 0;
        public bool IsPhased => PhaseStacks > 0 && !HasStatus(StatusType.SilencedFruit) && !HasStatus(StatusType.Solidified);
        public bool CanUseFruitSkill => !IsUnbitten && !HasStatus(StatusType.SilencedFruit) && EquippedFruit.FruitSkill != null;
        public bool CanTriggerBurst => IsAlive && CurrentEnergy >= MaxEnergy && BurstSkill != null;

        // Pre-selected honest enemy intent
        public SkillDefinitionSO PlannedEnemySkill { get; set; }
        public string TelegraphedIntent { get; set; } = "Preparing Strike";

        // Scene bindings
        public GameObject InstanceRoot { get; set; }
        public UnitVisualController Visuals { get; set; }

        private readonly Dictionary<StatusType, int> _statuses = new Dictionary<StatusType, int>();
        private readonly HashSet<StatusType> _freshStatusesThisTurn = new HashSet<StatusType>();
        private float _pendingSelfActionAdvance;

        // Resolved 4-Button Kit
        public SkillDefinitionSO BasicSkill => CharacterDef.BasicSkill;
        public SkillDefinitionSO StyleSkill => CharacterDef.StyleSkill;
        public SkillDefinitionSO Button3Skill => IsUnbitten
            ? CharacterDef.UnbittenOathSkill
            : EquippedFruit.FruitSkill;
        public SkillDefinitionSO BurstSkill => !IsUnbitten && EquippedFruit.OverrideBurstSkill != null
            ? EquippedFruit.OverrideBurstSkill
            : CharacterDef.PersonalBurst;

        // Computed Effective Stats
        public float EffectiveAttack
        {
            get
            {
                float mult = _attackScale;
                if (HasStatus(StatusType.AtkUp)) mult += BattleConstants.AtkUpRatio;
                if (HasStatus(StatusType.ShiftStance)) mult += BattleConstants.ShiftStanceAtkBonus;
                return CharacterDef.BaseAttack * mult;
            }
        }

        public float EffectiveDefense
        {
            get
            {
                float mult = HasStatus(StatusType.DefShred) ? (1f - BattleConstants.DefShredRatio) : 1f;
                return CharacterDef.BaseDefense * mult;
            }
        }

        public float EffectiveSpeed
        {
            get
            {
                float mult = 1.0f;
                if (HasStatus(StatusType.ShiftStance)) mult += BattleConstants.ShiftStanceSpeedBonus;
                return Mathf.Max(BattleConstants.MinEffectiveSpeed, CharacterDef.BaseSpeed * mult);
            }
        }

        public float CritRate => CharacterDef.BaseCritRate;
        public float CritDamage => CharacterDef.BaseCritDamage;

        public CombatUnitRuntime(
            string runtimeId,
            UnitFaction faction,
            CharacterDefinitionSO def,
            DriftfruitSO equippedFruit = null,
            bool explicitFruitOverride = false)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));

            RuntimeId = runtimeId;
            Faction = faction;
            CharacterDef = def;

            if (!def.CanEquipFruit)
            {
                EquippedFruit = null;
            }
            else if (explicitFruitOverride)
            {
                EquippedFruit = equippedFruit != null ? equippedFruit : null;
            }
            else
            {
                EquippedFruit = equippedFruit != null ? equippedFruit : def.DefaultEquippedFruit;
            }

            CurrentHP = MaxHP;
            CurrentEnergy = faction == UnitFaction.Player ? Mathf.Min(MaxEnergy, 40) : 0;
            CurrentMettle = Mathf.Min(MaxMettle, IsUnbitten ? BattleConstants.UnbittenStartMettle : BattleConstants.FruitBoundStartMettle);
            CurrentGuard = MaxGuard;
            PhaseStacks = !IsUnbitten ? EquippedFruit.StartingPhaseStacks : 0;
            ActionValue = CombatMath.CalculateBaseActionValue(EffectiveSpeed);
        }

        public void ApplyEncounterDifficultyScale(string nameOverride, int levelBonus, float hpMult, float atkMult, int bonusGuard, int bonusPhaseStacks)
        {
            if (!string.IsNullOrEmpty(nameOverride)) _displayNameOverride = nameOverride;
            _levelBonus = Mathf.Max(0, levelBonus);
            _maxHpOverride = Mathf.Max(1, Mathf.RoundToInt(CharacterDef.MaxHP * Mathf.Max(0.25f, hpMult)));
            _attackScale = Mathf.Max(0.25f, atkMult);
            if (Faction == UnitFaction.Enemy && CharacterDef.MaxGuard > 0)
                _maxGuardOverride = CharacterDef.MaxGuard + Mathf.Max(0, bonusGuard);

            CurrentHP = MaxHP;
            CurrentGuard = MaxGuard;
            if (bonusPhaseStacks > 0 && !IsUnbitten)
                PhaseStacks = Mathf.Min(3, PhaseStacks + bonusPhaseStacks);
            RefreshVisualsSafe();
        }

        /// <summary>
        /// Live Model-C Fruit swap for Step 0 testing (guards against dead units and free Phase-refill exploits).
        /// </summary>
        public bool TrySwapFruit(DriftfruitSO newFruit)
        {
            if (!IsAlive || !CharacterDef.CanEquipFruit) return false;
            if (EquippedFruit == newFruit) return false;

            EquippedFruit = newFruit;
            CurrentMettle = Mathf.Min(CurrentMettle, MaxMettle);

            // Prevent infinite Phase-stack refill exploit while Solidified or Silenced
            if (!IsUnbitten && !HasStatus(StatusType.Solidified) && !HasStatus(StatusType.SilencedFruit))
                PhaseStacks = Mathf.Min(PhaseStacks > 0 ? PhaseStacks : EquippedFruit.StartingPhaseStacks, EquippedFruit.StartingPhaseStacks);
            else
                PhaseStacks = 0;

            RemoveStatus(StatusType.ShiftStance);
            RefreshVisualsSafe();
            return true;
        }

        public void AddPendingSelfActionAdvance(float percent)
        {
            _pendingSelfActionAdvance += Mathf.Max(0f, percent);
        }

        public float ConsumePendingSelfActionAdvance()
        {
            float v = _pendingSelfActionAdvance;
            _pendingSelfActionAdvance = 0f;
            return v;
        }

        public ElementType ResolveAttackElement(bool isFruitSkill)
        {
            if (isFruitSkill && !IsUnbitten && EquippedFruit.FruitElement != ElementType.None)
                return EquippedFruit.FruitElement;
            return CharacterDef.NativeElement;
        }

        public bool IsWeakTo(ElementType element)
        {
            if (element == ElementType.None || CharacterDef.Weaknesses == null) return false;
            foreach (ElementType w in CharacterDef.Weaknesses)
            {
                if (w == element) return true;
            }
            return false;
        }

        public void ApplyDamage(int amount, bool grantHitEnergy = true)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentHP = Mathf.Max(0, CurrentHP - amount);
            if (grantHitEnergy && IsAlive) GainEnergy(10);
        }

        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
        }

        public void GainEnergy(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentEnergy = Mathf.Min(MaxEnergy, CurrentEnergy + amount);
        }

        public void ConsumeAllEnergy() => CurrentEnergy = 0;

        public void GainMettle(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            CurrentMettle = Mathf.Min(MaxMettle, CurrentMettle + amount);
        }

        public bool TrySpendMettle(int amount)
        {
            if (amount <= 0) return true;
            if (CurrentMettle < amount) return false;
            CurrentMettle -= amount;
            return true;
        }

        public bool ApplyGuardDamage(int guardDamage)
        {
            if (!IsAlive || MaxGuard <= 0 || IsGuardBroken || guardDamage <= 0) return false;
            CurrentGuard = Mathf.Max(0, CurrentGuard - guardDamage);
            if (CurrentGuard == 0)
            {
                IsGuardBroken = true;
                return true;
            }
            return false;
        }

        public bool StripPhaseStacks(int amount)
        {
            if (!IsAlive || PhaseStacks <= 0 || amount <= 0) return false;
            PhaseStacks = Mathf.Max(0, PhaseStacks - amount);
            if (PhaseStacks == 0)
            {
                ApplyStatus(StatusType.Solidified, BattleConstants.SolidifiedDurationTurns);
                RefreshVisualsSafe();
                return true;
            }
            RefreshVisualsSafe();
            return false;
        }

        public void AddPhaseStacks(int amount, int maxCap)
        {
            if (!IsAlive) return;
            PhaseStacks = Mathf.Min(maxCap, PhaseStacks + Mathf.Max(0, amount));
            RefreshVisualsSafe();
        }

        public void ApplyStatus(StatusType status, int turns, bool skipTickThisTurn = false)
        {
            if (!IsAlive) return;
            int clamped = Mathf.Max(1, turns);
            if (_statuses.TryGetValue(status, out int existing))
                _statuses[status] = Mathf.Max(existing, clamped);
            else
                _statuses[status] = clamped;

            if (skipTickThisTurn)
                _freshStatusesThisTurn.Add(status);

            RefreshVisualsSafe();
        }

        public bool HasStatus(StatusType status) => _statuses.ContainsKey(status);
        public int GetStatusTurns(StatusType status) => _statuses.TryGetValue(status, out int t) ? t : 0;
        public IReadOnlyDictionary<StatusType, int> ActiveStatuses => _statuses;

        public void RemoveStatus(StatusType status)
        {
            _freshStatusesThisTurn.Remove(status);
            if (_statuses.Remove(status))
                RefreshVisualsSafe();
        }

        public void OnTurnStartRecoverGuard()
        {
            if (IsGuardBroken)
            {
                IsGuardBroken = false;
                CurrentGuard = MaxGuard;
            }
        }

        public void TickStatusesOnTurnEnd()
        {
            if (_statuses.Count == 0)
            {
                _freshStatusesThisTurn.Clear();
                return;
            }

            var expired = new List<StatusType>();
            var keys = new List<StatusType>(_statuses.Keys);
            foreach (StatusType key in keys)
            {
                if (_freshStatusesThisTurn.Remove(key))
                    continue; // Self-buffs applied on this turn don't lose 1 turn immediately!

                _statuses[key]--;
                if (_statuses[key] <= 0) expired.Add(key);
            }

            _freshStatusesThisTurn.Clear();
            foreach (StatusType key in expired) _statuses.Remove(key);
            RefreshVisualsSafe();
        }

        private void RefreshVisualsSafe()
        {
            if (Visuals != null) Visuals.RefreshStateVisuals(this);
        }
    }
}
