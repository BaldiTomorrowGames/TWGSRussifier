namespace TWGSRussifier.API
{
    /// <summary>
    /// The mod's own pages on the start-up warning screen. The warning-screen patch translates the pages registered
    /// here (<see cref="OwnWarnings"/>).
    /// Stage 7 holds only the registry, so that the warning-screen patch builds on its own; the start-up checks
    /// (CyrillicPlus, game version) and the pages they add arrive in stage 8.
    /// </summary>
    internal static class DependencyCheck
    {
        /// <summary>The pages this mod registered, for the warning-screen patch.</summary>
        public static readonly OwnWarnings Warnings = new OwnWarnings();
    }
}
