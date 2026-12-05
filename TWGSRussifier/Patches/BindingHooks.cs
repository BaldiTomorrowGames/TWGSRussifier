using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TWGSRussifier.API;
using TWGSRussifier.Tables;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// The moments at which binding tables are applied. Each hook only hands its root object and table to
    /// <see cref="BindingService"/>.
    /// </summary>
    internal static class BindingHooks
    {
        private static bool _sceneTablesRegistered;

        /// <summary>
        /// Scene tables: applied after every load of their scene. Unity raises <c>sceneLoaded</c> after the scene's
        /// active objects have woken and before their <c>Start</c>; in the main menu every bound screen is still
        /// inactive then (MenuInitializer.Start switches the first one on), and in the credits only the first canvas is
        /// active and nothing has been drawn yet, so nothing is shown before the binding.
        /// Called once from the plugin's Awake.
        /// </summary>
        public static void RegisterSceneTables()
        {
            if (_sceneTablesRegistered)
            {
                API.Logger.Error("The scene binding tables were registered twice; the second registration is ignored.");
                return;
            }

            _sceneTablesRegistered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>Scene name -> the tables of its root objects.</summary>
        private static readonly Dictionary<string, SceneRootBinding[]> SceneTables = new Dictionary<string, SceneRootBinding[]>(StringComparer.Ordinal)
        {
            { MainMenuTables.SceneName, MainMenuTables.Roots },
            { CreditsTables.SceneName, CreditsTables.Roots },
        };

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!SceneTables.TryGetValue(scene.name, out SceneRootBinding[] roots)) return;

            try
            {
                BindingService.ApplyToScene(scene, roots);
            }
            catch (System.Exception e)
            {
                API.Logger.Error($"The binding tables of scene {scene.name} could not be applied.", e);
            }
        }

        /// <summary>
        /// Options menu: once per OptionsMenu instance (main menu and pause menu), when the game wakes it.
        /// At this moment the page objects that are still inactive have not woken, so the game's TextLocalizers that the
        /// table attaches translate when their page is first shown, exactly like the game's own texts.
        /// Pages that the Dev API adds in its own Awake postfix are not in the table and stay as their mod made them.
        /// </summary>
        [HarmonyPatch(typeof(OptionsMenu), "Awake")]
        private static class OptionsMenuAwake
        {
            [HarmonyPostfix]
            private static void Postfix(OptionsMenu __instance)
            {
                BindingService.Apply(__instance, OptionsTables.Options);
            }
        }

        /// <summary>
        /// Pause screen: once per CoreGameManager instance (the prefab is instantiated anew for every game start and
        /// lives until the game returns to the menu), through its <c>pauseScreen</c> field. The screen is inactive here
        /// and pausing is still disabled, so nothing is shown or toggled.
        /// </summary>
        [HarmonyPatch(typeof(CoreGameManager), "Start")]
        private static class CoreGameManagerStart
        {
            [HarmonyPostfix]
            private static void Postfix(CoreGameManager __instance)
            {
                BindingService.Apply(__instance.pauseScreen != null ? __instance.pauseScreen.transform : null, PauseTables.Pause);
            }
        }

        /// <summary>
        /// Elevator screen: once per ElevatorScreen instance (one is instantiated for every elevator ride; the pit stop
        /// keeps its instance and only calls <c>Reinit</c>, which does not run <c>Start</c> again). At this moment the
        /// results board and the error text are inactive, so their TextLocalizers translate when the game first shows
        /// them, like the game's own texts. The results appear only after the intro, the door animation and the board's
        /// swing (ElevatorScreen.Results), so nothing is shown before the binding.
        /// </summary>
        [HarmonyPatch(typeof(ElevatorScreen), "Start")]
        private static class ElevatorScreenStart
        {
            [HarmonyPostfix]
            private static void Postfix(ElevatorScreen __instance)
            {
                BindingService.Apply(__instance, ElevatorTables.Elevator);
            }
        }

        /// <summary>
        /// Endless-mode score screen: right before the game switches it on, for every EndlessGameManager whatever its
        /// prefab (RestartLevel is the one method that shows the screen; the manager calls it after the last life).
        /// The screen is inactive here, so its texts translate when the game activates it in the same call.
        /// </summary>
        [HarmonyPatch(typeof(EndlessGameManager), "RestartLevel")]
        private static class EndlessGameManagerRestartLevel
        {
            [HarmonyPrefix]
            private static void Prefix(EndlessGameManager __instance)
            {
                BindingService.Apply(__instance, EndlessTables.Score);
            }

            /// <summary>After the game has written the rank: the rank onto its placeholder in the sentence.</summary>
            [HarmonyPostfix]
            private static void Postfix(EndlessGameManager __instance)
            {
                if (__instance != null) EndlessRankLayout.Place(__instance.transform);
            }
        }

        /// <summary>
        /// Tutorial results screen: right before TutorialGameManager.LoadNextLevel switches it on.
        /// </summary>
        [HarmonyPatch(typeof(TutorialGameManager), "LoadNextLevel")]
        private static class TutorialGameManagerLoadNextLevel
        {
            [HarmonyPrefix]
            private static void Prefix(TutorialGameManager __instance)
            {
                BindingService.Apply(__instance, EndScreenTables.Tutorial);
            }
        }

        /// <summary>
        /// Ending: the fake error screen is switched on from a coroutine (FreakOut) that has no method of its own to
        /// hook, so the table is applied when the manager is initialized, long before the screen is shown. In free mode
        /// the game destroys the manager in this same call; binding the doomed object is harmless.
        /// </summary>
        [HarmonyPatch(typeof(PlaceholderWinManager), "Initialize")]
        private static class PlaceholderWinManagerInitialize
        {
            [HarmonyPostfix]
            private static void Postfix(PlaceholderWinManager __instance)
            {
                BindingService.Apply(__instance, EndScreenTables.EndingError);
            }
        }

        /// <summary>
        /// Challenge win screen: before ChallengeWin.Start switches its canvas on (each challenge manager activates its
        /// ChallengeWin object when the challenge is won).
        /// </summary>
        [HarmonyPatch(typeof(ChallengeWin), "Start")]
        private static class ChallengeWinStart
        {
            [HarmonyPrefix]
            private static void Prefix(ChallengeWin __instance)
            {
                BindingService.Apply(__instance, EndScreenTables.ChallengeWin);
            }
        }

        /// <summary>
        /// Picnic Panic: once per minigame start, when its controller is initialized (MinigameBase.Initialize calls it
        /// before the title screen), long before the first score indicator. 1.5.5 resized the indicator three times,
        /// 0.5, 1.5 and 3.5 s after MinigameBase.StartMinigame, and found the minigame by its object name.
        /// </summary>
        [HarmonyPatch(typeof(PicnicPanic.Minigame_Picnic), "Initialize")]
        private static class MinigamePicnicInitialize
        {
            [HarmonyPostfix]
            private static void Postfix(MinigameBase minigameBase)
            {
                BindingService.Apply(minigameBase, MinigameTables.PicnicPanic);
            }
        }

        /// <summary>
        /// Every field trip: once per start, right before MinigameBase.Initialize. The instance was created in the same
        /// call (MinigameBaseRoomFunction.StartMinigame), and Initialize ends with GlobalCam.FadeIn, which draws the menu
        /// at once and fades that picture in: so the title board gets its key and every text of the minigame its
        /// translation here, before that picture (step 18; before, the fade showed "Start! Scores Quit" in English).
        /// </summary>
        [HarmonyPatch(typeof(MinigameBase), nameof(MinigameBase.Initialize))]
        private static class MinigameBaseInitialize
        {
            [HarmonyPrefix]
            private static void Prefix(MinigameBase __instance)
            {
                BindingService.Apply(__instance, MinigameTables.Title);
                FreshTexts.TranslateNow(__instance, "Field trip " + (__instance != null ? __instance.name : "?"));
            }
        }

        /// <summary>
        /// Picnic Panic and Campfire Frenzy (both call MinigameBase.AwardPerfectBonus, once per game, before ShowResults):
        /// the perfect-bonus box, after the game has switched it on and written the line. Not per frame.
        /// </summary>
        [HarmonyPatch(typeof(MinigameBase), nameof(MinigameBase.AwardPerfectBonus))]
        private static class MinigameBaseAwardPerfectBonus
        {
            [HarmonyPostfix]
            private static void Postfix(MinigameBase __instance)
            {
                BindingService.Apply(__instance, MinigameTables.PerfectBonus);
            }
        }

        private static readonly FieldInfo? TeleporterObjectsField = AccessTools.Field(typeof(TeleporterRoomFunction), "teleporterObjects");
        private static readonly FieldInfo? TeleporterLabelField = AccessTools.Field(typeof(TeleporterRoomFunction), "label");

        /// <summary>True when the room's objects are in the game's own layout (the labels under teleporterObjects).</summary>
        private static bool HasGameLabelLayout(TeleporterRoomFunction room)
        {
            Transform? root = TeleporterObjectsField?.GetValue(room) as Transform;
            return root != null && root.Find(TeleporterTables.FirstLabelPath) != null;
        }

        /// <summary>
        /// Lab teleporter room labels, in every level that has the room. The root is the function's own reference to
        /// its objects (moved under the room in this call), so it does not depend on where the game puts them.
        /// A room whose objects hold no labels (Level Studio levels: an empty DummyTransform, the labels sit on its own
        /// button panel and are assigned to the label array before Setup) is left to the Setup postfix below.
        /// </summary>
        [HarmonyPatch(typeof(TeleporterRoomFunction), "Initialize")]
        private static class TeleporterRoomFunctionInitialize
        {
            [HarmonyPostfix]
            private static void Postfix(TeleporterRoomFunction __instance)
            {
                Transform? root = TeleporterObjectsField?.GetValue(__instance) as Transform;
                if (root != null && root.Find(TeleporterTables.FirstLabelPath) == null)
                {
                    API.Logger.Info($"Teleporter room {__instance.name}: no labels under {root.name} (not the game's layout); they are bound in Setup.");
                    return;
                }

                // A missing field (game update) gives a null root, which BindingService reports as a warning; the Setup
                // postfix then tries the label array.
                BindingService.Apply(root, TeleporterTables.Labels);
            }
        }

        /// <summary>
        /// Lab teleporter labels of a room that is not in the game's layout (see above): binds TeleporterRoomFunction.label[i]
        /// to TWGS_RoomLabel_i. In the game's own levels the labels were bound in Initialize and this does nothing.
        /// TeleporterRoomFunction.Setup(List&lt;TeleporterRoomFunction&gt;, int) switches on label[id] (decomp-0147).
        /// </summary>
        [HarmonyPatch(typeof(TeleporterRoomFunction), nameof(TeleporterRoomFunction.Setup))]
        private static class TeleporterRoomFunctionSetup
        {
            private static bool _warned;

            [HarmonyPostfix]
            private static void Postfix(TeleporterRoomFunction __instance)
            {
                if (HasGameLabelLayout(__instance)) return;

                if (!(TeleporterLabelField?.GetValue(__instance) is GameObject[] labels))
                {
                    WarnOnce($"Teleporter room {__instance.name}: the label array was not found; its labels keep the game's text.");
                    return;
                }

                int count = Math.Min(labels.Length, TeleporterTables.SingleLabels.Length);
                if (labels.Length != TeleporterTables.SingleLabels.Length)
                {
                    WarnOnce($"Teleporter room {__instance.name}: {labels.Length} labels, the mod knows {TeleporterTables.SingleLabels.Length}; the first {count} are bound.");
                }

                for (int i = 0; i < count; i++)
                {
                    if (labels[i] == null)
                    {
                        WarnOnce($"Teleporter room {__instance.name}: label {i} is missing; it keeps the game's text.");
                        continue;
                    }

                    BindingService.Apply(labels[i].transform, TeleporterTables.SingleLabels[i]);
                }
            }

            private static void WarnOnce(string message)
            {
                if (_warned) return;
                _warned = true;
                API.Logger.Warning(message + " Further cases are not logged.");
            }
        }
    }
}
