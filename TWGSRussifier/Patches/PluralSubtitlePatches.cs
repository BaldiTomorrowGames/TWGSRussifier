using System;
using System.Collections.Generic;
using HarmonyLib;
using TWGSRussifier.Text;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Mrs Pomp's "N минут(а/ы) ... осталось." subtitle: the piece after the number follows the minutes
    /// (Vfx_NoL_MinutesLeft -> Vfx_NoL_MinutesLeft@one/@few/@many, forms in the JSON value). Replaces
    /// MrsPompMinutesPatch (mod 1.5.5), which rewrote the key every frame from the previous second and used a separate
    /// "_Additional" key.
    /// Game 0.14.7: NoLateTeacher.UpdateTimer(float time) (instance, public) queues audNumbers[currentDisplayTime / 60] and
    /// then audMinutesLeft when the whole second changes and currentDisplayTime % 60 == 2. The subtitle reads
    /// audMinutesLeft.soundKey when the queued sound starts (SubtitleManager.CreateSubtitle), so the key is written only on
    /// that call.
    /// </summary>
    [HarmonyPatch(typeof(NoLateTeacher), "UpdateTimer", new[] { typeof(float) })]
    internal static class MinutesLeftPluralPatch
    {
        private static AccessTools.FieldRef<NoLateTeacher, SoundObject>? audMinutesLeft;
        private static AccessTools.FieldRef<NoLateTeacher, int>? currentDisplayTime;
        private static bool failed;

        private static bool Prepare()
        {
            try
            {
                audMinutesLeft = AccessTools.FieldRefAccess<NoLateTeacher, SoundObject>("audMinutesLeft");
                currentDisplayTime = AccessTools.FieldRefAccess<NoLateTeacher, int>("currentDisplayTime");
                return true;
            }
            catch (Exception e)
            {
                API.Logger.Error("Plural forms: NoLateTeacher fields not found; Mrs Pomp's \"minutes left\" subtitle keeps its plain form.", e);
                return false;
            }
        }

        private static void Prefix(NoLateTeacher __instance, float time)
        {
            if (failed || __instance == null || audMinutesLeft == null || currentDisplayTime == null) return;
            try
            {
                int minutes;
                if (!PluralSubtitleRules.TryGetQueuedMinutes(time, currentDisplayTime(__instance), out minutes)) return;
                SoundObject sound = audMinutesLeft(__instance);
                if (sound == null) return;
                sound.soundKey = PluralKeys.For(PluralSubtitleRules.MinutesLeftKey, minutes);
            }
            catch (Exception e)
            {
                // Runs every frame: report once and stop, the game's own logic is untouched.
                failed = true;
                API.Logger.Error("Plural forms: Mrs Pomp's subtitle patch failed and is switched off.", e);
            }
        }
    }

    /// <summary>
    /// Baldi's "Поздравляю! Ты нашёл все N тетради/тетрадей!" subtitle: the piece after the number follows the number the
    /// sound speaks (Vfx_BAL_AllNotebooks_2 -> @one/@few/@many). Replaces AllNotebooksPatch (mod 1.5.5), which cloned
    /// the SoundObject on every queue and only handled 4 notebooks.
    /// Game 0.14.7: the sounds BAL_AllNotebooks_4/7/9 have soundKey Vfx_BAL_AllNotebooks_1 and the timed keys
    /// Vfx_&lt;n&gt;, Vfx_BAL_AllNotebooks_2, ...; MainGameManager.AllNotebooks hands one to BaldiTV.Speak, which queues it
    /// through AudioManager.QueueAudio(SoundObject) -> QueueAudio(SoundObject, bool). SubtitleController reads the timed
    /// keys while the sound plays, so the key is set here, before the sound starts. The number comes from the sound
    /// itself (so the text matches the voice); the floor's notebook total is only the fallback.
    /// </summary>
    [HarmonyPatch(typeof(AudioManager), "QueueAudio", new[] { typeof(SoundObject), typeof(bool) })]
    internal static class AllNotebooksPluralPatch
    {
        private static bool failed;

        private static void Prefix(SoundObject file)
        {
            if (failed || file == null || file.soundKey != PluralSubtitleRules.AllNotebooksSoundKey) return;
            SubtitleTimedKey[] keys = file.additionalKeys;
            if (keys == null || keys.Length == 0) return;
            try
            {
                var names = new List<string?>(keys.Length);
                foreach (SubtitleTimedKey k in keys) names.Add(k?.key);
                long n = PluralSubtitleRules.SpokenNumber(names);
                if (n < 0) n = NotebookTotal();
                if (n < 0) return;

                string key = PluralKeys.For(PluralSubtitleRules.AllNotebooksWordKey, n);
                foreach (SubtitleTimedKey k in keys)
                {
                    if (k != null && PluralKeys.IsKeyOrDerived(k.key, PluralSubtitleRules.AllNotebooksWordKey)) k.key = key;
                }
            }
            catch (Exception e)
            {
                failed = true;
                API.Logger.Error("Plural forms: the all-notebooks subtitle patch failed and is switched off.", e);
            }
        }

        private static long NotebookTotal()
        {
            BaseGameManager manager = Singleton<BaseGameManager>.Instance;
            if (manager == null || manager.Ec == null) return -1;
            return manager.NotebookTotal;
        }
    }
}
