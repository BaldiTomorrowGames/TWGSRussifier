using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// Screens that end a game: the tutorial's results screen, the fake error screen of the ending and the challenge
    /// win screen. Each text is baked prefab text with no game key; the game never writes it from code, so the game's own
    /// TextLocalizer with the mod's key is enough. Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/>.
    /// </summary>
    internal static class EndScreenTables
    {
        /// <summary>Root: the TutorialGameManager object. <c>DefaultCanvas</c> is its results screen (shown by
        /// TutorialGameManager.LoadNextLevel).</summary>
        public static readonly BindingTable Tutorial = new BindingTable("tutorial-end",
            new BindingEntry("DefaultCanvas/Text") { Key = "TWGS_Tutorial_DefaultCanvas" });

        /// <summary>Root: the PlaceholderWinManager object. <c>EndingError</c> is switched on by the manager's FreakOut
        /// coroutine 25-37 s into the ending.</summary>
        public static readonly BindingTable EndingError = new BindingTable("ending-error",
            new BindingEntry("EndingError/Text (TMP)") { Key = "TWGS_EndingError_Text" });

        /// <summary>Root: the ChallengeWin object (a child of each challenge manager). ChallengeWin.Start switches its
        /// background canvas on. The text box is moved up and its lines set closer so that the four Russian lines clear
        /// Baldi's head (<see cref="ChallengeWinLayout"/>); the move is relative and only from the game's known position.</summary>
        public static readonly BindingTable ChallengeWin = new BindingTable("challenge-win",
            new BindingEntry("Canvas/Text (TMP)")
            {
                Key = "TWGS_ChallengeWin_Text",
                KnownAnchoredPosition = new Vector2(ChallengeWinLayout.KnownX, ChallengeWinLayout.KnownY),
                AnchoredShift = new Vector2(ChallengeWinLayout.ShiftX, ChallengeWinLayout.ShiftY),
                LineSpacing = ChallengeWinLayout.LineSpacing
            });
    }
}
