using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeyondTheBlue.Story
{
    public enum SpeakerAlignment
    {
        LeftAlly = 0,
        RightEnemyOrRival = 1
    }

    [Serializable]
    public class StoryLine
    {
        public string SpeakerCharId;
        public string SpeakerName;
        public string SpeakerTitle;
        public SpeakerAlignment Side;
        public Color AccentColor;
        public string Text;
    }

    [Serializable]
    public class StorySceneDefinition
    {
        public string SceneId;
        public string ChapterTag;
        public string SceneTitle;
        public string Summary;
        public float SkyDimAmount;
        public List<StoryLine> Lines = new List<StoryLine>();
    }

    [Serializable]
    public class DreamVignetteDefinition
    {
        public string VignetteId;
        public string HeroCharId;
        public string HeroName;
        public string DreamTitle;
        public string UnlockHint;
        public bool UnlockedByDefault;
        public StorySceneDefinition Scene;
    }

    /// <summary>
    /// Milestone 5: Original "Beyond the Blue" Act 0 Narrative ("The Silent Meridian") & Hero Dream Vignettes.
    /// Zero copyrighted tropes — grounded strictly in The Three Blues, The Meridian Gate, Driftfruits, and Unbitten Mettle.
    /// </summary>
    public static class StoryCatalog
    {
        private static readonly Color ColKael = new Color(1.00f, 0.72f, 0.24f);
        private static readonly Color ColRen = new Color(0.30f, 0.88f, 1.00f);
        private static readonly Color ColCaelum = new Color(0.24f, 0.90f, 0.65f);
        private static readonly Color ColNyx = new Color(0.84f, 0.60f, 1.00f);
        private static readonly Color ColVeyr = new Color(0.45f, 0.72f, 1.00f);

        public static StorySceneDefinition Act0Opening { get; } = new StorySceneDefinition
        {
            SceneId = "act0_opening",
            ChapterTag = "ACT 0  //  THE SILENT MERIDIAN",
            SceneTitle = "Arrival at the Meridian Gate",
            Summary = "The squad lands on the sunlit High-Blue deck — only for Warden Veyr to descend in Rift-Mist.",
            SkyDimAmount = 0.08f,
            Lines = new List<StoryLine>
            {
                new StoryLine
                {
                    SpeakerCharId = "char_ren_vance",
                    SpeakerName = "Ren Vance",
                    SpeakerTitle = "Sky-Runner",
                    Side = SpeakerAlignment.LeftAlly,
                    AccentColor = ColRen,
                    Text = "There it is -- the crack my brother chased six years ago! The Meridian Keystone is humming louder than any stormwind I've ever ridden."
                },
                new StoryLine
                {
                    SpeakerCharId = "char_soraia_kael",
                    SpeakerName = "Soraia Kael",
                    SpeakerTitle = "Unbitten Breaker",
                    Side = SpeakerAlignment.LeftAlly,
                    AccentColor = ColKael,
                    Text = "Hold your blade, Ren. That hum isn't stormlight -- it's Rift-Mist. I know a Meridian Warden's seal when it closes around my throat."
                },
                new StoryLine
                {
                    SpeakerCharId = "boss_warden_veyr",
                    SpeakerName = "Warden Veyr",
                    SpeakerTitle = "Rift-Mist Tyrant",
                    Side = SpeakerAlignment.RightEnemyOrRival,
                    AccentColor = ColVeyr,
                    Text = "Trespassers on the High Meridian. Turn your skiffs back to the Lower Clouds -- and you, Kael... you dare return bearing a shattered badge?"
                },
                new StoryLine
                {
                    SpeakerCharId = "char_soraia_kael",
                    SpeakerName = "Soraia Kael",
                    SpeakerTitle = "Unbitten Breaker",
                    Side = SpeakerAlignment.LeftAlly,
                    AccentColor = ColKael,
                    Text = "I broke your badge in Deep Blue when I saw what you buried down there, Veyr. Coat your Temper [SHIFT], squad -- Unbitten steel cuts straight through mist!"
                }
            }
        };

        public static StorySceneDefinition Act0MidBoss { get; } = new StorySceneDefinition
        {
            SceneId = "act0_midboss",
            ChapterTag = "MID-BATTLE PHASE SHIFT  //  50% HP",
            SceneTitle = "Sovereign Decree",
            Summary = "Warden Veyr erupts back into Rift-Mist, warning why the Gate was locked in the first place.",
            SkyDimAmount = 0.55f,
            Lines = new List<StoryLine>
            {
                new StoryLine
                {
                    SpeakerCharId = "boss_warden_veyr",
                    SpeakerName = "Warden Veyr",
                    SpeakerTitle = "Rift-Mist Tyrant",
                    Side = SpeakerAlignment.RightEnemyOrRival,
                    AccentColor = ColVeyr,
                    Text = "Stubborn Mettle... yet you understand nothing! The Meridian Gate is not a cage -- it is a dam holding back the Impossible!"
                },
                new StoryLine
                {
                    SpeakerCharId = "char_caelum_orin",
                    SpeakerName = "Caelum Orin",
                    SpeakerTitle = "Deep-Blue Diver",
                    Side = SpeakerAlignment.LeftAlly,
                    AccentColor = ColCaelum,
                    Text = "His Rift-Mist Veil just reformed (+2 Stacks)! Stack Temper [SHIFT] or trigger Soraia's Unbitten Decree before Meridian Flood sweeps the deck!"
                }
            }
        };

        public static StorySceneDefinition Act0Victory { get; } = new StorySceneDefinition
        {
            SceneId = "act0_victory",
            ChapterTag = "ACT 0 EPILOGUE  //  BEYOND THE SEAL",
            SceneTitle = "Signal Across the Blue",
            Summary = "Veyr's Veil shatters -- and a familiar distress beacon blinks from the uncharted side of the Gate.",
            SkyDimAmount = 0.30f,
            Lines = new List<StoryLine>
            {
                new StoryLine
                {
                    SpeakerCharId = "boss_warden_veyr",
                    SpeakerName = "Warden Veyr",
                    SpeakerTitle = "Rift-Mist Tyrant",
                    Side = SpeakerAlignment.RightEnemyOrRival,
                    AccentColor = ColVeyr,
                    Text = "Hmph... raw Unbitten willpower capable of cracking a Phase Sovereign. Go then -- touch the Keystone, and pray you survive what wakes Beyond the Blue."
                },
                new StoryLine
                {
                    SpeakerCharId = "char_ren_vance",
                    SpeakerName = "Ren Vance",
                    SpeakerTitle = "Sky-Runner",
                    Side = SpeakerAlignment.LeftAlly,
                    AccentColor = ColRen,
                    Text = "Wait -- look up through the Keystone fracture! That's a brass compass frequency! My brother's glider beacon is STILL transmitting on the other side!"
                },
                new StoryLine
                {
                    SpeakerCharId = "char_nyx_valen",
                    SpeakerName = "Nyx Valen",
                    SpeakerTitle = "Gate Cartographer (Signal)",
                    Side = SpeakerAlignment.RightEnemyOrRival,
                    AccentColor = ColNyx,
                    Text = "Took you Wayfarers long enough to kick Veyr's front door open. Tune my frequency at the Horizon Gate if you want a real cartographer for Act 1."
                }
            }
        };

        public static List<StorySceneDefinition> AllAct0Scenes { get; } = new List<StorySceneDefinition>
        {
            Act0Opening,
            Act0MidBoss,
            Act0Victory
        };

        public static List<DreamVignetteDefinition> AllDreamVignettes { get; } = new List<DreamVignetteDefinition>
        {
            new DreamVignetteDefinition
            {
                VignetteId = "dream_soraia_kael",
                HeroCharId = "char_soraia_kael",
                HeroName = "Soraia Kael",
                DreamTitle = "The Badge in the Abyss",
                UnlockHint = "Starter Hero Memory",
                UnlockedByDefault = true,
                Scene = new StorySceneDefinition
                {
                    SceneId = "dream_soraia_kael",
                    ChapterTag = "DREAM VIGNETTE  //  SORAIA KAEL",
                    SceneTitle = "The Badge in the Abyss",
                    Summary = "Why a former Warden elite forged a Null-Brine Halberd and swore never to bite a Driftfruit.",
                    SkyDimAmount = 0.72f,
                    Lines = new List<StoryLine>
                    {
                        new StoryLine
                        {
                            SpeakerCharId = "char_soraia_kael",
                            SpeakerName = "Soraia Kael",
                            SpeakerTitle = "Unbitten Breaker",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColKael,
                            Text = "Three miles below the coral pressure-domes, the Wardens ordered us to sink an entire archive of pre-Gate star charts. They called it 'mercy.'"
                        },
                        new StoryLine
                        {
                            SpeakerCharId = "char_soraia_kael",
                            SpeakerName = "Soraia Kael",
                            SpeakerTitle = "Unbitten Breaker",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColKael,
                            Text = "I refused the Rift-Fruit they offered as a promotion. If miracles can be silenced with Null-Brine, then my conviction will be the blade nobody can mute."
                        },
                        new StoryLine
                        {
                            SpeakerCharId = "char_caelum_orin",
                            SpeakerName = "Caelum Orin",
                            SpeakerTitle = "Deep-Blue Diver",
                            Side = SpeakerAlignment.RightEnemyOrRival,
                            AccentColor = ColCaelum,
                            Text = "You pulled three divers out of that collapse with bare steel, Soraia. Wherever you point that halberd next, Deep Blue walks behind you."
                        }
                    }
                }
            },
            new DreamVignetteDefinition
            {
                VignetteId = "dream_ren_vance",
                HeroCharId = "char_ren_vance",
                HeroName = "Ren Vance",
                DreamTitle = "Six-Year Slipstream",
                UnlockHint = "Starter Hero Memory",
                UnlockedByDefault = true,
                Scene = new StorySceneDefinition
                {
                    SceneId = "dream_ren_vance",
                    ChapterTag = "DREAM VIGNETTE  //  REN VANCE",
                    SceneTitle = "Six-Year Slipstream",
                    Summary = "A reckless courier's promise to fly past the edge of High Blue's maps.",
                    SkyDimAmount = 0.25f,
                    Lines = new List<StoryLine>
                    {
                        new StoryLine
                        {
                            SpeakerCharId = "char_ren_vance",
                            SpeakerName = "Ren Vance",
                            SpeakerTitle = "Sky-Runner",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColRen,
                            Text = "The Sky-Guild crossed my brother's name off the flight ledger six winters ago. Said nobody flies into the Meridian squall and comes back."
                        },
                        new StoryLine
                        {
                            SpeakerCharId = "char_ren_vance",
                            SpeakerName = "Ren Vance",
                            SpeakerTitle = "Sky-Runner",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColRen,
                            Text = "Doesn't matter if I ride Prism-Shatter light or pure wind -- I'm gonna hand him his flight scarf back in person on the far side of that Gate!"
                        }
                    }
                }
            },
            new DreamVignetteDefinition
            {
                VignetteId = "dream_caelum_orin",
                HeroCharId = "char_caelum_orin",
                HeroName = "Caelum Orin",
                DreamTitle = "Lanterns of the Trench",
                UnlockHint = "Starter Hero Memory",
                UnlockedByDefault = true,
                Scene = new StorySceneDefinition
                {
                    SceneId = "dream_caelum_orin",
                    ChapterTag = "DREAM VIGNETTE  //  CAELUM ORIN",
                    SceneTitle = "Lanterns of the Trench",
                    Summary = "A Deep-Blue medic's dream of bringing real sunlight back to the sunken domes.",
                    SkyDimAmount = 0.64f,
                    Lines = new List<StoryLine>
                    {
                        new StoryLine
                        {
                            SpeakerCharId = "char_caelum_orin",
                            SpeakerName = "Caelum Orin",
                            SpeakerTitle = "Deep-Blue Diver",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColCaelum,
                            Text = "Children born inside the Abyssal Domes only know blue bioluminescence. They think the sun is a rumor invented by High-Blue merchants."
                        },
                        new StoryLine
                        {
                            SpeakerCharId = "char_caelum_orin",
                            SpeakerName = "Caelum Orin",
                            SpeakerTitle = "Deep-Blue Diver",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColCaelum,
                            Text = "If opening the Meridian Gate reconnects the Three Blues, then every bruise I mend on this deck brings morning a little closer to home."
                        }
                    }
                }
            },
            new DreamVignetteDefinition
            {
                VignetteId = "dream_nyx_valen",
                HeroCharId = "char_nyx_valen",
                HeroName = "Nyx Valen",
                DreamTitle = "The Unmapped Meridian",
                UnlockHint = "Pull 5* Nyx Valen at Horizon Gate",
                UnlockedByDefault = false,
                Scene = new StorySceneDefinition
                {
                    SceneId = "dream_nyx_valen",
                    ChapterTag = "5* DREAM VIGNETTE  //  NYX VALEN",
                    SceneTitle = "The Unmapped Meridian",
                    Summary = "The rogue cartographer reveals the true secret etched onto every Driftfruit seed.",
                    SkyDimAmount = 0.78f,
                    Lines = new List<StoryLine>
                    {
                        new StoryLine
                        {
                            SpeakerCharId = "char_nyx_valen",
                            SpeakerName = "Nyx Valen",
                            SpeakerTitle = "Gate Cartographer",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColNyx,
                            Text = "You thought Driftfruits washed through the Gate by accident? Cute. Every single one carries coordinates -- a breadcrumb trail left by whoever built the seal."
                        },
                        new StoryLine
                        {
                            SpeakerCharId = "char_nyx_valen",
                            SpeakerName = "Nyx Valen",
                            SpeakerTitle = "Gate Cartographer",
                            Side = SpeakerAlignment.LeftAlly,
                            AccentColor = ColNyx,
                            Text = "Align my Solar Chakrams with Kael's Decree and Ren's compass... and for the first time in four centuries, we draw a map straight Beyond the Blue."
                        }
                    }
                }
            }
        };
    }
}
