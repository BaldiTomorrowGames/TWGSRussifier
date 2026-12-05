using System;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Marks a Harmony patch class that is applied in English mode too. Every other patch class of the mod is
    /// Russian-only: a new patch (plurals, input names, fonts...) is off in English mode without anyone having to
    /// remember it. Put it on the outer class; nested patch classes inherit it.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class KeepInEnglishModeAttribute : Attribute
    {
    }

    /// <summary>
    /// Which patch classes a mode applies. Pure reflection on <see cref="Type"/>; no Harmony here, so the unit tests
    /// link this file directly. <see cref="ModePatcher"/> does the patching.
    /// </summary>
    public static class PatchScope
    {
        /// <summary>True when the type or one of its declaring (outer) types carries <see cref="KeepInEnglishModeAttribute"/>.</summary>
        public static bool IsKeptInEnglishMode(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));

            for (Type? current = type; current != null; current = current.DeclaringType)
            {
                if (current.IsDefined(typeof(KeepInEnglishModeAttribute), false))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Russian mode applies every patch class; English mode only the marked ones.</summary>
        public static bool ShouldApply(Type type, GameLanguageMode mode)
        {
            return mode == GameLanguageMode.Russian || IsKeptInEnglishMode(type);
        }
    }
}
