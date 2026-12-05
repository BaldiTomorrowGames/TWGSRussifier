namespace TWGSRussifier.API
{
    /// <summary>
    /// The game's placeholder rows of the field-trip score tables (step 18, Unity-free part).
    ///
    /// HighScoreManager.SetDefaultsTrips fills every trip table with the name "Baldi" and the score 0, and that is what a
    /// fresh or reset save shows. A player's row is written only by HighScoreManager.AddTripScore, and every field trip
    /// calls it with greaterWins = true (MinigameBase.SetScore), which takes a place only with a score greater than the
    /// row it replaces: so a player's row always has a score of at least 1, and a row with the name "Baldi" and the score
    /// 0 is always the game's placeholder. A player who named the save "Baldi" keeps that name next to a real score.
    /// </summary>
    internal static class HighScorePlaceholder
    {
        /// <summary>The name HighScoreManager.SetDefaultsTrips writes (decomp 0.14.7).</summary>
        public const string GameDefaultName = "Baldi";

        /// <summary>The score HighScoreManager.SetDefaultsTrips writes.</summary>
        public const int GameDefaultScore = 0;

        /// <summary>The key of the name shown instead, in Russian mode.</summary>
        public const string DisplayNameKey = "TWGS_HighScore_DefaultName";

        public static bool IsGamePlaceholder(string? name, int score)
        {
            return score == GameDefaultScore && string.Equals(name, GameDefaultName, System.StringComparison.Ordinal);
        }
    }
}
