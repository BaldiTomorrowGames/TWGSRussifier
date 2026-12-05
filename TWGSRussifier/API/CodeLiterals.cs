using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace TWGSRussifier.API
{
    /// <summary>
    /// English literals that the game writes from code (owner's decision 7). A transpiler swaps the literal for a call
    /// that returns the translation of a key, or the literal itself when there is none (see <see cref="LiteralRewriter"/>).
    /// No per-frame work and no state.
    /// </summary>
    internal static class CodeLiterals
    {
        private static readonly MethodInfo TextMethod = AccessTools.Method(typeof(CodeLiterals), nameof(Text), new[] { typeof(string), typeof(string) });

        /// <summary>Called by the rewritten game code: the translation of <paramref name="key"/> or <paramref name="english"/>.</summary>
        public static string Text(string key, string english)
        {
            return GameText.Get(key, english);
        }

        /// <summary>Rewrites the literal in a game method; a count other than <paramref name="expected"/> is logged.</summary>
        public static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, string english, string key, int expected, string where)
        {
            return LiteralRewriter.Rewrite(instructions, english, key, expected, TextMethod, message => Logger.Warning(message), where);
        }
    }
}
