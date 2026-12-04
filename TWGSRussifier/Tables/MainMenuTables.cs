using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The screens of the game's <c>MainMenu</c> scene that the mod changes. Each screen is a root object of the scene
    /// (a canvas); paths are relative to it. Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/> every time the
    /// scene is loaded (the first start, a return from a game, from the credits, a reload after a save error or a
    /// deleted file), before the game shows any of these screens: <c>MenuInitializer.Start</c> switches on the name
    /// entry or the main menu only after the scene's load event, and the other screens are switched on by buttons.
    /// The keyed texts therefore translate when their screen is first shown, like the game's own texts.
    ///
    /// The values are those of 1.5.5, which set them when each screen was switched on. Entries of 1.5.5 that never
    /// matched anything are left out: the 158x30 size of the new-file button (owner's decision 8: keep today's look),
    /// <c>PickEndlessMap/Random</c> (no such object in 0.14.7) and the key <c>TWGS_Menu_Version</c> on the name entry's
    /// version label (not in the translation, so the label always kept the game's and the Dev API's text).
    ///
    /// <c>Menu/Reminder</c> is not here: the Dev API owns it (its "Modding API" label). The mod's own button is a
    /// separate object, <c>Menu/TWGS_ModInfo</c> (UI/ModInfoMenu, added by Patches/MainMenuPatch).
    /// </summary>
    internal static class MainMenuTables
    {
        public const string SceneName = "MainMenu";

        /// <summary>The main menu. The two test-map buttons are switched off by the game in releases
        /// (MenuInitializer.objectsToDisabledInReleases); they carry baked English text with no game key.</summary>
        public static readonly BindingTable Menu = new BindingTable("main-menu",
            new BindingEntry("StartTest") { Key = "TWGS_Menu_TestMapText", SizeDelta = new Vector2(210f, 32f) },
            new BindingEntry("StartTest_1") { Key = "TWGS_Menu_TestMapText_1", SizeDelta = new Vector2(228f, 32f) });

        /// <summary>The name entry (file list, keyboard, save-error screen). The game moves the new-file button itself
        /// (NameManager.Load sets its position); only the text inside it is changed.</summary>
        public static readonly BindingTable NameEntry = new BindingTable("name-entry",
            new BindingEntry("SaveError/Text (TMP)") { Key = "TWGS_Menu_SaveErrorText" },
            new BindingEntry("ClipboardScreen/NewFileButton/Text (TMP)") { AnchoredPosition = new Vector2(1f, 0f), SizeDelta = new Vector2(150f, 32f) });

        /// <summary>The mode picker and its first-time tutorial prompt: room for the longer Russian labels. The
        /// "Endless" button's box is grown downwards (offsetMin) so that "Бесконечный режим" fits on two lines.</summary>
        public static readonly BindingTable PickMode = new BindingTable("pick-mode",
            new BindingEntry("FieldTrips") { AnchoredPosition = new Vector2(-120f, 3f) },
            new BindingEntry("Tutorial") { AnchoredPosition = new Vector2(120f, 3f) },
            new BindingEntry("Endless") { OffsetMin = new Vector2(-216f, 0f) },
            new BindingEntry("TutorialPrompt/NoButton") { AnchoredPosition = new Vector2(-85f, -105f), SizeDelta = new Vector2(160f, 32f) },
            new BindingEntry("TutorialPrompt/NoButton/Text") { SizeDelta = new Vector2(155f, 32f) },
            new BindingEntry("TutorialPrompt/YesButton") { AnchoredPosition = new Vector2(90f, -105f) });

        /// <summary>Hide and Seek: the wider "continue saved game" button.</summary>
        public static readonly BindingTable HideSeekMenu = new BindingTable("hide-seek-menu",
            new BindingEntry("MainContinue") { SizeDelta = new Vector2(380f, 32f) });

        /// <summary>The challenge picker.</summary>
        public static readonly BindingTable PickChallenge = new BindingTable("pick-challenge",
            new BindingEntry("Stealthy") { SizeDelta = new Vector2(175f, 32f) });

        /// <summary>The endless-level picker: its title is baked English text with no game key.</summary>
        public static readonly BindingTable PickEndlessMap = new BindingTable("pick-endless-map",
            new BindingEntry("Text (TMP)") { Key = "TWGS_Menu_EndlessMapText" });

        /// <summary>The About screen: every text is baked English text with no game key, and the game never writes them
        /// from code. The anniversary and roadmap buttons are switched off in the scene data; they are keyed anyway so
        /// that they are Russian if a game update shows them. The save-folder text box is narrowed from 200 to 150 px
        /// (1.5.5's value, which the Russian line breaks are made for). 1.5.5 bound this screen each time it was switched
        /// on; the binding at scene load gives the same result before the screen is first shown.</summary>
        public static readonly BindingTable About = new BindingTable("about",
            new BindingEntry("DevUpdateTitle") { Key = "TWGS_About_DevUpdateTitle" },
            new BindingEntry("DevUpdateText") { Key = "TWGS_About_DevUpdateText" },
            new BindingEntry("Credits") { Key = "TWGS_About_CreditsText" },
            new BindingEntry("WebsiteButton") { Key = "TWGS_About_WebsiteButtonText" },
            new BindingEntry("DevlogsButton") { Key = "TWGS_About_DevlogsButtonText" },
            new BindingEntry("BugsButton") { Key = "TWGS_About_BugsButtonText" },
            new BindingEntry("SaveFolderButton") { Key = "TWGS_About_SaveFolderButtonText", SizeDelta = new Vector2(150f, 50f) },
            new BindingEntry("AnniversaryButton") { Key = "TWGS_About_AnniversaryButtonText" },
            new BindingEntry("RoadmapButton") { Key = "TWGS_About_RoadmapButtonText" });

        /// <summary>Root object name -> table, in the order they are applied.</summary>
        public static readonly SceneRootBinding[] Roots =
        {
            new SceneRootBinding("Menu", Menu),
            new SceneRootBinding("NameEntry", NameEntry),
            new SceneRootBinding("PickMode", PickMode),
            new SceneRootBinding("HideSeekMenu", HideSeekMenu),
            new SceneRootBinding("PickChallenge", PickChallenge),
            new SceneRootBinding("PickEndlessMap", PickEndlessMap),
            new SceneRootBinding("About", About),
        };
    }
}
