using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The pause screen of the <c>CoreGameManager</c> prefab. Paths are relative to the object in its <c>pauseScreen</c>
    /// field, which is <c>PauseMenuScreens</c> (the parent of <c>PauseScreen</c>, <c>Options</c> and the Rewired
    /// control mapper; checked with the probe). The pause menu's options pages are a separate <c>OptionsMenu</c>
    /// (<c>PauseMenuScreens/Options</c>) and are bound by <see cref="OptionsTables"/>.
    /// Applied once per CoreGameManager instance (a new one for every game start) by
    /// <see cref="TWGSRussifier.Patches.BindingHooks"/>.
    /// </summary>
    internal static class PauseTables
    {
        public static readonly BindingTable Pause = new BindingTable("pause",
            // The main buttons and labels. The prefab has the game's keys (But_Resume, But_Options, But_Quit, Men_Pause,
            // Men_PauseSeed); the mod's keys keep the texts of 1.5.5 ("Пауза?" instead of the game key's "Пауза?!").
            new BindingEntry("PauseScreen/Main/ResumeButton") { Key = "TWGS_Pause_ResumeButton" },
            new BindingEntry("PauseScreen/Main/OptionsButton") { Key = "TWGS_Pause_OptionsButton" },
            new BindingEntry("PauseScreen/Main/QuitButton") { Key = "TWGS_Pause_QuitButton" },
            new BindingEntry("PauseScreen/Main/PauseLabel") { Key = "TWGS_Pause_PauseLabel" },
            new BindingEntry("PauseScreen/Main/SeedLabel") { Key = "TWGS_Pause_SeedButton" },

            // The quit confirmation (the game writes Men_QuitConfirm or Men_QuitConfirmSaveAvailable into it on every
            // pause, CoreGameManager.Pause): moved up for the longer Russian text.
            new BindingEntry("PauseScreen/QuitConfirm/Text") { AnchoredPosition = new Vector2(0f, 88f) })
        {
            // The pause screen stays inactive until the first pause; 1.5.5 had its texts translated from the start.
            TranslateAtBind = true
        };
    }
}
