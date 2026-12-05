using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The endless-mode score screen of every <c>EndlessGameManager</c> (the game has two prefabs, EndlessGameManager and
    /// Medium_EndlessGameManager, with the same <c>Score</c> canvas; the table is applied by type, not by prefab name).
    /// Paths are relative to the manager object. Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/> right before
    /// the game shows the screen (EndlessGameManager.RestartLevel).
    ///
    /// "Text" and "Congrats" are baked prefab text with no game key. The game writes only the separate number texts
    /// (<c>Score/Score</c> and <c>Score/Rank</c>); the Russian sentence puts the rank in the middle ("Твой рекорд на N
    /// месте!"), so the rank number is moved onto the placeholder of the sentence: first to this fixed position (used
    /// as it is when the placeholder cannot be measured), then, after the game has written the rank, onto the
    /// placeholder's measured position by <see cref="EndlessRankLayout"/> (postfix of the same method).
    /// </summary>
    internal static class EndlessTables
    {
        public static readonly BindingTable Score = new BindingTable("endless-score",
            new BindingEntry("Score/Text") { Key = "TWGS_Endless_Text" },
            new BindingEntry("Score/Congrats") { Key = "TWGS_Endless_Score" },
            new BindingEntry("Score/Rank") { AnchoredPosition = new Vector2(-21f, -14f) });
    }
}
