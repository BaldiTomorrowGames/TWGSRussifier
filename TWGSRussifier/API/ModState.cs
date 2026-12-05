namespace TWGSRussifier.API
{
    /// <summary>
    /// Whether the mod shows Russian text in this session. Decided once in the plugin's Awake (see
    /// <see cref="DependencyCheck"/>) and never changed while the game runs.
    /// Reasons to stay inactive: a missing CyrillicPlus (owner's decision 2, stage 8) and, from stage 9, the English
    /// mode of the language switch (decision 9). Every patch asks this one property.
    /// </summary>
    internal static class ModState
    {
        private static bool _decided;

        /// <summary>True: Russian texts, textures, sounds and posters are applied. Defaults to true until decided.</summary>
        public static bool RussianTextActive { get; private set; } = true;

        /// <summary>Why the mod is inactive (English, for the log), or empty when it is active.</summary>
        public static string InactiveReason { get; private set; } = string.Empty;

        /// <summary>Called once from the plugin's Awake. A second call is an error and is ignored.</summary>
        public static void Decide(bool russianTextActive, string inactiveReason)
        {
            if (_decided)
            {
                Logger.Error("ModState.Decide was called twice; the second call is ignored.");
                return;
            }

            _decided = true;
            RussianTextActive = russianTextActive;
            InactiveReason = russianTextActive ? string.Empty : inactiveReason;
        }
    }
}
