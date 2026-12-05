using System;
using System.Collections.Generic;
using System.Text;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Russian names of input elements (keys, mouse buttons) as Rewired and the game's InputManager return them
    /// ("Left Mouse Button", "Up Arrow", "D, A, W, S, Up Arrow", "Control + E").
    ///
    /// Rules (owner, 2026-12-03, REFACTOR_DECISIONS.md "Controls menu"):
    /// - a name is translated only through the key <c>TWGS_Input:&lt;English name&gt;</c>; with no key the game's own text
    ///   stays (gamepad, Steam Input, letters, digits, F-keys and every other keycap word have no key);
    /// - a one-character token (E, 1, ",") is never looked up, so no data line can turn E into a Cyrillic letter;
    /// - inside a sentence ("Нажми {0} для прыжка!") the accusative <c>TWGS_InputAcc:&lt;English name&gt;</c> is used when an
    ///   <see cref="AccusativeScope"/> is open; it falls back to the nominative, then to the English name;
    /// - every word of a translated name starts with a capital letter (<see cref="CapitalizeEveryWord"/>).
    ///
    /// No Unity or game type is used here, so the class is unit-tested outside the game. The game lookup is set once
    /// through <see cref="SetLookup"/> (see GameText.TryGet).
    /// </summary>
    internal static class InputNames
    {
        internal const string NominativePrefix = "TWGS_Input:";
        internal const string AccusativePrefix = "TWGS_InputAcc:";

        /// <summary>
        /// OWNER CHOICE (2026-12-03): every word of a translated input name starts with a capital letter, as in the original
        /// ("Левая Кнопка Мыши", "Стрелка Вверх", "Левый Shift"). It is applied to the translated value only; names the mod
        /// does not translate keep the game's spelling. false = the data's own spelling is shown unchanged.
        /// </summary>
        internal const bool CapitalizeEveryWord = true;

        /// <summary>
        /// OWNER CHOICE (controls review, gamepad "Menu" button): names that are never looked up, even when the data has
        /// a key for them. Rewired's keyboard context-menu key and the Menu button of Xbox-style gamepads share the name
        /// "Menu", and a lookup by text cannot tell them apart; gamepad names must stay as the game shows them. Remove the
        /// entry to translate the keyboard key (and the gamepad button with it).
        /// </summary>
        internal static readonly HashSet<string> NeverTranslated = new HashSet<string>(StringComparer.Ordinal) { "Menu" };

        /// <summary>Separator of InputManager.GetInputButtonName lists (InputManager.cs:348,376,391,423).</summary>
        internal const string ListSeparator = ", ";

        /// <summary>Separator of modifier combinations (Rewired "{0} + {1}", LanguageData ModifierKeys.separator " + ").</summary>
        internal const string ComboSeparator = " + ";

        private static readonly string[] ListSeparatorArray = { ListSeparator };
        private static readonly string[] ComboSeparatorArray = { ComboSeparator };

        /// <summary>Looks a localization key up. Returns false when the key is missing.</summary>
        internal delegate bool TextLookup(string key, out string value);

        private static TextLookup? _lookup;

        // Only successful translations are cached: a miss before the language file is loaded must not stick.
        // Key: case flag + English token. Bounded, because the polling label and the grid redraw call this often.
        private const int CacheLimit = 512;
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);

        [ThreadStatic] private static int _accusativeDepth;

        /// <summary>Sets the key lookup (null: nothing is translated). Clears the cache.</summary>
        internal static void SetLookup(TextLookup? lookup)
        {
            _lookup = lookup;
            ClearCache();
        }

        internal static void ClearCache()
        {
            Cache.Clear();
        }

        /// <summary>True while an accusative scope is open on this thread.</summary>
        internal static bool IsAccusative => _accusativeDepth > 0;

        internal static void BeginAccusative()
        {
            _accusativeDepth++;
        }

        internal static void EndAccusative()
        {
            if (_accusativeDepth > 0) _accusativeDepth--;
        }

        /// <summary>using (InputNames.Accusative()) { ... sentence call ... }</summary>
        internal static AccusativeScope Accusative()
        {
            BeginAccusative();
            return new AccusativeScope(true);
        }

        internal readonly struct AccusativeScope : IDisposable
        {
            private readonly bool _open;

            internal AccusativeScope(bool open)
            {
                _open = open;
            }

            public void Dispose()
            {
                if (_open) EndAccusative();
            }
        }

        /// <summary>
        /// OWNER CHOICE (2026-12-04, Move tutorial poster): in a poster's list of several names a name of several words is
        /// kept on one line ("D, A, W, S," / "Стрелка Вверх," / "Стрелка Вниз"). true: such names get TMP's
        /// <see cref="NoBreakOpen"/> tag inside a <see cref="PosterList"/> scope (a no-break space does not work: the
        /// poster fonts draw it with no width). A single name ("Мышь По Горизонтали") is never wrapped.
        /// false: the poster lets TMP break lines anywhere, as before step 11.
        /// </summary>
        internal const bool KeepPosterListNamesWhole = true;

        /// <summary>TextMeshPro rich-text tags that keep their content on one line.</summary>
        internal const string NoBreakOpen = "<nobr>";
        internal const string NoBreakClose = "</nobr>";

        [ThreadStatic] private static int _posterListDepth;

        /// <summary>True while a poster scope is open on this thread (TextTextureGenerator.LoadPosterData).</summary>
        internal static bool IsPosterList => _posterListDepth > 0;

        internal static void BeginPosterList()
        {
            _posterListDepth++;
        }

        internal static void EndPosterList()
        {
            if (_posterListDepth > 0) _posterListDepth--;
        }

        /// <summary>
        /// A GetInputButtonName result ("D, A, W, S, Up Arrow") in the case of the current scope; inside a poster scope
        /// the multi-word names of a list of several names are kept whole (<see cref="KeepPosterListNamesWhole"/>).
        /// Null and empty strings come back unchanged.
        /// </summary>
        internal static string? TranslateList(string? list)
        {
            return TranslateList(list, IsAccusative, KeepPosterListNamesWhole && IsPosterList);
        }

        /// <summary>
        /// Like <see cref="TranslateList(string?, bool)"/>; with <paramref name="keepNamesWhole"/> and more than one name in
        /// the list, every name that contains a space is wrapped in <see cref="NoBreakOpen"/> / <see cref="NoBreakClose"/>
        /// (the separators stay outside, so a line may still break after a comma). A list of one name is unchanged.
        /// The cache holds plain names only; the tags are added here, so the mapper and the jump-rope hint never get them.
        /// </summary>
        internal static string? TranslateList(string? list, bool accusative, bool keepNamesWhole)
        {
            string? translated = TranslateList(list, accusative);
            if (!keepNamesWhole || string.IsNullOrEmpty(translated)) return translated;
            if (translated!.IndexOf(ListSeparator, StringComparison.Ordinal) < 0) return translated;

            string[] items = translated.Split(ListSeparatorArray, StringSplitOptions.None);
            int named = 0;
            foreach (string item in items)
            {
                if (item.Trim().Length > 0) named++;
            }
            if (named < 2) return translated;

            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i];
                // A name with a '<' is left alone, so no tag is ever nested or broken by a key named after a bracket.
                if (item.Trim().IndexOf(' ') > 0 && item.IndexOf('<') < 0)
                    items[i] = NoBreakOpen + item + NoBreakClose;
            }
            return string.Join(ListSeparator, items);
        }

        /// <summary>A comma list of names; each item may be a modifier combination. Unknown items stay as they are.</summary>
        internal static string? TranslateList(string? list, bool accusative)
        {
            if (string.IsNullOrEmpty(list)) return list;
            if (list!.IndexOf(ListSeparator, StringComparison.Ordinal) < 0) return TranslateCombo(list, accusative);

            string[] items = list.Split(ListSeparatorArray, StringSplitOptions.None);
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = TranslateCombo(items[i], accusative)!;
            }
            return string.Join(ListSeparator, items);
        }

        /// <summary>One name, possibly a combination ("Control + E", "Left Shift + Up Arrow").</summary>
        internal static string? TranslateCombo(string? combo, bool accusative)
        {
            if (string.IsNullOrEmpty(combo)) return combo;
            if (TryName(combo!, accusative, out string whole)) return whole;
            if (combo!.IndexOf(ComboSeparator, StringComparison.Ordinal) < 0) return combo;

            // Every part is an object of the same verb ("Нажми Левый Shift + Стрелку Вверх"), so the case applies to all.
            string[] parts = combo.Split(ComboSeparatorArray, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                if (TryName(parts[i], accusative, out string part)) parts[i] = part;
            }
            return string.Join(ComboSeparator, parts);
        }

        /// <summary>
        /// The Russian name of one element, or false (then the caller keeps the English name).
        /// Keycap rule: a token of one character is never looked up.
        /// </summary>
        internal static bool TryName(string english, bool accusative, out string russian)
        {
            russian = english;
            if (english == null || english.Length <= 1 || NeverTranslated.Contains(english)) return false;
            TextLookup? lookup = _lookup;
            if (lookup == null) return false;

            string cacheKey = (accusative ? "a|" : "n|") + english;
            if (Cache.TryGetValue(cacheKey, out string? cached) && cached != null)
            {
                russian = cached;
                return true;
            }

            string found;
            if (!(accusative && lookup(AccusativePrefix + english, out found) && found.Length > 0) &&
                !(lookup(NominativePrefix + english, out found) && found.Length > 0))
            {
                return false;
            }

            russian = CapitalizeEveryWord ? CapitalizeWords(found) : found;
            if (Cache.Count < CacheLimit) Cache[cacheKey] = russian;
            return true;
        }

        /// <summary>
        /// Upper-cases the first letter of every space-separated word; the rest of each word is kept
        /// ("левая кнопка мыши" -> "Левая Кнопка Мыши", "левый Shift" -> "Левый Shift", "Num 5" stays).
        /// Words inside rich-text tags are not expected in input names and are not treated specially.
        /// </summary>
        internal static string CapitalizeWords(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            StringBuilder? sb = null;
            bool wordStart = true;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == ' ')
                {
                    wordStart = true;
                    continue;
                }

                if (wordStart && char.IsLetter(c))
                {
                    char upper = char.ToUpperInvariant(c);
                    if (upper != c)
                    {
                        if (sb == null) sb = new StringBuilder(text);
                        sb[i] = upper;
                    }
                }
                wordStart = false;
            }
            return sb == null ? text : sb.ToString();
        }
    }
}
