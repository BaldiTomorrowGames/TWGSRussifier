using System;
using System.Collections.Generic;

namespace TWGSRussifier.Text
{
    /// <summary>
    /// Drop-in replacements for string.Format with the same signatures. The transpiler in PluralCallSites swaps the
    /// game's <c>call string::Format(...)</c> in selected methods for these. A format string that belongs to a catalog
    /// template gets its word forms chosen from the real arguments; any other text is formatted exactly as
    /// string.Format would. A text that string.Format rejects is shown unformatted (one warning) instead of throwing
    /// into the game. Pure code (no Unity).
    /// </summary>
    public static class PluralFormat
    {
        private const int MaxWarnings = 200;

        private static PluralCatalog catalog = PluralCatalog.Empty;
        private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Where warnings go (the mod's log). Each distinct message is written once.</summary>
        public static Action<string> Warn = _ => { };

        public static PluralCatalog Catalog => catalog;

        public static void Install(PluralCatalog value)
        {
            catalog = value ?? PluralCatalog.Empty;
        }

        public static string Format(string format, object? arg0)
        {
            return Run(format, new[] { arg0 });
        }

        public static string Format(string format, object? arg0, object? arg1)
        {
            return Run(format, new[] { arg0, arg1 });
        }

        public static string Format(string format, object? arg0, object? arg1, object? arg2)
        {
            return Run(format, new[] { arg0, arg1, arg2 });
        }

        public static string Format(string format, params object?[] args)
        {
            return Run(format, args);
        }

        /// <summary>
        /// The format string with its word forms chosen from <paramref name="args"/> (still a format string), or
        /// <paramref name="format"/> itself when it has no template. For the mod's own formatting code, which keeps its
        /// own error handling: <c>string.Format(PluralFormat.Resolve(value, args), args)</c>.
        /// </summary>
        public static string Resolve(string format, object?[]? args)
        {
            PluralTemplate? t = catalog.FindFormat(format);
            return t == null ? format : t.Resolve(args, WarnOnce);
        }

        private static string Run(string format, object?[] args)
        {
            PluralTemplate? t = catalog.FindFormat(format);
            string text = t == null ? format : t.Resolve(args, WarnOnce);
            try
            {
                return string.Format(text, args);
            }
            catch (FormatException e)
            {
                WarnOnce("text is not a valid format string (" + e.Message + "); shown unformatted: " + text);
                return text;
            }
            catch (ArgumentNullException e)
            {
                // string.Format(null, ...) or a null args array.
                WarnOnce("string.Format failed: " + e.Message);
                return text ?? string.Empty;
            }
        }

        internal static void WarnOnce(string message)
        {
            lock (Warned)
            {
                if (Warned.Count >= MaxWarnings || !Warned.Add(message)) return;
            }
            Warn(message);
        }
    }
}
