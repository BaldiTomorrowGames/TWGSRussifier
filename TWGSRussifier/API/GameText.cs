namespace TWGSRussifier.API
{
    /// <summary>
    /// Reads the game's localization table (into which the Dev API merges Subtitles_Russian.json) for texts that the
    /// mod writes from code. A key that is not in the table gives null, so callers keep the game's own text instead of
    /// showing a raw key. Nothing is translated while the mod is inactive (<see cref="ModState"/>).
    /// </summary>
    internal static class GameText
    {
        /// <summary>The translation of <paramref name="key"/>, or null (mod inactive, no LocalizationManager yet, or the
        /// key is not in the table: LocalizationManager.GetLocalizedText returns the key itself then).</summary>
        public static string? TryGet(string key)
        {
            if (!ModState.RussianTextActive || string.IsNullOrEmpty(key)) return null;

            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (manager == null) return null;

            string value = manager.GetLocalizedText(key);
            return value == key ? null : value;
        }

        /// <summary>The translation of <paramref name="key"/>, or <paramref name="english"/> when there is none.</summary>
        public static string Get(string key, string english)
        {
            return TryGet(key) ?? english;
        }
    }
}
