using System.Reflection;
using HarmonyLib;
using TMPro;
using TWGSRussifier.API;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Field-trip score tables (MinigameHighScoreTable, on the title board of every field trip): the game's placeholder
    /// rows ("Baldi", 0) show the Russian name of <see cref="HighScorePlaceholder.DisplayNameKey"/> (owner's finding of
    /// 2026-12-05). Display only: the text component is changed after the game has written it; HighScoreManager's
    /// arrays and the save are never touched, so English mode and a game without the mod show the game's own data.
    /// UpdateScores runs when the board is set up and again after every result, so the table is right each time it is
    /// shown. Endless mode needs nothing: its empty rows already use the game's key Name_Baldi.
    /// </summary>
    [HarmonyPatch(typeof(MinigameHighScoreTable), nameof(MinigameHighScoreTable.UpdateScores))]
    internal static class HighScoreNamePatch
    {
        private static readonly AccessTools.FieldRef<MinigameHighScoreTable, TMP_Text[]>? NameTexts = FindNameTexts();

        private static bool _warned;

        [HarmonyPostfix]
        private static void Postfix(MinigameHighScoreTable __instance, MinigameName minigame)
        {
            HighScoreManager scores = Singleton<HighScoreManager>.Instance;
            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (__instance == null || scores == null || manager == null) return;
            if (NameTexts == null)
            {
                WarnOnce("MinigameHighScoreTable has no field 'nameTmp' (game update?); the placeholder name stays Baldi.");
                return;
            }

            string display = manager.GetLocalizedText(HighScorePlaceholder.DisplayNameKey);
            if (display == HighScorePlaceholder.DisplayNameKey)
            {
                WarnOnce($"Key {HighScorePlaceholder.DisplayNameKey} is missing from the translation; the placeholder name stays Baldi.");
                return;
            }

            TMP_Text[] names = NameTexts(__instance);
            int table = (int)minigame;
            if (names == null || table < 0 || table >= scores.tripNames.GetLength(0)) return;
            for (int i = 0; i < names.Length && i < scores.tripNames.GetLength(1); i++)
            {
                if (names[i] != null && HighScorePlaceholder.IsGamePlaceholder(scores.tripNames[table, i], scores.tripScores[table, i]))
                {
                    names[i].text = display;
                }
            }
        }

        // Looked up by reflection first: the generic accessor throws when the field is missing, and that would
        // surface inside the game's own UpdateScores after a game update instead of the one warning below.
        private static AccessTools.FieldRef<MinigameHighScoreTable, TMP_Text[]>? FindNameTexts()
        {
            FieldInfo field = typeof(MinigameHighScoreTable).GetField("nameTmp",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null || field.FieldType != typeof(TMP_Text[])) return null;
            return AccessTools.FieldRefAccess<MinigameHighScoreTable, TMP_Text[]>(field);
        }

        private static void WarnOnce(string message)
        {
            if (_warned) return;
            _warned = true;
            Logger.Warning(message);
        }
    }
}
