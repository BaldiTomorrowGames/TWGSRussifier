using System;
using TMPro;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Writes a translation straight into a text of the mod's own main-menu elements (the label that replaces the
    /// Dev API's, the mod button and its link list). These texts carry no localizer component: the mod writes them
    /// whenever the main menu is shown or the update check ends, which is every moment their text can change.
    /// </summary>
    internal static class MenuText
    {
        /// <summary>
        /// Sets <paramref name="text"/> to the translation of <paramref name="key"/>, formatted with
        /// <paramref name="args"/> when any are given. A missing key or an empty translation leaves the text as it is.
        /// </summary>
        public static void Set(TMP_Text text, string key, params object[] args)
        {
            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (text == null || string.IsNullOrEmpty(key) || manager == null || !manager.HasKey(key)) return;

            string value = manager.GetLocalizedText(key);
            if (args.Length > 0 && !string.IsNullOrEmpty(value)) value = Format(key, value, args);
            if (!string.IsNullOrEmpty(value) && text.text != value) text.text = value;
        }

        private static string Format(string key, string value, object[] args)
        {
            try
            {
                return string.Format(value, args);
            }
            catch (FormatException e)
            {
                Logger.Warning($"Text of key {key} is not a valid format string ({e.Message}); shown unformatted: {value}");
                return value;
            }
        }
    }
}
