using HarmonyLib;
using TWGSRussifier.API;
using TWGSRussifier.Tables;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// The moments at which binding tables are applied. Each hook only hands its root object and table to
    /// <see cref="BindingService"/>.
    /// </summary>
    internal static class BindingHooks
    {
        /// <summary>
        /// Options menu: once per OptionsMenu instance (main menu and pause menu), when the game wakes it.
        /// At this moment the page objects that are still inactive have not woken, so the game's TextLocalizers that the
        /// table attaches translate when their page is first shown, exactly like the game's own texts.
        /// Pages that the Dev API adds in its own Awake postfix are not in the table and stay as their mod made them.
        /// </summary>
        [HarmonyPatch(typeof(OptionsMenu), "Awake")]
        private static class OptionsMenuAwake
        {
            [HarmonyPostfix]
            private static void Postfix(OptionsMenu __instance)
            {
                BindingService.Apply(__instance, OptionsTables.Options);
            }
        }
    }
}
