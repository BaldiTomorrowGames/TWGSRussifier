using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TWGSRussifier.Text;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Redirects <c>string.Format</c> in selected game methods to <see cref="PluralFormat.Format(string, object)"/>, which
    /// has the same signatures, so the word next to a number can follow the number ("Итог: 1 очко / 2 очка / 5 очков").
    /// Only the call operand changes; the game's logic, arguments and other mods' patches stay as they are. Every site
    /// is harmless without markup in the JSON: PluralFormat then formats exactly like string.Format.
    /// Applied by hand from TPPlugin (not by PatchAll), so a missing method or a failed patch only logs a warning.
    /// </summary>
    internal static class PluralCallSites
    {
        private sealed class Site
        {
            public readonly Type Type;
            public readonly string Name;
            public readonly Type[] Args;
            public readonly string Where;

            public Site(Type type, string name, Type[] args, string where)
            {
                Type = type;
                Name = name;
                Args = args;
                Where = where;
            }
        }

        // Checked against decomp-0147 and the IL of Assembly-CSharp 0.14.7 (see the stage report). Each entry names the
        // keys it serves. Methods that format only labels ("Счёт: {0}"), ordinals ("Раунд {0}", "место #{0}") or names
        // are not listed: their texts have no counted noun.
        private static readonly Site[] Sites =
        {
            // bonusTmp.text = string.Format(GetLocalizedText("Mgm_Base_Perfect"), perfectBonus) -- Format(string, object)
            new Site(typeof(MinigameBase), "AwardPerfectBonus", Type.EmptyTypes, "MinigameBase.AwardPerfectBonus (Mgm_Base_Perfect)"),
            // resultTmp.text = string.Format(GetLocalizedText("Mgm_FinalScore"), score) + ... -- Format(string, object), 3 calls
            new Site(typeof(MinigameBase), "ShowResults", new[] { typeof(bool), typeof(int), typeof(int) }, "MinigameBase.ShowResults(bool,int,int) (Mgm_FinalScore)"),

            // Steam recording timeline only, never on the game screen. The owner keeps these texts as they are
            // (decisions 20, 22, 23), so the sites stay off: without markup they would only add patches.
            // new Site(typeof(MinigameBase), "SetScore", new[] { typeof(int) }, "MinigameBase.SetScore (Steam_Highlight_MinigameHighScore_Desc)"),
            // new Site(typeof(EndlessGameManager), "RestartLevel", Type.EmptyTypes, "EndlessGameManager.RestartLevel (Steam_Highlight_HighScore_Desc)"),
            // new Site(typeof(BaseGameManager), "UpdateHighlightDescription", Type.EmptyTypes, "BaseGameManager.UpdateHighlightDescription (Notebooks)"),
        };

        private static List<KeyValuePair<MethodInfo, MethodInfo>>? swaps;
        private static int rewritten;

        public static void Apply(Harmony harmony)
        {
            swaps = BuildSwaps();
            if (swaps.Count == 0)
            {
                API.Logger.Warning("Plural forms: string.Format overloads not found; numbers keep the plain word form.");
                return;
            }

            var transpiler = new HarmonyMethod(AccessTools.Method(typeof(PluralCallSites), nameof(Transpiler)));
            int active = 0;
            foreach (Site site in Sites)
            {
                MethodInfo target = AccessTools.Method(site.Type, site.Name, site.Args);
                if (target == null)
                {
                    API.Logger.Warning("Plural forms: method not found, its text keeps the plain word form: " + site.Where);
                    continue;
                }

                try
                {
                    rewritten = 0;
                    harmony.Patch(target, transpiler: transpiler);
                    if (rewritten == 0)
                    {
                        API.Logger.Warning("Plural forms: no string.Format call found in " + site.Where + "; its text keeps the plain word form.");
                    }
                    else
                    {
                        active++;
                        API.Logger.Info("Plural forms: " + site.Where + ": " + rewritten + " string.Format call(s) redirected.");
                    }
                }
                catch (Exception e)
                {
                    // The method stays unpatched; the player sees the fallback text.
                    API.Logger.Error("Plural forms: patching " + site.Where + " failed; its text keeps the plain word form.", e);
                }
            }

            API.Logger.Info("Plural forms: " + active + "/" + Sites.Length + " call sites active.");
        }

        private static List<KeyValuePair<MethodInfo, MethodInfo>> BuildSwaps()
        {
            var list = new List<KeyValuePair<MethodInfo, MethodInfo>>();
            Add(list, new[] { typeof(string), typeof(object) });
            Add(list, new[] { typeof(string), typeof(object), typeof(object) });
            Add(list, new[] { typeof(string), typeof(object), typeof(object), typeof(object) });
            Add(list, new[] { typeof(string), typeof(object[]) });
            return list;
        }

        private static void Add(List<KeyValuePair<MethodInfo, MethodInfo>> list, Type[] args)
        {
            MethodInfo from = AccessTools.Method(typeof(string), "Format", args);
            MethodInfo to = AccessTools.Method(typeof(PluralFormat), "Format", args);
            if (from != null && to != null) list.Add(new KeyValuePair<MethodInfo, MethodInfo>(from, to));
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            if (swaps == null) return list;
            foreach (CodeInstruction ci in list)
            {
                if (ci.opcode != OpCodes.Call) continue;
                foreach (KeyValuePair<MethodInfo, MethodInfo> pair in swaps)
                {
                    if (ci.Calls(pair.Key))
                    {
                        // Same stack shape: (string, object...) -> string, both static.
                        ci.operand = pair.Value;
                        rewritten++;
                        break;
                    }
                }
            }
            return list;
        }
    }
}
