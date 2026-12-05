using MTM101BaldAPI;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Start-up checks of what the translation needs (CyrillicPlus, game version) and the warning pages that explain a
    /// problem to the player. Runs once in the plugin's Awake, before the Warnings scene, so the pages reach the Dev
    /// API's warning screen (MTM101BaldiDevAPI.AddWarningScreen, api-1132/MTM101BaldAPI/MTM101BaldiDevAPI.cs:729).
    /// All pages are non-fatal: the player dismisses them with any button and the game goes on.
    /// </summary>
    internal static class DependencyCheck
    {
        /// <summary>The game version this release was made for (owner's decision 4).</summary>
        public const string ExpectedGameVersion = "0.14.7";

        // ---- Owner choices (report: questions Q1-Q3). Change only these constants. ----

        /// <summary>
        /// Q1. Without CyrillicPlus the game's fonts cannot draw Russian letters.
        /// true (default): the mod stays inactive, like English mode: no texts, textures, sounds or posters are replaced,
        /// the player sees the English game and one English warning page.
        /// false: the mod still replaces textures and sounds (which do not need fonts), but no texts or posters.
        /// </summary>
        public static readonly bool InactiveWithoutCyrillicPlus = true;

        /// <summary>
        /// Q2. Language of the "CyrillicPlus older than 1.3" page. true (owner, 2026-12-05: the whole page Russian, like
        /// its header and footer): Russian (key TWGS_Warning_CyrillicPlusOld), which CyrillicPlus 1.2.1 can draw on
        /// this screen (it bakes Cyrillic into COMIC_* fonts on the Warnings scene load and the page uses COMIC_24_Pro),
        /// falling back to the English text when the key is missing. false: English only, which every version can draw.
        /// The page for a missing CyrillicPlus is always English (nothing can draw Cyrillic then).
        /// </summary>
        public static readonly bool OldCyrillicPlusPageInRussian = true;

        // ---- English page texts (shown when no translation can be drawn or none is in the table). ----

        public const string CyrillicPlusMissingEnglish =
            "<color=yellow>Baldi's Basics Plus Russifier</color> needs the <color=yellow>Cyrillic Plus</color> mod (version 1.3 or newer) " +
            "to draw Russian letters, and it is not installed or did not load.\n" +
            "The game stays in English for now. Put CyrillicPlus.dll into <color=yellow>BepInEx > plugins</color> and restart the game.";

        public const string CyrillicPlusOldEnglish =
            "<color=yellow>Baldi's Basics Plus Russifier</color> needs <color=yellow>Cyrillic Plus</color> 1.3 or newer, " +
            "but version {0} is installed.\n" +
            "The translation works, but posters use simpler fonts and some bold texts may miss Russian letters. " +
            "Please update Cyrillic Plus.";

        public const string GameVersionEnglish =
            "<color=yellow>Baldi's Basics Plus Russifier</color> was made for game version {1}, but this game is version {0}.\n" +
            "The translation keeps working, but some texts, textures, sounds or posters may stay in English or look wrong.";

        // Keys in Subtitles_Russian.json.
        public const string KeyGameVersion = "TWGS_Warning_GameVersion";
        public const string KeyCyrillicPlusOld = "TWGS_Warning_CyrillicPlusOld";

        /// <summary>The pages this mod registered, for the warning-screen patch.</summary>
        public static readonly OwnWarnings Warnings = new OwnWarnings();

        private static bool _ran;

        /// <summary>
        /// OWNER CHOICE (language Q7/Q8): in English mode the mod replaces nothing, so neither the game-version page nor
        /// the CyrillicPlus pages are shown (true). false: they are shown in English mode too (English texts).
        /// </summary>
        public static readonly bool SkipPagesInEnglishMode = true;

        /// <summary>Runs the checks, registers the warning pages and decides <see cref="ModState"/>.
        /// <paramref name="englishMode"/>: the player chose English (decision 9); the mod is then inactive whatever
        /// the checks find.</summary>
        public static void Run(bool englishMode)
        {
            if (_ran)
            {
                Logger.Error("DependencyCheck.Run was called twice; the second call is ignored.");
                return;
            }

            _ran = true;
            _englishMode = englishMode;

            if (englishMode && SkipPagesInEnglishMode)
            {
                ModState.Decide(false, "English mode is selected on the Language page");
                return;
            }

            CyrillicPlusState cyrillic = CyrillicPlusBridge.Initialize();
            switch (cyrillic)
            {
                case CyrillicPlusState.Missing:
                    AddPage(Warnings.Register(CyrillicPlusMissingEnglish, null));
                    break;
                case CyrillicPlusState.TooOld:
                    string english = string.Format(CyrillicPlusOldEnglish, CyrillicPlusBridge.FoundVersion);
                    AddPage(Warnings.Register(english, OldCyrillicPlusPageInRussian ? KeyCyrillicPlusOld : null, CyrillicPlusBridge.FoundVersion?.ToString() ?? "?"));
                    break;
            }

            if (!VersionCheck.CheckGameVersion(ExpectedGameVersion))
            {
                string english = string.Format(GameVersionEnglish, Application.version, ExpectedGameVersion);
                AddPage(Warnings.Register(english, KeyGameVersion, Application.version, ExpectedGameVersion));
            }

            bool missing = cyrillic == CyrillicPlusState.Missing;
            _cyrillicMissing = missing;
            if (englishMode) ModState.Decide(false, "English mode is selected on the Language page");
            else ModState.Decide(!missing, missing ? "CyrillicPlus is not installed or did not load" : string.Empty);
        }

        /// <summary>
        /// Q1 = false only: whether textures and sounds are still replaced while texts are not. Always false with the
        /// default, and never in English mode.
        /// </summary>
        public static bool ResourcesWithoutText => !InactiveWithoutCyrillicPlus && _cyrillicMissing && !_englishMode;

        private static bool _cyrillicMissing;
        private static bool _englishMode;

        private static void AddPage(string english)
        {
            MTM101BaldiDevAPI.AddWarningScreen(english, false);
            Logger.Info("Warning page added to the start-up screen: " + english.Replace("\n", " "));
        }
    }
}
