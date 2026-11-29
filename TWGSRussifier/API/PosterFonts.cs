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
    /// Шрифты для текста плакатов (поле fontName в PosterData.json).
    /// Обычное имя (COMIC_18_Pro) - шрифт игры. Имя вида "CyrillicPlus:ComicSansBold:15" или
    /// "CyrillicPlus:ComicSansBold:15:RASTER" - шрифт, запечённый сразу в нужном размере из TTF, который хранит
    /// CyrillicPlus 1.3+ (ComicSans, ComicSansBold, LiberationSans, SansSerif); последняя часть - режим растеризации
    /// (по умолчанию RASTER_HINTED). В игре жирный шрифт есть только в 24-м размере, а при уменьшении растровый
    /// шрифт заплывает; запечённый в своём размере остаётся чётким.
    /// </summary>
    internal static class PosterFonts
    {
        private const string GeneratedPrefix = "CyrillicPlus:";
        private const string CyrillicApiType = "CyrillicPlus.CyrillicAPI, CyrillicPlus";
        private const string EmbeddedFontPrefix = "CyrillicPlus.Embeds.Font.";

        // Латиница, знаки и кириллица: всё, что может встретиться в надписи.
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
                    Logger.Warning($"Неверное имя шрифта '{fontName}'. Ожидается CyrillicPlus:<шрифт>:<размер>[:<режим, например RASTER>].");
                }
                else
                {
                    Type? api = Type.GetType(CyrillicApiType, false);
                    MethodInfo? getFont = api?.GetMethod("GetFont", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    Font? source = getFont?.Invoke(null, new object[] { EmbeddedFontPrefix + parts[1] }) as Font;
                    if (source == null)
                    {
                        Logger.Warning($"CyrillicPlus 1.3+ не дал шрифт '{parts[1]}' для '{fontName}'.");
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
                            Logger.Info($"Создан шрифт {font.name} для плакатов.");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Warning($"Не удалось создать шрифт '{fontName}': {e.Message}");
                font = null;
            }

            generated[fontName] = font;
            return font;
        }

        /// <summary>
        /// Растровый шрифт рисуется точка в точку, только если размеры и отступы букв - целые пиксели. Растеризатор
        /// отдаёт их дробными, и тогда буква выходит на пиксель выше, ниже или вытянутой (так "д" получалась на
        /// пиксель выше соседних, а "Б" - на пиксель ниже строки). Размер берётся из рисунка буквы в атласе.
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
                // Шрифт называет высоту на пиксель-другой больше, чем высота рисунка буквы. Лишнее обычно сверху
                // (буква по рисунку упирается в строку или в свой нижний выносной элемент). Исключение - буква, чей
                // названный низ лишь чуть ниже строки ("Б"): её рисунок стоит на строке, лишнее снизу.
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
