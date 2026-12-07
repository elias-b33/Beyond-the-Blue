using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    [CreateAssetMenu(fileName = "Effect_Damage", menuName = "BeyondTheBlue/Skill Effects/Damage")]
    public class DamageEffectSO : SkillEffectSO
    {
        public float AttackMultiplier = 1.0f;
        public int HitCount = 1;
        public bool ConsumeEchoMark = true;

        public override void Execute(SkillExecutionContext ctx)
        {
            if (ctx == null || ctx.Caster == null || !ctx.Caster.IsAlive || ctx.Skill == null || ctx.Targets == null)
                return;

            ElementType attackElement = ctx.Skill.SkillElement != ElementType.None
                ? ctx.Skill.SkillElement
                : ctx.Caster.ResolveAttackElement(ctx.Skill.IsFruitPower);

            int safeHits = Mathf.Max(1, HitCount);
            float perHitMult = AttackMultiplier / safeHits;
            float perHitPoise = (float)ctx.Skill.BasePoiseDamage / safeHits;

            foreach (CombatUnitRuntime target in ctx.Targets)
            {
                if (target == null || !target.IsAlive) continue;

                int totalDamage = 0;
                bool anyCrit = false;
                bool uncoatedPhasedHit = false;
                bool counterElementPhasedHit = false;
                bool solidifiedNow = false;
                bool brokeGuardNow = false;

                for (int h = 0; h < safeHits; h++)
                {
                    if (!target.IsAlive) break;

                    DamageResolution res = CombatMath.ResolveAttack(
                        ctx.Caster,
                        target,
                        perHitMult,
                        perHitPoise,
                        attackElement,
                        ctx.TemperTier,
                        applyPhaseStrip: h == 0);

                    // Grant hit-taken Energy once per skill cast (on first hit), not multiplied by multi-hit count
                    target.ApplyDamage(res.FinalDamage, grantHitEnergy: h == 0);
                    totalDamage += res.FinalDamage;
                    anyCrit |= res.IsCrit;
                    uncoatedPhasedHit |= res.WasUncoatedPhased;
                    counterElementPhasedHit |= res.WasCounterElementPhased;

                    if (target.IsAlive && res.PhaseStacksStripped > 0 && target.StripPhaseStacks(res.PhaseStacksStripped))
                    {
                        solidifiedNow = true;
                    }

                    if (target.IsAlive && res.GuardDamage > 0 && target.ApplyGuardDamage(res.GuardDamage))
                    {
                        brokeGuardNow = true;
                        ctx.Queue?.DelayUnit(target, BattleConstants.GuardBreakDelayPercent);
                        ctx.Caster.GainMettle(1);
                    }
                }

                // Echo-Mark detonation bonus
                if (ConsumeEchoMark && target.IsAlive && target.HasStatus(StatusType.EchoMark))
                {
                    target.RemoveStatus(StatusType.EchoMark);
                    int echoDmg = Mathf.RoundToInt(totalDamage * BattleConstants.EchoMarkDetonateMultiplier);
                    if (echoDmg > 0)
                    {
                        target.ApplyDamage(echoDmg, grantHitEnergy: false);
                        totalDamage += echoDmg;
                        ctx.SpawnFloatingText?.Invoke(target, $"ECHO +{echoDmg}!", new Color(0.55f, 0.92f, 1f));
                        ctx.LogEvent?.Invoke($"Echo Mark detonated on {target.DisplayName} for +{echoDmg} DMG!");
                    }
                }

                // Visual popup + log
                string tag;
                Color col;
                if (uncoatedPhasedHit)
                {
                    tag = $"PHASED ({totalDamage})";
                    col = new Color(0.45f, 0.72f, 1.0f);
                }
                else if (counterElementPhasedHit)
                {
                    tag = $"COUNTER {totalDamage}";
                    col = new Color(0.65f, 0.88f, 1.0f);
                }
                else
                {
                    tag = anyCrit ? $"CRIT {totalDamage}!" : $"{totalDamage}";
                    col = anyCrit ? new Color(1.0f, 0.82f, 0.25f) : Color.white;
                }
                ctx.SpawnFloatingText?.Invoke(target, tag, col);
                ctx.OnHitImpact?.Invoke(target, ctx.TemperTier, anyCrit, uncoatedPhasedHit);

                if (solidifiedNow)
                {
                    ctx.SpawnFloatingText?.Invoke(target, "SOLIDIFIED!", new Color(1.0f, 0.55f, 0.15f));
                    ctx.LogEvent?.Invoke($"{ctx.Caster.DisplayName} shattered {target.DisplayName}'s Phase Veil! (+20% DMG taken)");
                    ctx.OnVeilShattered?.Invoke(target);
                }

                if (brokeGuardNow)
                {
                    ctx.SpawnFloatingText?.Invoke(target, "GUARD BROKEN!", new Color(1.0f, 0.30f, 0.25f));
                    ctx.LogEvent?.Invoke($"{target.DisplayName}'s Guard SHATTERED! Delayed +25% AV (+1 MT)");
                    ctx.OnGuardBroken?.Invoke(target);
                }

                // Phase contact backlash ONLY on uncoated, non-counter melee hits
                if (uncoatedPhasedHit && !ctx.Skill.IsNonContact && target.IsAlive && target.IsPhased && ctx.Caster.IsAlive)
                {
                    int backlash = Mathf.Max(1, Mathf.RoundToInt(target.EffectiveAttack * BattleConstants.PhaseBacklashAttackRatio));
                    ctx.Caster.ApplyDamage(backlash, grantHitEnergy: true);
                    ctx.SpawnFloatingText?.Invoke(ctx.Caster, $"MIST BACKLASH -{backlash}", new Color(0.45f, 0.65f, 1.0f));
                    ctx.LogEvent?.Invoke($"{target.DisplayName}'s Phase Veil lashed back at {ctx.Caster.DisplayName} for {backlash} DMG!");
                    if (ctx.Caster.Visuals != null) ctx.Caster.Visuals.RefreshStateVisuals(ctx.Caster);
                }

                ctx.LogEvent?.Invoke($"{ctx.Caster.DisplayName} hit {target.DisplayName} with {ctx.Skill.SkillName} (Temper T{ctx.TemperTier}) for {totalDamage} DMG.");
            }
        }
    }
}
