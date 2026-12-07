using System;
using BeyondTheBlue.Core;
using BeyondTheBlue.Data;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    public struct DamageResolution
    {
        public int FinalDamage;
        public int GuardDamage;
        public int PhaseStacksStripped;
        public bool IsCrit;
        public bool WasUncoatedPhased;
        public bool WasCounterElementPhased;
        public bool WasWeaknessMatch;
    }

    public struct SkillImpactPreview
    {
        public bool DealsDamage;
        public int EstimatedDamage;
        public int EstimatedGuardDamage;
        public int PhaseStacksStripped;
        public bool WillSolidify;
        public bool WillBreakGuard;
        public bool IsPhasedWarning;
        public bool IsCounterElement;
        public bool IsWeaknessMatch;
        public ElementType AttackElement;
    }

    /// <summary>
    /// Stateless, unit-testable combat math implementing Beyond the Blue's 4-pillar formulas.
    /// </summary>
    public static class CombatMath
    {
        public static float CalculateBaseActionValue(float effectiveSpeed)
        {
            float clampedSpeed = Mathf.Max(BattleConstants.MinEffectiveSpeed, effectiveSpeed);
            return BattleConstants.ActionValueBase / clampedSpeed;
        }

        public static DamageResolution ResolveAttack(
            CombatUnitRuntime caster,
            CombatUnitRuntime target,
            float skillMultiplier,
            float basePoiseDamage,
            ElementType attackElement,
            int temperTier,
            bool applyPhaseStrip = true,
            Func<float> random01Provider = null)
        {
            if (caster == null || target == null || caster.CharacterDef == null || target.CharacterDef == null)
                return default;

            int clampedTemper = Mathf.Clamp(temperTier, 0, 2);
            float rng = random01Provider != null ? random01Provider() : UnityEngine.Random.value;
            bool isCrit = rng < caster.CritRate;
            float critMult = isCrit ? caster.CritDamage : 1.0f;

            // Temper multipliers
            float temperDmgMult = BattleConstants.TemperDamageMultipliers[clampedTemper];
            float temperGuardMult = BattleConstants.TemperGuardMultipliers[clampedTemper];

            // Defense formula: K / (K + DEF_eff) where K = 200 + 10 * Level
            float k = 200f + (10f * caster.Level);
            float effectiveDefMult = k / (k + Mathf.Max(0f, target.EffectiveDefense));

            // Phase-Class Intangibility vs Temper / Counter Element / Solidified
            bool targetPhased = target.IsPhased;
            bool isCounterElement = targetPhased
                && target.EquippedFruit != null
                && attackElement != ElementType.None
                && attackElement == target.EquippedFruit.CounterElement;

            float phaseMult = 1.0f;
            float phaseGuardMult = 1.0f;
            int phaseStripped = 0;
            bool wasUncoatedPhased = false;
            bool wasCounterElementPhased = false;

            if (target.HasStatus(StatusType.Solidified))
            {
                phaseMult = BattleConstants.SolidifiedDamageMultiplier; // 1.20x payoff
            }
            else if (targetPhased)
            {
                if (clampedTemper >= 1)
                {
                    // Temper pierces Phase DR completely and strips 1-2 stacks
                    phaseMult = 1.0f;
                    phaseGuardMult = 1.0f;
                    phaseStripped = applyPhaseStrip ? BattleConstants.TemperPhaseStrips[clampedTemper] : 0;
                }
                else if (isCounterElement)
                {
                    phaseMult = BattleConstants.PhaseCounterElementMultiplier; // 0.50x
                    phaseGuardMult = 0.50f;
                    phaseStripped = applyPhaseStrip ? 1 : 0;
                    wasCounterElementPhased = true;
                }
                else
                {
                    // Uncoated non-counter hit gets dissolved by Phase Veil
                    phaseMult = BattleConstants.PhaseUncoatedDamageMultiplier; // 0.20x
                    phaseGuardMult = 0.0f;
                    wasUncoatedPhased = true;
                }
            }

            // Guard Break multiplier applies only to units that actually have a Guard Bar (enemies/bosses)
            float breakMult = target.MaxGuard <= 0
                ? 1.0f
                : (target.IsGuardBroken ? BattleConstants.GuardBrokenDamageMultiplier : BattleConstants.GuardIntactDamageMultiplier);

            float rawDamage = caster.EffectiveAttack
                * Mathf.Max(0f, skillMultiplier)
                * temperDmgMult
                * critMult
                * effectiveDefMult
                * phaseMult
                * breakMult;

            // Guard (Poise) Damage calculation
            bool isWeakness = target.IsWeakTo(attackElement);
            float matchMult = isWeakness
                ? 1.0f
                : (clampedTemper >= 1 ? BattleConstants.TemperOffWeaknessGuardRatio : 0.0f);

            float breakEffBonus = caster.IsUnbitten ? (1f + caster.CharacterDef.UnbittenBreakBonus) : 1.0f;
            float rawGuardDamage = Mathf.Max(0f, basePoiseDamage)
                * matchMult
                * temperGuardMult
                * phaseGuardMult
                * breakEffBonus;

            return new DamageResolution
            {
                FinalDamage = Mathf.Max(1, Mathf.RoundToInt(rawDamage)),
                GuardDamage = target.MaxGuard > 0 && !target.IsGuardBroken ? Mathf.RoundToInt(rawGuardDamage) : 0,
                PhaseStacksStripped = phaseStripped,
                IsCrit = isCrit,
                WasUncoatedPhased = wasUncoatedPhased,
                WasCounterElementPhased = wasCounterElementPhased,
                WasWeaknessMatch = isWeakness
            };
        }

        /// <summary>
        /// Computes exact, deterministic HUD impact preview simulating mid-combo Phase Solidify,
        /// Guard Break transitions, and single Echo-Mark detonation accurately.
        /// </summary>
        public static SkillImpactPreview PreviewSkillImpact(
            CombatUnitRuntime caster,
            SkillDefinitionSO skill,
            CombatUnitRuntime target,
            int temperTier)
        {
            var preview = new SkillImpactPreview();
            if (caster == null || skill == null || target == null || !target.IsAlive || skill.Effects == null)
                return preview;

            ElementType atkElem = skill.SkillElement != ElementType.None
                ? skill.SkillElement
                : caster.ResolveAttackElement(skill.IsFruitPower);
            preview.AttackElement = atkElem;

            int validTemper = Mathf.Clamp(temperTier, 0, Mathf.Min(2, caster.CurrentMettle));
            int totalDmg = 0;
            int totalGuard = 0;
            int totalPhaseStrip = 0;
            bool dealsDamage = false;

            // Track simulated mid-combo transitions without mutating live target
            int simPhase = target.IsPhased ? target.PhaseStacks : 0;
            bool simSolidified = target.HasStatus(StatusType.Solidified);
            int simGuard = target.IsGuardBroken ? 0 : target.CurrentGuard;
            bool simGuardBroken = target.IsGuardBroken;
            bool simEchoAvailable = target.HasStatus(StatusType.EchoMark);
            bool phaseStripConsumed = false;

            float k = 200f + (10f * caster.Level);
            float effectiveDefMult = k / (k + Mathf.Max(0f, target.EffectiveDefense));
            float temperDmgMult = BattleConstants.TemperDamageMultipliers[validTemper];
            float temperGuardMult = BattleConstants.TemperGuardMultipliers[validTemper];
            bool isWeakness = target.IsWeakTo(atkElem);
            float matchMult = isWeakness ? 1.0f : (validTemper >= 1 ? BattleConstants.TemperOffWeaknessGuardRatio : 0.0f);
            float breakEffBonus = caster.IsUnbitten ? (1f + caster.CharacterDef.UnbittenBreakBonus) : 1.0f;
            float critMult = caster.CritRate >= 1.0f ? caster.CritDamage : 1.0f;

            foreach (SkillEffectSO eff in skill.Effects)
            {
                if (eff is DamageEffectSO dmgEff)
                {
                    dealsDamage = true;
                    int hits = Mathf.Max(1, dmgEff.HitCount);
                    float perMult = dmgEff.AttackMultiplier / hits;
                    float perPoise = (float)skill.BasePoiseDamage / hits;
                    int effectDmg = 0;

                    for (int h = 0; h < hits; h++)
                    {
                        bool isCounter = simPhase > 0
                            && target.EquippedFruit != null
                            && atkElem != ElementType.None
                            && atkElem == target.EquippedFruit.CounterElement;

                        float phaseMult = 1.0f;
                        float phaseGuardMult = 1.0f;
                        int strippedThisHit = 0;

                        if (simSolidified)
                        {
                            phaseMult = BattleConstants.SolidifiedDamageMultiplier;
                        }
                        else if (simPhase > 0)
                        {
                            if (validTemper >= 1)
                            {
                                phaseMult = 1.0f;
                                phaseGuardMult = 1.0f;
                                if (!phaseStripConsumed)
                                {
                                    strippedThisHit = Mathf.Min(simPhase, BattleConstants.TemperPhaseStrips[validTemper]);
                                    phaseStripConsumed = true;
                                }
                            }
                            else if (isCounter)
                            {
                                phaseMult = BattleConstants.PhaseCounterElementMultiplier;
                                phaseGuardMult = 0.50f;
                                if (!phaseStripConsumed)
                                {
                                    strippedThisHit = Mathf.Min(simPhase, 1);
                                    phaseStripConsumed = true;
                                }
                                preview.IsCounterElement = true;
                            }
                            else
                            {
                                phaseMult = BattleConstants.PhaseUncoatedDamageMultiplier;
                                phaseGuardMult = 0.0f;
                                preview.IsPhasedWarning = true;
                            }
                        }

                        float breakMult = target.MaxGuard <= 0
                            ? 1.0f
                            : (simGuardBroken ? BattleConstants.GuardBrokenDamageMultiplier : BattleConstants.GuardIntactDamageMultiplier);

                        int hitDmg = Mathf.Max(1, Mathf.RoundToInt(
                            caster.EffectiveAttack * Mathf.Max(0f, perMult) * temperDmgMult * critMult * effectiveDefMult * phaseMult * breakMult));
                        effectDmg += hitDmg;

                        if (strippedThisHit > 0)
                        {
                            simPhase = Mathf.Max(0, simPhase - strippedThisHit);
                            totalPhaseStrip += strippedThisHit;
                            if (simPhase == 0) simSolidified = true;
                        }

                        if (target.MaxGuard > 0 && !simGuardBroken)
                        {
                            int hitGuard = Mathf.RoundToInt(Mathf.Max(0f, perPoise) * matchMult * temperGuardMult * phaseGuardMult * breakEffBonus);
                            int appliedGuard = Mathf.Min(simGuard, hitGuard);
                            simGuard -= appliedGuard;
                            totalGuard += appliedGuard;
                            if (simGuard == 0 && hitGuard > 0) simGuardBroken = true;
                        }
                    }

                    if (dmgEff.ConsumeEchoMark && simEchoAvailable)
                    {
                        simEchoAvailable = false;
                        effectDmg += Mathf.RoundToInt(effectDmg * BattleConstants.EchoMarkDetonateMultiplier);
                    }

                    totalDmg += effectDmg;
                    preview.IsWeaknessMatch |= isWeakness;
                }
            }

            preview.DealsDamage = dealsDamage;
            preview.EstimatedDamage = totalDmg;
            preview.EstimatedGuardDamage = totalGuard;
            preview.PhaseStacksStripped = totalPhaseStrip;
            preview.WillSolidify = target.IsPhased && simSolidified;
            preview.WillBreakGuard = target.MaxGuard > 0 && !target.IsGuardBroken && simGuardBroken;
            return preview;
        }
    }
}
