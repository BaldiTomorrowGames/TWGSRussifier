using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Applies PosterFiles/&lt;PosterObject name&gt;/PosterData.json to the game's PosterObject assets, once at
    /// assets-loaded (the game bakes poster textures from PosterObject.textData when a poster is placed, so changing the
    /// assets is enough). Parsing and checks: <see cref="PosterDataReader"/>; fonts: <see cref="PosterFonts"/>.
    /// Replaces TPPlugin.UpdatePosters and the mod's PosterTextData/PosterTextTable classes (which hid the game's
    /// PosterTextData type inside the mod's namespace).
    /// </summary>
    internal static class PosterService
    {
        public const string PosterFolder = "PosterFiles";
        public const string PosterFileName = "PosterData.json";

        /// <summary>
        /// OWNER CHOICE (warnings Q8). false (default until a render run shows that applying them changes no poster):
        /// style and alignment from PosterData.json are not applied, as in 1.5.5; every item whose values differ from the
        /// game's is listed in the summary line. true: they are applied and listed the same way.
        /// </summary>
        public static readonly bool ApplyStyleAndAlignment = false;

        /// <param name="modPath">The mod's data folder.</param>
        public static void Apply(string modPath)
        {
            string postersPath = Path.Combine(modPath, PosterFolder);
            if (!Directory.Exists(postersPath))
            {
                Logger.Warning($"Poster folder not found: {postersPath}. Posters are not translated.");
                return;
            }

            PosterObject[] allPosters = Resources.FindObjectsOfTypeAll<PosterObject>();
            TMP_FontAsset[] allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            var usedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int applied = 0, failed = 0, warnings = 0;
            var styleChanges = new List<string>();

            foreach (PosterObject poster in allPosters)
            {
                if (poster == null) continue;
                string path = Path.Combine(postersPath, poster.name, PosterFileName);
                if (!File.Exists(path)) continue;
                usedFolders.Add(poster.name);

                PosterFileData data;
                try
                {
                    data = PosterDataReader.Parse(File.ReadAllText(path));
                }
                catch (Exception e) when (e is JsonException || e is IOException)
                {
                    failed++;
                    Logger.Error($"Poster {poster.name}: {path} could not be read; the poster keeps the game's texts. {e.GetType().Name}: {e.Message}");
                    continue;
                }
                catch (Exception e)
                {
                    // Anything else (access rights, ...) must not stop the other posters or the loading step.
                    failed++;
                    Logger.Error($"Poster {poster.name}: {path} could not be read; the poster keeps the game's texts.", e);
                    continue;
                }

                try
                {
                    PosterTextData[] game = poster.textData ?? new PosterTextData[0];
                    foreach (PosterProblem problem in PosterDataReader.Check(poster.name, data, game.Length))
                    {
                        if (problem.IsWarning) { warnings++; Logger.Warning(problem.Message); }
                        else Logger.Info(problem.Message);
                    }

                    if (data.Items == null) continue;
                    int count = Math.Min(data.Items.Count, game.Length);
                    for (int i = 0; i < count; i++)
                    {
                        PosterItemData? item = data.Items[i];
                        if (item == null || game[i] == null) continue;
                        if (ApplyItem(poster.name, i, item, game[i], allFonts, styleChanges)) warnings++;
                    }

                    applied++;
                    Logger.Info($"Poster {poster.name} updated ({count} text items).");
                }
                catch (Exception e)
                {
                    // The final catch per poster (1.5.5 had one): one broken poster (for example a font asset that cannot
                    // be created) is one error line, and the other posters are still applied. Items before the failure
                    // keep their new values.
                    failed++;
                    Logger.Error($"Poster {poster.name}: applying {path} failed; the rest of this poster keeps the game's values.", e);
                }
            }

            int unused = 0;
            foreach (string folder in Directory.GetDirectories(postersPath))
            {
                string name = Path.GetFileName(folder);
                if (usedFolders.Contains(name) || !File.Exists(Path.Combine(folder, PosterFileName))) continue;
                unused++;
                Logger.Info($"Poster folder {name}: no PosterObject of that name in the game.");
            }

            // One always-on summary line: a tour can compare it between stages.
            Logger.ForceInfo($"Posters: {applied} updated, {failed} unreadable, {warnings} warnings, {unused} folders without a game poster, " +
                             $"{styleChanges.Count} items with style/alignment other than the game's " +
                             (ApplyStyleAndAlignment ? "(applied)" : "(not applied)") +
                             (styleChanges.Count > 0 ? ": " + string.Join(", ", styleChanges.ToArray()) : "."));
        }

        /// <returns>True when a warning was logged (the item's font was not available).</returns>
        private static bool ApplyItem(string poster, int index, PosterItemData item, PosterTextData target, TMP_FontAsset[] allFonts, List<string> styleChanges)
        {
            if (item.TextKey != null) target.textKey = item.TextKey;
            if (item.Position?.X != null && item.Position.Z != null) target.position = new IntVector2(item.Position.X.Value, item.Position.Z.Value);
            if (item.Size?.X != null && item.Size.Z != null) target.size = new IntVector2(item.Size.X.Value, item.Size.Z.Value);
            if (item.FontSize.HasValue && item.FontSize.Value >= 0) target.fontSize = item.FontSize.Value;
            if (item.Color?.R != null && item.Color.G != null && item.Color.B != null && item.Color.A != null)
                target.color = new Color(item.Color.R.Value, item.Color.G.Value, item.Color.B.Value, item.Color.A.Value);

            if (item.Style.HasValue && PosterDataReader.IsValidStyle(item.Style.Value) && (int)target.style != item.Style.Value)
            {
                styleChanges.Add($"{poster}[{index}].style {(int)target.style}->{item.Style.Value}");
                if (ApplyStyleAndAlignment) target.style = (FontStyles)item.Style.Value;
            }

            if (item.Alignment.HasValue && PosterDataReader.IsValidAlignment(item.Alignment.Value) && (int)target.alignment != item.Alignment.Value)
            {
                styleChanges.Add($"{poster}[{index}].alignment {(int)target.alignment}->{item.Alignment.Value}");
                if (ApplyStyleAndAlignment) target.alignment = (TextAlignmentOptions)item.Alignment.Value;
            }

            if (string.IsNullOrEmpty(item.FontName)) return false;

            TMP_FontAsset? font = PosterFonts.Resolve(item.FontName!, allFonts);
            if (font != null)
            {
                target.font = font;
                return false;
            }

            // Fallback (for example CyrillicPlus older than 1.3 cannot bake the font).
            TMP_FontAsset? fallback = string.IsNullOrEmpty(item.FallbackFontName) ? null : PosterFonts.Resolve(item.FallbackFontName!, allFonts);
            if (fallback != null)
            {
                target.font = fallback;
                if (item.FallbackFontSize.HasValue && item.FallbackFontSize.Value > 0) target.fontSize = item.FallbackFontSize.Value;
            }

            Logger.Warning($"Poster {poster} item {index}: font '{item.FontName}' not available, " +
                           (fallback != null ? $"using the fallback '{fallback.name}'." : "keeping the poster's own font."));
            return true;
        }
    }
}
