using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Data
{
    /// <summary>
    /// Unified Dual-Track Banner asset (Model C: Complete Characters + Finite Non-Dupe Driftfruits).
    /// </summary>
    [CreateAssetMenu(fileName = "Banner_HorizonGate", menuName = "BeyondTheBlue/Banner Definition")]
    public class BannerDefinitionSO : ScriptableObject
    {
        public string BannerId = "banner_horizon_gate_01";
        public string BannerName = "Echoes of the Meridian Gate";

        [Header("Featured 5-Star Showcase")]
        public CharacterDefinitionSO FeaturedFiveStarCharacter;
        public DriftfruitSO FeaturedFiveStarFruit;

        [Header("Pools")]
        public List<CharacterDefinitionSO> StandardFiveStarCharacters = new List<CharacterDefinitionSO>();
        public List<CharacterDefinitionSO> FourStarCharacters = new List<CharacterDefinitionSO>();
        public List<DriftfruitSO> FiveStarFruits = new List<DriftfruitSO>();
        public List<DriftfruitSO> FourStarFruits = new List<DriftfruitSO>();
    }
}
