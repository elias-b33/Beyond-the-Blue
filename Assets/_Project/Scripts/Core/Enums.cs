namespace BeyondTheBlue.Core
{
    public enum ElementType
    {
        None = 0,
        Gale,       // High Blue wind/lightning
        Abyss,      // Deep Blue tide/mist
        Solar,      // High Blue prism/light
        Cinder,     // Thermal/flare
        Iron        // Physical/kinetic/Null-Brine
    }

    public enum DriftfruitClass
    {
        ParadoxUtility = 0,  // Rule-bender: DEF shred, AV swap/delay, echo link
        ShiftTransform = 1,  // 2-turn stance/transformation with modular sockets
        PhaseElemental = 2   // Elemental intangibility via Phase Stacks
    }

    public enum CastArchetype
    {
        MeleeStrike = 0,
        WeaponSweep = 1,
        ChannelCast = 2,
        GroundSlam = 3,
        SelfBuffStance = 4,
        UltimatePose = 5
    }

    public enum SocketType
    {
        RightHand = 0,
        LeftHand = 1,
        WeaponTip = 2,
        ChestCore = 3,
        HeadAura = 4,
        FeetGround = 5,
        ArenaCenter = 6
    }

    public enum SkillTargetType
    {
        SingleEnemy = 0,
        AllEnemies = 1,
        Self = 2,
        SingleAlly = 3,
        AllAllies = 4
    }

    public enum UnitFaction
    {
        Player = 0,
        Enemy = 1
    }

    public enum Rarity
    {
        ThreeStar = 3,
        FourStar = 4,
        FiveStar = 5
    }

    public enum StatusType
    {
        DefShred = 0,       // -30% DEF
        AtkUp = 1,          // +25% ATK
        Solidified = 2,     // Phase stacks broken: +20% DMG taken, cannot regen Phase
        SilencedFruit = 3,  // Null-Brine [Silenced]: Fruit passives & Button 3 disabled
        ShiftStance = 4,    // 2-turn Shift-Class predator boost (+30% ATK, +20% SPD)
        EchoMark = 5        // Marked target takes bonus burst damage on next hit
    }
}
