using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The game's <c>Credits</c> scene. Its screens are root canvases (<c>Credits.screens</c>); only the eight
    /// "Main Credits" canvases carry text the mod translates (baked English text with no game key; the backer names
    /// are not translated). Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/> on every load of the scene
    /// (MainMenu.LoadCredits and the return from the credits both go through AdditiveSceneManager), before
    /// <c>Credits.Start</c>. At that moment only the first canvas is active: its texts are translated at once, and the
    /// others translate when <c>Credits.Update</c> first switches them on, so no screen is ever shown in English and
    /// every visit is bound anew (1.5.5's bugs: English on the second visit, a flash of English on the first).
    ///
    /// Two entries of 1.5.5 that never matched anything in 0.14.7 are left out: <c>Main Credits (1)/Text (1)</c>
    /// (key <c>TWGS_Credits_ArtistsText</c>) and <c>Main Credits (3)/Text (1)</c> (<c>TWGS_Credits_AssetsText</c>); those
    /// canvases have one text each, which holds the artists and the assets as well.
    /// </summary>
    internal static class CreditsTables
    {
        public const string SceneName = "Credits";

        public static readonly BindingTable Main = new BindingTable("credits-main",
            new BindingEntry("Text") { Key = "TWGS_Credits_MainTitleText" },
            new BindingEntry("TrademarkText") { Key = "TWGS_Credits_UnityDisclaimerText" });

        public static readonly BindingTable Screen1 = new BindingTable("credits-1",
            new BindingEntry("Text") { Key = "TWGS_Credits_VoicesText" });

        public static readonly BindingTable Screen2 = new BindingTable("credits-2",
            new BindingEntry("Text") { Key = "TWGS_Credits_TestingFeedbackText" },
            new BindingEntry("Text (1)") { Key = "TWGS_Credits_TutorialsText" },
            new BindingEntry("Text (2)") { Key = "TWGS_Credits_OtherTestersText" });

        public static readonly BindingTable Screen3 = new BindingTable("credits-3",
            new BindingEntry("Text") { Key = "TWGS_Credits_ToolsText" });

        /// <summary>
        /// The sound-library list is seven lines in Russian (each "Библиотеки звуковых эффектов" line carries its name on
        /// the next line, so that every line fits a 4:3 screen, 480 units). Centred where the game has it, (0, 0), its
        /// last line would touch the trademark text under it (about 5 units); it is moved 40 units up, which leaves 40
        /// units to the top of the screen and about 35 to the trademark text (English: four lines, 37 units).
        /// </summary>
        public static readonly BindingTable Screen3_5 = new BindingTable("credits-3.5",
            new BindingEntry("Text")
            {
                Key = "TWGS_Credits_SoundsFromText",
                KnownAnchoredPosition = new Vector2(0f, 0f),
                AnchoredShift = new Vector2(0f, 40f)
            },
            new BindingEntry("TrademarkText") { Key = "TWGS_Credits_WarnerDisclaimerText" });

        public static readonly BindingTable Screen3_75 = new BindingTable("credits-3.75",
            new BindingEntry("Text") { Key = "TWGS_Credits_OpenSourceText" },
            new BindingEntry("LicenseText") { Key = "TWGS_Credits_LicenseText" });

        public static readonly BindingTable Screen4 = new BindingTable("credits-4",
            new BindingEntry("Text") { Key = "TWGS_Credits_MusicText" },
            new BindingEntry("Text (1)") { Key = "TWGS_Credits_SpecialThanksText" },
            new BindingEntry("Text (2)") { Key = "TWGS_Credits_BibleVerseText" });

        public static readonly BindingTable Screen5 = new BindingTable("credits-5",
            new BindingEntry("Text") { Key = "TWGS_Credits_ThankYouText" });

        /// <summary>Root canvas name -> table, in the order the game shows them.</summary>
        public static readonly SceneRootBinding[] Roots =
        {
            new SceneRootBinding("Main Credits", Main),
            new SceneRootBinding("Main Credits (1)", Screen1),
            new SceneRootBinding("Main Credits (2)", Screen2),
            new SceneRootBinding("Main Credits (3)", Screen3),
            new SceneRootBinding("Main Credits (3.5)", Screen3_5),
            new SceneRootBinding("Main Credits (3.75)", Screen3_75),
            new SceneRootBinding("Main Credits (4)", Screen4),
            new SceneRootBinding("Main Credits (5)", Screen5),
        };
    }
}
