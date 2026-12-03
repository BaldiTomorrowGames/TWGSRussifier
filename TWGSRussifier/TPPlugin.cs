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
        public static Dictionary<string, AudioClip> AllClips { get; private set; } = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
        private Harmony? harmonyInstance = null!;
        private const string expectedGameVersion = "0.14.7";

        private static readonly string[] menuTextureNames =
        {
            "About_Lit", "About_Unlit",
            "Options_Lit", "Options_Unlit",
            "Play_Lit", "Play_Unlit",
            "TempMenu_Low"
        };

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

            VersionCheck.CheckGameVersion(expectedGameVersion);

            string modPath = AssetLoader.GetModPath(this);
            string langPath = Path.Combine(modPath, "Language", "Russian");
            if (Directory.Exists(langPath))
            {
                API.Logger.Info($"Loading the localization folder {langPath}");
                AssetLoader.LoadLocalizationFolder(langPath, Language.English);
            }
            else
            {
                API.Logger.Error($"Localization folder not found: {langPath}. The game stays in English.");
            }

            LoadingEvents.RegisterOnAssetsLoaded(Info, OnAssetsLoaded(), LoadingEventOrder.Post);
            
            gameObject.AddComponent<MenuTextureManager>();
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

            yield return "Загрузка текстур...";
            ApplyAllTextures();

            yield return "Загрузка звуков...";
            if (ConfigManager.AreSoundsEnabled())
            {
                string audiosPath = Path.Combine(modPath, "Audios");
                if (!Directory.Exists(audiosPath))
                {
                    API.Logger.Warning($"Audio folder not found: {audiosPath}. Sounds are not replaced.");
                }
                else
                {
                    API.Logger.Info($"Caching and replacing sounds from {audiosPath}");

                    string[] audioFiles = Directory.GetFiles(audiosPath, "*.wav").Concat(Directory.GetFiles(audiosPath, "*.ogg")).ToArray();
                    foreach (string audioFile in audioFiles)
                    {
                        string clipName = Path.GetFileNameWithoutExtension(audioFile);
                        if (!AllClips.ContainsKey(clipName))
                        {
                            AudioClip newClip = AssetLoader.AudioClipFromFile(audioFile);
                            if (newClip)
                            {
                                newClip.name = clipName;
                                AllClips.Add(clipName, newClip);
                                API.Logger.Info($"Audio clip '{clipName}' cached.");
                            }
                            else
                            {
                                API.Logger.Warning($"Audio file could not be loaded: {audioFile}");
                            }
                        }
                    }

                    SoundObject[] allSounds = Resources.FindObjectsOfTypeAll<SoundObject>();
                    foreach (SoundObject soundObject in allSounds)
                    {
                        // A file may be named after the sound object or after its clip (Ben_Skip_Away / Ben_Skip_SkipAway).
                        if (AllClips.TryGetValue(soundObject.name, out AudioClip newClip) ||
                            (soundObject.soundClip != null && AllClips.TryGetValue(soundObject.soundClip.name, out newClip)))
                        {
                            soundObject.soundClip = newClip;
                            API.Logger.Info($"Sound '{soundObject.name}' replaced.");
                        }
                    }
                }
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

        public void ApplyMenuTextures()
        {
            if (!ConfigManager.AreTexturesEnabled()) return;

            string modPath = AssetLoader.GetModPath(this);
            string texturesPath = Path.Combine(modPath, "Textures");

            if (Directory.Exists(texturesPath))
            {
                API.Logger.Info("Applying the main-menu textures again...");
                Texture2D[] allGameTextures = Resources.FindObjectsOfTypeAll<Texture2D>();
                foreach (string textureName in menuTextureNames)
                {
                    Texture2D originalTexture = allGameTextures.FirstOrDefault(t => t.name == textureName);
                    if (originalTexture != null)
                    {
                        string textureFile = Path.Combine(texturesPath, textureName + ".png");
                        if (File.Exists(textureFile))
                        {
                            try
                            {
                                Texture2D newTexture = AssetLoader.TextureFromFile(textureFile);
                                if (newTexture != null)
                                {
                                    if (originalTexture.width != newTexture.width || originalTexture.height != newTexture.height)
                                    {
                                        API.Logger.Warning($"Texture '{textureName}' not replaced: the file is {newTexture.width}x{newTexture.height}, the game's texture is {originalTexture.width}x{originalTexture.height}.");
                                        continue;
                                    }

                                    newTexture = AssetLoader.AttemptConvertTo(newTexture, originalTexture.format);
                                    AssetLoader.ReplaceTexture(originalTexture, newTexture);
                                }
                                else
                                {
                                    API.Logger.Warning($"Texture file could not be loaded: {textureFile}");
                                }
                            }
                            catch (Exception e)
                            {
                                API.Logger.Error($"Main-menu texture '{textureName}' could not be replaced from {textureFile}.", e);
                            }
                        }
                    }
                }
            }
        }

        public void ApplyAllTextures()
        {
            if (!ConfigManager.AreTexturesEnabled()) return;

            string modPath = AssetLoader.GetModPath(this);
            string texturesPath = Path.Combine(modPath, "Textures");

            if (Directory.Exists(texturesPath))
            {
                API.Logger.Info($"Replacing textures from {texturesPath}");
                
                Texture2D[] allGameTextures = Resources.FindObjectsOfTypeAll<Texture2D>();
                string[] textureFiles = Directory.GetFiles(texturesPath, "*.png", SearchOption.AllDirectories);

                foreach (string textureFile in textureFiles)
                {
                    string textureName = Path.GetFileNameWithoutExtension(textureFile);
                    Texture2D originalTexture = allGameTextures.FirstOrDefault(t => t.name == textureName);

                    if (originalTexture != null)
                    {
                        try
                        {
                            Texture2D newTexture = AssetLoader.TextureFromFile(textureFile);
                            if (newTexture != null)
                            {
                                if (originalTexture.width != newTexture.width || originalTexture.height != newTexture.height)
                                {
                                    API.Logger.Warning($"Texture '{textureName}' not replaced: the file is {newTexture.width}x{newTexture.height}, the game's texture is {originalTexture.width}x{originalTexture.height}.");
                                    continue;
                                }

                                newTexture = AssetLoader.AttemptConvertTo(newTexture, originalTexture.format);
                                AssetLoader.ReplaceTexture(originalTexture, newTexture);
                                API.Logger.Info($"Texture '{textureName}' replaced.");
                            }
                            else
                            {
                                API.Logger.Warning($"Texture file could not be loaded: {textureFile}");
                            }
                        }
                        catch (Exception e)
                        {
                            API.Logger.Error($"Texture '{textureName}' could not be replaced from {textureFile}.", e);
                        }
                    }
                    else
                    {
                        API.Logger.Warning($"No game texture named '{textureName}' for the file {textureFile}");
                    }
                }
            }
            else
            {
                API.Logger.Warning($"Texture folder not found: {texturesPath}. Textures are not replaced.");
            }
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
