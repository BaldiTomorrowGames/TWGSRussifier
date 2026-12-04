using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TWGSRussifier.API;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Texts the game writes from code in English (owner's decision 7), each through a transpiler that replaces the one
    /// literal (<see cref="CodeLiterals"/>). Places checked in decomp-0147:
    /// - ElevatorScreen.Update: buttonLabel.text = "Menu" once, when the level generator failed (ElevatorScreen.cs:159).
    /// - ElevatorScreen.OpenShop (an iterator; the literal is in its MoveNext): buttonLabel.text = "Continue" when the
    ///   pit-stop shop opens (ElevatorScreen.cs:380).
    /// - OptionsMenu.SetConfirmAction: confirmTmp.text = "How did we get here?" for ConfirmAction.Null (OptionsMenu.cs:478),
    ///   a fallback the game normally never shows.
    /// "ANY BUTTON" (WarningScreen.cs:25) is not here: the Dev API replaces WarningScreen.Start, so the warning-screen
    /// postfix translates it (<see cref="WarningScreenTextPatch"/>).
    /// </summary>
    internal static class CodeLiteralPatches
    {
        public const string KeyElevatorMenu = "TWGS_Elevator_Menu";
        public const string KeyElevatorContinue = "TWGS_Elevator_Continue";
        public const string KeyConfirmNull = "TWGS_Options_ConfirmNull";

        [HarmonyPatch(typeof(ElevatorScreen), "Update")]
        private static class ElevatorMenuLabel
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return CodeLiterals.Rewrite(instructions, "Menu", KeyElevatorMenu, 1, "ElevatorScreen.Update");
            }
        }

        [HarmonyPatch]
        private static class ElevatorContinueLabel
        {
            private static MethodBase TargetMethod()
            {
                // The compiler-generated MoveNext of the OpenShop iterator.
                return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(ElevatorScreen), "OpenShop"));
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return CodeLiterals.Rewrite(instructions, "Continue", KeyElevatorContinue, 1, "ElevatorScreen.OpenShop");
            }
        }

        [HarmonyPatch(typeof(OptionsMenu), nameof(OptionsMenu.SetConfirmAction))]
        private static class OptionsConfirmNull
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return CodeLiterals.Rewrite(instructions, "How did we get here?", KeyConfirmNull, 1, "OptionsMenu.SetConfirmAction");
            }
        }
    }
}
