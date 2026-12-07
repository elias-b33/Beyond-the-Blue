using System;
using System.Collections.Generic;
using System.Linq;
using BeyondTheBlue.Core;

namespace BeyondTheBlue.Gacha
{
    /// <summary>
    /// Pure C# Model C Gacha Engine:
    /// - Unified banner with independent 5* Character (hard 70) and 5* Driftfruit (hard 80) pity tracks.
    /// - Pulling a 5* Driftfruit NEVER resets 5* Character pity (Double Miracle if both hit together).
    /// - Strict Non-Dupe Finite Pool for all 4* and 5* Driftfruits.
    /// </summary>
    public class GachaEngine
    {
        private readonly Func<double> _nextDouble;
        private readonly Func<int, int> _nextInt;

        public GachaEngine(int? seed = null)
        {
            var rng = seed.HasValue ? new Random(seed.Value) : new Random();
            _nextDouble = () => rng.NextDouble();
            _nextInt = max => max <= 1 ? 0 : rng.Next(max);
        }

        public GachaEngine(Func<double> nextDouble, Func<int, int> nextInt)
        {
            _nextDouble = nextDouble;
            _nextInt = nextInt;
        }

        public List<PullResult> ExecutePulls(PlayerSaveData save, BannerPoolSnapshot pool, int count, bool spendGems = true)
        {
            var results = new List<PullResult>();
            if (count <= 0 || save == null || pool == null) return results;
            EnsureSaveInitialized(save);

            int totalCost = count * BattleConstants.GemsPerPull;
            if (spendGems && save.Gems < totalCost) return results;
            if (spendGems) save.Gems -= totalCost;

            for (int i = 0; i < count; i++)
                results.AddRange(ExecuteSinglePull(save, pool));

            return results;
        }

        public bool TryExchangeDispenserCharacter(PlayerSaveData save, string charId, string displayName, out PullResult granted)
        {
            granted = null;
            if (save == null || string.IsNullOrEmpty(charId)) return false;
            EnsureSaveInitialized(save);
            if (save.Pity.PermanentResonanceTokens < BattleConstants.DispenserFiveStarCharCost) return false;

            save.Pity.PermanentResonanceTokens -= BattleConstants.DispenserFiveStarCharCost;
            granted = GrantCharacter(save, charId, string.IsNullOrEmpty(displayName) ? charId : displayName, Rarity.FiveStar, isFeatured: true);
            return true;
        }

        public bool TryExchangeDispenserFruit(PlayerSaveData save, string fruitId, string displayName, out PullResult granted)
        {
            granted = null;
            if (save == null || string.IsNullOrEmpty(fruitId)) return false;
            EnsureSaveInitialized(save);
            if (save.OwnedFruitIds.Contains(fruitId) || save.Pity.PermanentResonanceTokens < BattleConstants.DispenserFiveStarFruitCost)
                return false;

            save.Pity.PermanentResonanceTokens -= BattleConstants.DispenserFiveStarFruitCost;
            granted = GrantFruit(save, fruitId, string.IsNullOrEmpty(displayName) ? fruitId : displayName, Rarity.FiveStar, isFeatured: true, isDoubleMiracle: false);
            return true;
        }

        private List<PullResult> ExecuteSinglePull(PlayerSaveData save, BannerPoolSnapshot pool)
        {
            var dropped = new List<PullResult>();
            GachaPityState pity = save.Pity;
            pity.TotalPulls++;
            pity.FiveStarCharPity++;
            pity.FourStarPity++;
            pity.PermanentResonanceTokens++;

            var unowned5Fruits = GetUnownedFruits(pool.FiveStarFruits, save.OwnedFruitIds);
            var unowned4Fruits = GetUnownedFruits(pool.FourStarFruits, save.OwnedFruitIds);
            bool fiveStarFruitPoolComplete = unowned5Fruits.Count == 0;

            // Only advance 5* Fruit pity while unowned 5* Fruits remain in the finite pool!
            if (!fiveStarFruitPoolComplete)
                pity.FiveStarFruitPity++;

            // Track 1: 5* Character (independent)
            bool hasAnyFiveStarChar = !string.IsNullOrEmpty(pool.FeaturedFiveStarCharId) || (pool.StandardFiveStarChars != null && pool.StandardFiveStarChars.Count > 0);
            double charRate = ComputeFiveStarCharRate(pity.FiveStarCharPity, fiveStarFruitPoolComplete);
            bool hitFiveStarChar = hasAnyFiveStarChar
                && (pity.FiveStarCharPity >= BattleConstants.FiveStarCharHardPity || _nextDouble() < charRate);

            // Track 2: 5* Mythic Driftfruit (independent — NEVER resets Character pity!)
            double fruitRate = ComputeFiveStarFruitRate(pity.FiveStarFruitPity);
            bool hitFiveStarFruit = !fiveStarFruitPoolComplete
                && (pity.FiveStarFruitPity >= BattleConstants.FiveStarFruitHardPity || _nextDouble() < fruitRate);

            if (hitFiveStarChar)
            {
                pity.FiveStarCharPity = 0;
                pity.FourStarPity = 0;
                dropped.Add(RollFiveStarCharacter(save, pool));
            }

            if (hitFiveStarFruit)
            {
                pity.FiveStarFruitPity = 0;
                if (!hitFiveStarChar) pity.FourStarPity = 0;
                dropped.Add(RollUnownedFiveStarFruit(save, pool, unowned5Fruits, isDoubleMiracle: hitFiveStarChar));
            }

            if (dropped.Count > 0)
                return dropped;

            // 4* Track (Guaranteed every 10 pulls; full 3.0% fruit rate spills cleanly into 4* chars when completed)
            bool hasFourStarChars = pool.FourStarChars != null && pool.FourStarChars.Count > 0;
            bool hasAnyFourStar = hasFourStarChars || unowned4Fruits.Count > 0;

            double fourStarCharRate = hasFourStarChars
                ? BattleConstants.FourStarCharBaseRate + (unowned4Fruits.Count == 0 ? BattleConstants.FourStarFruitBaseRate : 0.0)
                : 0.0;
            double fourStarFruitRate = unowned4Fruits.Count > 0 ? BattleConstants.FourStarFruitBaseRate : 0.0;
            bool forceFourStar = hasAnyFourStar && pity.FourStarPity >= BattleConstants.FourStarHardPity;

            double roll = _nextDouble();
            if (hasAnyFourStar && (forceFourStar || roll < (fourStarCharRate + fourStarFruitRate)))
            {
                pity.FourStarPity = 0;
                bool pickFruit = unowned4Fruits.Count > 0
                    && (!hasFourStarChars || (forceFourStar ? _nextDouble() < 0.30 : roll >= fourStarCharRate));

                if (pickFruit)
                {
                    var chosen = unowned4Fruits[_nextInt(unowned4Fruits.Count)];
                    dropped.Add(GrantFruit(save, chosen.id, chosen.name, Rarity.FourStar, isFeatured: false, isDoubleMiracle: false));
                }
                else
                {
                    var chosen = pool.FourStarChars[_nextInt(pool.FourStarChars.Count)];
                    dropped.Add(GrantCharacter(save, chosen.id, chosen.name, Rarity.FourStar, isFeatured: false));
                }

                return dropped;
            }

            // 3* Baseline Drop
            if (fiveStarFruitPoolComplete && _nextDouble() < 0.05)
            {
                save.MythicEssence += 1;
                dropped.Add(new PullResult
                {
                    Kind = PullItemKind.MythicEssence,
                    Rarity = Rarity.ThreeStar,
                    ItemId = "mat_mythic_essence",
                    DisplayName = "Mythic Awakening Essence",
                    IsNew = false
                });
            }
            else
            {
                dropped.Add(new PullResult
                {
                    Kind = PullItemKind.WillpowerScroll,
                    Rarity = Rarity.ThreeStar,
                    ItemId = "scroll_mettle_3",
                    DisplayName = "Horizon Mettle Scroll",
                    IsNew = false
                });
            }

            return dropped;
        }

        private PullResult RollFiveStarCharacter(PlayerSaveData save, BannerPoolSnapshot pool)
        {
            bool hasFeatured = !string.IsNullOrEmpty(pool.FeaturedFiveStarCharId);
            bool hasStandard = pool.StandardFiveStarChars != null && pool.StandardFiveStarChars.Count > 0;

            bool winFeatured = hasFeatured && (save.Pity.FiveStarCharGuaranteedFeatured || !hasStandard || _nextDouble() < 0.50);
            if (winFeatured)
            {
                save.Pity.FiveStarCharGuaranteedFeatured = false;
                return GrantCharacter(save, pool.FeaturedFiveStarCharId, pool.FeaturedFiveStarCharName, Rarity.FiveStar, isFeatured: true);
            }

            save.Pity.FiveStarCharGuaranteedFeatured = true;
            var offBanner = pool.StandardFiveStarChars[_nextInt(pool.StandardFiveStarChars.Count)];
            return GrantCharacter(save, offBanner.id, offBanner.name, Rarity.FiveStar, isFeatured: false);
        }

        private PullResult RollUnownedFiveStarFruit(
            PlayerSaveData save,
            BannerPoolSnapshot pool,
            List<(string id, string name)> unowned5Fruits,
            bool isDoubleMiracle)
        {
            bool featuredAvailable = !string.IsNullOrEmpty(pool.FeaturedFiveStarFruitId)
                && unowned5Fruits.Any(f => f.id == pool.FeaturedFiveStarFruitId);

            if (featuredAvailable && (unowned5Fruits.Count == 1 || _nextDouble() < 0.55))
            {
                return GrantFruit(save, pool.FeaturedFiveStarFruitId, pool.FeaturedFiveStarFruitName, Rarity.FiveStar, isFeatured: true, isDoubleMiracle);
            }

            // Exclude featured fruit on the non-featured fallback branch so actual featured odds stay true to 55%!
            var nonFeatured = unowned5Fruits.Where(f => f.id != pool.FeaturedFiveStarFruitId).ToList();
            var fallbackPool = nonFeatured.Count > 0 ? nonFeatured : unowned5Fruits;
            var chosen = fallbackPool[_nextInt(fallbackPool.Count)];
            return GrantFruit(save, chosen.id, chosen.name, Rarity.FiveStar, chosen.id == pool.FeaturedFiveStarFruitId, isDoubleMiracle);
        }

        private PullResult GrantCharacter(PlayerSaveData save, string id, string name, Rarity rarity, bool isFeatured)
        {
            CharacterOwnership existing = save.OwnedCharacters.FirstOrDefault(c => c.CharacterId == id);
            bool isNew = existing == null;
            int bonusTokens = 0;

            if (isNew)
            {
                save.OwnedCharacters.Add(new CharacterOwnership { CharacterId = id, ImprintLevel = 0 });
            }
            else if (existing.ImprintLevel < BattleConstants.MaxCharacterImprints)
            {
                existing.ImprintLevel++;
                bonusTokens = rarity == Rarity.FiveStar ? 10 : 2;
            }
            else
            {
                bonusTokens = rarity == Rarity.FiveStar ? 40 : 5;
            }

            save.Pity.PermanentResonanceTokens += bonusTokens;

            return new PullResult
            {
                Kind = PullItemKind.Character,
                Rarity = rarity,
                ItemId = id,
                DisplayName = name,
                IsNew = isNew,
                IsFeatured = isFeatured,
                BonusTokensGranted = bonusTokens
            };
        }

        private PullResult GrantFruit(PlayerSaveData save, string id, string name, Rarity rarity, bool isFeatured, bool isDoubleMiracle)
        {
            if (!save.OwnedFruitIds.Contains(id))
                save.OwnedFruitIds.Add(id);

            return new PullResult
            {
                Kind = PullItemKind.Driftfruit,
                Rarity = rarity,
                ItemId = id,
                DisplayName = name,
                IsNew = true,
                IsFeatured = isFeatured,
                IsDoubleMiracleBonus = isDoubleMiracle
            };
        }

        private static double ComputeFiveStarCharRate(int pityCount, bool fiveStarFruitPoolComplete)
        {
            if (pityCount >= BattleConstants.FiveStarCharHardPity) return 1.0;
            double baseRate = BattleConstants.FiveStarCharBaseRate + (fiveStarFruitPoolComplete ? 0.004 : 0.0);
            if (pityCount < BattleConstants.FiveStarCharSoftPity) return baseRate;
            int over = pityCount - BattleConstants.FiveStarCharSoftPity;
            return Math.Min(0.95, baseRate + ((over + 1) * BattleConstants.FiveStarCharSoftStep));
        }

        private static double ComputeFiveStarFruitRate(int pityCount)
        {
            if (pityCount >= BattleConstants.FiveStarFruitHardPity) return 1.0;
            if (pityCount < BattleConstants.FiveStarFruitSoftPity) return BattleConstants.FiveStarFruitBaseRate;
            int over = pityCount - BattleConstants.FiveStarFruitSoftPity;
            return Math.Min(0.95, BattleConstants.FiveStarFruitBaseRate + ((over + 1) * BattleConstants.FiveStarFruitSoftStep));
        }

        private static List<(string id, string name)> GetUnownedFruits(List<(string id, string name)> pool, List<string> ownedIds)
        {
            var result = new List<(string, string)>();
            if (pool == null) return result;
            foreach (var entry in pool)
            {
                if (!string.IsNullOrEmpty(entry.id) && !ownedIds.Contains(entry.id))
                    result.Add(entry);
            }
            return result;
        }

        private static void EnsureSaveInitialized(PlayerSaveData save)
        {
            if (save.Pity == null) save.Pity = new GachaPityState();
            if (save.OwnedCharacters == null) save.OwnedCharacters = new List<CharacterOwnership>();
            if (save.OwnedFruitIds == null) save.OwnedFruitIds = new List<string>();
        }
    }
}
