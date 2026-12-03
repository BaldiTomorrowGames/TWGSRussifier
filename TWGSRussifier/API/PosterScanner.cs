using System;
using System.IO;
using UnityEngine;

namespace TWGSRussifier.API
{
#if DEBUG
    /// <summary>Developer tool (DEBUG builds, dev mode on): writes PosterData.json for posters that have none yet.</summary>
    public static class PosterScanner
    {
        /// <param name="modPath">The mod's data folder.</param>
        public static void ScanAndExportNewPosters(string modPath)
        {
            if (!ConfigManager.IsDevModeEnabled())
            {
                Logger.Debug("Dev mode is off; poster scan skipped.");
                return;
            }

            string postersPath = Path.Combine(modPath, "PosterFiles");
            if (!Directory.Exists(postersPath))
            {
                Directory.CreateDirectory(postersPath);
                Logger.ForceInfo($"[DEV MODE] Created the poster folder {postersPath}");
            }

            Logger.ForceInfo("=== POSTER SCAN (DEV MODE) ===");
            PosterObject[] allPosters = Resources.FindObjectsOfTypeAll<PosterObject>();
            Logger.ForceInfo($"Posters in the game: {allPosters.Length}; folder: {postersPath}");
            Logger.ForceInfo("---");

            int newPostersCount = 0;
            int existingPostersCount = 0;
            int errorCount = 0;

            foreach (PosterObject poster in allPosters)
            {
                try
                {
                    string posterFolderPath = Path.Combine(postersPath, poster.name);
                    string posterDataPath = Path.Combine(posterFolderPath, "PosterData.json");

                    if (File.Exists(posterDataPath))
                    {
                        existingPostersCount++;
                        continue;
                    }

                    newPostersCount++;
                    Logger.ForceInfo($"New poster: {poster.name}");

                    if (!Directory.Exists(posterFolderPath))
                    {
                        Directory.CreateDirectory(posterFolderPath);
                        Logger.ForceInfo($"  created folder {posterFolderPath}");
                    }

                    ExportPosterData(poster, posterDataPath);
                    LogPosterDetails(poster);
                    Logger.ForceInfo("---");
                }
                catch (Exception ex)
                {
                    errorCount++;
                    Logger.Error($"[DEV MODE] Poster '{poster.name}' could not be exported.", ex);
                }
            }

            Logger.ForceInfo("=== POSTER SCAN DONE ===");
            Logger.ForceInfo($"Posters in the game: {allPosters.Length}, already exported: {existingPostersCount}, new: {newPostersCount}");

            if (errorCount > 0)
            {
                Logger.Warning($"[DEV MODE] Poster scan errors: {errorCount}");
            }

            if (newPostersCount > 0)
            {
                Logger.Warning($"[DEV MODE] {newPostersCount} new posters exported. Translate them in PosterFiles, then turn dev mode off in the config.");
            }
            else
            {
                Logger.ForceInfo("No new posters.");
            }
        }

        private static void ExportPosterData(PosterObject poster, string outputPath)
        {
            PosterTextTable posterTable = new PosterTextTable();

            if (poster.textData != null && poster.textData.Length > 0)
            {
                foreach (var textData in poster.textData)
                {
                    PosterTextData exportData = new PosterTextData
                    {
                        textKey = textData.textKey,
                        position = new IntVector2(textData.position.x, textData.position.z),
                        size = new IntVector2(textData.size.x, textData.size.z),
                        fontSize = textData.fontSize,
                        color = textData.color
                    };

                    posterTable.items.Add(exportData);
                }
            }

            string json = JsonUtility.ToJson(posterTable, true);
            File.WriteAllText(outputPath, json);

            Logger.ForceInfo($"  wrote {outputPath} ({posterTable.items.Count} text items)");
        }

        private static void LogPosterDetails(PosterObject poster)
        {
            if (poster.textData == null) return;
            for (int i = 0; i < poster.textData.Length; i++)
            {
                var textData = poster.textData[i];
                Logger.Debug($"  item {i}: key='{textData.textKey}', fontSize={textData.fontSize}, pos=({textData.position.x}, {textData.position.z})");
            }
        }
    }
#endif
}
