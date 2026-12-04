using System;
using System.Collections.Generic;
using System.Globalization;

namespace TWGSRussifier.Text
{
    /// <summary>
    /// The game-side decisions of the two subtitle patches, as pure functions so that they can be unit-tested.
    /// </summary>
    public static class PluralSubtitleRules
    {
        /// <summary>Subtitle piece after Mrs Pomp's number ("minutes left.").</summary>
        public const string MinutesLeftKey = "Vfx_NoL_MinutesLeft";

        /// <summary>First piece of Baldi's all-notebooks line; the sound's own key.</summary>
        public const string AllNotebooksSoundKey = "Vfx_BAL_AllNotebooks_1";

        /// <summary>The piece after the number ("notebooks!").</summary>
        public const string AllNotebooksWordKey = "Vfx_BAL_AllNotebooks_2";

        /// <summary>Prefix of the number pieces inside the all-notebooks sound ("Vfx_4" in BAL_AllNotebooks_4).</summary>
        public const string NumberKeyPrefix = "Vfx_";

        /// <summary>
        /// Mirrors NoLateTeacher.UpdateTimer(float time) in game 0.14.7:
        /// <code>
        /// if (Mathf.Floor(time) != (float)currentDisplayTime) {
        ///     currentDisplayTime = Mathf.Max((int)Mathf.Floor(time), 0);
        ///     ...
        ///     if (currentDisplayTime % 60 == 2) { QueueAudio(audNumbers[currentDisplayTime / 60]); QueueAudio(audMinutesLeft); }
        /// }
        /// </code>
        /// True only for the call that queues the "minutes left" sound; <paramref name="minutes"/> is then the same index
        /// the game uses for the number sound. Called from a prefix, so <paramref name="currentDisplayTime"/> is the value
        /// before the call. The key must be written only on that call: UpdateTimer runs every frame and the subtitle reads
        /// the key when the queued sound starts, so writing it later could pick the next minute's form.
        /// </summary>
        public static bool TryGetQueuedMinutes(float time, int currentDisplayTime, out int minutes)
        {
            minutes = 0;
            float floor = (float)Math.Floor(time);
            if (floor == (float)currentDisplayTime) return false;
            int display = Math.Max(FloorToInt(time), 0);
            if (display % 60 != 2) return false;
            minutes = display / 60;
            return true;
        }

        private static int FloorToInt(float time)
        {
            // (int)Mathf.Floor(time) on Mono x64 gives int.MinValue for NaN and out-of-range values; Max(.., 0) then
            // gives 0, which never queues (0 % 60 != 2). Clamp the same way here without relying on the cast.
            if (float.IsNaN(time)) return int.MinValue;
            double f = Math.Floor(time);
            if (f >= int.MaxValue || f <= int.MinValue) return int.MinValue;
            return (int)f;
        }

        /// <summary>
        /// The number the all-notebooks sound speaks: the first timed key "Vfx_&lt;digits&gt;" (exactly digits, so
        /// "Vfx_4!" and "Vfx_BAL_..." do not count). Returns -1 when there is none.
        /// </summary>
        public static long SpokenNumber(IEnumerable<string?> timedKeys)
        {
            if (timedKeys == null) return -1;
            foreach (string? key in timedKeys)
            {
                if (key == null || key.Length <= NumberKeyPrefix.Length || key.Length > NumberKeyPrefix.Length + 9) continue;
                if (!key.StartsWith(NumberKeyPrefix, StringComparison.Ordinal)) continue;
                // A separate variable: TryParse sets its out argument to 0 on failure.
                long parsed;
                if (long.TryParse(key.Substring(NumberKeyPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out parsed))
                {
                    return parsed;
                }
            }
            return -1;
        }
    }
}
