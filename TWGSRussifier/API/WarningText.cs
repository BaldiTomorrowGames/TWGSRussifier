using System;
using System.Collections.Generic;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Text rules of the start-up warning screen. Pure string logic (no Unity, no game types), unit-tested.
    ///
    /// Who writes what on that screen (checked against decomp-0147 and api-1132):
    /// - Page 1: the Dev API's prefix on WarningScreen.Start (WarningScreenStartPatch, priority 800, returns false, so the
    ///   game's own Start never runs) writes string.Format(GetLocalizedText("Men_Warning"), X), where X is the Steam
    ///   Input button name or the literal "ANY BUTTON" (the same literal as decomp-0147/WarningScreen.cs:25).
    /// - Later pages: the Dev API's prefix on WarningScreen.Advance (WarningScreenAdvancePatch) writes
    ///   "&lt;color=yellow&gt;WARNING!&lt;/color&gt;\n" + body + "\n\n" + "PRESS X TO CONTINUE", or the same with
    ///   "&lt;color=red&gt;ERROR!&lt;/color&gt;\n" for a fatal page, and "\n\nPRESS ALT+F4 TO EXIT" on the last fatal page.
    ///   The bodies come from MTM101BaldiDevAPI.AddWarningScreen (other mods, the Dev API itself and this mod).
    /// The mod rewrites only these literals, by exact prefix and suffix, and the bodies it registered itself
    /// (<see cref="OwnWarnings"/>). A page that does not match is left as it is, so a rewrite is idempotent.
    /// </summary>
    internal static class WarningText
    {
        // Literals of the Dev API 11.3.0.2 and the game 0.14.7.
        public const string AnyButtonEnglish = "ANY BUTTON";
        public const string WarningWordEnglish = "WARNING!";
        public const string ErrorWordEnglish = "ERROR!";
        public const string PressToContinueEnglish = "PRESS {0} TO CONTINUE";
        public const string PressAltF4English = "PRESS ALT+F4 TO EXIT";

        private const string WarningHeaderOpen = "<color=yellow>";
        private const string ErrorHeaderOpen = "<color=red>";
        private const string HeaderClose = "</color>\n";
        private const string FooterSeparator = "\n\n";
        private const string PressPrefix = "PRESS ";
        private const string ContinueSuffix = " TO CONTINUE";

        // Keys in Subtitles_Russian.json (translator data).
        public const string KeyFirstPage = "Men_Warning";
        public const string KeyAnyButton = "TWGS_Warning_AnyButton";
        public const string KeyWarningWord = "TWGS_Warning_Header";
        public const string KeyErrorWord = "TWGS_Warning_ErrorHeader";
        public const string KeyPressToContinue = "TWGS_Warning_PressToContinue";
        public const string KeyPressAltF4 = "TWGS_Warning_PressAltF4";

        /// <summary>
        /// The first page, built like the game and the Dev API build it, from the (translated) Men_Warning.
        /// </summary>
        /// <param name="steamButtonName">The Steam Input button name, or null when Steam Input is not active. Gamepad and
        /// Steam Input names stay as the game shows them (owner, 2026-12-03).</param>
        /// <param name="lookup">Translation of a key, or null when the key is not in the table.</param>
        /// <param name="problem">Set when Men_Warning could not be formatted (the unformatted text is returned then).</param>
        /// <returns>The page text, or null when Men_Warning has no translation (the screen is left as the Dev API wrote it).</returns>
        public static string? FirstPage(string? steamButtonName, Func<string, string?> lookup, out string? problem)
        {
            problem = null;
            string? template = lookup(KeyFirstPage);
            if (template == null) return null;

            string button = steamButtonName ?? (lookup(KeyAnyButton) ?? AnyButtonEnglish);
            string? formatted = TryFormat(template, button);
            if (formatted == null)
            {
                problem = $"{KeyFirstPage} is not a valid format string (only {{0}} may be used, a literal brace is written {{{{ or }}}}).";
                return template;
            }

            return formatted;
        }

        /// <summary>
        /// A later page with its Dev API header and footer translated and, if it is one of this mod's own warnings, its
        /// body translated. Any part that does not match the Dev API's literals is kept.
        /// </summary>
        /// <param name="ownBody">Translation of a body registered by this mod, or null for any other body.</param>
        /// <param name="problems">Receives format problems (the English part is kept then).</param>
        public static string Page(string text, Func<string, string?> lookup, Func<string, string?> ownBody, ICollection<string>? problems = null)
        {
            if (string.IsNullOrEmpty(text)) return text;

            string header;
            int bodyStart;
            if (TryHeader(text, WarningHeaderOpen, WarningWordEnglish, out bodyStart))
            {
                header = WarningHeaderOpen + (lookup(KeyWarningWord) ?? WarningWordEnglish) + HeaderClose;
            }
            else if (TryHeader(text, ErrorHeaderOpen, ErrorWordEnglish, out bodyStart))
            {
                header = ErrorHeaderOpen + (lookup(KeyErrorWord) ?? ErrorWordEnglish) + HeaderClose;
            }
            else
            {
                // Not a Dev API page (or already rewritten): nothing to do.
                return text;
            }

            string footer = string.Empty;
            int bodyEnd = text.Length;

            string altF4 = FooterSeparator + PressAltF4English;
            if (text.EndsWith(altF4, StringComparison.Ordinal) && text.Length - altF4.Length >= bodyStart)
            {
                bodyEnd = text.Length - altF4.Length;
                footer = FooterSeparator + (lookup(KeyPressAltF4) ?? PressAltF4English);
            }
            else if (text.EndsWith(ContinueSuffix, StringComparison.Ordinal))
            {
                int start = text.LastIndexOf(FooterSeparator + PressPrefix, StringComparison.Ordinal);
                int buttonStart = start + FooterSeparator.Length + PressPrefix.Length;
                int buttonEnd = text.Length - ContinueSuffix.Length;
                if (start >= bodyStart && buttonEnd > buttonStart && text.IndexOf('\n', buttonStart, buttonEnd - buttonStart) < 0)
                {
                    string button = text.Substring(buttonStart, buttonEnd - buttonStart);
                    if (button == AnyButtonEnglish) button = lookup(KeyAnyButton) ?? AnyButtonEnglish;

                    string template = lookup(KeyPressToContinue) ?? PressToContinueEnglish;
                    string? formatted = TryFormat(template, button);
                    if (formatted == null)
                    {
                        problems?.Add($"{KeyPressToContinue} is not a valid format string; the English footer is kept.");
                        formatted = string.Format(PressToContinueEnglish, button);
                    }

                    bodyEnd = start;
                    footer = FooterSeparator + formatted;
                }
            }

            string body = text.Substring(bodyStart, bodyEnd - bodyStart);
            string translatedBody = ownBody(body) ?? body;
            return header + translatedBody + footer;
        }

        /// <summary>string.Format with one argument, or null when the template is not a valid format string.</summary>
        public static string? TryFormat(string template, params object[] args)
        {
            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                // Expected for a broken translation; the caller reports it with the key's name.
                return null;
            }
        }

        private static bool TryHeader(string text, string open, string word, out int bodyStart)
        {
            string header = open + word + HeaderClose;
            bool match = text.StartsWith(header, StringComparison.Ordinal);
            bodyStart = match ? header.Length : 0;
            return match;
        }
    }

    /// <summary>
    /// The warning pages this mod adds through MTM101BaldiDevAPI.AddWarningScreen. The Dev API gets the English text (it
    /// is what the player sees when no translation can be shown); the warning-screen patch swaps in the translation of
    /// the page's key when the Russian table has it. Pure (no Unity); one instance per session in
    /// <see cref="DependencyCheck"/>.
    /// </summary>
    internal sealed class OwnWarnings
    {
        private sealed class Entry
        {
            public Entry(string? key, object[] args)
            {
                Key = key;
                Args = args;
            }

            public string? Key { get; }
            public object[] Args { get; }
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        /// <summary>Remembers a page. <paramref name="key"/> null: the page is never translated (for example the
        /// CyrillicPlus warning, which must stay readable without Cyrillic glyphs).</summary>
        /// <returns>The English text to hand to the Dev API.</returns>
        public string Register(string english, string? key, params object[] args)
        {
            _entries[english] = new Entry(key, args ?? new object[0]);
            return english;
        }

        public int Count => _entries.Count;

        /// <summary>The translated body for a page this mod registered, or null (not ours, no key, no translation, or a
        /// broken format string, reported in <paramref name="problems"/>).</summary>
        public string? Translate(string body, Func<string, string?> lookup, ICollection<string>? problems = null)
        {
            if (!_entries.TryGetValue(body, out Entry? entry) || entry == null || entry.Key == null) return null;

            string? template = lookup(entry.Key);
            if (template == null) return null;

            string? formatted = WarningText.TryFormat(template, entry.Args);
            if (formatted == null)
            {
                problems?.Add($"{entry.Key} is not a valid format string for {entry.Args.Length} argument(s); the English page is kept.");
            }

            return formatted;
        }
    }
}
