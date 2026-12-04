using BepInEx;
using TWGSRussifier.API;
using HarmonyLib;
using MTM101BaldAPI.Registers;
using MTM101BaldAPI.AssetTools;
using System.IO;
using UnityEngine;
using System.Collections;
using System.Linq;
using System;
using System.Collections.Generic;
using TMPro;

namespace TWGSRussifier
{
    [Serializable]
    public class PosterTextData
    {
        public string textKey = string.Empty;
        public IntVector2 position;
        public IntVector2 size;
        public int fontSize;
        public Color color;
        // Optional: a game font name (for example COMIC_18_Pro) or "CyrillicPlus:ComicSansBold:15", a font baked at
        // that size (see PosterFonts). Empty: the poster's font is not changed.
        public string fontName = string.Empty;
        // Optional: a game font and size to use when fontName cannot be resolved.
        public string fallbackFontName = string.Empty;
        public int fallbackFontSize;
    }

    [Serializable]
    public class PosterTextTable
    {
        public List<PosterTextData> items = new List<PosterTextData>();
    }

    [BepInPlugin(RussifierTemp.ModGUID, RussifierTemp.ModName, RussifierTemp.ModVersion)]
    [BepInDependency("mtm101.rulerp.bbplus.baldidevapi", BepInDependency.DependencyFlags.HardDependency)]
    [BepInProcess("BALDI.exe")]
    public class TPPlugin : BaseUnityPlugin
    {
        public static TPPlugin Instance { get; private set; } = null!;
        private Harmony? harmonyInstance = null!;
        private const string expectedGameVersion = "0.14.7";

        void Awake()
        {
            Instance = this;
            API.Logger.Init(Logger);
            ConfigManager.Initialize(this, Logger);

            API.Logger.Info($"{RussifierTemp.ModName} {RussifierTemp.ModVersion} starting. " +
                           $"Textures: {(ConfigManager.AreTexturesEnabled() ? "on" : "off")}, " +
                           $"sounds: {(ConfigManager.AreSoundsEnabled() ? "on" : "off")}, " +
                           $"verbose log: {(ConfigManager.IsLoggingEnabled() ? "on" : "off")}.");

            harmonyInstance = new Harmony(RussifierTemp.ModGUID);
            harmonyInstance.PatchAll();
            Patches.BindingHooks.RegisterSceneTables();

            VersionCheck.CheckGameVersion(expectedGameVersion);

            string modPath = AssetLoader.GetModPath(this);
            string langPath = Path.Combine(modPath, "Language", "Russian");
            if (Directory.Exists(langPath))
            {
                API.Logger.Info($"Loading the localization folder {langPath}");
                AssetLoader.LoadLocalizationFolder(langPath, Language.English);

                // Plural forms (stage 7): after the folder is queued, so the callback's fallback texts overwrite the raw
                // [[i:one|few|many]] markup; then the game methods that format those texts are redirected.
                API.PluralLocalization.Register(langPath, Language.English);
                Patches.PluralCallSites.Apply(harmonyInstance);
            }
            else
            {
                API.Logger.Error($"Localization folder not found: {langPath}. The game stays in English.");
            }

            LoadingEvents.RegisterOnAssetsLoaded(Info, OnAssetsLoaded(), LoadingEventOrder.Post);
        }

        private IEnumerator OnAssetsLoaded()
        {
            // Dev API loading bar (ModLoadingScreenManager.BeginLoadEnumerator): the first int is the number of steps,
            // the first string is only the opening caption, and every later string is one step. So: 3 steps
            // (textures, sounds, posters), and one more step announced before the DEBUG-only poster scan.
            yield return 3;

            yield return "Загрузка ресурсов русификатора...";
            API.Logger.Info("Loading the mod's resources...");

            string modPath = AssetLoader.GetModPath(this);

            // Textures and sounds: two steps. A later language switch skips this one call in English mode.
            foreach (string step in ResourceService.LoadAndApply(modPath))
            {
                yield return step;
            }

            yield return "Обновление плакатов...";
            UpdatePosters(modPath);

#if DEBUG
            if (ConfigManager.IsDevModeEnabled())
            {
                yield return 1;
                yield return "Сканирование новых постеров (DEV MODE)...";
                PosterScanner.ScanAndExportNewPosters(modPath);
            }
#endif

            API.Logger.Info("Mod resources loaded.");
        }

        private void UpdatePosters(string modPath)
        {
            string postersPath = Path.Combine(modPath, "PosterFiles");
            if (!Directory.Exists(postersPath))
            {
                API.Logger.Warning($"Poster folder not found: {postersPath}. Posters are not translated.");
                return;
            }

            API.Logger.Info("Updating posters...");
            PosterObject[] allPosters = Resources.FindObjectsOfTypeAll<PosterObject>();
            TMP_FontAsset[] allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            foreach (PosterObject poster in allPosters)
            {
                string posterDataPath = Path.Combine(postersPath, poster.name, "PosterData.json");
                if (File.Exists(posterDataPath))
                {
                    try
                    {
                        PosterTextTable? posterData = JsonUtility.FromJson<PosterTextTable>(File.ReadAllText(posterDataPath));
                        
                        if (posterData != null)
                        {
                            for (int i = 0; i < Math.Min(posterData.items.Count, poster.textData.Length); i++)
                            {
                                var sourceData = poster.textData[i];
                                var modifiedData = posterData.items[i];
                                
                                sourceData.textKey = modifiedData.textKey;
                                sourceData.position = new IntVector2(modifiedData.position.x, modifiedData.position.z);
                                sourceData.size = new IntVector2(modifiedData.size.x, modifiedData.size.z);
                                sourceData.fontSize = modifiedData.fontSize;
                                sourceData.color = modifiedData.color;

                                if (!string.IsNullOrEmpty(modifiedData.fontName))
                                {
                                    TMP_FontAsset? font = PosterFonts.Resolve(modifiedData.fontName, allFonts);
                                    if (font != null)
                                    {
                                        sourceData.font = font;
                                    }
                                    else
                                    {
                                        // Fallback (for example CyrillicPlus older than 1.3 cannot bake the font).
                                        TMP_FontAsset? fallback = PosterFonts.Resolve(modifiedData.fallbackFontName, allFonts);
                                        if (fallback != null)
                                        {
                                            sourceData.font = fallback;
                                            if (modifiedData.fallbackFontSize > 0) sourceData.fontSize = modifiedData.fallbackFontSize;
                                        }
                                        API.Logger.Warning($"Poster {poster.name}: font '{modifiedData.fontName}' not available, " +
                                            (fallback != null ? $"using the fallback '{fallback.name}'." : "keeping the poster's own font."));
                                    }
                                }
                            }

                            API.Logger.Info($"Poster {poster.name} updated.");
                        }
                        else
                        {
                            API.Logger.Warning($"Poster {poster.name}: {posterDataPath} holds no data.");
                        }
                    }
                    catch (Exception ex)
                    {
                        API.Logger.Error($"Poster {poster.name} could not be updated from {posterDataPath}.", ex);
                    }
                }
            }
            API.Logger.Info("Posters updated.");
        }

        void OnDestroy()
        {
            if (harmonyInstance != null)
            {
                harmonyInstance.UnpatchSelf();
                harmonyInstance = null;
            }
        }
    }
}
