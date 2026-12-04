using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The IL rewrite behind <see cref="CodeLiterals"/>, without game or Unity types (unit-tested):
    ///   ldstr "Menu"   becomes   ldstr "TWGS_Elevator_Menu"; ldstr "Menu"; call Text(string key, string english)
    /// The original instruction is kept (only its operand changes), so labels and exception blocks on it stay valid.
    /// </summary>
    internal static class LiteralRewriter
    {
        public static List<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, string english, string key, int expected,
            MethodInfo textMethod, Action<string> report, string where)
        {
            var result = new List<CodeInstruction>();
            int found = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                result.Add(instruction);
                if (instruction.opcode == System.Reflection.Emit.OpCodes.Ldstr && instruction.operand is string text && text == english)
                {
                    found++;
                    instruction.operand = key;
                    result.Add(new CodeInstruction(System.Reflection.Emit.OpCodes.Ldstr, english));
                    result.Add(new CodeInstruction(System.Reflection.Emit.OpCodes.Call, textMethod));
                }
            }

            if (found != expected)
            {
                report($"{where}: expected {expected} literal(s) \"{english}\", found {found}. " +
                       (found == 0 ? "The text stays English (did the game change?)." : "All of them are translated."));
            }

            return result;
        }
    }
}
