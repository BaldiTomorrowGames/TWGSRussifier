using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// Field-trip minigames. Paths are relative to the MinigameBase object (the minigame prefab instance).
    /// Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/>.
    /// </summary>
    internal static class MinigameTables
    {
        /// <summary>
        /// Picnic Panic: the score indicator over a clicked plate. The game writes it from code (MinigameHUD.IndicateText,
        /// keys Mgm_GoodIndicator / Mgm_BadIndicator, or "+N"); the Russian words are longer than the 64 px box, so the
        /// box is widened and the text auto-sizes (the values of 1.5.5).
        /// </summary>
        public static readonly BindingTable PicnicPanic = new BindingTable("picnic-panic",
            new BindingEntry("GameCanvas/Game/MinigameHUD/ScoreIndicatorBase/ScoreIndicator")
            {
                SizeDelta = new Vector2(103f, 32f),
                AutoSizeMin = 8f,
                AutoSizeMax = 32f
            });
    }
}
