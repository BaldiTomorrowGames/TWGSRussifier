using UnityEngine;

namespace TWGSRussifier.API
{
    public static class VersionCheck
    {
        /// <summary>
        /// Compares the running game's version with the one the mod was made for. The mod keeps working on any
        /// version (owner's decision 4); a mismatch is written to the log as a warning.
        /// </summary>
        public static bool CheckGameVersion(string expectedVersion)
        {
            if (Application.version == expectedVersion)
            {
                Logger.Info($"Game version {Application.version} matches the version the mod was made for.");
                return true;
            }

            Logger.Warning($"Game version mismatch: the game is {Application.version}, the mod was made for {expectedVersion}. " +
                           "The mod keeps working, but texts, textures, sounds or posters that changed in this version " +
                           "may stay untranslated or look wrong.");
            return false;
        }
    }
}
