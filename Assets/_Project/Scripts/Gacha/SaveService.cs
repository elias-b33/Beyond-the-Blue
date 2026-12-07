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
                if (File.Exists(_filePath)) File.Delete(_filePath);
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
            EnsureStarterCollection(data);
            return data;
        }

        public static void EnsureStarterCollection(PlayerSaveData data)
        {
            if (data == null) return;
            EnsureOwnedHero(data, "char_ren_vance", "fruit_prism_shatter");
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
