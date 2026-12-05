using System;
using System.Collections.Generic;
using System.Globalization;

namespace TWGSRussifier.API
{
    /// <summary>One font of <see cref="TWGSRussifier.Tables.LetterSpacingTables"/>: the game font's name (without
    /// CyrillicPlus's suffix), the measured glyph metrics and the pairs.</summary>
    internal sealed class LetterSpacingFont
    {
        public LetterSpacingFont(string fontName, string glyphs, string pairs)
        {
            FontName = fontName;
            Glyphs = glyphs;
            Pairs = pairs;
        }

        public string FontName { get; }

        /// <summary>"character advance width bearingX" entries separated by '|'.</summary>
        public string Glyphs { get; }

        /// <summary>Space-separated tokens of three characters: first, second, extra advance (one digit).</summary>
        public string Pairs { get; }
    }

    /// <summary>The metrics a glyph had when the table was measured (font pixels).</summary>
    internal readonly struct GlyphFingerprint
    {
        public GlyphFingerprint(float advance, float width, float bearingX)
        {
            Advance = advance;
            Width = width;
            BearingX = bearingX;
        }

        public float Advance { get; }
        public float Width { get; }
        public float BearingX { get; }

        public bool Matches(GlyphFingerprint other)
        {
            const float tolerance = 0.01f;
            return Math.Abs(Advance - other.Advance) < tolerance && Math.Abs(Width - other.Width) < tolerance && Math.Abs(BearingX - other.BearingX) < tolerance;
        }
    }

    internal readonly struct SpacingPair
    {
        public SpacingPair(char first, char second, int extraAdvance)
        {
            First = first;
            Second = second;
            ExtraAdvance = extraAdvance;
        }

        public char First { get; }
        public char Second { get; }

        /// <summary>Font pixels added to the first glyph's advance when the second follows it.</summary>
        public int ExtraAdvance { get; }
    }

    /// <summary>
    /// The Unity-free part of the letter spacing (step 18): reading the table and choosing the pairs that fit the fonts
    /// as they are found. <see cref="LetterSpacing"/> applies the result to the font assets.
    /// </summary>
    internal static class LetterSpacingPlan
    {
        /// <summary>Suffix of the font assets CyrillicPlus makes from the game's fonts (CyrillicAPI.FontSuffix).</summary>
        public const string CyrillicPlusSuffix = "_$cyrp";

        /// <summary>The game font's name of a CyrillicPlus font asset ("COMIC_24_Pro_$cyrp" -> "COMIC_24_Pro"); null for
        /// any other font (the game's own fonts, the mod's poster fonts, CyrillicPlus's temporary fonts).</summary>
        public static string? CyrillicPlusBaseName(string? fontAssetName)
        {
            if (fontAssetName == null || fontAssetName.Length <= CyrillicPlusSuffix.Length) return null;
            if (!fontAssetName.EndsWith(CyrillicPlusSuffix, StringComparison.Ordinal)) return null;
            return fontAssetName.Substring(0, fontAssetName.Length - CyrillicPlusSuffix.Length);
        }

        public static Dictionary<char, GlyphFingerprint> ParseGlyphs(string glyphs)
        {
            var result = new Dictionary<char, GlyphFingerprint>();
            foreach (string entry in glyphs.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                // The character itself may be any symbol except '|' and the space; the three numbers follow it.
                if (entry.Length < 7 || entry[1] != ' ') throw new FormatException("Glyph entry '" + entry + "' is not 'character advance width bearingX'.");
                string[] numbers = entry.Substring(2).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (numbers.Length != 3) throw new FormatException("Glyph entry '" + entry + "' needs three numbers.");
                result[entry[0]] = new GlyphFingerprint(Number(numbers[0]), Number(numbers[1]), Number(numbers[2]));
            }

            return result;
        }

        public static List<SpacingPair> ParsePairs(string pairs)
        {
            var result = new List<SpacingPair>();
            foreach (string token in pairs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.Length != 3 || token[2] < '1' || token[2] > '9') throw new FormatException("Pair '" + token + "' is not two characters and one digit.");
                result.Add(new SpacingPair(token[0], token[1], token[2] - '0'));
            }

            return result;
        }

        /// <summary>
        /// The pairs of <paramref name="font"/> whose two glyphs are in the font asset with the measured metrics.
        /// <paramref name="actual"/> gives a glyph's metrics in the font asset as found, or null when the font has no such
        /// character. Pairs with a missing or different glyph are counted in <paramref name="skipped"/> and left out.
        /// </summary>
        public static List<SpacingPair> Select(LetterSpacingFont font, Func<char, GlyphFingerprint?> actual, out int skipped)
        {
            Dictionary<char, GlyphFingerprint> measured = ParseGlyphs(font.Glyphs);
            var fits = new Dictionary<char, bool>();
            var result = new List<SpacingPair>();
            skipped = 0;
            foreach (SpacingPair pair in ParsePairs(font.Pairs))
            {
                if (Fits(pair.First, measured, actual, fits) && Fits(pair.Second, measured, actual, fits)) result.Add(pair);
                else skipped++;
            }

            return result;
        }

        private static bool Fits(char c, Dictionary<char, GlyphFingerprint> measured, Func<char, GlyphFingerprint?> actual, Dictionary<char, bool> cache)
        {
            if (cache.TryGetValue(c, out bool known)) return known;
            GlyphFingerprint? found = actual(c);
            bool fits = found.HasValue && measured.TryGetValue(c, out GlyphFingerprint expected) && expected.Matches(found.Value);
            cache[c] = fits;
            return fits;
        }

        private static float Number(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
