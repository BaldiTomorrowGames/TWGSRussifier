using System;
using System.Globalization;

namespace TWGSRussifier.Text
{
    /// <summary>The three Russian word forms that depend on a number: 1 очко, 2 очка, 5 очков.</summary>
    public enum PluralForm
    {
        One = 0,
        Few = 1,
        Many = 2,
    }

    /// <summary>
    /// The Russian plural rule. Pure code (no Unity), shared by the format interceptor and the subtitle patches.
    /// one: n % 10 == 1 and n % 100 != 11; few: n % 10 in 2..4 and n % 100 not in 12..14; many: everything else
    /// (0, 5-20, 11-14, 25 ...). Negative numbers use their magnitude. A number shown with visible fraction digits
    /// ("1.5", "2,0") takes the genitive singular, which is the Few form (1,5 очка, 0,5 минуты).
    /// </summary>
    public static class RussianPlural
    {
        public static PluralForm Of(long n)
        {
            // |n| without overflow, so long.MinValue is safe.
            ulong m = n < 0 ? unchecked((ulong)(-(n + 1))) + 1UL : (ulong)n;
            return OfMagnitude(m);
        }

        public static PluralForm OfMagnitude(ulong m)
        {
            ulong d10 = m % 10UL;
            ulong d100 = m % 100UL;
            if (d10 == 1UL && d100 != 11UL) return PluralForm.One;
            if (d10 >= 2UL && d10 <= 4UL && (d100 < 12UL || d100 > 14UL)) return PluralForm.Few;
            return PluralForm.Many;
        }

        /// <summary>Form for a floating value as string.Format shows it by default ("2" for 2.0, "1.5" for 1.5).</summary>
        public static PluralForm Of(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return PluralForm.Many;
            if (value != Math.Floor(value)) return PluralForm.Few;
            // Integral: only the last two digits matter; fmod is exact for doubles of any size.
            double last = Math.Abs(value) % 100.0;
            return OfMagnitude((ulong)last);
        }

        /// <summary>
        /// Form for a boxed string.Format argument. <paramref name="numeric"/> is false for null, non-numeric text and
        /// other types; the form is Many then.
        /// </summary>
        public static PluralForm OfArgument(object? arg, out bool numeric)
        {
            numeric = true;
            if (arg is int i) return Of((long)i);
            if (arg is long l) return Of(l);
            if (arg is short s) return Of((long)s);
            if (arg is sbyte sb) return Of((long)sb);
            if (arg is byte b) return OfMagnitude(b);
            if (arg is ushort us) return OfMagnitude(us);
            if (arg is uint ui) return OfMagnitude(ui);
            if (arg is ulong ul) return OfMagnitude(ul);
            if (arg is float f) return Of((double)f);
            if (arg is double d) return Of(d);
            // decimal keeps its scale (2.0m prints "2.0"), so classify the text it prints.
            if (arg is decimal dec) return OfText(dec.ToString(CultureInfo.InvariantCulture), out numeric);
            if (arg is string str) return OfText(str, out numeric);
            numeric = false;
            return PluralForm.Many;
        }

        /// <summary>
        /// Form for a number written as text: "5", "-21", "+3", "05", "1,000" or "1 000" (thousands groups),
        /// "1.5" or "1,5" (fraction: Few). Anything else is not numeric (Many). Any length is accepted: only the last
        /// two digits of an integer matter.
        /// </summary>
        public static PluralForm OfText(string? text, out bool numeric)
        {
            numeric = false;
            if (text == null) return PluralForm.Many;
            string t = text.Trim();
            int start = 0;
            if (t.Length > 0 && (t[0] == '-' || t[0] == '+' || t[0] == '−')) start = 1;
            if (start >= t.Length) return PluralForm.Many;

            // A '.' is always a decimal point. A ',' is a thousands separator when every group after it has exactly
            // three digits ("1,000", "12,345,678"); otherwise a single ',' is a decimal comma ("1,5").
            int dot = t.IndexOf('.', start);
            if (dot >= 0)
            {
                if (t.IndexOf('.', dot + 1) >= 0) return PluralForm.Many;
                if (!IsIntegerPart(t, start, dot, out _)) return PluralForm.Many;
                if (!AllDigits(t, dot + 1, t.Length) || dot + 1 == t.Length) return PluralForm.Many;
                numeric = true;
                return PluralForm.Few;
            }

            int lastTwo;
            if (IsIntegerPart(t, start, t.Length, out lastTwo))
            {
                numeric = true;
                return OfMagnitude((ulong)lastTwo);
            }

            int comma = t.IndexOf(',', start);
            if (comma > start && t.IndexOf(',', comma + 1) < 0 && comma + 1 < t.Length
                && AllDigits(t, start, comma) && AllDigits(t, comma + 1, t.Length))
            {
                numeric = true;
                return PluralForm.Few;
            }

            return PluralForm.Many;
        }

        public static string Select(long n, string one, string few, string many)
        {
            switch (Of(n))
            {
                case PluralForm.One: return one;
                case PluralForm.Few: return few;
                default: return many;
            }
        }

        private static bool IsGroupSeparator(char c)
        {
            return c == ',' || c == ' ' || c == ' ' || c == ' ' || c == '\'';
        }

        private static bool AllDigits(string t, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                if (t[i] < '0' || t[i] > '9') return false;
            }
            return true;
        }

        /// <summary>
        /// Digits, or digits in thousands groups ("1,000", "1 000"); returns the value of the last two digits.
        /// </summary>
        private static bool IsIntegerPart(string t, int from, int to, out int lastTwo)
        {
            lastTwo = 0;
            if (from >= to) return false;
            int groupLength = 0;
            bool grouped = false;
            char separator = '\0';
            int firstGroup = -1;
            for (int i = from; i < to; i++)
            {
                char c = t[i];
                if (c >= '0' && c <= '9')
                {
                    groupLength++;
                    lastTwo = (lastTwo * 10 + (c - '0')) % 100;
                    continue;
                }

                if (!IsGroupSeparator(c) || groupLength == 0) return false;
                if (!grouped)
                {
                    grouped = true;
                    separator = c;
                    firstGroup = groupLength;
                    if (firstGroup > 3) return false;
                }
                else
                {
                    if (c != separator || groupLength != 3) return false;
                }
                groupLength = 0;
            }

            if (groupLength == 0) return false;
            if (grouped && groupLength != 3) return false;
            return true;
        }
    }
}
