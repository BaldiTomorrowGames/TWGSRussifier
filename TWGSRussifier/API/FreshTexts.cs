using TMPro;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Translates the game's <c>TextLocalizer</c> texts of an object that was just instantiated, before the game draws it
    /// for the first time (step 18).
    ///
    /// The game's TextLocalizer translates in its Start. A screen that the game draws in the same call that created it
    /// (GlobalCam.FadeIn renders the camera at once and fades that frozen picture in over about 16 frames) is therefore
    /// drawn with the prefab's English texts: the field-trip menu (MinigameBase.Initialize ends with FadeIn) showed
    /// "Start! Scores Quit" through the whole fade. Writing the translation now, with the same rules as the game's
    /// TextLocalizer.Start (empty key: nothing; onlySetIfBlank: only into an empty text), gives the first picture the
    /// final texts; the localizer's own Start later writes the same text. Once per instance, no per-frame work.
    /// </summary>
    internal static class FreshTexts
    {
        public static void TranslateNow(Component? root, string what)
        {
            if (root == null) return;
            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (manager == null)
            {
                Logger.Warning($"{what}: the game's localization is not loaded yet; its texts are translated by the game when first shown.");
                return;
            }

            int written = 0;
            foreach (global::TextLocalizer localizer in root.GetComponentsInChildren<global::TextLocalizer>(true))
            {
                if (localizer == null || string.IsNullOrEmpty(localizer.key)) continue;
                TMP_Text text = localizer.GetComponent<TMP_Text>();
                if (text == null) continue;
                if (localizer.onlySetIfBlank && !string.IsNullOrEmpty(text.text)) continue;
                text.text = manager.GetLocalizedText(localizer.key, localizer.encrypted);
                written++;
            }

            Logger.Info($"{what}: {written} texts translated before the first picture.");
        }
    }
}
