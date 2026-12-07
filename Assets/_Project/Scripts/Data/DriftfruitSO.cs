using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    /// <summary>
    /// Immutable 1-of-1 Driftfruit blueprint.
    /// Injects Button 3 active power, Phase stacks, and modular O(M) visuals onto any compatible unit.
    /// </summary>
    [CreateAssetMenu(fileName = "Fruit_New", menuName = "BeyondTheBlue/Driftfruit Definition")]
    public class DriftfruitSO : ScriptableObject
    {
        [Header("Identity")]
        public string FruitId = "fruit_unknown";
        public string DisplayName = "Mysterious Driftfruit";
        [TextArea(2, 4)]
        public string LoreSummary;
        public Rarity Rarity = Rarity.FiveStar;
        public DriftfruitClass FruitClass = DriftfruitClass.ParadoxUtility;
        public ElementType FruitElement = ElementType.Abyss;
        public ElementType CounterElement = ElementType.Solar;

        [Header("Combat Payload")]
        [Tooltip("Non-zero for Phase-Class fruits (e.g., 2-3 stacks).")]
        public int StartingPhaseStacks;
        [Tooltip("Active power slotted into Button 3 when equipped.")]
        public SkillDefinitionSO FruitSkill;
        [Tooltip("Optional alternate Burst Ultimate when this fruit is equipped.")]
        public SkillDefinitionSO OverrideBurstSkill;

        [Header("Modular O(M) Visual Injection")]
        public Color AuraColor = new Color(0.15f, 0.55f, 1.0f);
        public AnimationClip OptionalCastOverride;
        public Material PhaseShellMaterial;
        public GameObject BodyAuraVfxPrefab;
        public GameObject ShiftAttachmentPrefab;
        public SocketType AttachmentSocket = SocketType.ChestCore;
    }
}
