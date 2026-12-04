using System;
using System.Collections.Generic;
using System.IO;
using MTM101BaldAPI.AssetTools;
using TWGSRussifier.Text;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Feeds the plural catalog from the mod's language folder and keeps the raw markup out of the game's dictionary.
    /// <para>
    /// The Dev API loads every *.json of the folder into the dictionary (AssetLoader.LoadLocalizationFolder, queued in
    /// TPPlugin.Awake), and then applies the results of every AssetLoader.LocalizationFromFunction callback, which
    /// overwrite existing keys (AssetLoader.LoadAllQueuedLocalization, run from the Dev API's postfix on
    /// LocalizationManager.LoadLocalizedText(string, Language), after every language load). Our callback returns, for
    /// each value with markup, the fallback text (the Many form) and the derived subtitle keys. So no game code ever
    /// reads "[[", and callers the mod does not intercept show the same text as mod 1.5.5 (for example "Итог: 5 очков").
    /// </para>
    /// </summary>
    internal static class PluralLocalization
    {
        /// <summary>
        /// Reads every *.json in <paramref name="langPath"/> in the Dev API's order (Directory.GetFiles; a later file and
        /// a later item win for a duplicate key), builds the catalog, installs it and registers the dictionary callback
        /// for every game language. Call once, next to AssetLoader.LoadLocalizationFolder, and only when the
        /// mod's texts are loaded at all (Russian mode).
        /// </summary>
        public static PluralCatalog Register(string langPath)
        {
            var entries = new List<KeyValuePair<string, string>>();
            foreach (string file in Directory.GetFiles(langPath, "*.json"))
            {
                try
                {
                    LocalizationData data = JsonUtility.FromJson<LocalizationData>(File.ReadAllText(file));
                    if (data == null || data.items == null)
                    {
                        Logger.Warning($"Plural forms: {Path.GetFileName(file)} holds no items.");
                        continue;
                    }
                    foreach (LocalizationItem item in data.items)
                    {
                        if (item != null && item.key != null) entries.Add(new KeyValuePair<string, string>(item.key, item.value ?? string.Empty));
                    }
                }
                catch (Exception e)
                {
                    // The Dev API logs the same file as broken; the plural forms of this file are skipped.
                    Logger.Error($"Plural forms: {file} could not be read; its word forms are not used.", e);
                }
            }

            PluralCatalog catalog = PluralCatalog.Build(entries);
            foreach (string warning in catalog.Warnings) Logger.Warning("Plural forms: " + warning);

            PluralFormat.Warn = message => Logger.Warning("Plural forms: " + message);
            PluralFormat.Install(catalog);
            PluralKeys.Install(catalog, KeyLoaded);

            // A copy per call: the Dev API writes the pairs into the game's dictionary and we keep ours unchanged.
            // For every game language: the Russian folder is queued for every language (LanguageGate), so the table
            // holds the raw markup whatever the player file's subtitle language is.
            AssetLoader.LocalizationFromFunction(lang => new Dictionary<string, string>(catalog.DictionaryOverrides));

            Logger.Info($"Plural forms: {catalog.Count} texts with word forms, {catalog.DictionaryOverrides.Count} dictionary entries.");
            return catalog;
        }

        private static bool KeyLoaded(string key)
        {
            return GameText.HasKey(key);
        }
    }
}
