using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TWGSRussifier.API
{
    /// <summary>
    /// PosterFiles/&lt;PosterObject name&gt;/PosterData.json: translator data for the texts drawn on a poster.
    /// Pure (no Unity, no game types): parsing and checks are unit-tested; <see cref="PosterService"/> applies the result.
    ///
    /// Item fields: the game's PosterTextData fields (decomp-0147/PosterTextData.cs: textKey, position {x,z},
    /// size {x,z}, fontSize, color {r,g,b,a}, style = TMPro.FontStyles, alignment = TMPro.TextAlignmentOptions) plus
    /// the mod's fontName, fallbackFontName and fallbackFontSize (see <see cref="PosterFontName"/>). The "font" entries
    /// ({m_FileID, m_PathID}) are left-overs of a JsonUtility dump and are ignored.
    ///
    /// Every field is optional: a missing field keeps the game's value (1.5.5 read the file with JsonUtility, which set a
    /// missing color to transparent black and a missing key to an empty string). Style and alignment are read and
    /// checked; they are applied only when <see cref="PosterService.ApplyStyleAndAlignment"/> is true. It is false, so,
    /// as in 1.5.5, the game's own style and alignment stay (the summary line lists every item whose values differ).
    /// </summary>
    internal sealed class PosterFileData
    {
        [JsonProperty("items")]
        public List<PosterItemData>? Items { get; set; }
    }

    internal sealed class PosterItemData
    {
        [JsonProperty("textKey")] public string? TextKey { get; set; }
        [JsonProperty("position")] public PosterVector? Position { get; set; }
        [JsonProperty("size")] public PosterVector? Size { get; set; }
        [JsonProperty("fontSize")] public int? FontSize { get; set; }
        [JsonProperty("color")] public PosterColor? Color { get; set; }
        [JsonProperty("style")] public int? Style { get; set; }
        [JsonProperty("alignment")] public int? Alignment { get; set; }
        [JsonProperty("fontName")] public string? FontName { get; set; }
        [JsonProperty("fallbackFontName")] public string? FallbackFontName { get; set; }
        [JsonProperty("fallbackFontSize")] public int? FallbackFontSize { get; set; }
    }

    /// <summary>The game's IntVector2 as the dump writes it (x and z).</summary>
    internal sealed class PosterVector
    {
        [JsonProperty("x")] public int? X { get; set; }
        [JsonProperty("z")] public int? Z { get; set; }
    }

    internal sealed class PosterColor
    {
        [JsonProperty("r")] public float? R { get; set; }
        [JsonProperty("g")] public float? G { get; set; }
        [JsonProperty("b")] public float? B { get; set; }
        [JsonProperty("a")] public float? A { get; set; }
    }

    /// <summary>One finding of the poster checks.</summary>
    internal sealed class PosterProblem
    {
        public PosterProblem(bool isWarning, string message)
        {
            IsWarning = isWarning;
            Message = message;
        }

        /// <summary>True: always logged. False: verbose log only.</summary>
        public bool IsWarning { get; }
        public string Message { get; }

        public override string ToString() => (IsWarning ? "warning: " : "info: ") + Message;
    }

    internal static class PosterDataReader
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore,
            // A wrong type (text where a number belongs) is an error of the whole file, reported by the caller.
            Culture = CultureInfo.InvariantCulture,
        };

        /// <summary>Parses a PosterData.json text. Throws JsonException for text that is not valid JSON of this shape.</summary>
        public static PosterFileData Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            // File.ReadAllText drops a UTF-8 BOM, but text read another way may still start with one.
            if (json.Length > 0 && json[0] == '﻿') json = json.Substring(1);
            JToken token = JToken.Parse(json);
            if (token.Type != JTokenType.Object) throw new JsonSerializationException("The file must hold one JSON object with an \"items\" array.");
            return token.ToObject<PosterFileData>(JsonSerializer.Create(Settings)) ?? new PosterFileData();
        }

        // TMPro.FontStyles is a flag set up to Highlight = 512; TMPro.TextAlignmentOptions combines one horizontal flag
        // (1..32) with one vertical flag (256..8192), and Converted = 65535. Values copied from Unity.TextMeshPro 2020.3.
        private const int FontStylesMask = 0x3FF;
        private const int HorizontalMask = 0x3F;
        private const int VerticalMask = 0x3F00;
        private const int AlignmentConverted = 0xFFFF;

        /// <summary>
        /// Checks a file against the poster it belongs to.
        /// </summary>
        /// <param name="poster">The PosterObject name (for messages).</param>
        /// <param name="gameItemCount">PosterObject.textData.Length in the running game.</param>
        public static List<PosterProblem> Check(string poster, PosterFileData data, int gameItemCount)
        {
            var problems = new List<PosterProblem>();
            if (data.Items == null)
            {
                problems.Add(new PosterProblem(true, $"Poster {poster}: the file has no \"items\" array; the poster keeps the game's texts."));
                return problems;
            }

            int fileCount = data.Items.Count;
            problems.AddRange(CheckCount(poster, fileCount, gameItemCount));

            for (int i = 0; i < fileCount; i++)
            {
                PosterItemData? item = data.Items[i];
                string where = $"Poster {poster} item {i}";
                if (item == null)
                {
                    problems.Add(new PosterProblem(true, $"{where}: null item; the game's item is kept."));
                    continue;
                }

                if (i >= gameItemCount) continue; // already reported by the count check

                if (item.TextKey == null) problems.Add(new PosterProblem(true, $"{where}: no textKey; the game's key is kept."));
                else if (item.TextKey.Length == 0) problems.Add(new PosterProblem(true, $"{where}: empty textKey; the poster shows no text there."));

                CheckVector(problems, where, "position", item.Position, allowNegative: true);
                CheckVector(problems, where, "size", item.Size, allowNegative: false);

                if (item.FontSize < 0) problems.Add(new PosterProblem(true, $"{where}: fontSize {item.FontSize} is negative."));
                if (item.FallbackFontSize < 0) problems.Add(new PosterProblem(true, $"{where}: fallbackFontSize {item.FallbackFontSize} is negative."));

                if (item.Color != null)
                {
                    if (item.Color.R == null || item.Color.G == null || item.Color.B == null || item.Color.A == null)
                        problems.Add(new PosterProblem(true, $"{where}: color needs r, g, b and a; the game's color is kept."));
                    else if (!InUnitRange(item.Color.R.Value) || !InUnitRange(item.Color.G.Value) || !InUnitRange(item.Color.B.Value) || !InUnitRange(item.Color.A.Value))
                        problems.Add(new PosterProblem(true, $"{where}: color components must be between 0 and 1."));
                }

                if (item.Style.HasValue && !IsValidStyle(item.Style.Value))
                    problems.Add(new PosterProblem(true, $"{where}: style {item.Style} is not a FontStyles value; the game's style is kept."));

                if (item.Alignment.HasValue && !IsValidAlignment(item.Alignment.Value))
                    problems.Add(new PosterProblem(true, $"{where}: alignment {item.Alignment} is not a TextAlignmentOptions value; the game's alignment is kept."));

                if (!string.IsNullOrEmpty(item.FontName) && !PosterFontName.IsValid(item.FontName!, out string? fontProblem))
                    problems.Add(new PosterProblem(true, $"{where}: fontName '{item.FontName}': {fontProblem}"));
                if (!string.IsNullOrEmpty(item.FallbackFontName) && PosterFontName.IsGenerated(item.FallbackFontName!))
                    problems.Add(new PosterProblem(true, $"{where}: fallbackFontName must be a game font, not '{item.FallbackFontName}'."));
            }

            return problems;
        }

        /// <summary>
        /// The item-count check. 1.5.5 applied min(file, game) items and dropped the rest without a word.
        /// An empty file is a deliberate "no change" (19 such files in 1.5.5 data) and is only noted.
        /// </summary>
        public static List<PosterProblem> CheckCount(string poster, int fileCount, int gameItemCount)
        {
            var problems = new List<PosterProblem>();
            if (fileCount == gameItemCount) return problems;

            if (fileCount == 0)
            {
                problems.Add(new PosterProblem(false, $"Poster {poster}: the file lists no text items; the game's {gameItemCount} stay."));
            }
            else if (fileCount > gameItemCount)
            {
                problems.Add(new PosterProblem(true, $"Poster {poster}: the file has {fileCount} text items, the game's poster has {gameItemCount}; " +
                                                     $"items {gameItemCount}..{fileCount - 1} are ignored."));
            }
            else
            {
                problems.Add(new PosterProblem(true, $"Poster {poster}: the file has {fileCount} text items, the game's poster has {gameItemCount}; " +
                                                     $"game items {fileCount}..{gameItemCount - 1} keep the game's text."));
            }

            return problems;
        }

        public static bool IsValidStyle(int style) => style >= 0 && (style & ~FontStylesMask) == 0;

        /// <summary>
        /// One vertical flag and at most one horizontal flag (the game's own data holds 256 = Top without a horizontal
        /// flag: Chk_Chalk, PHT_BeAKid), or Converted.
        /// </summary>
        public static bool IsValidAlignment(int alignment)
        {
            if (alignment == AlignmentConverted) return true;
            if (alignment <= 0 || (alignment & ~(HorizontalMask | VerticalMask)) != 0) return false;
            int horizontal = alignment & HorizontalMask;
            int vertical = alignment & VerticalMask;
            return IsSingleFlagOrZero(horizontal) && vertical != 0 && IsSingleFlagOrZero(vertical);
        }

        private static bool IsSingleFlagOrZero(int value) => (value & (value - 1)) == 0;

        private static bool InUnitRange(float value) => value >= 0f && value <= 1f;

        private static void CheckVector(List<PosterProblem> problems, string where, string name, PosterVector? vector, bool allowNegative)
        {
            if (vector == null) return;
            if (vector.X == null || vector.Z == null)
            {
                problems.Add(new PosterProblem(true, $"{where}: {name} needs x and z; the game's {name} is kept."));
                return;
            }

            if (!allowNegative && (vector.X < 0 || vector.Z < 0))
                problems.Add(new PosterProblem(true, $"{where}: {name} ({vector.X}, {vector.Z}) is negative."));
        }
    }

    /// <summary>
    /// The fontName field. A plain name (COMIC_18_Pro) is a game font. "CyrillicPlus:&lt;font&gt;:&lt;size&gt;[:&lt;render mode&gt;]"
    /// is a font baked at that size from a TTF that CyrillicPlus 1.3+ carries (ComicSans, ComicSansBold,
    /// LiberationSans, SansSerif). Pure parsing; the render mode name is checked by the Unity side.
    /// </summary>
    internal static class PosterFontName
    {
        public const string GeneratedPrefix = "CyrillicPlus:";
        public const int MinPointSize = 6;
        public const int MaxPointSize = 72;

        public static bool IsGenerated(string fontName) => fontName.StartsWith(GeneratedPrefix, StringComparison.Ordinal);

        /// <summary>Splits a generated font name. renderMode is null when the name has no fourth part.</summary>
        public static bool TryParseGenerated(string fontName, out string font, out int pointSize, out string? renderMode, out string? problem)
        {
            font = string.Empty;
            pointSize = 0;
            renderMode = null;
            problem = null;

            // char[] overload: Unity 2020.3 Mono has no string.Split(char).
            string[] parts = fontName.Split(new[] { ':' });
            if (!IsGenerated(fontName) || parts.Length < 3 || parts.Length > 4)
            {
                problem = "expected CyrillicPlus:<font>:<size>[:<render mode, for example RASTER>].";
                return false;
            }

            if (parts[1].Length == 0)
            {
                problem = "the font part is empty.";
                return false;
            }

            if (!int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out pointSize) || pointSize < MinPointSize || pointSize > MaxPointSize)
            {
                problem = $"the size must be a whole number from {MinPointSize} to {MaxPointSize}.";
                return false;
            }

            font = parts[1];
            if (parts.Length == 4)
            {
                if (parts[3].Length == 0)
                {
                    problem = "the render mode part is empty.";
                    return false;
                }

                renderMode = parts[3];
            }

            return true;
        }

        public static bool IsValid(string fontName, out string? problem)
        {
            problem = null;
            if (!IsGenerated(fontName)) return true; // a game font name; whether it exists is known only in game
            return TryParseGenerated(fontName, out _, out _, out _, out problem);
        }
    }
}
