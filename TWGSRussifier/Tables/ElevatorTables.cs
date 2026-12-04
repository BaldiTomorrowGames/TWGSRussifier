using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The elevator screen (<c>ElevatorScreen</c> prefab): the results board (<c>ElevatorTransission/BigScreen</c>) and
    /// the level-generator error text. Paths are relative to the ElevatorScreen object. Applied once per ElevatorScreen
    /// instance by <see cref="TWGSRussifier.Patches.BindingHooks"/>.
    ///
    /// None of these texts is written by the game's code (decomp ElevatorScreen.Results only switches the labels on and
    /// off and writes the separate value texts), so they are baked prefab text with no game key; the mod's keys are
    /// attached through the game's own TextLocalizer. Not in this table: the button label (key But_Start, rewritten by
    /// the game's code with "Menu"/"Continue"), the skip button (But_Skip) and the store confirmation (Men_Store*): they
    /// carry the game's own keys.
    /// </summary>
    internal static class ElevatorTables
    {
        private const string Board = "ElevatorTransission/BigScreen/";

        // The number baked into the prefab's bonus texts ("+100 YTPs"). The game never writes these two texts and never
        // switches them on in 0.14.7 (ElevatorScreen.Results only switches them off), so the prefab's number is the only
        // value there is.
        private const int BakedBonusValue = 100;

        public static readonly BindingTable Elevator = new BindingTable("elevator",
            // Labels of the results board; the longer Russian labels get wider boxes and the board is re-spaced.
            new BindingEntry(Board + "ResultsText") { Key = "TWGS_Elevator_ResultsText", AnchoredPosition = new Vector2(-64f, 104f), SizeDelta = new Vector2(137.01f, 33.45f) },
            new BindingEntry(Board + "TimeText") { Key = "TWGS_Elevator_TimeText" },
            new BindingEntry(Board + "YTPText") { Key = "TWGS_Elevator_YTPText", AnchoredPosition = new Vector2(50f, 74.5f), SizeDelta = new Vector2(202f, 30f) },
            new BindingEntry(Board + "TotalText") { Key = "TWGS_Elevator_TotalText", AnchoredPosition = new Vector2(52f, -30.5f), SizeDelta = new Vector2(202f, 30f) },
            new BindingEntry(Board + "StickerText") { Key = "TWGS_Elevator_StickerBonuses", AnchoredPosition = new Vector2(52f, 4.5f), SizeDelta = new Vector2(213f, 30f) },
            new BindingEntry(Board + "MultiplierText") { Key = "TWGS_Elevator_MultiplierText", AnchoredPosition = new Vector2(50f, 39.5f) },
            new BindingEntry(Board + "TimeBonusText") { Key = "TWGS_Elevator_TimeBonusText", AnchoredPosition = new Vector2(90f, -65f), SizeDelta = new Vector2(94f, 30f) },
            new BindingEntry(Board + "GradeBonusText") { Key = "TWGS_Elevator_GradeBonusText", AnchoredPosition = new Vector2(80f, -31f), SizeDelta = new Vector2(103f, 30f) },

            // Bonus values: the key's text is a format ("+{0} ОТМ"), the number is the argument.
            new BindingEntry(Board + "TimeBonusValue") { Key = "TWGS_Elevator_TimeBonusValue", FormatArgs = new object[] { BakedBonusValue }, AnchoredPosition = new Vector2(105f, -79f) },
            new BindingEntry(Board + "GradeBonusValue") { Key = "TWGS_Elevator_GradeBonusValue", FormatArgs = new object[] { BakedBonusValue }, AnchoredPosition = new Vector2(105f, -45f) },

            // Value texts (written by the game's code): moved next to their re-spaced labels.
            new BindingEntry(Board + "YTPValue") { AnchoredPosition = new Vector2(58f, 74.5f) },
            new BindingEntry(Board + "TotalValue") { AnchoredPosition = new Vector2(60f, -30.5f) },
            new BindingEntry(Board + "StickerValue") { AnchoredPosition = new Vector2(60f, 4.5f) },
            new BindingEntry(Board + "MultiplierValue") { AnchoredPosition = new Vector2(55f, 39.5f) },

            // Shown only when the level generator fails (ElevatorScreen.Update switches it on).
            new BindingEntry("ElevatorTransission/Error") { Key = "TWGS_GeneratorError_Text" });
    }
}
