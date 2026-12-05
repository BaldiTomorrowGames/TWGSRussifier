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
    [BepInPlugin(RussifierTemp.ModGUID, RussifierTemp.ModName, RussifierTemp.ModVersion)]
    [BepInDependency("mtm101.rulerp.bbplus.baldidevapi", BepInDependency.DependencyFlags.HardDependency)]
    // CyrillicPlus is a soft dependency (owner's decision 2). Declaring it makes BepInEx load it first when it is
    // installed, so DependencyCheck finds it in Chainloader.PluginInfos; without it the mod loads too.
    [BepInDependency(CyrillicPlusBridge.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("BALDI.exe")]
    public class TPPlugin : BaseUnityPlugin
    {
        public static TPPlugin Instance { get; private set; } = null!;
        private Harmony? harmonyInstance = null!;

        void Awake()
        {
            Instance = this;
            API.Logger.Init(Logger);
            ConfigManager.Initialize(this, Logger);

            API.Logger.Info($"{RussifierTemp.ModName} {RussifierTemp.ModVersion} starting. " +
                           $"Textures: {(ConfigManager.AreTexturesEnabled() ? "on" : "off")}, " +
                           $"sounds: {(ConfigManager.AreSoundsEnabled() ? "on" : "off")}, " +
                           $"verbose log: {(ConfigManager.IsLoggingEnabled() ? "on" : "off")}.");

            // The session's language is decided here, once (decision 9); the page only changes the next start.
            LanguageGate.Initialize(Config);

            harmonyInstance = new Harmony(RussifierTemp.ModGUID);

            // CyrillicPlus and game version, with warning pages on the start-up screen, and the one switch
            // ModState.RussianTextActive (off in English mode and without CyrillicPlus). Must run before anything that
            // shows Russian text.
            DependencyCheck.Run(LanguageGate.IsEnglish);
            bool active = ModState.RussianTextActive;

            // Russian (active): every patch class, as PatchAll did. Otherwise only the classes marked [KeepInEnglishMode]:
            // the mod's menu button and the update check keep working with their English texts (decision 3).
            ModePatcher.PatchForMode(harmonyInstance, typeof(TPPlugin).Assembly, active ? GameLanguageMode.Russian : GameLanguageMode.English);

            string modPath = AssetLoader.GetModPath(this);
            // The language page exists in every mode, with the English texts it falls back to.
            Options.LanguageOptionsPage.Register();
            bool russianQueued = LanguageGate.RegisterLocalization(modPath, active);

            if (!active)
            {
                if (LanguageGate.IsEnglish)
                {
                    API.Logger.ForceInfo("English mode: the mod replaces nothing. Switch back on the Language page of the options menu.");
                }
                else
                {
                    API.Logger.Warning($"The Russian translation is off for this session: {ModState.InactiveReason}. " +
                                       "No texts or posters are replaced" + (DependencyCheck.ResourcesWithoutText ? "; textures and sounds are." : ", nor textures or sounds."));
                }

                if (DependencyCheck.ResourcesWithoutText)
                {
                    LoadingEvents.RegisterOnAssetsLoaded(Info, OnAssetsLoadedResourcesOnly(), LoadingEventOrder.Post);
                }
                return;
            }

            // Controls (input names, Rewired control mapper): applied per target outside the patch classes, so a failing
            // target only leaves its own text English. An unexpected failure must not stop the rest of Awake (scene
            // tables, localization, resources): it is logged and the input names stay English.
            try
            {
                Patches.InputNamePatches.Apply(harmonyInstance);
            }
            catch (Exception e)
            {
                API.Logger.Error("Input names: applying the patches failed; input names and the control mapper stay English.", e);
            }
            Patches.BindingHooks.RegisterSceneTables();
            // Cyrillic letters that touch the next one get one font pixel of room (step 18), in CyrillicPlus's run-time fonts.
            LetterSpacing.Register(this);

            if (russianQueued)
            {
                // Plural forms (stage 7): after the folder is queued, so the callback's fallback texts overwrite the raw
                // [[i:one|few|many]] markup; then the game methods that format those texts are redirected.
                API.PluralLocalization.Register(LanguageGate.RussianFolder(modPath));
                Patches.PluralCallSites.Apply(harmonyInstance);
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
            PosterService.Apply(modPath);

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

        /// <summary>Owner choice Q1 = false only (DependencyCheck.InactiveWithoutCyrillicPlus): textures and sounds
        /// without texts. The loading captions are English, because Cyrillic cannot be drawn in this case.</summary>
        private IEnumerator OnAssetsLoadedResourcesOnly()
        {
            yield return 1;
            yield return "Loading the Russifier's textures and sounds...";
            foreach (string step in ResourceService.LoadAndApply(AssetLoader.GetModPath(this)))
            {
                API.Logger.Info(step);
            }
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
