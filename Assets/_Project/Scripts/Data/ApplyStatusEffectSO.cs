using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    [CreateAssetMenu(fileName = "Effect_ApplyStatus", menuName = "BeyondTheBlue/Skill Effects/Apply Status")]
    public class ApplyStatusEffectSO : SkillEffectSO
    {
        public StatusType Status = StatusType.DefShred;
        public int DurationTurns = 2;

        public override void Execute(SkillExecutionContext ctx)
        {
            if (ctx == null || ctx.Caster == null || !ctx.Caster.IsAlive || ctx.Targets == null)
                return;

            foreach (CombatUnitRuntime target in ctx.Targets)
            {
                if (target == null || !target.IsAlive) continue;

                // Pure Unbitten units are 100% immune to Null-Brine fruit silencing!
                if (Status == StatusType.SilencedFruit && target.IsUnbitten)
                {
                    ctx.SpawnFloatingText?.Invoke(target, "UNBITTEN IMMUNE!", new Color(1.0f, 0.85f, 0.35f));
                    ctx.LogEvent?.Invoke($"{target.DisplayName} is Unbitten and shrugged off Null-Brine Silence!");
                    continue;
                }

                bool appliedToSelf = target == ctx.Caster;
                target.ApplyStatus(Status, DurationTurns, skipTickThisTurn: appliedToSelf);
                string label = FormatStatusLabel(Status);
                ctx.SpawnFloatingText?.Invoke(target, $"+{label}", new Color(0.85f, 0.65f, 1.0f));
                ctx.LogEvent?.Invoke($"{target.DisplayName} gained [{label}] ({DurationTurns}T).");
            }
        }

        private static string FormatStatusLabel(StatusType status)
        {
            return status switch
            {
                StatusType.DefShred => "DEF Down",
                StatusType.AtkUp => "ATK Up",
                StatusType.Solidified => "Solidified",
                StatusType.SilencedFruit => "Silenced",
                StatusType.ShiftStance => "Shift Stance",
                StatusType.EchoMark => "Echo Mark",
                _ => status.ToString()
            };
        }
    }
}
