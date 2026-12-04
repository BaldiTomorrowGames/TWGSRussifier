using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Reads the game's localization table (into which the Dev API merges Subtitles_Russian.json) for texts that the
    /// mod writes from code. A key that is not in the table gives null, so callers keep the game's own text instead of
    /// showing a raw key. Nothing is translated while the mod is inactive (<see cref="ModState"/>).
    /// A missing key is what GetLocalizedText returns unchanged (LocalizationManager.cs:55-63). Before
    /// LocalizationManager.Start has loaded a file its dictionary is null and GetLocalizedText would throw (:57-58);
    /// that case is reported as "missing" too.
    /// </summary>
    internal static class GameText
    {
        private const string DictionaryField = "localizedText";

        // Resolved on first use, not in a static initializer: a renamed game field must not make this type unusable.
        private static AccessTools.FieldRef<LocalizationManager, Dictionary<string, string>>? _localizedText;
        private static bool _fieldResolved;

        /// <summary>The translation of <paramref name="key"/>, or null (mod inactive, no LocalizationManager or no file
        /// loaded yet, or the key is not in the table).</summary>
        public static string? TryGet(string key)
        {
            if (!ModState.RussianTextActive || string.IsNullOrEmpty(key)) return null;

            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (manager == null || !IsLoaded(manager)) return null;

            string value = manager.GetLocalizedText(key);
            return string.IsNullOrEmpty(value) || value == key ? null : value;
        }

        /// <summary>Lookup form for delegates: true and the translation, or false and the key itself.</summary>
        public static bool TryGet(string key, out string value)
        {
            string? found = TryGet(key);
            value = found ?? key;
            return found != null;
        }

        /// <summary>The translation of <paramref name="key"/>, or <paramref name="english"/> when there is none.</summary>
        public static string Get(string key, string english)
        {
            return TryGet(key) ?? english;
        }

        /// <summary>
        /// True when the game's table holds <paramref name="key"/> now, whatever the mod's state. For code that runs
        /// while the table is being built (the Dev API's LocalizationFromFunction callbacks) and must see what the
        /// queued files provided. False when no table is loaded or the game field cannot be read.
        /// </summary>
        public static bool HasKey(string key)
        {
            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (manager == null || string.IsNullOrEmpty(key)) return false;
            IsLoaded(manager);
            Dictionary<string, string>? table = _localizedText != null ? _localizedText(manager) : null;
            return table != null && table.ContainsKey(key);
        }

        private static bool IsLoaded(LocalizationManager manager)
        {
            if (!_fieldResolved)
            {
                _fieldResolved = true;
                FieldInfo? field = AccessTools.DeclaredField(typeof(LocalizationManager), DictionaryField);
                if (field != null && field.FieldType == typeof(Dictionary<string, string>))
                {
                    _localizedText = AccessTools.FieldRefAccess<LocalizationManager, Dictionary<string, string>>(field);
                }
                else
                {
                    Logger.Warning($"LocalizationManager.{DictionaryField} was not found; texts written by the mod are looked up without the loaded-table check.");
                }
            }

            // Without the field (another game build) the lookup is attempted as before.
            return _localizedText == null || _localizedText(manager) != null;
        }
    }
}
