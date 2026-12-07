using System;
using System.Collections.Generic;
using BeyondTheBlue.Core;

namespace BeyondTheBlue.Gacha
{
    public enum PullItemKind
    {
        Character = 0,
        Driftfruit = 1,
        WillpowerScroll = 2,
        MythicEssence = 3
    }

    [Serializable]
    public class PullResult
    {
        public PullItemKind Kind;
        public Rarity Rarity;
        public string ItemId;
        public string DisplayName;
        public bool IsNew;
        public bool IsFeatured;
        public bool IsDoubleMiracleBonus;
        public int BonusTokensGranted;
    }

    [Serializable]
    public class GachaPityState
    {
        public int FiveStarCharPity;
        public bool FiveStarCharGuaranteedFeatured;
        public int FiveStarFruitPity;
        public int FourStarPity;
        public int TotalPulls;
        public int PermanentResonanceTokens;
    }

    [Serializable]
    public class CharacterOwnership
    {
        public string CharacterId;
        public int ImprintLevel; // 0 (base) to 4 (max)
        public string EquippedFruitId;
    }

    [Serializable]
    public class PlayerSaveData
    {
        public int Gems = 16000; // Start prototype with 100 pulls for immediate testing
        public int MythicEssence;
        public int BattlesWon;
        public bool Tier1FirstClearClaimed;
        public bool Tier2FirstClearClaimed;
        public bool IntroStorySeen;
        public GachaPityState Pity = new GachaPityState();
        public List<CharacterOwnership> OwnedCharacters = new List<CharacterOwnership>();
        public List<string> OwnedFruitIds = new List<string>();
        public List<string> ActiveSquadIds = new List<string>();
        public List<string> UnlockedDreamIds = new List<string>();

        // Semi-Open-World Overworld Persistence
        public List<string> OpenedChestIds = new List<string>();
        public List<string> ActivatedWaypointIds = new List<string>();
        public List<string> ActivatedPylonIds = new List<string>();
        public List<string> DefeatedOverworldIds = new List<string>();
        public bool SkyBridgeUnlocked;
        public int ActiveOverworldLeaderIndex;
    }

    /// <summary>
    /// Pure C# banner snapshot decoupled from Unity ScriptableObjects so GachaEngine is 100% unit-testable.
    /// </summary>
    public class BannerPoolSnapshot
    {
        public string FeaturedFiveStarCharId;
        public string FeaturedFiveStarCharName;
        public string FeaturedFiveStarFruitId;
        public string FeaturedFiveStarFruitName;

        public List<(string id, string name)> StandardFiveStarChars = new List<(string, string)>();
        public List<(string id, string name)> FourStarChars = new List<(string, string)>();
        public List<(string id, string name)> FiveStarFruits = new List<(string, string)>();
        public List<(string id, string name)> FourStarFruits = new List<(string, string)>();
    }
}
