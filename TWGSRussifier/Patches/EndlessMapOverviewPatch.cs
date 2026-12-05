using System;
using System.Reflection;
using HarmonyLib;
using TWGSRussifier.API;
using TWGSRussifier.Tables;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Endless map overview: the game writes the level name as "{size} {type}" (decomp-0147/EndlessMapOverview.cs:45),
    /// which cannot agree in gender in Russian ("Большая фабрика", "Большое обслуживание"). After LoadScores this
    /// writes the whole name from TWGS_Floor_EndlessName_&lt;type&gt;_&lt;size&gt; when the table has it; otherwise the
    /// game's text stays.
    /// The three private fields are bound once, checked by name and type before the patch is applied; if the game
    /// renames one, the patch is not applied and one warning says so (1.5.5 used Traverse on every call and would throw).
    /// </summary>
    [HarmonyPatch(typeof(EndlessMapOverview), nameof(EndlessMapOverview.LoadScores))]
    internal static class EndlessMapOverviewPatch
    {
        private static AccessTools.FieldRef<EndlessMapOverview, EndlessLevelTypeContainer[]>? _level;
        private static AccessTools.FieldRef<EndlessMapOverview, int>? _currentType;
        private static AccessTools.FieldRef<EndlessMapOverview, int>? _currentSize;
        // Harmony may call Prepare more than once; the fields are checked (and a problem logged) only the first time.
        private static bool _prepared;

        private static bool Prepare()
        {
            if (_prepared) return _level != null;
            _prepared = true;

            if (!HasField("level", typeof(EndlessLevelTypeContainer[])) || !HasField("currentType", typeof(int)) || !HasField("currentSize", typeof(int)))
            {
                return false;
            }

            _level = AccessTools.FieldRefAccess<EndlessMapOverview, EndlessLevelTypeContainer[]>("level");
            _currentType = AccessTools.FieldRefAccess<EndlessMapOverview, int>("currentType");
            _currentSize = AccessTools.FieldRefAccess<EndlessMapOverview, int>("currentSize");
            return true;
        }

        private static bool HasField(string name, Type type)
        {
            FieldInfo? field = AccessTools.DeclaredField(typeof(EndlessMapOverview), name);
            if (field != null && field.FieldType == type) return true;

            API.Logger.Warning($"EndlessMapOverview.{name} ({type.Name}) was not found: endless level names keep the game's \"size type\" order.");
            return false;
        }

        private static void Postfix(EndlessMapOverview __instance)
        {
            if (_level == null || _currentType == null || _currentSize == null || __instance.levelName == null) return;

            EndlessLevelTypeContainer[] levels = _level(__instance);
            int type = _currentType(__instance);
            int size = _currentSize(__instance);
            // The game indexed the same arrays a moment ago in LoadScores, so these hold unless another mod changed them.
            if (levels == null || type < 0 || type >= levels.Length || levels[type]?.size == null || size < 0 || size >= levels[type].size.Length) return;

            string? key = FloorTables.EndlessNameKey(levels[type].typeKey, levels[type].size[size]?.sizeKey);
            string? name = key != null ? GameText.TryGet(key) : null;
            if (name != null) __instance.levelName.text = name;
        }
    }
}
