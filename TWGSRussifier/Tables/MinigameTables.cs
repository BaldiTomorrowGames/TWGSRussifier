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

        /// <summary>
        /// Every field trip (Picnic Panic, Campfire Frenzy and their tutorials): the start button of the title board.
        /// The game keys it with But_Start, which the endless map overview and the elevator button share; there the
        /// "!" already stands apart from the last letter. On the boards' smooth font it touches the letter, so the
        /// board gets its own key with a 1 px gap before the "!" (owner's choice of 2026-12-05, like the tip posters),
        /// and the other screens keep But_Start as it is.
        /// </summary>
        public static readonly BindingTable Title = new BindingTable("minigame-title",
            new BindingEntry("GameCanvas/Overlay/Title/Start") { Key = "TWGS_Minigame_Start" })
        {
            // Applied before MinigameBase.Initialize, whose FadeIn draws the board at once (step 18): the text is written
            // at bind time as well, not only when the localizer starts.
            TranslateAtBind = true
        };

        /// <summary>
        /// Picnic Panic and Campfire Frenzy: the perfect-bonus line on the results board (MinigameBase.AwardPerfectBonus,
        /// key Mgm_Base_Perfect, "ИДЕАЛЬНАЯ ИГРА! +250 ОТМ"; 250 is the prefabs' perfectBonus in 0.14.7). The line fills its
        /// 340-unit box, and centred at the game's position (0, -76) its last letter touches the dark inner edge of the
        /// board's right frame (steps 11 and 12, 960x720: 8 px of dark gap on the left, 0 px on the right). The box is
        /// moved 2 units to the left, which gives equal gaps of about 4 px (owner's choice, 2026-12-04). Applied when the
        /// bonus is awarded, so the win and lose lines that the game writes into the same box keep the game's position.
        /// The move is relative and only from the game's known position: a box found elsewhere (game update, another mod)
        /// is left alone with one warning.
        /// </summary>
        public static readonly BindingTable PerfectBonus = new BindingTable("perfect-bonus",
            new BindingEntry("ResultsCanvas/ChalkBoard/PerfectBonus")
            {
                KnownAnchoredPosition = new Vector2(0f, -76f),
                AnchoredShift = new Vector2(-2f, 0f)
            });
    }
}
