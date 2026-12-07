using System.Collections.Generic;
using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    /// <summary>
    /// Data-driven skill blueprint composed of modular SkillEffectSO blocks.
    /// </summary>
    [CreateAssetMenu(fileName = "Skill_New", menuName = "BeyondTheBlue/Skill Definition")]
    public class SkillDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        public string SkillId = "skill_unknown";
        public string SkillName = "Strike";
        [TextArea(2, 3)]
        public string Description;

        [Header("Targeting & Costs")]
        public SkillTargetType TargetType = SkillTargetType.SingleEnemy;
        public ElementType SkillElement = ElementType.None;
        public bool IsBasicAttack;
        public bool IsBurst;
        public bool IsFruitPower;
        public bool IsNonContact; // Utility/Paradox skills avoid Phase backlash
        public int SpCost = 1;
        public int EnergyGain = 20;
        public int BasePoiseDamage = 20;

        [Header("Presentation Contract")]
        public CastArchetype CastArchetype = CastArchetype.MeleeStrike;
        public SocketType CastVfxSocket = SocketType.RightHand;
        public Color VfxAccentColor = Color.white;
        public float CastDurationSeconds = 0.65f;
        public float HitFrameNormalizedTime = 0.45f;

        [Header("Composable Effects")]
        public List<SkillEffectSO> Effects = new List<SkillEffectSO>();
    }
}
