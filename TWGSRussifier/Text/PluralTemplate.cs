using System;
using System.Collections.Generic;
using System.Text;

namespace TWGSRussifier.Text
{
    /// <summary>
    /// A localized value with number-dependent word forms written as <c>[[i:one|few|many]]</c>, where i is the index of
    /// the string.Format argument that holds the number. Examples:
    /// <c>Итог: {0} [[0:очко|очка|очков]]</c>, <c>очк[[0:о|а|ов]]</c>, <c>[[0:Осталась|Осталось|Осталось]] {0} ...</c>.
    /// The number itself is still printed by the value's own <c>{0}</c>; the markup only chooses words.
    /// <para>
    /// Parsing never throws. A broken token (no closing <c>]]</c>, nested <c>[[</c>, a stray <c>]]</c>, not three
    /// forms, a bad index, a brace or bracket inside a form) is reported in <see cref="Problems"/> and replaced by its
    /// readable text without brackets, so the player never sees markup.
    /// </para>
    /// Pure code (no Unity).
    /// </summary>
    public sealed class PluralTemplate
    {
        public const string Open = "[[";
        public const string Close = "]]";

        /// <summary>Highest argument index a token may use.</summary>
        public const int MaxIndex = 99;

        private static readonly char[] Bar = { '|' };
        private static readonly char[] Forbidden = { '{', '}', '[', ']', '|' };

        private sealed class Segment
        {
            public string? Literal;   // plain text; null for a token
            public int Arg;
            public string[]? Forms;   // [one, few, many]; null for plain text
        }

        private readonly Segment[] segments;
        private readonly Dictionary<int, string> itemFormats;

        public string Key { get; }

        /// <summary>The value as written in the JSON (with markup).</summary>
        public string Source { get; }

        /// <summary>Every token replaced by its Many form (broken tokens by their readable text). Never contains markup.
        /// This is what the game's dictionary holds, so callers the mod does not intercept show today's text.</summary>
        public string Fallback { get; }

        /// <summary>True when the text contains string.Format items ({0} ...).</summary>
        public bool HasFormatItems { get; }

        /// <summary>Highest token index used (-1 if there is no valid token).</summary>
        public int MaxArgIndex { get; }

        /// <summary>Number of valid tokens.</summary>
        public int TokenCount { get; }

        /// <summary>What is wrong with the markup or the format text; empty when the value is fine.</summary>
        public IReadOnlyList<string> Problems { get; }

        private PluralTemplate(string key, string source, Segment[] segments, string fallback, List<string> problems)
        {
            Key = key;
            Source = source;
            this.segments = segments;
            Fallback = fallback;
            Problems = problems;

            int max = -1, count = 0;
            foreach (Segment s in segments)
            {
                if (s.Forms == null) continue;
                count++;
                if (s.Arg > max) max = s.Arg;
            }
            MaxArgIndex = max;
            TokenCount = count;

            string? formatProblem;
            int maxItem;
            itemFormats = FormatItems.Scan(fallback, out maxItem, out formatProblem);
            HasFormatItems = maxItem >= 0;
            if (formatProblem != null) problems.Add("not a valid string.Format text: " + formatProblem);
        }

        public static bool ContainsMarkup(string? value)
        {
            return value != null && value.IndexOf(Open, StringComparison.Ordinal) >= 0;
        }

        /// <summary>Parses a value. Never throws and never returns null.</summary>
        public static PluralTemplate Parse(string key, string source)
        {
            if (source == null) source = string.Empty;
            var problems = new List<string>();
            var segs = new List<Segment>();
            var literal = new StringBuilder();
            var fallback = new StringBuilder(source.Length);

            int pos = 0;
            while (pos < source.Length)
            {
                int open = source.IndexOf(Open, pos, StringComparison.Ordinal);
                int strayClose = source.IndexOf(Close, pos, StringComparison.Ordinal);
                if (strayClose >= 0 && (open < 0 || strayClose < open))
                {
                    // "]]" with no "[[" before it: drop the brackets, keep the text around them.
                    AppendLiteral(source, pos, strayClose - pos, literal, fallback);
                    problems.Add("']]' without '[[' at " + strayClose);
                    pos = strayClose + Close.Length;
                    continue;
                }

                if (open < 0)
                {
                    AppendLiteral(source, pos, source.Length - pos, literal, fallback);
                    break;
                }

                AppendLiteral(source, pos, open - pos, literal, fallback);
                int close = source.IndexOf(Close, open + Open.Length, StringComparison.Ordinal);
                if (close < 0)
                {
                    // Unclosed: drop the "[[" and keep scanning the rest as text.
                    problems.Add("'[[' without ']]' at " + open);
                    pos = open + Open.Length;
                    continue;
                }

                int nested = source.IndexOf(Open, open + Open.Length, StringComparison.Ordinal);
                if (nested >= 0 && nested < close)
                {
                    // "[[ ... [[ ... ]]": tokens cannot nest. Drop the outer "[[" and parse from the inner one.
                    problems.Add("nested '[[' at " + nested);
                    pos = open + Open.Length;
                    continue;
                }

                string inner = source.Substring(open + Open.Length, close - open - Open.Length);
                Segment? token;
                string? error;
                if (TryParseToken(inner, out token, out error) && token != null)
                {
                    if (literal.Length > 0)
                    {
                        segs.Add(new Segment { Literal = literal.ToString() });
                        literal.Length = 0;
                    }
                    segs.Add(token);
                    fallback.Append(token.Forms![(int)PluralForm.Many]);
                }
                else
                {
                    problems.Add(error + " in '[[" + inner + "]]'");
                    string readable = Readable(inner);
                    literal.Append(readable);
                    fallback.Append(readable);
                }
                pos = close + Close.Length;
            }

            if (literal.Length > 0) segs.Add(new Segment { Literal = literal.ToString() });
            return new PluralTemplate(key, source, segs.ToArray(), fallback.ToString(), problems);
        }

        private static void AppendLiteral(string source, int start, int count, StringBuilder literal, StringBuilder fallback)
        {
            if (count <= 0) return;
            literal.Append(source, start, count);
            fallback.Append(source, start, count);
        }

        private static bool TryParseToken(string inner, out Segment? token, out string? error)
        {
            token = null;
            int colon = inner.IndexOf(':');
            if (colon <= 0)
            {
                error = "missing 'index:'";
                return false;
            }

            int arg = 0;
            for (int i = 0; i < colon; i++)
            {
                char c = inner[i];
                if (c < '0' || c > '9')
                {
                    error = "the index is not a number";
                    return false;
                }
                arg = arg * 10 + (c - '0');
                if (arg > MaxIndex)
                {
                    error = "the index is larger than " + MaxIndex;
                    return false;
                }
            }

            string[] forms = inner.Substring(colon + 1).Split(Bar);
            if (forms.Length != 3)
            {
                error = "expected 3 forms one|few|many, got " + forms.Length;
                return false;
            }

            for (int i = 0; i < 3; i++)
            {
                if (forms[i].IndexOfAny(Forbidden) >= 0)
                {
                    error = "a form contains { } [ or ]";
                    return false;
                }
            }

            token = new Segment { Arg = arg, Forms = forms };
            error = null;
            return true;
        }

        /// <summary>Best readable text of a broken token: the Many form if it can be found, without markup characters.</summary>
        private static string Readable(string inner)
        {
            string body = inner;
            int colon = inner.IndexOf(':');
            if (colon > 0)
            {
                bool digits = true;
                for (int i = 0; i < colon; i++)
                {
                    if (inner[i] < '0' || inner[i] > '9') { digits = false; break; }
                }
                if (digits) body = inner.Substring(colon + 1);
            }

            string[] parts = body.Split(Bar);
            string pick = parts.Length >= 3 ? parts[2] : parts[parts.Length - 1];
            var sb = new StringBuilder(pick.Length);
            foreach (char c in pick)
            {
                if (Array.IndexOf(Forbidden, c) < 0) sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// The value with every token replaced by the form chosen from <paramref name="args"/>. The result is still a
        /// format string (the {n} items are left for string.Format). Never throws.
        /// </summary>
        public string Resolve(object?[]? args, Action<string>? warn = null)
        {
            var sb = new StringBuilder(Source.Length);
            foreach (Segment s in segments)
            {
                if (s.Forms == null)
                {
                    sb.Append(s.Literal);
                    continue;
                }
                sb.Append(s.Forms[(int)FormFor(s.Arg, args, warn)]);
            }
            return sb.ToString();
        }

        private PluralForm FormFor(int index, object?[]? args, Action<string>? warn)
        {
            if (args == null || index >= args.Length)
            {
                warn?.Invoke(Key + ": no argument " + index + " for [[" + index + ":...]]; the last form is used");
                return PluralForm.Many;
            }

            object? arg = args[index];
            bool numeric;
            PluralForm form;
            string? itemFormat;
            if (arg != null && itemFormats.TryGetValue(index, out itemFormat) && itemFormat.Length > 0)
            {
                // {0:N0}, {0:F1} ...: the form follows the text the player sees, not the raw value.
                string shown;
                try
                {
                    shown = string.Format("{0:" + itemFormat + "}", arg);
                }
                catch (FormatException)
                {
                    shown = arg.ToString() ?? string.Empty;
                }
                form = RussianPlural.OfText(shown, out numeric);
            }
            else
            {
                form = RussianPlural.OfArgument(arg, out numeric);
            }

            if (!numeric) warn?.Invoke(Key + ": argument " + index + " is not a number; the last form is used");
            return form;
        }

        /// <summary>Text for a single known number (subtitle pieces without {n}, derived keys).</summary>
        public string ResolveFor(long n)
        {
            var args = new object?[MaxArgIndex < 0 ? 1 : MaxArgIndex + 1];
            for (int i = 0; i < args.Length; i++) args[i] = n;
            return Resolve(args);
        }

        /// <summary>string.Format(Fallback, args) with the right word forms. Throws FormatException like string.Format.</summary>
        public string Format(object?[] args, Action<string>? warn = null)
        {
            return string.Format(Resolve(args, warn), args);
        }

        /// <summary>Scanner of composite format items ({index[,alignment][:format]}), with "{{" and "}}" escapes.</summary>
        internal static class FormatItems
        {
            /// <summary>Returns the format string of the first item per index (empty when none).</summary>
            public static Dictionary<int, string> Scan(string text, out int maxIndex, out string? problem)
            {
                var result = new Dictionary<int, string>();
                maxIndex = -1;
                problem = null;
                int i = 0;
                while (i < text.Length)
                {
                    char c = text[i];
                    if (c == '}')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '}') { i += 2; continue; }
                        problem = "'}' without '{' at " + i;
                        return result;
                    }
                    if (c != '{') { i++; continue; }
                    if (i + 1 < text.Length && text[i + 1] == '{') { i += 2; continue; }

                    int start = i;
                    i++;
                    int index = 0, digits = 0;
                    while (i < text.Length && text[i] >= '0' && text[i] <= '9')
                    {
                        if (index < 1000000) index = index * 10 + (text[i] - '0');
                        digits++;
                        i++;
                    }
                    if (digits == 0) { problem = "'{' without an index at " + start; return result; }
                    while (i < text.Length && text[i] == ' ') i++;
                    if (i < text.Length && text[i] == ',')
                    {
                        i++;
                        while (i < text.Length && text[i] == ' ') i++;
                        if (i < text.Length && text[i] == '-') i++;
                        int alignDigits = 0;
                        while (i < text.Length && text[i] >= '0' && text[i] <= '9') { i++; alignDigits++; }
                        if (alignDigits == 0) { problem = "bad alignment at " + start; return result; }
                        while (i < text.Length && text[i] == ' ') i++;
                    }

                    string itemFormat = string.Empty;
                    if (i < text.Length && text[i] == ':')
                    {
                        i++;
                        int fstart = i;
                        while (i < text.Length && text[i] != '}' && text[i] != '{') i++;
                        itemFormat = text.Substring(fstart, i - fstart);
                    }

                    if (i >= text.Length || text[i] != '}') { problem = "unclosed '{' at " + start; return result; }
                    i++;
                    if (!result.ContainsKey(index)) result[index] = itemFormat;
                    if (index > maxIndex) maxIndex = index;
                }
                return result;
            }
        }
    }
}
