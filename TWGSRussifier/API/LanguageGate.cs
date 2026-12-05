using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using MTM101BaldAPI.AssetTools;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The one place that decides the session's language (decision 9). The mode is read from the BepInEx config once,
    /// in the plugin's Awake, and never changes while the game runs: the options page only writes the config, and the
    /// new value applies after a restart. Every service asks <see cref="IsRussian"/>; nothing else reads the setting.
    /// </summary>
    internal static class LanguageGate
    {
        private const string Section = "Language";
        private const string Key = "Game Language";
        private const string Description =
            "Language of the whole game: Russian (the mod translates texts, textures, sounds and posters) or English " +
            "(the mod replaces nothing; only its options page and its main-menu button remain). " +
            "Changed on the mod's page in the options menu; applies after a restart of the game.";

        private static ConfigEntry<string>? _entry;
        private static bool _decided;
        private static readonly HashSet<string> _warnedMissingKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The mode of this session. Fixed in <see cref="Initialize"/>.</summary>
        public static GameLanguageMode Current { get; private set; } = LanguageModeParser.Default;

        public static bool IsRussian => Current == GameLanguageMode.Russian;
        public static bool IsEnglish => Current == GameLanguageMode.English;

        /// <summary>The mode stored in the config now (what the next start will use).</summary>
        public static GameLanguageMode Saved
        {
            get
            {
                if (_entry == null) return Current;
                return LanguageModeParser.Parse(_entry.Value, out _);
            }
        }

        /// <summary>Binds the setting and fixes <see cref="Current"/>. Called once from the plugin's Awake.</summary>
        public static void Initialize(ConfigFile config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (_decided)
            {
                Logger.Error("The language mode was initialized twice; the second call is ignored.");
                return;
            }

            _entry = config.Bind(Section, Key, LanguageModeParser.RussianValue, Description);
            Current = LanguageModeParser.Parse(_entry.Value, out string? problem);
            _decided = true;

            if (problem != null)
            {
                // The file is left as it is; the page writes a clean value as soon as the player changes the language.
                Logger.Warning($"Config [{Section}] {Key}: {problem}");
            }
            Logger.ForceInfo($"Game language for this session: {Current}.");
        }

        /// <summary>Stores the language for the next start. The running session keeps <see cref="Current"/>.</summary>
        public static void Save(GameLanguageMode mode)
        {
            if (_entry == null)
            {
                Logger.Error("The language could not be saved: the config setting is not bound.");
                return;
            }

            string value = LanguageModeParser.ToConfigValue(mode);
            if (_entry.Value == value) return;

            // ConfigFile.SaveOnConfigSet is on by default, so this writes the file at once.
            _entry.Value = value;
            Logger.Info($"Game language for the next start: {mode} (this session stays {Current}).");
        }

        /// <summary>The mod's Russian text folder under the mod's data folder.</summary>
        public static string RussianFolder(string modPath)
        {
            return Path.Combine(Path.Combine(modPath, "Language"), "Russian");
        }

        /// <summary>
        /// Queues the mod's texts with the Dev API (only when <paramref name="loadRussian"/>: Russian mode with the mod
        /// active) and the English fallback of the page (always).
        /// The Russian folder is queued for every game language, so the table is Russian whatever the subtitle
        /// language saved in the player file (1.5.5 queued it for English only).
        /// Returns true when the Russian folder was queued.
        /// </summary>
        public static bool RegisterLocalization(string modPath, bool loadRussian)
        {
            bool queued = false;
            if (loadRussian)
            {
                string langPath = RussianFolder(modPath);
                if (Directory.Exists(langPath))
                {
                    Logger.Info($"Loading the localization folder {langPath}");
                    foreach (Language language in (Language[])Enum.GetValues(typeof(Language)))
                    {
                        AssetLoader.LoadLocalizationFolder(langPath, language);
                    }
                    queued = true;
                }
                else
                {
                    // Only the texts depend on this folder: the Russian patch set is already applied, and the mod's
                    // textures, sounds and poster layouts are still loaded from the rest of the data folder.
                    Logger.Error($"Localization folder not found: {langPath}. The texts stay English; the mod's textures, " +
                                 "sounds and poster layouts are still applied. Reinstall the mod's data folder " +
                                 "(BALDI_Data\\StreamingAssets\\Modded\\twgs.plus.russifier) from the release archive.");
                }
            }

            _russianQueued = queued;
            // Runs after the queued files on every table load (AssetLoader.LoadAllQueuedLocalization), so it sees
            // which keys the Russian file provided.
            AssetLoader.LocalizationFromFunction(SupplementTable);
            return queued;
        }

        private static bool _russianQueued;

        private static Dictionary<string, string> SupplementTable(Language language)
        {
            Dictionary<string, string> missing = LanguageTexts.MissingEntries(GameText.HasKey);

            if (_russianQueued)
            {
                foreach (string key in LanguageTexts.PageKeys)
                {
                    if (missing.ContainsKey(key) && _warnedMissingKeys.Add(key))
                    {
                        Logger.Warning($"Key {key} is missing from the Russian text file; the language page shows its English text.");
                    }
                }
            }
            return missing;
        }
    }
}
