using HarmonyLib;
using TMPro;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Posters keep the fonts' own letter spacing (step 18). The letter-spacing pairs of
    /// <see cref="TWGSRussifier.API.LetterSpacing"/> widen a line by a pixel per touching pair; on posters, whose texts
    /// are fitted to drawn frames to the pixel (owner's rule: text inside the frame, no margin may get smaller), that
    /// re-wrapped a character poster onto its frame and narrowed six margins in the step-18 trial. So the texts of the
    /// game's poster renderer (TextTextureGenerator.textureTMPPre, every poster of a level) draw without pair adjustments,
    /// exactly as before. Set right before the renderer lays out a poster's texts; the value is a fixed one.
    /// </summary>
    [HarmonyPatch(typeof(TextTextureGenerator), nameof(TextTextureGenerator.LoadPosterData))]
    internal static class PosterSpacingPatch
    {
        [HarmonyPrefix]
        private static void Prefix(TextTextureGenerator __instance)
        {
            if (__instance == null || __instance.textureTMPPre == null) return;
            foreach (TMP_Text text in __instance.textureTMPPre)
            {
                if (text != null) text.enableKerning = false;
            }
        }
    }
}
