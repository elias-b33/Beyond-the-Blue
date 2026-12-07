using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.VFX
{
    /// <summary>
    /// Serialized asset registry holding direct references to all URP 17 VFX shaders, 2K textures/flipbooks/LUTs,
    /// and sculpted Blender 5.3 FBX meshes for DECREE: GATEBREAKER and future flagship skills.
    /// Guarantees zero Shader.Find stripping and zero Resources.Load fragility in standalone builds.
    /// </summary>
    [CreateAssetMenu(fileName = "VfxShaderLibrary", menuName = "Beyond The Blue/VFX/VFX Shader Library")]
    public sealed class VfxShaderLibrarySO : ScriptableObject
    {
        // Canonical V coordinates for the 8-row ACES-calibrated T_GB_ColorRamp_LUT.png (Row k = (k + 0.5) / 8)
        public const float LutRowSolarIronBody = 0.0625f;     // Row 0: Solar-Iron Alpha-Body
        public const float LutRowSolarIronSpine = 0.1875f;    // Row 1: Solar-Iron Additive Spine
        public const float LutRowElectricCyan = 0.3125f;      // Row 2: Electric-Cyan Opposite Accent
        public const float LutRowCraterMolten = 0.4375f;      // Row 3: Crater Molten Cooling Walk
        public const float LutRowShatterExit = 0.5625f;       // Row 4: Drawn Shatter Exit Cool-Down
        public const float LutRowPrismatic5Star = 0.6875f;    // Row 5: 5-Star Prismatic Iridescent

        [Header("URP 17 Flagship VFX Shaders (4)")]
        public Shader AnimeVfxUberShader;
        public Shader ParallaxCraterShader;
        public Shader ShockRefractionShader;
        public Shader ImpactFrameV2Shader;

        [Header("2K Texture, Flipbook & ACES LUT Kit (10)")]
        public Texture2D ColorRampLut;
        public Texture2D CleaveBrush2K;
        public Texture2D FiberErosionFlow2K;
        public Texture2D AstrolabeMeridian2K;
        public Texture2D CraterFracture2K;
        public Texture2D PlasmaPillar4x4;
        public Texture2D LightningArc4x2;
        public Texture2D AnimeSmokeDust4x4;
        public Texture2D SparkGlint4x4;
        public Texture2D SpeedlinesPolar;

        [Header("Sculpted 3D Dual-UV VFX Mesh Kit (13)")]
        public Mesh CleaveDishOuter;
        public Mesh CleaveDishCore;
        public Mesh SkyPillarJacket;
        public Mesh SkyPillarCore;
        public Mesh ShockBellCrown;
        public Mesh HelixRibbonDual;
        public Mesh LightningArcCoil;
        public Mesh RefractionDome;
        public Mesh CraterDiscHero;
        public Mesh MarbleDebrisA;
        public Mesh MarbleDebrisB;
        public Mesh MarbleDebrisC;
        public Mesh PlungeSpearCone;

        /// <summary>Returns one of the three irregular carved-marble debris meshes deterministically by index.</summary>
        public Mesh GetMarbleDebris(int index)
        {
            int mod = ((index % 3) + 3) % 3;
            switch (mod)
            {
                case 0: return MarbleDebrisA != null ? MarbleDebrisA : (MarbleDebrisB != null ? MarbleDebrisB : MarbleDebrisC);
                case 1: return MarbleDebrisB != null ? MarbleDebrisB : (MarbleDebrisA != null ? MarbleDebrisA : MarbleDebrisC);
                default: return MarbleDebrisC != null ? MarbleDebrisC : (MarbleDebrisA != null ? MarbleDebrisA : MarbleDebrisB);
            }
        }

        /// <summary>Validates that all 4 shaders, 10 textures, and 13 meshes are assigned.</summary>
        public bool ValidateComplete(out string missingSummary)
        {
            var missing = new List<string>();

            Check(AnimeVfxUberShader, nameof(AnimeVfxUberShader), missing);
            Check(ParallaxCraterShader, nameof(ParallaxCraterShader), missing);
            Check(ShockRefractionShader, nameof(ShockRefractionShader), missing);
            Check(ImpactFrameV2Shader, nameof(ImpactFrameV2Shader), missing);

            Check(ColorRampLut, nameof(ColorRampLut), missing);
            Check(CleaveBrush2K, nameof(CleaveBrush2K), missing);
            Check(FiberErosionFlow2K, nameof(FiberErosionFlow2K), missing);
            Check(AstrolabeMeridian2K, nameof(AstrolabeMeridian2K), missing);
            Check(CraterFracture2K, nameof(CraterFracture2K), missing);
            Check(PlasmaPillar4x4, nameof(PlasmaPillar4x4), missing);
            Check(LightningArc4x2, nameof(LightningArc4x2), missing);
            Check(AnimeSmokeDust4x4, nameof(AnimeSmokeDust4x4), missing);
            Check(SparkGlint4x4, nameof(SparkGlint4x4), missing);
            Check(SpeedlinesPolar, nameof(SpeedlinesPolar), missing);

            Check(CleaveDishOuter, nameof(CleaveDishOuter), missing);
            Check(CleaveDishCore, nameof(CleaveDishCore), missing);
            Check(SkyPillarJacket, nameof(SkyPillarJacket), missing);
            Check(SkyPillarCore, nameof(SkyPillarCore), missing);
            Check(ShockBellCrown, nameof(ShockBellCrown), missing);
            Check(HelixRibbonDual, nameof(HelixRibbonDual), missing);
            Check(LightningArcCoil, nameof(LightningArcCoil), missing);
            Check(RefractionDome, nameof(RefractionDome), missing);
            Check(CraterDiscHero, nameof(CraterDiscHero), missing);
            Check(MarbleDebrisA, nameof(MarbleDebrisA), missing);
            Check(MarbleDebrisB, nameof(MarbleDebrisB), missing);
            Check(MarbleDebrisC, nameof(MarbleDebrisC), missing);
            Check(PlungeSpearCone, nameof(PlungeSpearCone), missing);

            missingSummary = missing.Count == 0 ? string.Empty : string.Join(", ", missing);
            return missing.Count == 0;
        }

        private static void Check(Object asset, string fieldName, List<string> missing)
        {
            if (asset == null)
            {
                missing.Add(fieldName);
            }
        }
    }
}
