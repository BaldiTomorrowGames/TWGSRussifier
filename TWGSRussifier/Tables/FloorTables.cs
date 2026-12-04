using System;
using System.Collections.Generic;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The elevator's floor display (owner's decision 1: tables that describe the game are code). Key: the name of the
    /// game's SceneObject asset (CoreGameManager.sceneObject.name); value: the key of its short title in
    /// Subtitles_Russian.json. The game shows SceneObject.levelTitle ("F1", "F2", "END" ...) there
    /// (decomp-0147/ElevatorScreen.cs:173-176); levelTitle is read nowhere else in the game.
    /// Taken unchanged from 1.5.5 FloorsPatch.
    /// </summary>
    internal static class FloorTables
    {
        public static readonly Dictionary<string, string> TitleKeys = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "MainLevel_1", "TWGS_Floor_Level1" },
            { "MainLevel_2", "TWGS_Floor_Level2" },
            { "MainLevel_3", "TWGS_Floor_Level3" },
            { "MainLevel_4", "TWGS_Floor_Level4" },
            { "MainLevel_5", "TWGS_Floor_Level5" },

            { "PlaceholderEnding", "TWGS_Floor_Ending" },
            { "Pitstop", "TWGS_Floor_Pitstop" },
            { "Tutorial", "TWGS_Floor_Tutorial" },
            { "EndlessPremadeMedium", "TWGS_Floor_EndlessPremade" },
            { "Endless_Factory_Large", "TWGS_Floor_Endless_Factory_Large" },
            { "Endless_Factory_Medium", "TWGS_Floor_Endless_Factory_Medium" },
            { "Endless_Laboratory_Large", "TWGS_Floor_Endless_Laboratory_Large" },
            { "Endless_Laboratory_Medium", "TWGS_Floor_Endless_Laboratory_Medium" },
            { "Endless_Maintenance_Large", "TWGS_Floor_Endless_Maintenance_Large" },
            { "Endless_Maintenance_Medium", "TWGS_Floor_Endless_Maintenance_Medium" },
            { "Endless_Schoolhouse_Large", "TWGS_Floor_Endless_Schoolhouse_Large" },
            { "Endless_Schoolhouse_Medium", "TWGS_Floor_Endless_Schoolhouse_Medium" },
            { "Endless_Schoolhouse_Small", "TWGS_Floor_Endless_Schoolhouse_Small" },

            { "StealthyChallenge", "TWGS_Floor_StealthyChallenge" },
            { "GrappleChallenge", "TWGS_Floor_GrappleChallenge" },
            { "SpeedyChallenge", "TWGS_Floor_SpeedyChallenge" },

            { "EventTest", "TWGS_Floor_EventTest" },
        };

        /// <summary>Prefixes of the game's endless-mode keys (EndlessLevelTypeContainer.typeKey and
        /// EndlessLevelSizeContainer.sizeKey), for example Level_Type_Factory and Level_Size_Large.</summary>
        public const string EndlessTypePrefix = "Level_Type_";
        public const string EndlessSizePrefix = "Level_Size_";

        /// <summary>Prefix of the mod's whole endless level names ("Большая фабрика"): Russian puts the adjective in the
        /// noun's gender, which the game's "{size} {type}" cannot do.</summary>
        public const string EndlessNamePrefix = "TWGS_Floor_EndlessName_";

        /// <summary>
        /// The key of a whole endless level name, for example (Level_Type_Factory, Level_Size_Large) ->
        /// TWGS_Floor_EndlessName_Factory_Large, or null when either key is empty.
        /// </summary>
        public static string? EndlessNameKey(string? typeKey, string? sizeKey)
        {
            if (string.IsNullOrEmpty(typeKey) || string.IsNullOrEmpty(sizeKey)) return null;
            return EndlessNamePrefix + StripPrefix(typeKey!, EndlessTypePrefix) + "_" + StripPrefix(sizeKey!, EndlessSizePrefix);
        }

        private static string StripPrefix(string value, string prefix)
        {
            return value.StartsWith(prefix, StringComparison.Ordinal) ? value.Substring(prefix.Length) : value;
        }
    }
}
