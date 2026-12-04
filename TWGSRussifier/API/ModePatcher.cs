using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Replaces <c>Harmony.PatchAll()</c>: walks the mod's types the same way (HarmonyX 2.9 PatchAll(Assembly) runs
    /// <c>CreateClassProcessor(type).Patch()</c> for every type of the assembly) but skips the patch classes that
    /// <see cref="PatchScope"/> keeps out of the running mode.
    /// </summary>
    internal static class ModePatcher
    {
        public static void PatchForMode(Harmony harmony, Assembly assembly, GameLanguageMode mode)
        {
            if (harmony == null) throw new ArgumentNullException(nameof(harmony));
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));

            var skipped = new List<string>();
            int applied = 0;
            foreach (Type type in AccessTools.GetTypesFromAssembly(assembly))
            {
                bool isPatchClass = type.IsDefined(typeof(HarmonyAttribute), false);
                if (!PatchScope.ShouldApply(type, mode))
                {
                    if (isPatchClass) skipped.Add(type.FullName);
                    continue;
                }

                // Same call PatchAll makes; a type with no Harmony attributes patches nothing. A failure throws, as
                // PatchAll did, so a broken patch still stops the plugin visibly.
                harmony.CreateClassProcessor(type).Patch();
                if (isPatchClass) applied++;
            }

            Logger.Info($"Harmony: {applied} patch classes applied in {mode} mode, {harmony.GetPatchedMethods().Count()} methods patched.");
            if (skipped.Count > 0)
            {
                Logger.Info($"Harmony: {skipped.Count} Russian-only patch classes not applied: {string.Join(", ", skipped.ToArray())}.");
            }
        }
    }
}
