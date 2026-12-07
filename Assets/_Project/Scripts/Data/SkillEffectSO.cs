using System.Collections.Generic;
using BeyondTheBlue.Combat;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    public sealed class SkillExecutionContext
    {
        public CombatUnitRuntime Caster;
        public List<CombatUnitRuntime> Targets;
        public SkillDefinitionSO Skill;
        public int TemperTier; // 0 = Uncoated, 1 = 1 MT, 2 = 2 MT
        public bool IsInterruptBurst;
        public ActionQueueManager Queue;
        public System.Action<string> LogEvent;
        public System.Action<CombatUnitRuntime, string, Color> SpawnFloatingText;
        public System.Action<CombatUnitRuntime, int, bool, bool> OnHitImpact;
        public System.Action<CombatUnitRuntime> OnVeilShattered;
        public System.Action<CombatUnitRuntime> OnGuardBroken;
    }

    /// <summary>
    /// Strategy Pattern base class for composable skill behavior.
    /// </summary>
    public abstract class SkillEffectSO : ScriptableObject
    {
        public abstract void Execute(SkillExecutionContext ctx);
    }
}
