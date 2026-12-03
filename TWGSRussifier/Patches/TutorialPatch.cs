using HarmonyLib;
using UnityEngine;
using System.Collections;

namespace TWGSRussifier.Patches
{
    // The tutorial's sounds are replaced by the resource service when the scene loads; this patch only adds the
    // localizer of the tutorial's default canvas text.
    [HarmonyPatch(typeof(TutorialGameManager), "BeginPlay")]
    public static class TutorialPatch
    {
        [HarmonyPostfix]
        public static void Postfix(TutorialGameManager __instance)
        {
            __instance.StartCoroutine(ApplyChangesWithDelay());
        }

        private static IEnumerator ApplyChangesWithDelay()
        {
            yield return new WaitForSeconds(0.5f);

            GameObject tutorialManager = GameObject.Find("TutorialGameManager(Clone)");
            if (tutorialManager != null)
            {
                Transform textTransform = tutorialManager.transform.Find("DefaultCanvas/Text");
                if (textTransform != null)
                {
                    TextLocalizer existingLocalizer = textTransform.GetComponent<TextLocalizer>();
                    if (existingLocalizer == null)
                    {
                        TextLocalizer localizer = textTransform.gameObject.AddComponent<TextLocalizer>();
                        localizer.key = "TWGS_Tutorial_DefaultCanvas";
                    }
                }
            }
        }
    }
}
