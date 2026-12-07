using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Combat
{
    /// <summary>
    /// Pure C# Action-Value (AV) turn order scheduler using one shared tie-breaker across queue & HUD.
    /// </summary>
    public class ActionQueueManager
    {
        private const float AvEpsilon = 0.0001f;
        private readonly List<CombatUnitRuntime> _units = new List<CombatUnitRuntime>();

        public IReadOnlyList<CombatUnitRuntime> AllUnits => _units;

        public void Initialize(IEnumerable<CombatUnitRuntime> units)
        {
            _units.Clear();
            foreach (CombatUnitRuntime u in units)
            {
                if (u == null) continue;
                u.ActionValue = CombatMath.CalculateBaseActionValue(u.EffectiveSpeed);
                _units.Add(u);
            }
        }

        public CombatUnitRuntime AdvanceToNextTurn()
        {
            CombatUnitRuntime next = GetNextAliveUnit();
            if (next == null) return null;

            float deltaAv = Mathf.Max(0f, next.ActionValue);
            foreach (CombatUnitRuntime u in _units)
            {
                if (!u.IsAlive) continue;
                u.ActionValue = Mathf.Max(0f, u.ActionValue - deltaAv);
            }

            return next;
        }

        public void ResetUnitTurnAV(CombatUnitRuntime unit)
        {
            if (unit == null) return;
            unit.ActionValue = CombatMath.CalculateBaseActionValue(unit.EffectiveSpeed);
            float selfAdv = unit.ConsumePendingSelfActionAdvance();
            if (selfAdv > 0f) AdvanceUnit(unit, selfAdv);
        }

        public void AdvanceUnit(CombatUnitRuntime unit, float percent)
        {
            if (unit == null || !unit.IsAlive) return;
            float baseAv = CombatMath.CalculateBaseActionValue(unit.EffectiveSpeed);
            unit.ActionValue = Mathf.Max(0f, unit.ActionValue - (baseAv * Mathf.Clamp01(percent)));
        }

        public void DelayUnit(CombatUnitRuntime unit, float percent)
        {
            if (unit == null || !unit.IsAlive) return;
            float baseAv = CombatMath.CalculateBaseActionValue(unit.EffectiveSpeed);
            unit.ActionValue += baseAv * Mathf.Max(0f, percent);
        }

        public void FillOrderedAliveUnits(List<CombatUnitRuntime> buffer)
        {
            buffer.Clear();
            foreach (CombatUnitRuntime u in _units)
            {
                if (u.IsAlive) buffer.Add(u);
            }
            buffer.Sort(CompareUnits);
        }

        public List<CombatUnitRuntime> GetOrderedAliveUnits()
        {
            var list = new List<CombatUnitRuntime>(_units.Count);
            FillOrderedAliveUnits(list);
            return list;
        }

        private CombatUnitRuntime GetNextAliveUnit()
        {
            CombatUnitRuntime best = null;
            foreach (CombatUnitRuntime u in _units)
            {
                if (!u.IsAlive) continue;
                if (best == null || CompareUnits(u, best) < 0)
                    best = u;
            }
            return best;
        }

        private static int CompareUnits(CombatUnitRuntime a, CombatUnitRuntime b)
        {
            float avDiff = a.ActionValue - b.ActionValue;
            if (Mathf.Abs(avDiff) > AvEpsilon)
                return avDiff < 0f ? -1 : 1;

            int spdCmp = b.EffectiveSpeed.CompareTo(a.EffectiveSpeed);
            if (spdCmp != 0) return spdCmp;

            return string.CompareOrdinal(a.RuntimeId, b.RuntimeId);
        }
    }
}
