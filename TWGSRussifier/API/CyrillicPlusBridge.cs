using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>What the mod found of CyrillicPlus at start-up.</summary>
    internal enum CyrillicPlusState
    {
        /// <summary>Not checked yet.</summary>
        Unknown,
        /// <summary>Not installed (or BepInEx did not load it). The game's fonts have no Cyrillic glyphs.</summary>
        Missing,
        /// <summary>Installed, older than <see cref="CyrillicPlusBridge.MinimumVersion"/>. It still gives the game's regular
        /// fonts Cyrillic glyphs, but it has no API for the poster fonts.</summary>
        TooOld,
        /// <summary>Version 1.3 or newer, and its API was bound.</summary>
        Ready,
        /// <summary>Version 1.3 or newer, but CyrillicAPI.GetFont(string) was not found (a later version changed its
        /// API). Cyrillic still renders; only the poster fonts fall back.</summary>
        ApiMissing,
    }

    /// <summary>
    /// Everything the mod asks of CyrillicPlus (soft dependency, owner's decision 2) in one place.
    ///
    /// The mod has no compile-time reference to CyrillicPlus.dll: the one member it needs, the static
    /// <c>CyrillicPlus.CyrillicAPI.GetFont(string) : UnityEngine.Font</c> (cp13-CyrillicPlus/CyrillicPlus/CyrillicAPI.cs:753),
    /// is bound once to a typed delegate after the presence and version check. No method of the mod mentions a
    /// CyrillicPlus type, so a missing or older DLL can never cause a TypeLoadException or MissingMethodException; the
    /// failure is one log line and the poster fallback fonts.
    ///
    /// Presence and version come from BepInEx (<see cref="Chainloader.PluginInfos"/>). The plugin declares a soft
    /// dependency on <see cref="Guid"/>, so BepInEx loads CyrillicPlus first when it is installed and it is in
    /// PluginInfos by the time this mod's Awake runs (BepInEx 5 Chainloader fills PluginInfos plugin by plugin, in
    /// dependency order). The version is the BepInPlugin version: CyrillicPlus 1.3 declares "1.3.0.0"
    /// (cp13 CyrillicPlusBasePlugin.cs:18); the release called 1.2.1 declares "1.0.0.0" (its BasePlugin attribute).
    /// </summary>
    internal static class CyrillicPlusBridge
    {
        /// <summary>CyrillicPlus's plugin GUID (the same in 1.2.1 and 1.3).</summary>
        public const string Guid = "blayms.tbb.baldiplus.cyrillic";

        /// <summary>Name of CyrillicPlus's public API class (1.3+).</summary>
        private const string ApiTypeName = "CyrillicPlus.CyrillicAPI";

        /// <summary>Prefix of the TTF fonts CyrillicPlus 1.3 registers at start-up (CyrillicPlusBasePlugin.LoadFontsFromEmbeds).</summary>
        private const string EmbeddedFontPrefix = "CyrillicPlus.Embeds.Font.";

        /// <summary>The first version with the API and the embedded TTF fonts the posters use.</summary>
        public static readonly Version MinimumVersion = new Version(1, 3);

        private static Func<string, Font?>? _getFont;

        public static CyrillicPlusState State { get; private set; } = CyrillicPlusState.Unknown;

        /// <summary>The version BepInEx reports, or null when CyrillicPlus is missing.</summary>
        public static Version? FoundVersion { get; private set; }

        /// <summary>True when CyrillicPlus is loaded at all (any version): the game's fonts get Cyrillic glyphs.</summary>
        public static bool DrawsCyrillic => State == CyrillicPlusState.TooOld || State == CyrillicPlusState.Ready || State == CyrillicPlusState.ApiMissing;

        /// <summary>
        /// <see cref="DrawsCyrillic"/> in any mode: English mode does not run <see cref="Initialize"/>, so there the
        /// plugin list of BepInEx is asked directly (no log line). Used by the language page's selector.
        /// </summary>
        public static bool CanDrawCyrillic => State != CyrillicPlusState.Unknown ? DrawsCyrillic : Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>True when the poster fonts can be baked from CyrillicPlus's TTF fonts.</summary>
        public static bool HasFontApi => State == CyrillicPlusState.Ready;

        /// <summary>Checks presence and version and binds the API. Called once from the plugin's Awake.</summary>
        public static CyrillicPlusState Initialize()
        {
            if (State != CyrillicPlusState.Unknown) return State;

            if (!Chainloader.PluginInfos.TryGetValue(Guid, out PluginInfo info) || info == null)
            {
                State = CyrillicPlusState.Missing;
                Logger.Warning("CyrillicPlus is not loaded: the game's fonts have no Cyrillic glyphs.");
                return State;
            }

            FoundVersion = info.Metadata.Version;
            if (FoundVersion < MinimumVersion)
            {
                State = CyrillicPlusState.TooOld;
                Logger.Warning($"CyrillicPlus {FoundVersion} is older than {MinimumVersion}: posters use their fallback fonts.");
                return State;
            }

            State = Bind(info) ? CyrillicPlusState.Ready : CyrillicPlusState.ApiMissing;
            if (State == CyrillicPlusState.Ready)
            {
                Logger.Info($"CyrillicPlus {FoundVersion} found; its font API is bound.");
            }

            return State;
        }

        /// <summary>
        /// One of the TTF fonts CyrillicPlus 1.3 carries (ComicSans, ComicSansBold, LiberationSans, SansSerif), or null
        /// when the font API is not available or has no such font.
        /// </summary>
        public static Font? GetEmbeddedFont(string shortName)
        {
            if (_getFont == null || string.IsNullOrEmpty(shortName)) return null;
            return _getFont(EmbeddedFontPrefix + shortName);
        }

        private static bool Bind(PluginInfo info)
        {
            // The plugin's own assembly; Type.GetType("CyrillicPlus.CyrillicAPI, CyrillicPlus") would depend on the
            // assembly's simple name instead.
            Assembly? assembly = info.Instance != null ? info.Instance.GetType().Assembly : null;
            Type? api = assembly?.GetType(ApiTypeName, false) ?? Type.GetType(ApiTypeName + ", CyrillicPlus", false);
            MethodInfo? getFont = api?.GetMethod("GetFont", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            if (getFont == null || getFont.ReturnType != typeof(Font))
            {
                Logger.Warning($"CyrillicPlus {FoundVersion}: {ApiTypeName}.GetFont(string) returning Font was not found; posters use their fallback fonts.");
                return false;
            }

            // A static method with exactly this signature: CreateDelegate cannot fail after the checks above.
            _getFont = (Func<string, Font?>)Delegate.CreateDelegate(typeof(Func<string, Font>), getFont);
            return true;
        }
    }
}
