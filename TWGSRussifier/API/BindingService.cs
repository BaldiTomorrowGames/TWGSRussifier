using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Applies a <see cref="BindingTable"/> to a root object (a prefab instance, a scene root, the object of a component):
    /// attaches or re-keys the game's own <c>TextLocalizer</c> on each keyed text and sets the layout values once.
    /// The game then translates the text itself; there is no per-frame work and nothing is enabled or disabled.
    ///
    /// Applying a table twice to the same root is harmless: every step sets a value, and an existing localizer is reused.
    /// Problems (path not found, missing key, no text component) are always-on warnings, written once per table, scene
    /// and path, so that after a game update the log lists exactly what moved.
    /// </summary>
    internal static class BindingService
    {
        // TextLocalizer.textBox is set in the game's TextLocalizer.Awake; while it is null the localizer has not woken
        // yet and will translate by itself (TextLocalizer.cs: Awake caches the text, Start localizes).
        private static readonly FieldInfo? TextBoxField = AccessTools.Field(typeof(global::TextLocalizer), "textBox");

        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

        public static void Apply(Component owner, BindingTable table)
        {
            if (owner == null)
            {
                Logger.Warning($"Binding table '{table.Name}': the root object is missing; nothing applied.");
                return;
            }

            Apply(owner.transform, table);
        }

        public static void Apply(Transform? root, BindingTable table)
        {
            if (root == null)
            {
                Logger.Warning($"Binding table '{table.Name}': the root object is missing; nothing applied.");
                return;
            }

            string scene = root.gameObject.scene.IsValid() ? root.gameObject.scene.name : "<prefab>";
            int applied = 0;
            // The hooks call this from Harmony prefixes and postfixes of game methods. An exception must never stop the
            // game's screen (a throwing prefix skips the original method, a throwing postfix skips later postfixes), so
            // it is logged as an error and the rest of the table is left as it is.
            try
            {
                foreach (BindingEntry entry in table.Entries)
                {
                    Transform? target = entry.Path.Length == 0 ? root : root.Find(entry.Path);
                    if (target == null)
                    {
                        WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}' (scene {scene}, root {root.name}): object not found: {entry.Path}");
                        continue;
                    }

                    if (ApplyEntry(table, scene, target, entry)) applied++;
                }
            }
            catch (Exception e)
            {
                Logger.Error($"Binding table '{table.Name}' failed on {root.name} (scene {scene}) after {applied} entries.", e);
                return;
            }

            Logger.Info($"Binding table '{table.Name}' applied to {root.name} (scene {scene}): {applied} of {table.Entries.Length} entries.");
        }

        /// <summary>
        /// Applies each table to the scene root object of its name. A missing root is an always-on warning (once per
        /// scene and root); the other tables are still applied.
        /// </summary>
        public static void ApplyToScene(Scene scene, SceneRootBinding[] roots)
        {
            GameObject[] sceneRoots = scene.GetRootGameObjects();
            foreach (SceneRootBinding binding in roots)
            {
                GameObject? root = null;
                foreach (GameObject candidate in sceneRoots)
                {
                    if (candidate.name == binding.RootName)
                    {
                        root = candidate;
                        break;
                    }
                }

                if (root == null)
                {
                    WarnOnce(binding.Table, scene.name, "root:" + binding.RootName, $"Binding table '{binding.Table.Name}': scene {scene.name} has no root object {binding.RootName}; nothing applied.");
                    continue;
                }

                Apply(root.transform, binding.Table);
            }
        }

        private static bool ApplyEntry(BindingTable table, string scene, Transform target, BindingEntry entry)
        {
            bool ok = true;
            if (entry.HasRect)
            {
                if (target is RectTransform rect)
                {
                    if (entry.AnchoredPosition.HasValue) rect.anchoredPosition = entry.AnchoredPosition.Value;
                    if (entry.AnchoredShift.HasValue || entry.KnownAnchoredPosition.HasValue) ok &= ApplyShift(table, scene, rect, entry);
                    if (entry.SizeDelta.HasValue) rect.sizeDelta = entry.SizeDelta.Value;
                    if (entry.OffsetMin.HasValue) rect.offsetMin = entry.OffsetMin.Value;
                    if (entry.OffsetMax.HasValue) rect.offsetMax = entry.OffsetMax.Value;
                }
                else
                {
                    WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}' (scene {scene}): {entry.Path} has no RectTransform; its layout is not applied.");
                    ok = false;
                }
            }

            if (!entry.HasText) return ok;

            TMP_Text text = target.GetComponent<TMP_Text>();
            if (text == null)
            {
                WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}' (scene {scene}): {entry.Path} has no text component; its text settings are not applied.");
                return false;
            }

            if (entry.FontSize.HasValue) text.fontSize = entry.FontSize.Value;
            if (entry.Alignment.HasValue) text.alignment = entry.Alignment.Value;
            if (entry.WordWrapping.HasValue) text.enableWordWrapping = entry.WordWrapping.Value;
            if (entry.LineSpacing.HasValue) text.lineSpacing = entry.LineSpacing.Value;
            if (entry.HasAutoSize)
            {
                text.enableAutoSizing = true;
                text.fontSizeMin = entry.AutoSizeMin!.Value;
                text.fontSizeMax = entry.AutoSizeMax!.Value;
            }
            else if (entry.AutoSizeMin.HasValue || entry.AutoSizeMax.HasValue)
            {
                WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}': {entry.Path} sets only one auto-size bound; auto-size is not applied.");
                ok = false;
            }

            if (entry.Key != null) ok &= BindKey(table, scene, text, entry);
            return ok;
        }

        /// <summary>
        /// Moves the rect by <see cref="BindingEntry.AnchoredShift"/> when it is at the game's known position; leaves an
        /// already shifted rect alone; at any other position leaves it and warns once with the found value.
        /// </summary>
        private static bool ApplyShift(BindingTable table, string scene, RectTransform rect, BindingEntry entry)
        {
            if (!entry.AnchoredShift.HasValue || !entry.KnownAnchoredPosition.HasValue || entry.AnchoredPosition.HasValue)
            {
                WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}': {entry.Path} needs both a shift and a known position, without an absolute position; its shift is not applied.");
                return false;
            }

            Vector2 found = rect.anchoredPosition, known = entry.KnownAnchoredPosition.Value, shift = entry.AnchoredShift.Value;
            switch (LayoutShift.Decide(found.x, found.y, known.x, known.y, shift.x, shift.y))
            {
                case LayoutShiftDecision.Shift:
                    rect.anchoredPosition = found + shift;
                    return true;
                case LayoutShiftDecision.AlreadyShifted:
                    return true;
                default:
                    WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}' (scene {scene}): {entry.Path} is at {Point(found)}, " +
                        $"not the game's {Point(known)}; it is left where it is (game update or another mod?).");
                    return false;
            }
        }

        private static string Point(Vector2 v) =>
            "(" + v.x.ToString("0.##", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.##", CultureInfo.InvariantCulture) + ")";

        private static bool BindKey(BindingTable table, string scene, TMP_Text text, BindingEntry entry)
        {
            string key = entry.Key!;
            LocalizationManager manager = Singleton<LocalizationManager>.Instance;
            if (manager == null)
            {
                WarnOnce(table, scene, entry.Path, $"Binding table '{table.Name}' (scene {scene}): the game's localization is not loaded yet; {entry.Path} is not bound.");
                return false;
            }

            // A missing key comes back unchanged (LocalizationManager.GetLocalizedText); binding it would show the raw key.
            string value = manager.GetLocalizedText(key);
            if (value == key)
            {
                WarnOnce(table, scene, "key:" + key, $"Binding table '{table.Name}' (scene {scene}): key {key} is missing from the translation; {entry.Path} keeps its text.");
                return false;
            }

            global::TextLocalizer localizer = text.GetComponent<global::TextLocalizer>();
            if (entry.FormatArgs != null)
            {
                // The game's localizer would overwrite the formatted text with the raw one: silence it and write once.
                if (localizer != null) localizer.key = "";
                text.text = Format(table, key, value, entry.FormatArgs);
                return true;
            }

            if (localizer == null) localizer = text.gameObject.AddComponent<global::TextLocalizer>();
            localizer.key = key;

            // A localizer that is already awake may have localized with its old key already (its Start has run, or runs
            // before the next frame): translate with the new key now, through the game's own method; its Start, if still
            // due, writes the same text. A sleeping one translates by itself in its Start, after its object is first
            // activated; tables that want the inactive object translated before that get the text written now as well.
            if (IsAwake(localizer)) localizer.GetLocalizedText(key);
            else if (table.TranslateAtBind) text.text = manager.GetLocalizedText(key, localizer.encrypted);
            return true;
        }

        private static bool IsAwake(global::TextLocalizer localizer)
        {
            if (TextBoxField != null) return TextBoxField.GetValue(localizer) != null;
            // The field was renamed in a game update: fall back to the hierarchy state (Awake has run when active).
            return localizer.gameObject.activeInHierarchy;
        }

        private static string Format(BindingTable table, string key, string value, object[] args)
        {
            try
            {
                // Plural forms (stage 7): a bound text with [[i:one|few|many]] gets its word forms from the arguments.
                return string.Format(TWGSRussifier.Text.PluralFormat.Resolve(value, args), args);
            }
            catch (FormatException e)
            {
                WarnOnce(table, "*", "format:" + key, $"Binding table '{table.Name}': the text of key {key} is not a valid format string ({e.Message}); shown unformatted.");
                return value;
            }
        }

        private static void WarnOnce(BindingTable table, string scene, string what, string message)
        {
            if (Reported.Add(table.Name + "|" + scene + "|" + what)) Logger.Warning(message);
        }

        static BindingService()
        {
            if (TextBoxField == null)
            {
                Logger.Warning("The game's TextLocalizer has no field 'textBox' (game update?); bound texts are re-translated only on active objects.");
            }
        }
    }
}
