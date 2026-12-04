using System;

namespace TWGSRussifier.Text
{
    /// <summary>
    /// Subtitle keys by number, for sounds that show a number and a word as separate subtitle pieces (the game queues
    /// "Vfx_NoL_Nums_2" and then "Vfx_NoL_MinutesLeft"). The piece's JSON value holds the markup
    /// (<c>[[0:осталась|осталось|осталось]].</c>), the catalog derives <c>key@one/@few/@many</c>, and the audio patches
    /// point the sound at the derived key. Pure code (no Unity).
    /// </summary>
    public static class PluralKeys
    {
        private static PluralCatalog catalog = PluralCatalog.Empty;
        private static Func<string, bool> keyExists = _ => false;

        /// <param name="value">The catalog.</param>
        /// <param name="exists">True when the game's dictionary holds the key right now (another language may be loaded).</param>
        public static void Install(PluralCatalog value, Func<string, bool> exists)
        {
            catalog = value ?? PluralCatalog.Empty;
            keyExists = exists ?? (_ => false);
        }

        /// <summary>
        /// <c>baseKey@one/@few/@many</c> for <paramref name="n"/> when the piece has forms and the derived key is loaded;
        /// otherwise <paramref name="baseKey"/>, so a raw "@" key can never reach the screen.
        /// </summary>
        public static string For(string baseKey, long n)
        {
            string derived = catalog.KeyFor(baseKey, n);
            if (ReferenceEquals(derived, baseKey) || derived == baseKey) return baseKey;
            return keyExists(derived) ? derived : baseKey;
        }

        /// <summary>True for the base key and for its derived keys (what a patch may have written earlier).</summary>
        public static bool IsKeyOrDerived(string? key, string baseKey)
        {
            if (key == null) return false;
            if (key == baseKey) return true;
            return key.Length > baseKey.Length + 1
                && key.StartsWith(baseKey, StringComparison.Ordinal)
                && key[baseKey.Length] == '@';
        }
    }
}
