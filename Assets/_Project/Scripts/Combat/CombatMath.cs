using System;
using BeyondTheBlue.Core;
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
    }
}
