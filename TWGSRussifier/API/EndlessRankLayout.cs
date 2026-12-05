using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Puts the endless result's rank number (the game's separate text <c>Score/Rank</c>) into the Russian sentence of
    /// <c>Score/Congrats</c> ("Твой рекорд на N месте!"). The sentence holds an invisible placeholder for the number: the
    /// run of white characters (the data writes it as <c>&lt;color=white&gt;0&lt;/color&gt;</c>, white on the white
    /// screen). Once per showing of the screen (EndlessGameManager.RestartLevel, after the game has written the rank):
    ///   1. the placeholder's characters are replaced by the rank's own digits (still white), so the sentence makes
    ///      room for exactly as many digits as the rank has (1 and 10 alike);
    ///   2. the rank text is moved so that its first character stands on the first placeholder character, by the two
    ///      characters' origins and baselines as laid out by TextMeshPro. The visible red digits then cover the white
    ///      ones, and the gaps on both sides are the sentence's own word gaps.
    /// The sentence written in step 1 is no longer the key's text, so the game's TextLocalizer on it is silenced, like
    /// for every formatted bound text (<see cref="BindingService"/>); the binding table re-keys it on the next showing.
    /// When the placeholder is not found (other data) nothing is moved: the table's fixed position stays.
    /// </summary>
    internal static class EndlessRankLayout
    {
        public const string CongratsPath = "Score/Congrats";
        public const string RankPath = "Score/Rank";
        public const string SentenceKey = "TWGS_Endless_Score";

        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

        public static void Place(Transform root)
        {
            if (root == null) return;
            try
            {
                TMP_Text? congrats = root.Find(CongratsPath)?.GetComponent<TMP_Text>();
                TMP_Text? rank = root.Find(RankPath)?.GetComponent<TMP_Text>();
                if (congrats == null || rank == null)
                {
                    WarnOnce("objects", $"Endless result: {CongratsPath} or {RankPath} (with a text) not found under {root.name}; the rank keeps its fixed position.");
                    return;
                }

                // No new record: the game leaves the sentence switched off.
                string digits = rank.text ?? string.Empty;
                if (!congrats.gameObject.activeInHierarchy || !rank.gameObject.activeInHierarchy || digits.Length == 0) return;

                LocalizationManager manager = Singleton<LocalizationManager>.Instance;
                if (manager == null) return;
                string sentence = manager.GetLocalizedText(SentenceKey);
                if (sentence == SentenceKey) return; // missing key: the binding table has warned already

                congrats.text = sentence;
                congrats.ForceMeshUpdate();
                if (!FindPlaceholder(congrats, out int first, out int last))
                {
                    WarnOnce("placeholder", $"Endless result: the text of {SentenceKey} has no white placeholder for the rank; the rank keeps its fixed position.");
                    return;
                }

                TMP_CharacterInfo[] info = congrats.textInfo.characterInfo;
                int start = info[first].index;
                int end = info[last].index + info[last].stringLength;
                if (start < 0 || end > sentence.Length || end <= start)
                {
                    WarnOnce("index", $"Endless result: the placeholder of {SentenceKey} could not be located in its text; the rank keeps its fixed position.");
                    return;
                }

                global::TextLocalizer localizer = congrats.GetComponent<global::TextLocalizer>();
                if (localizer != null) localizer.key = "";
                congrats.text = sentence.Substring(0, start) + digits + sentence.Substring(end);
                congrats.ForceMeshUpdate();
                rank.ForceMeshUpdate();
                if (!FindPlaceholder(congrats, out first, out _) || rank.textInfo.characterCount == 0)
                {
                    WarnOnce("layout", "Endless result: the rank's place in the sentence could not be measured; the rank keeps its fixed position.");
                    return;
                }

                TMP_CharacterInfo target = congrats.textInfo.characterInfo[first];
                TMP_CharacterInfo own = rank.textInfo.characterInfo[0];
                RectTransform rect = rank.rectTransform;
                Transform? parent = rect.parent;
                if (parent == null) return;
                Vector3 to = parent.InverseTransformPoint(congrats.transform.TransformPoint(new Vector3(target.origin, target.baseLine, 0f)));
                Vector3 from = parent.InverseTransformPoint(rank.transform.TransformPoint(new Vector3(own.origin, own.baseLine, 0f)));
                Vector2 before = rect.anchoredPosition;
                rect.anchoredPosition = before + new Vector2(to.x - from.x, to.y - from.y);
                Logger.Info($"Endless result: rank {digits} moved from {Point(before)} to {Point(rect.anchoredPosition)} onto its place in the sentence.");
            }
            catch (Exception e)
            {
                // A postfix of the game's method: never let it break the result screen.
                Logger.Error("Endless result: placing the rank in the sentence failed; the rank keeps its fixed position.", e);
            }
        }

        /// <summary>The first and last visible character of the first run of white characters.</summary>
        private static bool FindPlaceholder(TMP_Text text, out int first, out int last)
        {
            first = last = -1;
            TMP_TextInfo info = text.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo c = info.characterInfo[i];
                bool white = c.isVisible && c.color.r == 255 && c.color.g == 255 && c.color.b == 255;
                if (white)
                {
                    if (first < 0) first = i;
                    last = i;
                }
                else if (first >= 0 && c.isVisible)
                {
                    break;
                }
            }

            return first >= 0;
        }

        private static string Point(Vector2 v) =>
            "(" + v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ")";

        private static void WarnOnce(string what, string message)
        {
            if (Reported.Add(what)) Logger.Warning(message);
        }
    }
}
