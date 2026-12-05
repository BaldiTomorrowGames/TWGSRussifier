using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The mod's BepInEx config (BepInEx\config\twgs.plus.russifier.cfg). Entries of 1.6.0:
    /// [General] Enable Textures, Enable Sounds, Verbose Logging (was "Enable Logging" up to 1.5.5; migrated by
    /// <see cref="ConfigMigration"/>); [Language] Game Language (bound by <see cref="LanguageGate"/>);
    /// [Development] Enable Dev Mode (Debug builds only). The update check has no entry (owner decision 3); the test
    /// harness turns it off with the environment variable TWGS_RUSSIFIER_UPDATE_CHECK=0.
    /// </summary>
    public static class ConfigManager
    {
        public const string GeneralSection = "General";

        /// <summary>The name of the verbose-log switch up to 1.5.5.</summary>
        public const string LegacyLoggingKey = "Enable Logging";
        public const string VerboseLoggingKey = "Verbose Logging";

        public static ConfigEntry<bool> EnableTextures { get; private set; } = null!;
        public static ConfigEntry<bool> EnableSounds { get; private set; } = null!;
        public static ConfigEntry<bool> VerboseLogging { get; private set; } = null!;
#if DEBUG
        public static ConfigEntry<bool> EnableDevMode { get; private set; } = null!;
#endif
        private static ManualLogSource _logger = null!;

        public static void Initialize(BaseUnityPlugin plugin, ManualLogSource logger)
        {
            _logger = logger;

            EnableTextures = plugin.Config.Bind(GeneralSection, "Enable Textures", true,
                "Replace the game's textures that carry English text (signs, chalkboards, menu pictures) with the mod's translated ones.");
            EnableSounds = plugin.Config.Bind(GeneralSection, "Enable Sounds", true,
                "Replace the game's voice lines and sounds with the mod's Russian ones.");
            VerboseLogging = ConfigMigration.BindRenamedBool(plugin.Config, GeneralSection, VerboseLoggingKey, LegacyLoggingKey, false,
                "Write detailed (info and debug) messages to the BepInEx log, for example the texture and sound report. " +
                "Warnings and errors are always written.", out string? migrationNote);
#if DEBUG
            EnableDevMode = plugin.Config.Bind("Development", "Enable Dev Mode", false, "Enable development mode (scans and exports new posters). DISABLE FOR RELEASE!");
#endif

            if (migrationNote != null) _logger.LogInfo(migrationNote);
            _logger.LogInfo("Config loaded successfully.");
        }

        public static bool AreTexturesEnabled()
        {
            return EnableTextures.Value;
        }

        public static bool AreSoundsEnabled()
        {
            return EnableSounds.Value;
        }

        public static bool IsLoggingEnabled()
        {
            return VerboseLogging.Value;
        }

        public static bool IsDevModeEnabled()
        {
#if DEBUG
            return EnableDevMode.Value;
#else
            return false;
#endif
        }
    }
}
