using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The game's options menu (<c>OptionsMenu</c>): the main-menu copy in the MainMenu scene and the pause-menu copy in
    /// the CoreGameManager prefab share this layout. Paths are relative to the OptionsMenu object; each game page
    /// (General, Audio, Graphics, ControlsTemp, Data) is listed by name, so pages that the Dev API or other mods add to
    /// the same menu are never touched. Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/>.
    /// </summary>
    internal static class OptionsTables
    {
        public static readonly BindingTable Options = new BindingTable("options",
            // General: the longer Russian "reduce flashing" label is moved up and its click area widened.
            new BindingEntry("General/FlashToggle/ToggleText") { AnchoredPosition = new Vector2(-8f, 12f) },
            new BindingEntry("General/FlashToggle/HotSpot") { SizeDelta = new Vector2(232f, 60f) },

            // Graphics.
            new BindingEntry("Graphics/PixelFilterToggle/HotSpot") { AnchoredPosition = new Vector2(-14f, -20f), SizeDelta = new Vector2(300f, 60f) },
            new BindingEntry("Graphics/FullScreenToggle/ToggleText") { AnchoredPosition = new Vector2(-6f, 0f) },
            new BindingEntry("Graphics/FullScreenToggle/HotSpot") { SizeDelta = new Vector2(265f, 32f) },
            // The only apply button of the game's own pages (Graphics). A Dev API page makes its own "ApplyButton"
            // (CustomOptionsCategory.CreateApplyButton); it belongs to that page and is left as it is.
            new BindingEntry("Graphics/ApplyButton") { AnchoredPosition = new Vector2(115f, -160f), SizeDelta = new Vector2(140f, 32f) },
            new BindingEntry("Graphics/ApplyButton/ApplyText") { SizeDelta = new Vector2(132f, 32f) },

            // Controls (the page with the control-mapper buttons). Their texts have no game key.
            new BindingEntry("ControlsTemp/MapperButton") { SizeDelta = new Vector2(370f, 32f) },
            new BindingEntry("ControlsTemp/MapperButton/MapperButton") { Key = "TWGS_Menu_MapperButtonText", AnchoredPosition = new Vector2(5f, 0f), SizeDelta = new Vector2(400f, 32f) },
            new BindingEntry("ControlsTemp/SteamButton") { SizeDelta = new Vector2(355f, 32f) },
            new BindingEntry("ControlsTemp/SteamButton/SteamInputButton") { Key = "TWGS_Menu_SteamInputText", AnchoredPosition = new Vector2(4f, 0f), SizeDelta = new Vector2(360f, 32f) },
            new BindingEntry("ControlsTemp/SteamButton/SteamDesc") { Key = "TWGS_Menu_SteamDescText", SizeDelta = new Vector2(340f, 128f) },

            // Data: the three buttons are spaced for the longer Russian labels.
            new BindingEntry("Data/Main/DeleteFileButton") { AnchoredPosition = new Vector2(0f, -123f) },
            new BindingEntry("Data/Main/ResetTripScoresButton") { AnchoredPosition = new Vector2(0f, -65f), OffsetMin = new Vector2(-160f, -110f) },
            new BindingEntry("Data/Main/ResetEndlessScoresButton") { AnchoredPosition = new Vector2(0f, -10f), OffsetMin = new Vector2(-160f, -60f) });
    }
}
