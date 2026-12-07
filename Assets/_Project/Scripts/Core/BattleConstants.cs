namespace BeyondTheBlue.Core
{
    /// <summary>
    /// Central tuning constants for Beyond the Blue (v1 trimmed 4-pillar combat + Model C gacha).
    /// </summary>
    public static class BattleConstants
    {
        // Action-Value Turn Queue
        public const float ActionValueBase = 10000f;
        public const float MinEffectiveSpeed = 50f;

        // Shared Squad Skill Points (SP)
        public const int MaxSquadSP = 5;
        public const int StartingSquadSP = 3;

        // Mettle (Willpower) Limits
        public const int FruitBoundMaxMettle = 3;
        public const int DefaultUnbittenMaxMettle = 5;
        public const int FruitBoundStartMettle = 1;
        public const int UnbittenStartMettle = 2;

        // Temper (Hardening) Multipliers — Tier 0 / 1 / 2
        public static readonly float[] TemperDamageMultipliers = { 1.00f, 1.25f, 1.50f };
        public static readonly float[] TemperGuardMultipliers  = { 1.00f, 1.40f, 1.85f };
        public static readonly int[] TemperPhaseStrips         = { 0, 1, 2 };
        public const float TemperOffWeaknessGuardRatio = 0.75f;
        public const float TemperTier2TrueDamageShare = 0.20f;

        // Phase-Class Intangibility Multipliers
        public const float PhaseUncoatedDamageMultiplier = 0.20f; // 80% DR vs uncoated hits
        public const float PhaseCounterElementMultiplier = 0.50f; // 50% DR + strips 1 stack
        public const float SolidifiedDamageMultiplier    = 1.20f; // +20% bonus damage when Unveiled
        public const int SolidifiedDurationTurns = 2;
        public const float PhaseBacklashAttackRatio = 0.25f;

        // Guard Break (Poise)
        public const float GuardIntactDamageMultiplier = 0.90f;
        public const float GuardBrokenDamageMultiplier = 1.35f;
        public const float GuardBreakDelayPercent = 0.25f;

        // Status Values
        public const float DefShredRatio = 0.30f;
        public const float AtkUpRatio = 0.25f;
        public const float ShiftStanceAtkBonus = 0.30f;
        public const float ShiftStanceSpeedBonus = 0.20f;
        public const float EchoMarkDetonateMultiplier = 0.45f;

        // Model C Gacha Constants (Unified Dual-Track, Non-Dupe Fruits)
        public const int GemsPerPull = 160;
        public const double FiveStarCharBaseRate = 0.010;   // 1.0%
        public const int FiveStarCharSoftPity = 55;
        public const double FiveStarCharSoftStep = 0.07;    // +7% / pull
        public const int FiveStarCharHardPity = 70;

        public const double FiveStarFruitBaseRate = 0.008;  // 0.8% (independent track!)
        public const int FiveStarFruitSoftPity = 65;
        public const double FiveStarFruitSoftStep = 0.06;   // +6% / pull
        public const int FiveStarFruitHardPity = 80;

        public const double FourStarCharBaseRate = 0.072;   // 7.2%
        public const double FourStarFruitBaseRate = 0.030;  // 3.0%
        public const int FourStarHardPity = 10;

        public const int DispenserFiveStarCharCost = 160;
        public const int DispenserFiveStarFruitCost = 120;
        public const int MaxCharacterImprints = 4;
    }
}
