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

        /// <summary>
        /// Pause screen: once per CoreGameManager instance (the prefab is instantiated anew for every game start and
        /// lives until the game returns to the menu), through its <c>pauseScreen</c> field. The screen is inactive here
        /// and pausing is still disabled, so nothing is shown or toggled.
        /// </summary>
        [HarmonyPatch(typeof(CoreGameManager), "Start")]
        private static class CoreGameManagerStart
        {
            [HarmonyPostfix]
            private static void Postfix(CoreGameManager __instance)
            {
                BindingService.Apply(__instance.pauseScreen != null ? __instance.pauseScreen.transform : null, PauseTables.Pause);
            }
        }

        /// <summary>
        /// Elevator screen: once per ElevatorScreen instance (one is instantiated for every elevator ride; the pit stop
        /// keeps its instance and only calls <c>Reinit</c>, which does not run <c>Start</c> again). At this moment the
        /// results board and the error text are inactive, so their TextLocalizers translate when the game first shows
        /// them, like the game's own texts. The results appear only after the intro, the door animation and the board's
        /// swing (ElevatorScreen.Results), so nothing is shown before the binding.
        /// </summary>
        [HarmonyPatch(typeof(ElevatorScreen), "Start")]
        private static class ElevatorScreenStart
        {
            [HarmonyPostfix]
            private static void Postfix(ElevatorScreen __instance)
            {
                BindingService.Apply(__instance, ElevatorTables.Elevator);
            }
        }
    }
}
