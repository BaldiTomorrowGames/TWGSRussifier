using HarmonyLib;
using TMPro;
using TWGSRussifier.API;
using TWGSRussifier.Tables;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// The elevator's floor display. The game writes CoreGameManager.sceneObject.levelTitle into the private floorText
    /// (decomp-0147/ElevatorScreen.cs:173-176; called from Start, Update and the error branch, lines 104, 141, 152).
    /// This postfix writes the translated title over it. It never changes SceneObject.levelTitle: the Dev API and other
    /// mods identify floors by that string (GeneratorManagement.Invoke(levelTitle, ...),
    /// api-1132/MTM101BaldAPI/ModLoadingScreenManager.cs:263), and 1.5.5 rewrote it for the rest of the session.
    /// No reflection into other mods: a floor of another mod is translated when its SceneObject name is in
    /// <see cref="FloorTables.TitleKeys"/>; otherwise the mod's own title stays.
    /// Replaces FloorsPatch (1.5.5), including its BBTimesManager.CurrentLevel reflection.
    /// </summary>
    [HarmonyPatch(typeof(ElevatorScreen), nameof(ElevatorScreen.UpdateFloorDisplay))]
    internal static class FloorTitlePatch
    {
        private static AccessTools.FieldRef<ElevatorScreen, TMP_Text>? _floorText;

        private static bool Prepare()
        {
            if (_floorText != null) return true;

            if (!ModState.RussianTextActive) return false;

            System.Reflection.FieldInfo? field = AccessTools.DeclaredField(typeof(ElevatorScreen), "floorText");
            if (field == null || field.FieldType != typeof(TMP_Text))
            {
                API.Logger.Warning("ElevatorScreen.floorText (TMP_Text) was not found: floor titles in the elevator stay as the game writes them.");
                return false;
            }

            _floorText = AccessTools.FieldRefAccess<ElevatorScreen, TMP_Text>(field.Name);
            return true;
        }

        private static void Postfix(ElevatorScreen __instance)
        {
            if (_floorText == null) return;

            CoreGameManager core = Singleton<CoreGameManager>.Instance;
            SceneObject? scene = core != null ? core.sceneObject : null;
            if (scene == null || !FloorTables.TitleKeys.TryGetValue(scene.name, out string key)) return;

            string? title = GameText.TryGet(key);
            TMP_Text text = _floorText(__instance);
            if (title != null && text != null) text.text = title;
        }
    }
}
