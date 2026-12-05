using System;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Clip-name normalisation for matching the mod's audio files. Pure (no Unity): unit-tested outside the game.
    ///
    /// The Time Acceleration mod renames the AudioSource clips of a scene to "&lt;name&gt;_TimeAcceleration_x3" while its
    /// x3 clock is active (its sceneLoaded handler runs before the mod's scene pass). Without the suffix such a clip
    /// would no longer match the file of its original name.
    /// </summary>
    internal static class ClipNames
    {
        /// <summary>The suffix Time Acceleration appends to the clips it speeds up.</summary>
        public const string TimeAccelerationSuffix = "_TimeAcceleration_x3";

        /// <summary>
        /// The name to look a clip up by: the clip's name without a trailing <see cref="TimeAccelerationSuffix"/>
        /// (exact case, only at the end, and only when a name remains before it). Null stays null.
        /// </summary>
        public static string? ForMatching(string? name)
        {
            if (name == null) return null;
            if (name.Length > TimeAccelerationSuffix.Length && name.EndsWith(TimeAccelerationSuffix, StringComparison.Ordinal))
            {
                return name.Substring(0, name.Length - TimeAccelerationSuffix.Length);
            }

            return name;
        }
    }
}
