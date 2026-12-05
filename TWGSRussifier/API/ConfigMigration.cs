using BepInEx.Configuration;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Renamed config entries: carries the value a player set under the old name over to the new name, then removes the
    /// old line from the file.
    ///
    /// BepInEx 5 keeps an entry it does not know as an "orphan" (ConfigFile.OrphanedEntries is private in 5.4.22 and
    /// 5.4.23) and writes it back on every save, so without this the old line would stay in the file forever and its
    /// value would be ignored. Only the public API is used: binding the old definition as a string adopts the orphan's
    /// raw text (a sentinel default tells "absent" from a real value), and <see cref="ConfigFile.Remove"/> plus
    /// <see cref="ConfigFile.Save"/> drop it from the file.
    /// </summary>
    internal static class ConfigMigration
    {
        // Never a valid bool text, so it cannot be mistaken for a value written by a player.
        private const string Absent = "<absent>";

        /// <summary>
        /// Binds <paramref name="newKey"/> in <paramref name="section"/>. If the file still has <paramref name="oldKey"/>
        /// in the same section with a valid bool, that value wins (it is the value the player last edited: either before
        /// the rename, or with an older mod version that did not know the new name) and the old line is removed.
        /// <paramref name="note"/> describes what happened, for the log; null when there was nothing to migrate.
        /// </summary>
        public static ConfigEntry<bool> BindRenamedBool(ConfigFile config, string section, string newKey, string oldKey, bool defaultValue, string description, out string? note)
        {
            note = null;
            bool saveOnSet = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                ConfigEntry<string> old = config.Bind(section, oldKey, Absent, "Obsolete: renamed to \"" + newKey + "\".");
                string raw = old.Value == null ? Absent : old.Value.Trim();
                config.Remove(old.Definition);

                ConfigEntry<bool> entry = config.Bind(section, newKey, defaultValue, description);
                if (raw != Absent)
                {
                    if (bool.TryParse(raw, out bool value))
                    {
                        entry.Value = value;
                        note = $"Config: \"{section}.{oldKey}\" = {raw} was moved to \"{section}.{newKey}\".";
                    }
                    else
                    {
                        note = $"Config: \"{section}.{oldKey}\" had the value '{raw}', which is not true or false; it was removed and \"{newKey}\" keeps {entry.Value}.";
                    }
                }

                // Writes the new entry (and drops the old line) even when nothing was migrated, as Bind would have done.
                config.Save();
                return entry;
            }
            finally
            {
                config.SaveOnConfigSet = saveOnSet;
            }
        }
    }
}
