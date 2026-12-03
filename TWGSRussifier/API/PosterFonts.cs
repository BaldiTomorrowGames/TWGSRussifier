using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Fonts for poster texts (the fontName field of PosterData.json).
    /// A plain name (COMIC_18_Pro) is a game font. A name like "CyrillicPlus:ComicSansBold:15" or
    /// "CyrillicPlus:ComicSansBold:15:RASTER" is a font baked at exactly that size from a TTF that CyrillicPlus 1.3+
    /// carries (ComicSans, ComicSansBold, LiberationSans, SansSerif); the last part is the render mode
    /// (default RASTER_HINTED). The game has its bold font only at size 24, and a raster font blurs when it is
    /// scaled down; a font baked at its own size stays crisp.
    /// </summary>
    internal static class PosterFonts
    {
        private const string GeneratedPrefix = "CyrillicPlus:";
        private const string CyrillicApiType = "CyrillicPlus.CyrillicAPI, CyrillicPlus";
        private const string EmbeddedFontPrefix = "CyrillicPlus.Embeds.Font.";

        // Latin letters, punctuation and Cyrillic: everything a poster text may hold.
        private static readonly string Characters = BuildCharacters();

        private static readonly Dictionary<string, TMP_FontAsset?> generated = new Dictionary<string, TMP_FontAsset?>();

        public static bool IsGenerated(string fontName)
        {
            return fontName.StartsWith(GeneratedPrefix, StringComparison.Ordinal);
        }

        public static TMP_FontAsset? Resolve(string fontName, TMP_FontAsset[] gameFonts)
        {
            if (string.IsNullOrEmpty(fontName)) return null;
            if (IsGenerated(fontName)) return Generate(fontName);
            return gameFonts.FirstOrDefault(f => f != null && f.name == fontName);
        }

        private static TMP_FontAsset? Generate(string fontName)
        {
            if (generated.TryGetValue(fontName, out TMP_FontAsset? cached)) return cached;

            TMP_FontAsset? font = null;
            try
            {
                string[] parts = fontName.Split(new[] { ':' });
                GlyphRenderMode renderMode = GlyphRenderMode.RASTER_HINTED;
                if (parts.Length < 3 || parts.Length > 4 || !int.TryParse(parts[2], out int pointSize) || pointSize < 6 || pointSize > 72 ||
                    (parts.Length == 4 && !Enum.TryParse(parts[3], out renderMode)))
                {
                    Logger.Warning($"Invalid poster font name '{fontName}'. Expected CyrillicPlus:<font>:<size>[:<render mode, for example RASTER>].");
                }
                else
                {
                    Type? api = Type.GetType(CyrillicApiType, false);
                    MethodInfo? getFont = api?.GetMethod("GetFont", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    Font? source = getFont?.Invoke(null, new object[] { EmbeddedFontPrefix + parts[1] }) as Font;
                    if (source == null)
                    {
                        Logger.Warning($"CyrillicPlus 1.3+ did not provide the font '{parts[1]}' for '{fontName}' (CyrillicPlus missing or older than 1.3?).");
                    }
                    else
                    {
                        font = TMP_FontAsset.CreateFontAsset(source, pointSize, 2, renderMode, 512, 512, AtlasPopulationMode.Dynamic, true);
                        if (font != null)
                        {
                            font.name = "TWGS_" + parts[1] + "_" + pointSize + "_" + renderMode;
                            font.hideFlags = HideFlags.HideAndDontSave;
                            font.TryAddCharacters(Characters);
                            if (font.atlasTexture != null) font.atlasTexture.filterMode = FilterMode.Point;
                            SnapToPixels(font);
                            Logger.Info($"Poster font {font.name} created.");
                        }
                        else
                        {
                            Logger.Warning($"TextMeshPro could not create the poster font '{fontName}'.");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"Poster font '{fontName}' could not be created.", e);
                font = null;
            }

            generated[fontName] = font;
            return font;
        }

        /// <summary>
        /// A raster font is drawn pixel for pixel only when glyph sizes and bearings are whole pixels. The rasterizer
        /// returns fractions, and then a letter ends up a pixel higher, lower or stretched (this is how "д" sat a pixel
        /// above its neighbours and "Б" a pixel below the line). The size is taken from the glyph's image in the atlas.
        /// </summary>
        private static void SnapToPixels(TMP_FontAsset font)
        {
            foreach (Glyph glyph in font.glyphTable)
            {
                if (glyph == null) continue;
                GlyphMetrics metrics = glyph.metrics;
                int top = Mathf.RoundToInt(metrics.horizontalBearingY);
                int bottom = top - Mathf.RoundToInt(metrics.height);
                int extraRows = top - bottom - glyph.glyphRect.height;
                // The font reports a height a pixel or two larger than the glyph's image. The extra rows are usually
                // at the top (the image rests on the baseline or on its own descender). The exception is a glyph whose
                // reported bottom is only slightly below the baseline ("Б"): its image stands on the line, the extra is below.
                if (extraRows > 0 && !(bottom < 0 && bottom >= -extraRows))
                {
                    top -= extraRows;
                }

                metrics.width = glyph.glyphRect.width;
                metrics.height = glyph.glyphRect.height;
                metrics.horizontalBearingX = Mathf.Round(metrics.horizontalBearingX);
                metrics.horizontalBearingY = top;
                metrics.horizontalAdvance = Mathf.Round(metrics.horizontalAdvance);
                glyph.metrics = metrics;
            }

            FaceInfo face = font.faceInfo;
            face.lineHeight = Mathf.Round(face.lineHeight);
            face.ascentLine = Mathf.Round(face.ascentLine);
            face.descentLine = Mathf.Round(face.descentLine);
            face.baseline = Mathf.Round(face.baseline);
            font.faceInfo = face;
        }

        private static string BuildCharacters()
        {
            var builder = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) builder.Append(c);
            for (char c = 'Ѐ'; c <= 'џ'; c++) builder.Append(c);
            builder.Append("«»–—…№");
            return builder.ToString();
        }
    }
}
