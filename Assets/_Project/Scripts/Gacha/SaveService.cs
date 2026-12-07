using System;
using System.Collections.Generic;
using System.IO;
using BeyondTheBlue.Data;
using UnityEngine;

namespace BeyondTheBlue.Gacha
{
    /// <summary>
    /// Swappable economy save interface (v1: local JSON; later: PlayFab / Supabase with zero UI rewrite).
    /// </summary>
    public interface IEconomyService
    {
        PlayerSaveData Load();
        void Save(PlayerSaveData data);
        void ResetSave();
    }

    public class JsonLocalEconomyService : IEconomyService
    {
        private readonly string _filePath;

        public JsonLocalEconomyService(string fileName = "beyond_the_blue_save.json")
        {
            _filePath = Path.Combine(Application.persistentDataPath, fileName);
        }

        public PlayerSaveData Load()
        {
            try
            {
                if (!File.Exists(_filePath))
                    return Sanitize(new PlayerSaveData());

                string json = File.ReadAllText(_filePath);
                return Sanitize(JsonUtility.FromJson<PlayerSaveData>(json) ?? new PlayerSaveData());
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BeyondTheBlue] Failed to load save, creating fresh profile: {ex.Message}");
                return Sanitize(new PlayerSaveData());
            }
        }

        public void Save(PlayerSaveData data)
        {
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonUtility.ToJson(Sanitize(data), prettyPrint: true);
                string tmp = _filePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(_filePath))
                    File.Replace(tmp, _filePath, _filePath + ".bak", ignoreMetadataErrors: true);
                else
                    File.Move(tmp, _filePath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BeyondTheBlue] Failed to save profile: {ex.Message}");
            }
        }

        public void ResetSave()
        {
            if (File.Exists(_filePath))
                File.Delete(_filePath);
        }

        private static PlayerSaveData Sanitize(PlayerSaveData data)
        {
            if (data == null) data = new PlayerSaveData();
            if (data.Pity == null) data.Pity = new GachaPityState();
            if (data.OwnedCharacters == null) data.OwnedCharacters = new List<CharacterOwnership>();
            if (data.OwnedFruitIds == null) data.OwnedFruitIds = new List<string>();
            if (data.ActiveSquadIds == null) data.ActiveSquadIds = new List<string>();
            if (data.UnlockedDreamIds == null) data.UnlockedDreamIds = new List<string>();
            if (data.OpenedChestIds == null) data.OpenedChestIds = new List<string>();
            if (data.ActivatedWaypointIds == null) data.ActivatedWaypointIds = new List<string>();
            if (data.ActivatedPylonIds == null) data.ActivatedPylonIds = new List<string>();
            if (data.DefeatedOverworldIds == null) data.DefeatedOverworldIds = new List<string>();
            data.ActiveOverworldLeaderIndex = Mathf.Clamp(data.ActiveOverworldLeaderIndex, 0, 3);

            // Clamp negative currency/pity values cleanly
            data.Gems = Mathf.Max(0, data.Gems);
            data.MythicEssence = Mathf.Max(0, data.MythicEssence);
            data.BattlesWon = Mathf.Max(0, data.BattlesWon);
            data.Pity.FiveStarCharPity = Mathf.Max(0, data.Pity.FiveStarCharPity);
            data.Pity.FiveStarFruitPity = Mathf.Max(0, data.Pity.FiveStarFruitPity);
            data.Pity.FourStarPity = Mathf.Max(0, data.Pity.FourStarPity);
            data.Pity.TotalPulls = Mathf.Max(0, data.Pity.TotalPulls);
            data.Pity.PermanentResonanceTokens = Mathf.Max(0, data.Pity.PermanentResonanceTokens);

            EnsureStarterCollection(data);

            // Deduplicate owned Fruits
            var uniqueFruits = new HashSet<string>();
            for (int i = data.OwnedFruitIds.Count - 1; i >= 0; i--)
            {
                string fid = data.OwnedFruitIds[i];
                if (string.IsNullOrEmpty(fid) || !uniqueFruits.Add(fid))
                    data.OwnedFruitIds.RemoveAt(i);
            }

            // Deduplicate owned Characters & enforce strict 1-of-1 unique owned EquippedFruitId + Pure Unbitten rule!
            var seenChars = new HashSet<string>();
            var usedEquippedFruits = new HashSet<string>();
            for (int i = data.OwnedCharacters.Count - 1; i >= 0; i--)
            {
                CharacterOwnership co = data.OwnedCharacters[i];
                if (co == null || string.IsNullOrEmpty(co.CharacterId) || !seenChars.Add(co.CharacterId))
                {
                    data.OwnedCharacters.RemoveAt(i);
                    continue;
                }
                co.ImprintLevel = Mathf.Clamp(co.ImprintLevel, 0, Core.BattleConstants.MaxCharacterImprints);
                bool pureUnbitten = co.CharacterId == "char_soraia_kael" || co.CharacterId == "char_caelum_orin";
                if (pureUnbitten || string.IsNullOrEmpty(co.EquippedFruitId) || !uniqueFruits.Contains(co.EquippedFruitId) || !usedEquippedFruits.Add(co.EquippedFruitId))
                    co.EquippedFruitId = "";
            }

            // Deduplicate ActiveSquadIds, ensure all entries are owned, and cap at 3!
            var uniqueSquad = new List<string>();
            foreach (string id in data.ActiveSquadIds)
            {
                if (!string.IsNullOrEmpty(id) && seenChars.Contains(id) && !uniqueSquad.Contains(id))
                {
                    uniqueSquad.Add(id);
                    if (uniqueSquad.Count >= 3) break;
                }
            }
            string[] defaults = { "char_ren_vance", "char_soraia_kael", "char_caelum_orin" };
            foreach (string defId in defaults)
            {
                if (uniqueSquad.Count >= 3) break;
                if (seenChars.Contains(defId) && !uniqueSquad.Contains(defId))
                    uniqueSquad.Add(defId);
            }
            data.ActiveSquadIds = uniqueSquad;

            return data;
        }

        public static void EnsureStarterCollection(PlayerSaveData data)
        {
            if (data == null) return;
            bool prismAlreadyEquipped = data.OwnedCharacters.Exists(c => c != null && c.EquippedFruitId == "fruit_prism_shatter");
            EnsureOwnedHero(data, "char_ren_vance", prismAlreadyEquipped ? "" : "fruit_prism_shatter");
            EnsureOwnedHero(data, "char_soraia_kael", "");
            EnsureOwnedHero(data, "char_caelum_orin", "");

            if (!data.OwnedFruitIds.Contains("fruit_prism_shatter"))
                data.OwnedFruitIds.Add("fruit_prism_shatter");

            if (data.ActiveSquadIds.Count == 0)
            {
                data.ActiveSquadIds.Add("char_ren_vance");
                data.ActiveSquadIds.Add("char_soraia_kael");
                data.ActiveSquadIds.Add("char_caelum_orin");
            }
        }

        private static void EnsureOwnedHero(PlayerSaveData data, string charId, string defaultFruitId)
        {
            if (!data.OwnedCharacters.Exists(c => c != null && c.CharacterId == charId))
            {
                data.OwnedCharacters.Add(new CharacterOwnership
                {
                    CharacterId = charId,
                    ImprintLevel = 0,
                    EquippedFruitId = defaultFruitId
                });
            }
        }
    }

    public static class BannerSnapshotMapper
    {
        public static BannerPoolSnapshot FromAsset(BannerDefinitionSO asset)
        {
            var snap = new BannerPoolSnapshot();
            if (asset == null) return snap;

            if (asset.FeaturedFiveStarCharacter != null)
            {
                snap.FeaturedFiveStarCharId = asset.FeaturedFiveStarCharacter.CharacterId;
                snap.FeaturedFiveStarCharName = asset.FeaturedFiveStarCharacter.DisplayName;
            }
            if (asset.FeaturedFiveStarFruit != null)
            {
                snap.FeaturedFiveStarFruitId = asset.FeaturedFiveStarFruit.FruitId;
                snap.FeaturedFiveStarFruitName = asset.FeaturedFiveStarFruit.DisplayName;
                snap.FiveStarFruits.Add((asset.FeaturedFiveStarFruit.FruitId, asset.FeaturedFiveStarFruit.DisplayName));
            }

            if (asset.StandardFiveStarCharacters != null)
            {
                foreach (var c in asset.StandardFiveStarCharacters)
                    if (c != null && !snap.StandardFiveStarChars.Exists(x => x.id == c.CharacterId))
                        snap.StandardFiveStarChars.Add((c.CharacterId, c.DisplayName));
            }

            if (asset.FourStarCharacters != null)
            {
                foreach (var c in asset.FourStarCharacters)
                    if (c != null && !snap.FourStarChars.Exists(x => x.id == c.CharacterId))
                        snap.FourStarChars.Add((c.CharacterId, c.DisplayName));
            }

            if (asset.FiveStarFruits != null)
            {
                foreach (var f in asset.FiveStarFruits)
                    if (f != null && !snap.FiveStarFruits.Exists(x => x.id == f.FruitId))
                        snap.FiveStarFruits.Add((f.FruitId, f.DisplayName));
            }

            if (asset.FourStarFruits != null)
            {
                foreach (var f in asset.FourStarFruits)
                    if (f != null && !snap.FourStarFruits.Exists(x => x.id == f.FruitId))
                        snap.FourStarFruits.Add((f.FruitId, f.DisplayName));
            }

            return snap;
        }
    }
}
