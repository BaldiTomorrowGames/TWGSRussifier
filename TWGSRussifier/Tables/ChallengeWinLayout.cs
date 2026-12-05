namespace TWGSRussifier.Tables
{
    /// <summary>
    /// Layout numbers of the challenge win text in Russian mode (no Unity types, unit-tested; used by
    /// <see cref="EndScreenTables.ChallengeWin"/>). The Russian text (TWGS_ChallengeWin_Text) takes four lines where the
    /// English one takes three, and at the game's position its last line lies on Baldi's head (step 16, part C: 27 px at
    /// 960x720). The owner chose variant 5 on 2026-12-05: the same words, the text box moved 20 units up from the game's
    /// (0, 128) and the line spacing set to -10 (the prefab's is 0). Measured with these values in step 16: text rows
    /// 28..222 of 720 at 4:3, 27 px above the head, top line inside the screen.
    ///
    /// The three challenges (Grapple, Speedy, Stealthy) each have their own ChallengeWin object with the same layout; a
    /// replayed challenge is a new instance, so the move is applied to each showing from the game's position.
    /// </summary>
    internal static class ChallengeWinLayout
    {
        /// <summary>The game's anchoredPosition of <c>ChallengeWin/Canvas/Text (TMP)</c> in 0.14.7.</summary>
        internal const float KnownX = 0f;
        internal const float KnownY = 128f;

        /// <summary>Relative move (up) from the known position.</summary>
        internal const float ShiftX = 0f;
        internal const float ShiftY = 20f;

        /// <summary>Line spacing set as a fixed value (TMP lineSpacing; not added to the game's value).</summary>
        internal const float LineSpacing = -10f;
    }
}
