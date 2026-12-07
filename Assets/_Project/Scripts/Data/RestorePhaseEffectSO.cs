using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    [CreateAssetMenu(fileName = "Effect_RestorePhase", menuName = "BeyondTheBlue/Skill Effects/Restore Phase Stacks")]
    public class RestorePhaseEffectSO : SkillEffectSO
    {
        public int StacksToAdd = 2;
        public int MaxStacksCap = 3;

        public override void Execute(SkillExecutionContext ctx)
        {
            if (ctx == null || ctx.Caster == null || !ctx.Caster.IsAlive || ctx.Targets == null)
                return;

            foreach (CombatUnitRuntime target in ctx.Targets)
            {
                if (target == null || !target.IsAlive) continue;
                if (target.HasStatus(StatusType.Solidified) || target.HasStatus(StatusType.SilencedFruit))
                {
                    ctx.SpawnFloatingText?.Invoke(target, "PHASE BLOCKED!", Color.gray);
                    continue;
                }

                int before = target.PhaseStacks;
                target.AddPhaseStacks(StacksToAdd, MaxStacksCap);
                int added = target.PhaseStacks - before;
                if (added > 0)
                {
                    ctx.SpawnFloatingText?.Invoke(target, $"+{added} PHASE", new Color(0.35f, 0.78f, 1f));
                    ctx.LogEvent?.Invoke($"{target.DisplayName} shrouded in Mist ({target.PhaseStacks} Phase Stacks).");
                }
                else
                {
                    ctx.SpawnFloatingText?.Invoke(target, "PHASE MAX", new Color(0.35f, 0.78f, 1f));
                }
            }
        }
    }
}
