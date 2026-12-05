using HarmonyLib;
using TWGSRussifier.Tables;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Drops queued sounds whose clip is listed in <see cref="ResourceTables.SuppressedClips"/> (Mrs Pomp's separate
    /// word "minutes").
    /// </summary>
    [HarmonyPatch(typeof(AudioManager), "QueueAudio", new System.Type[] { typeof(SoundObject), typeof(bool) })]
    internal static class SuppressedClipsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(SoundObject file)
        {
            if (file == null || file.soundClip == null) return true;
            return !ResourceTables.SuppressedClips.Contains(file.soundClip.name);
        }
    }
}
