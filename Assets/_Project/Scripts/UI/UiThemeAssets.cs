using TMPro;
using UnityEngine;

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Track 4 AAA UI Theme Asset Registry (serialized directly onto BattleHUD, SkyHub & StoryDialogueOverlay).
    /// Carries our 3 OFL TMP SDF Fonts (CinzelDecorative Display, Poppins Body, Rajdhani Numeric),
    /// Celestial Glass & 2.5D Holo Foil Materials, 9-Slice Gold Filigree Sprites, and Painted Relic Icons!
    /// </summary>
    [CreateAssetMenu(menuName = "BeyondTheBlue/UI Theme Assets", fileName = "BTB_UiThemeAssets")]
    public class UiThemeAssets : ScriptableObject
    {
        [Header("OFL Anime Typography (GPU SDF)")]
        public TMP_FontAsset DisplayFont;   // CinzelDecorative-Bold (Regal Headers, Ult Decree, Boss Names)
        public TMP_FontAsset SubheaderFont; // Marcellus-Regular (Refined Serif Subheaders, Titles, Landmarks)
        public TMP_FontAsset BodyFont;      // Poppins-SemiBold / Bold (Clean Anime RPG UI & Dialogue)
        public TMP_FontAsset NumericFont;   // Rajdhani-Bold (HP, Guard, AV, Gems, Pity Counters)

        [Header("Celestial Glass & 2.5D Holo Materials")]
        public Material CelestialGlassMat;
        public Material HoloGoldCardMat;
        public Material HoloVioletCardMat;

        [Header("2x SSAA Celestial Filigree 9-Slice Sprites")]
        public Sprite CelestialPanelSprite;
        public Sprite GoldFiligreeFrameSprite;

        [Header("Painted Relic & Driftfruit Icons")]
        public Sprite IconRiftMist;
        public Sprite IconPrismShatter;
        public Sprite IconObsidianRaptor;
        public Sprite IconHorizonScroll;

        public TMP_FontAsset ResolveSubheaderFont()
        {
            if (SubheaderFont != null) return SubheaderFont;
            if (BodyFont != null) return BodyFont;
            return DisplayFont;
        }

        public Sprite ResolveRelicIcon(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return IconHorizonScroll;
            if (itemId.Contains("rift_mist")) return IconRiftMist;
            if (itemId.Contains("prism")) return IconPrismShatter;
            if (itemId.Contains("raptor") || itemId.Contains("obsidian")) return IconObsidianRaptor;
            return IconHorizonScroll;
        }
    }
}
