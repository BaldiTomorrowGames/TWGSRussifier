using System;
using System.Collections.Generic;

namespace TWGSRussifier.UI
{
    /// <summary>One entry of the mod button's link list.</summary>
    internal sealed class ModInfoLink
    {
        public ModInfoLink(string objectName, string key, string fallbackText, string url)
        {
            ObjectName = objectName;
            Key = key;
            FallbackText = fallbackText;
            Url = url;
        }

        /// <summary>Name of the button object under the list (tours address it by this name).</summary>
        public string ObjectName { get; }
        public string Key { get; }
        /// <summary>Shown when the key is not loaded (English mode of the planned language switch).</summary>
        public string FallbackText { get; }
        public string Url { get; }
    }

    /// <summary>
    /// What the mod's main-menu button shows: texts, links and their order. Game-describing data stays code (owner
    /// decision 1). Free of Unity so that it is unit-tested outside the game.
    /// </summary>
    internal static class ModInfoTable
    {
        public const string ButtonKey = "TWGS_Menu_ModInfo";
        /// <summary>Fallback of <see cref="ButtonKey"/>; {0} is the plugin version.</summary>
        public const string ButtonFallback = "TWGSRussifier V{0}";

        public const string UpdateKey = "TWGS_Menu_UpdateAvailable";
        /// <summary>OWNER CHOICE (English mode only): fallback of the update notice when the Russian texts are not loaded.</summary>
        public const string UpdateFallback = "TWGSRussifier\nupdate available!";

        /// <summary>The links, in the order of 1.5.5.</summary>
        public static readonly IList<ModInfoLink> Links = new List<ModInfoLink>
        {
            new ModInfoLink("TelegramButton", "TWGS_Menu_Telegram", "Telegram", "https://t.me/translate_balda"),
            new ModInfoLink("DiscordButton", "TWGS_Menu_Discord", "Discord", "https://discord.gg/cGmxrmp5Tj"),
            new ModInfoLink("GameBananaButton", "TWGS_Menu_GameBanana", "GameBanana", "https://gamebanana.com/mods/597541"),
            new ModInfoLink("YouTubeButton", "TWGS_Menu_YouTube", "YouTube", "https://www.youtube.com/@DragTors"),
            new ModInfoLink("GithubButton", "TWGS_Menu_Github", "Github", "https://github.com/BaldiTomorrowGames/TWGSRussifier"),
        }.AsReadOnly();

        /// <summary>The text of a key: <paramref name="localized"/> is what LocalizationManager returned, which is the
        /// key itself when the key is not loaded.</summary>
        public static string TextOrFallback(string key, string localized, string fallback)
        {
            return string.IsNullOrEmpty(localized) || localized == key ? fallback : localized;
        }

        /// <summary>The button text with the version filled in. A template that is not a valid format string is shown
        /// as it is and <paramref name="error"/> says why (the caller logs it once).</summary>
        public static string FormatButton(string template, string version, out string error)
        {
            try
            {
                error = string.Empty;
                return string.Format(template, version);
            }
            catch (FormatException e)
            {
                error = "the text of " + ButtonKey + " is not a valid format string (" + e.Message + ")";
                return template;
            }
        }
    }
}
