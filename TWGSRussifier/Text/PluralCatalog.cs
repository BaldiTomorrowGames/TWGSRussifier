using System;
using System.Collections.Generic;

namespace TWGSRussifier.Text
{
    /// <summary>
    /// Every localized value with <c>[[i:one|few|many]]</c> markup, built once at load. Pure code (no Unity).
    /// <list type="bullet">
    /// <item><see cref="DictionaryOverrides"/>: what goes into the game's dictionary instead of the raw markup: the
    /// fallback text (the Many form) for the key itself, and for values without {n} (subtitle pieces) also the derived
    /// keys <c>key@one</c>, <c>key@few</c>, <c>key@many</c>.</item>
    /// <item><see cref="ByFormat"/>: fallback text (and the raw source) -> template, for <see cref="PluralFormat"/>,
    /// which receives the format string a game method passes to string.Format.</item>
    /// </list>
    /// </summary>
    public sealed class PluralCatalog
    {
        public static readonly string[] Suffix = { "@one", "@few", "@many" };
        private static readonly long[] Sample = { 1, 2, 5 };

        public static readonly PluralCatalog Empty = new PluralCatalog();

        public Dictionary<string, string> DictionaryOverrides { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        public Dictionary<string, PluralTemplate> ByFormat { get; } = new Dictionary<string, PluralTemplate>(StringComparer.Ordinal);

        public Dictionary<string, PluralTemplate> ByKey { get; } = new Dictionary<string, PluralTemplate>(StringComparer.Ordinal);

        /// <summary>One line per key with a problem (markup or format text), ready for the log.</summary>
        public List<string> Warnings { get; } = new List<string>();

        public int Count => ByKey.Count;

        /// <summary>
        /// Builds the catalog from the key/value pairs in load order. A later pair wins for a duplicate key, as in the
        /// Dev API's loader (later files and later items overwrite earlier ones).
        /// </summary>
        public static PluralCatalog Build(IEnumerable<KeyValuePair<string, string>> entries)
        {
            var catalog = new PluralCatalog();
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (KeyValuePair<string, string> e in entries)
            {
                if (e.Key == null) continue;
                if (!values.ContainsKey(e.Key)) order.Add(e.Key);
                values[e.Key] = e.Value ?? string.Empty;
            }

            foreach (string key in order)
            {
                string value = values[key];
                if (!PluralTemplate.ContainsMarkup(value)) continue;

                PluralTemplate t = PluralTemplate.Parse(key, value);
                var problems = new List<string>(t.Problems);
                catalog.ByKey[key] = t;
                catalog.DictionaryOverrides[key] = t.Fallback;   // the raw markup never reaches the game

                if (t.HasFormatItems)
                {
                    // Only format strings can reach PluralFormat. Subtitle pieces ("осталось.") stay out of this map
                    // so that they cannot be matched against unrelated format strings.
                    AddFormat(catalog, t.Fallback, t, problems);
                    if (!string.Equals(t.Source, t.Fallback, StringComparison.Ordinal)) AddFormat(catalog, t.Source, t, problems);
                }
                else if (t.TokenCount > 0)
                {
                    for (int f = 0; f < 3; f++)
                    {
                        string derived = key + Suffix[f];
                        if (values.ContainsKey(derived)) problems.Add("the derived key " + derived + " also exists in the file and is overwritten");
                        catalog.DictionaryOverrides[derived] = t.ResolveFor(Sample[f]);
                    }
                }

                if (problems.Count > 0) catalog.Warnings.Add(key + ": " + string.Join("; ", problems.ToArray()));
            }

            return catalog;
        }

        private static void AddFormat(PluralCatalog catalog, string text, PluralTemplate t, List<string> problems)
        {
            PluralTemplate? other;
            if (catalog.ByFormat.TryGetValue(text, out other))
            {
                if (!ReferenceEquals(other, t)) problems.Add("same text as " + other.Key + "; the first one is used");
                return;
            }
            catalog.ByFormat[text] = t;
        }

        /// <summary>Template for a format string a game method passes to string.Format, or null.</summary>
        public PluralTemplate? FindFormat(string? format)
        {
            PluralTemplate? t;
            return format != null && ByFormat.TryGetValue(format, out t) ? t : null;
        }

        /// <summary>The derived key for a subtitle piece (<c>key@one</c> ...), or the key itself when it has no forms.</summary>
        public string KeyFor(string baseKey, long n)
        {
            PluralTemplate? t;
            if (baseKey == null || !ByKey.TryGetValue(baseKey, out t) || t.HasFormatItems || t.TokenCount == 0) return baseKey!;
            return baseKey + Suffix[(int)RussianPlural.Of(n)];
        }
    }
}
