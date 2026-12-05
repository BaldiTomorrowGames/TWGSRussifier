using System;
using System.Collections.Generic;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Texts of the language page.
    /// Russian texts are translator data: they live in Subtitles_Russian.json under the keys below.
    /// English texts live here, because in English mode the mod loads no data file and the game's table has no TWGS
    /// keys; <see cref="MissingEntries"/> adds them to the table (through the Dev API's LocalizationFromFunction)
    /// for every key the table lacks, so the same keys work in both modes and a key missing from the Russian file
    /// shows English instead of the raw key.
    /// No Unity types here, so the unit tests link this file directly.
    /// </summary>
    public static class LanguageTexts
    {
        // ---- Keys of the language page (Russian values: review\out\prep-language-values.json) ----

        /// <summary>The page's name in the options menu header (OptionsMenu.ChangeCategory localizes it).</summary>
        public const string KeyPage = "TWGS_Lang_Page";
        /// <summary>The short description above the selector.</summary>
        public const string KeyDescription = "TWGS_Lang_Description";
        /// <summary>The caption of the selector.</summary>
        public const string KeyLabel = "TWGS_Lang_Label";
        /// <summary>The note shown only after the selected language differs from the running one.</summary>
        public const string KeyRestartNote = "TWGS_Lang_RestartNote";

        // The mod's main-menu button and its links keep their English texts in one place, UI/ModInfoTable (its
        // fallbacks are shown whenever a TWGS_Menu_* key is not in the table, so English mode needs nothing here).

        // ---- OWNER CHOICE: the names in the selector. Each language is named in itself, in both modes. ----

        public const string RussianName = "Русский";
        public const string EnglishName = "English";

        /// <summary>
        /// OWNER CHOICE (2026-12-04): the name of Russian when the game cannot draw Cyrillic (CyrillicPlus missing): the
        /// game's fonts would draw <see cref="RussianName"/> blank.
        /// </summary>
        public const string RussianNameWithoutCyrillic = "Russian";

        /// <summary>
        /// OWNER CHOICE: English texts (English mode; and the fallback for a key missing from the Russian file).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { KeyPage, "Language" },
            { KeyDescription, "Russian - the game translated by TWGSRussifier.\nEnglish - the original game, nothing replaced." },
            { KeyLabel, "Game language" },
            { KeyRestartNote, "The new language applies after you restart the game." },
        };

        /// <summary>The keys of the language page; Russian mode warns once for each of them missing from the file.</summary>
        public static readonly string[] PageKeys = { KeyPage, KeyDescription, KeyLabel, KeyRestartNote };

        /// <summary>The name shown in the selector for a mode.</summary>
        public static string NameOf(GameLanguageMode mode)
        {
            return NameOf(mode, cyrillicDrawable: true);
        }

        /// <summary>
        /// The name shown in the selector for a mode; <paramref name="cyrillicDrawable"/> false (no CyrillicPlus, so the
        /// fonts have no Cyrillic glyphs) names Russian in Latin letters.
        /// </summary>
        public static string NameOf(GameLanguageMode mode, bool cyrillicDrawable)
        {
            if (mode == GameLanguageMode.English) return EnglishName;
            return cyrillicDrawable ? RussianName : RussianNameWithoutCyrillic;
        }

        /// <summary>
        /// The English entries whose key the table does not have yet (<paramref name="hasKey"/> asks the table).
        /// Existing keys are never returned, so the Russian file always wins in Russian mode and nothing of the
        /// game's own table is overwritten.
        /// </summary>
        public static Dictionary<string, string> MissingEntries(Func<string, bool> hasKey)
        {
            if (hasKey == null) throw new ArgumentNullException(nameof(hasKey));

            var missing = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in English)
            {
                if (!hasKey(entry.Key))
                {
                    missing[entry.Key] = entry.Value;
                }
            }
            return missing;
        }
    }
}
