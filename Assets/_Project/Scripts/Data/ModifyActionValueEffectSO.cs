using BeyondTheBlue.Combat;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    [CreateAssetMenu(fileName = "Effect_ModifyAV", menuName = "BeyondTheBlue/Skill Effects/Modify Action Value")]
    public class ModifyActionValueEffectSO : SkillEffectSO
    {
        [Tooltip("Positive advances turn forward; negative delays enemy turn.")]
        public float ActionAdvancePercent = 0.25f;

        public override void Execute(SkillExecutionContext ctx)
        {
            if (ctx == null || ctx.Caster == null || !ctx.Caster.IsAlive || ctx.Targets == null || ctx.Queue == null)
                return;

            foreach (CombatUnitRuntime target in ctx.Targets)
            {
                if (target == null || !target.IsAlive) continue;

                // Self-AV advance on the active caster is queued to apply right after Turn-End AV reset so it isn't overwritten!
                if (target == ctx.Caster && ActionAdvancePercent > 0f && !ctx.IsInterruptBurst)
                {
                    target.AddPendingSelfActionAdvance(ActionAdvancePercent);
                    ctx.SpawnFloatingText?.Invoke(target, $"AV +{Mathf.RoundToInt(ActionAdvancePercent * 100)}%", Color.cyan);
                    continue;
                }

                if (ActionAdvancePercent >= 0f)
                {
                    ctx.Queue.AdvanceUnit(target, ActionAdvancePercent);
                    ctx.SpawnFloatingText?.Invoke(target, $"AV +{Mathf.RoundToInt(ActionAdvancePercent * 100)}%", Color.cyan);
                }
                else
                {
                    ctx.Queue.DelayUnit(target, -ActionAdvancePercent);
                    ctx.SpawnFloatingText?.Invoke(target, $"DELAYED {Mathf.RoundToInt(-ActionAdvancePercent * 100)}%", new Color(1f, 0.6f, 0.2f));
                }
            }
        }
    }
}
