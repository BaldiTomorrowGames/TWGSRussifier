using System;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Fit of the jump-rope hint (Jumprope/TextCanvas/Instructions: 460x64, COMIC_24_Pro size 24, no auto size, wrap on,
    /// overflow Overflow; stage-0 probe P8). Two lines fit the 64 px height; a third line (88 px) runs out of the box.
    /// "Нажми Левую Кнопку Мыши для прыжка!" is about 480-490 px wide at size 24, so it wraps to a third line.
    ///
    /// This class holds only the decision (no Unity type), so it is unit-tested; InputNamePatches.JumpropeStartPostfix applies it.
    /// </summary>
    internal static class JumpropeHintLayout
    {
        /// <summary>What the mod does when the hint's longest line is wider than its box.</summary>
        internal enum Policy
        {
            /// <summary>Leave the game's layout (the line wraps to a third line and overflows the 64 px box).</summary>
            Keep,

            /// <summary>Widen the box symmetrically up to the canvas width minus margins; if that is not enough, wrap.</summary>
            Widen,

            /// <summary>Widen as above; if that is not enough, shrink the font, never below <see cref="MinFontSize"/>.</summary>
            WidenThenShrink,

            /// <summary>Keep the width and shrink the font (TMP auto size), never below <see cref="MinFontSize"/>.</summary>
            Shrink,
        }

        /// <summary>OWNER CHOICE (question P8 in prep-controls-report.md). Default: keep the font size, use the free screen width.</summary>
        internal const Policy Current = Policy.WidenThenShrink;

        /// <summary>Clear space kept between the widened box and each side of the canvas, in canvas units.</summary>
        internal const float SideMargin = 12f;

        /// <summary>Lowest font size used by the shrink step (the game's size is 24).</summary>
        internal const float MinFontSize = 20f;

        /// <summary>Extra width so that TMP's rounding cannot wrap a line that measured exactly the box width.</summary>
        internal const float Slack = 2f;

        internal readonly struct Result
        {
            internal readonly float Width;
            internal readonly bool Shrink;

            internal Result(float width, bool shrink)
            {
                Width = width;
                Shrink = shrink;
            }
        }

        /// <summary>
        /// The box width to use and whether to switch on auto size.
        /// lineWidth: preferred width of the longest line without wrapping; boxWidth: current width;
        /// canvasWidth: width of the hint's canvas (0 or less: unknown, no widening).
        /// </summary>
        internal static Result Decide(Policy policy, float lineWidth, float boxWidth, float canvasWidth)
        {
            if (lineWidth <= boxWidth || policy == Policy.Keep) return new Result(boxWidth, false);
            if (policy == Policy.Shrink) return new Result(boxWidth, true);

            float available = canvasWidth > 0f ? canvasWidth - 2f * SideMargin : boxWidth;
            float wanted = lineWidth + Slack;
            if (wanted <= available) return new Result(Math.Max(boxWidth, wanted), false);

            float widest = Math.Max(boxWidth, available);
            return new Result(widest, policy == Policy.WidenThenShrink);
        }
    }
}
