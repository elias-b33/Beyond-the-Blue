using BeyondTheBlue.Combat;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    [CreateAssetMenu(fileName = "Effect_Heal", menuName = "BeyondTheBlue/Skill Effects/Heal")]
    public class HealEffectSO : SkillEffectSO
    {
        public float MaxHpPercent = 0.28f;
        public int FlatHeal = 150;

        public override void Execute(SkillExecutionContext ctx)
        {
            if (ctx == null || ctx.Caster == null || !ctx.Caster.IsAlive || ctx.Targets == null)
                return;

            foreach (CombatUnitRuntime target in ctx.Targets)
            {
                if (target == null || !target.IsAlive) continue;
                int amount = FlatHeal + Mathf.RoundToInt(target.MaxHP * MaxHpPercent);
                target.Heal(amount);
                ctx.SpawnFloatingText?.Invoke(target, $"+{amount} HP", new Color(0.35f, 1f, 0.55f));
                ctx.LogEvent?.Invoke($"{ctx.Caster.DisplayName} healed {target.DisplayName} for {amount} HP.");
            }
        }
    }
}
