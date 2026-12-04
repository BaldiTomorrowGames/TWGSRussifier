using System.Collections.Generic;
using HarmonyLib;
using TWGSRussifier.API;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// The start-up warning screen. The Dev API owns the screen and its page list (its prefixes on WarningScreen.Start
    /// and Advance replace the game's methods, api-1132/MTM101BaldAPI.Patches/WarningScreenStartPatch.cs and
    /// WarningScreenAdvancePatch.cs); this patch only translates what was written, in postfixes, which Harmony runs
    /// even when a prefix skipped the original. The English literals and the rules are in <see cref="WarningText"/>;
    /// the texts are the keys Men_Warning and TWGS_Warning_*.
    /// Replaces the 1.5.5 copy of the Dev API's patches (WarningScreenPatches.cs), whose private page list never
    /// received AddWarningScreen pages, and its hard-coded Russian strings.
    /// </summary>
    [HarmonyPatch(typeof(WarningScreen))]
    internal static class WarningScreenTextPatch
    {
        private const string DevApiGuid = "mtm101.rulerp.bbplus.baldidevapi";

        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        [HarmonyAfter(DevApiGuid)]
        private static void StartPostfix(WarningScreen __instance)
        {
            if (!ModState.RussianTextActive || __instance.textBox == null) return;

            InputManager input = Singleton<InputManager>.Instance;
            // The same call as decomp-0147/WarningScreen.cs:21 and the Dev API's copy of it. "Press {0} to continue": the
            // button name sits in a sentence, so the accusative form is asked for (InputNames; Steam's own names have no
            // key and stay as Steam shows them).
            string? steamButton = null;
            if (input != null && input.SteamInputActive)
            {
                using (InputNames.Accusative())
                {
                    steamButton = input.GetInputButtonName("MouseSubmit", "Interface", false);
                }
            }

            string? page = WarningText.FirstPage(steamButton, GameText.TryGet, out string? problem);
            if (problem != null) API.Logger.Warning("Warning screen: " + problem);
            if (page != null) __instance.textBox.text = page;
        }

        [HarmonyPatch("Advance")]
        [HarmonyPostfix]
        [HarmonyAfter(DevApiGuid)]
        private static void AdvancePostfix(WarningScreen __instance)
        {
            if (!ModState.RussianTextActive || __instance.textBox == null) return;

            var problems = new List<string>();
            string text = __instance.textBox.text;
            string page = WarningText.Page(text, GameText.TryGet, body => DependencyCheck.Warnings.Translate(body, GameText.TryGet, problems), problems);
            foreach (string problem in problems) API.Logger.Warning("Warning screen: " + problem);
            if (page != text) __instance.textBox.text = page;
        }
    }
}
