using BeyondTheBlue.Core;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    /// <summary>
    /// Immutable blueprint for a playable hero or enemy/boss.
    /// Never mutate runtime HP/Energy/Mettle on this ScriptableObject!
    /// </summary>
    [CreateAssetMenu(fileName = "Char_New", menuName = "BeyondTheBlue/Character Definition")]
    public class CharacterDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        public string CharacterId = "char_unknown";
        public string DisplayName = "Wayfarer";
        public string Title = "Horizon Drifter";
        public Rarity Rarity = Rarity.FourStar;
        public ElementType NativeElement = ElementType.Iron;
        public Color SignatureAccentColor = new Color(0.20f, 0.72f, 0.96f);

        [Header("3D Visual Contract")]
        public GameObject CharacterPrefab;
        public AnimatorOverrideController BaseOverrides;
        public Sprite PortraitSprite;
        public Sprite SplashCutoutSprite;

        [Header("Base Combat Stats (Lv. 80 Reference)")]
        public int Level = 80;
        public int MaxHP = 2400;
        public int BaseAttack = 680;
        public int BaseDefense = 420;
        public int BaseSpeed = 115;
        public int MaxEnergy = 100;
        public float BaseCritRate = 0.25f;
        public float BaseCritDamage = 1.50f;

        [Header("Enemy / Boss Settings")]
        public int MaxGuard = 80;
        public ElementType[] Weaknesses = { ElementType.Iron, ElementType.Solar };
        public bool IsBoss;

        [Header("Permanent Martial Kit (Always Available)")]
        public SkillDefinitionSO BasicSkill;       // Button 1
        public SkillDefinitionSO StyleSkill;       // Button 2
        public SkillDefinitionSO PersonalBurst;    // Button 4 (Default Ultimate)

        [Header("Driftfruit & Unbitten Rules")]
        [Tooltip("If false, this character is a Pure Unbitten legend who cannot equip Fruits.")]
        public bool CanEquipFruit = true;
        [Tooltip("Optional default Driftfruit used in scenarios or enemy encounters.")]
        public DriftfruitSO DefaultEquippedFruit;
        [Tooltip("Button 3 skill used whenever EquippedFruit is null (Unbitten Oath).")]
        public SkillDefinitionSO UnbittenOathSkill;
        public int UnbittenMaxMettle = BattleConstants.DefaultUnbittenMaxMettle;
        public float UnbittenBreakBonus = 0.20f;
    }
}
