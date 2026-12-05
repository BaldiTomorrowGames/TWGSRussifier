using System;
using System.Collections.Generic;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Layout of the Rewired control mapper for Russian texts (step 12). Russian input and action names are longer than the
    /// English ones. In the game's layout "Стрелка Вверх", "Левая Кнопка Мыши", "Мышь По Горизонтали" wrap to two lines in
    /// the 72-unit grid cells at the game's smallest auto size (27.7 of 32) and the lower line touches the cell's dark
    /// bottom edge; long action names ("Использовать предмет", "Курсор вверх-вниз (стик)") shrink to 30.8 of 36; and
    /// "Выбрать контроллер" fills its 300-unit button edge to edge. Measured in step 12 (tools\mapfit.py): two cell lines
    /// fit inside a 72-unit cell's fill with a visible margin only at about size 27, so the rows are made taller and the
    /// controller buttons wider instead, and every text keeps the game's size.
    ///
    /// What the mod sets, once per grid build of a mapper (<see cref="MapperGridBuilds"/>), in Russian mode only (InputNamePatches applies it):
    /// - before the grid is built (ControlMapper.Initialize): the row height ControlMapper._inputRowHeight, the game's 80 ->
    ///   <see cref="RowHeight"/>; grid cells are the row minus the game's row padding (8), so 72 -> 88 units;
    /// - after it is built: grid cell texts are centred on their ink (TMP vertical geometry alignment, "Midline") with a
    ///   bottom margin of <see cref="CellBottomMargin"/> (the cell's dark bottom edge is thicker than its light top
    ///   edge), and the controller
    ///   buttons' grid cell width, the game's 300 -> <see cref="ButtonCellWidth"/>, with a side margin of
    ///   <see cref="ButtonTextMargin"/> on their texts; hyphenated words of action labels are kept on one line
    ///   (<see cref="KeepHyphenatedWordsWhole"/>);
    /// - whenever the mapper's theme styles a grid text (ThemeSettings.Apply, which sets the line spacing): the line
    ///   spacing of grid cell texts and action labels to <see cref="LineSpacing"/>. It acts between lines only, so
    ///   single-line texts are not moved by it.
    /// With the taller rows the game's own auto size gives every cell text and action label that is too wide for one line
    /// two lines at the full size (32 for cells, 36 for labels) instead of a smaller font; nothing else is shrunk.
    ///
    /// This class holds only the numbers and decisions (no Unity type), so it is unit-tested.
    /// </summary>
    internal static class MapperLayout
    {
        /// <summary>The row height of the game's mapper (0.14.7: every grid row and action label is 80 units tall).</summary>
        internal const int GameRowHeight = 80;

        /// <summary>
        /// Row height used for Russian texts. Two cell lines at the full size 32 with <see cref="LineSpacing"/> take about
        /// 89 px of ink at 2560x1440 (65 units); an 88-unit cell has about 107 px (79 units) of fill inside its edges.
        /// </summary>
        internal const int RowHeight = 96;

        /// <summary>
        /// Line spacing of grid cell texts and action labels (TMP lineSpacing; the mapper's theme sets 1). At -20 two lines
        /// of the cell font keep about 9 px (2560x1440) between the first line's descenders and the second line's capitals.
        /// </summary>
        internal const float LineSpacing = -20f;

        /// <summary>Bottom margin of grid cell texts, in canvas units: centres the ink on the cell's fill.</summary>
        internal const float CellBottomMargin = 3f;

        /// <summary>Cell width of the controller buttons' grid (Remove, Calibrate, Assign Controller) in the game.</summary>
        internal const float GameButtonCellWidth = 300f;

        /// <summary>
        /// Cell width used for Russian texts: "Выбрать контроллер" needs about 319 units at the buttons' size 30.9; 350 leaves
        /// about 15 units (21 px at 2560x1440) on each side, like the other buttons of the mapper.
        /// </summary>
        internal const float ButtonCellWidth = 350f;

        /// <summary>Side margin of the controller buttons' texts, in canvas units.</summary>
        internal const float ButtonTextMargin = 4f;

        /// <summary>
        /// The row height to use for a mapper whose own row height is <paramref name="current"/>: <see cref="RowHeight"/>
        /// for the game's known value, otherwise <paramref name="current"/> unchanged (another game build or another mod
        /// changed the mapper; the mod then leaves its layout alone).
        /// </summary>
        internal static int RowHeightFor(int current) => current == GameRowHeight ? RowHeight : current;

        /// <summary>
        /// The controller buttons' cell width for a grid whose cell width is <paramref name="current"/>:
        /// <see cref="ButtonCellWidth"/> for the game's known value (within 0.5 units), otherwise unchanged.
        /// </summary>
        internal static float ButtonCellWidthFor(float current) =>
            current > GameButtonCellWidth - 0.5f && current < GameButtonCellWidth + 0.5f ? ButtonCellWidth : current;

        /// <summary>
        /// True when the controller buttons' cell width is already <see cref="ButtonCellWidth"/> (within 0.5 units): the
        /// mod set it for an earlier grid of the same mapper (the buttons are not rebuilt with the grid), so it is not a
        /// foreign layout.
        /// </summary>
        internal static bool IsLaidOutButtonCellWidth(float current) =>
            current > ButtonCellWidth - 0.5f && current < ButtonCellWidth + 0.5f;

        /// <summary>
        /// An action label for the grid: every word that joins two letters with a hyphen ("вперёд-назад", "вверх-вниз") is
        /// wrapped in TMP's &lt;nobr&gt; tag, so that a two-line label breaks between words ("Ходьба / вперёд-назад") and
        /// never after the hyphen ("Ходьба вперёд- / назад"). A lone "-" or "+" (axis signs) is not a word of that kind.
        /// Texts that already contain '&lt;' are returned unchanged (no tags inside tags); null stays null.
        /// </summary>
        internal static string? KeepHyphenatedWordsWhole(string? label)
        {
            if (string.IsNullOrEmpty(label) || label!.IndexOf('<') >= 0 || label.IndexOf('-') < 0) return label;
            string[] words = label.Split(new[] { ' ' }, StringSplitOptions.None);
            bool changed = false;
            for (int i = 0; i < words.Length; i++)
            {
                if (JoinsLettersWithHyphen(words[i]))
                {
                    words[i] = "<nobr>" + words[i] + "</nobr>";
                    changed = true;
                }
            }

            return changed ? string.Join(" ", words) : label;
        }

        private static bool JoinsLettersWithHyphen(string word)
        {
            for (int i = 1; i < word.Length - 1; i++)
            {
                if (word[i] == '-' && char.IsLetter(word[i - 1]) && char.IsLetter(word[i + 1])) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Which mappers have their current input grid laid out for Russian texts, by the mapper's instance id. A mapper can
    /// build its grid more than once on the same instance: ControlMapper.Reset calls ClearCompletely (destroys the grid's
    /// columns and sets initialized = false) and then Initialize, which builds new columns under the same grid object.
    /// <see cref="GridBuildStarting"/> is called before every Initialize of a mapper that is not initialized, so the next
    /// <see cref="TryClaim"/> succeeds once for the new grid. No Unity type, so it is unit-tested.
    /// </summary>
    internal sealed class MapperGridBuilds
    {
        private readonly HashSet<int> laidOut = new HashSet<int>();

        /// <summary>The mapper is about to build a grid: an earlier grid of it (if any) is gone.</summary>
        public void GridBuildStarting(int mapperId)
        {
            laidOut.Remove(mapperId);
        }

        /// <summary>True once per grid build of the mapper: the caller lays that grid out.</summary>
        public bool TryClaim(int mapperId)
        {
            return laidOut.Add(mapperId);
        }
    }
}
