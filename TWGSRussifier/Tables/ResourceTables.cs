using System;
using System.Collections.Generic;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// Facts about the game that the resource service needs (owner's decision 1: tables that describe the game are code,
    /// translator data stays in the data folder). Read by <see cref="TWGSRussifier.API.ResourceService"/> and the
    /// sound-suppression patch.
    /// </summary>
    internal static class ResourceTables
    {
        /// <summary>Folder of the replacement textures under the mod's data folder (PNG files, searched recursively).
        /// A file replaces every game texture with the same name (case-sensitive), same size and a copyable format.</summary>
        public const string TextureFolder = "Textures";

        /// <summary>Folder of the replacement sounds under the mod's data folder (searched recursively).</summary>
        public const string AudioFolder = "Audios";

        /// <summary>Supported audio file extensions, in order of preference: when two files share a name
        /// (Ben_Spit_Casserole.wav and .mp3), the earlier extension is used and the other file is reported.</summary>
        public static readonly string[] AudioExtensions = { ".wav", ".ogg", ".mp3" };

        /// <summary>Game clips that are never played. NoL_Minutes is Mrs Pomp's separate word "minutes": the Russian
        /// number clips already end with the right form of the word, so the extra clip would repeat it.</summary>
        public static readonly HashSet<string> SuppressedClips = new HashSet<string>(StringComparer.Ordinal)
        {
            "NoL_Minutes",
        };

        /// <summary>Textures that exist only while one scene is loaded, so they cannot match at the end of loading.
        /// They are not reported as unmatched then; if still unmatched when their scene loads, they are.
        /// Key: texture name; value: scene name.</summary>
        public static readonly Dictionary<string, string> SceneOnlyTextures = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "AwaitingSubmission", "Credits" },
        };
    }
}
