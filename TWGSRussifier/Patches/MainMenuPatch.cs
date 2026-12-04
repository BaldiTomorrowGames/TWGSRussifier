using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TWGSRussifier.API;
using TWGSRussifier.UI;
using UnityEngine;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// The main menu's own texts are bound by Tables/MainMenuTables.cs. This patch only adds the mod's element
    /// (<see cref="ModInfoMenu"/>) once per main-menu scene, after the Dev API has written its label into
    /// <c>Menu/Reminder</c> (InjectAPIMainName, a postfix on the same method). <c>Menu/Reminder</c> is left to the Dev API.
    /// </summary>
    // Kept in English mode and while the translation is off (no CyrillicPlus): the mod button, its links and the
    // update check stay, so the player can see which mod is installed and switch the language back (decision 9).
    [HarmonyPatch(typeof(MainMenu), "Start")]
    [KeepInEnglishMode]
    internal static class MainMenuPatch
    {
        private const string DevApiGuid = "mtm101.rulerp.bbplus.baldidevapi";
        private const string MenuObjectName = "Menu";

        [HarmonyPostfix]
        [HarmonyAfter(DevApiGuid)]
        private static void Postfix(MainMenu __instance)
        {
            if (__instance.gameObject.name != MenuObjectName)
            {
                API.Logger.Info($"Main menu: MainMenu on '{__instance.gameObject.name}' is not the main menu; the mod button is not added there.");
                return;
            }

            try
            {
                ModInfoMenu.Build(__instance.transform);
            }
            catch (Exception e)
            {
                // The menu itself must keep working; the mod button is then missing and the log says why.
                API.Logger.Error("Main menu: the mod button could not be built.", e);
            }
        }

        // A separate method that is never inlined, so that test tools can replace it and press the links without
        // opening a browser (the probe's "linkguard" patches TWGSRussifier.Patches.MainMenuPatch.OpenLink by name).
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void OpenLink(string url)
        {
            Application.OpenURL(url);
        }
    }
}
