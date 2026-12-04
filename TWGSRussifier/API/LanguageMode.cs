using System;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The language the whole game runs in for one session (decision 9). Russian: the mod translates everything.
    /// English: the mod replaces nothing; only its options page and its main-menu button remain.
    /// </summary>
    public enum GameLanguageMode
    {
        Russian,
        English,
    }

    /// <summary>
    /// Reads and writes the config value of <see cref="GameLanguageMode"/>. No Unity, BepInEx or Harmony types here,
    /// so the unit tests link this file directly.
    /// </summary>
    public static class LanguageModeParser
    {
        /// <summary>The mode used when the config has no value or a value that cannot be read.</summary>
        public const GameLanguageMode Default = GameLanguageMode.Russian;

        /// <summary>The words written to the config file.</summary>
        public const string RussianValue = "Russian";
        public const string EnglishValue = "English";

        /// <summary>
        /// Reads a config value. Accepted, ignoring case and surrounding white space: Russian, English, ru, en,
        /// Русский. Anything else (empty, a typo, a damaged file) gives <see cref="Default"/> and a problem text
        /// for the log; a recognised value gives a null problem.
        /// </summary>
        public static GameLanguageMode Parse(string? raw, out string? problem)
        {
            problem = null;
            if (raw == null)
            {
                problem = "the language setting is missing; Russian is used.";
                return Default;
            }

            string value = raw.Trim();
            if (value.Length == 0)
            {
                problem = "the language setting is empty; Russian is used.";
                return Default;
            }

            if (Matches(value, RussianValue) || Matches(value, "ru") || Matches(value, "Русский"))
            {
                return GameLanguageMode.Russian;
            }

            if (Matches(value, EnglishValue) || Matches(value, "en"))
            {
                return GameLanguageMode.English;
            }

            problem = $"the language setting '{Shorten(value)}' is not '{RussianValue}' or '{EnglishValue}'; Russian is used.";
            return Default;
        }

        /// <summary>The config word for a mode. An undefined enum value is written as the default.</summary>
        public static string ToConfigValue(GameLanguageMode mode)
        {
            return mode == GameLanguageMode.English ? EnglishValue : RussianValue;
        }

        /// <summary>The other of the two modes (the page's selector has exactly two states).</summary>
        public static GameLanguageMode Other(GameLanguageMode mode)
        {
            return mode == GameLanguageMode.English ? GameLanguageMode.Russian : GameLanguageMode.English;
        }

        private static bool Matches(string value, string expected)
        {
            return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
        }

        // A damaged file can hold anything; the log gets at most 40 characters of it.
        private static string Shorten(string value)
        {
            return value.Length <= 40 ? value : value.Substring(0, 40) + "...";
        }
    }
}
