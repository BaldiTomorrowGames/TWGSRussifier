using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using TWGSRussifier.Tables;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Adds the pair adjustments of <see cref="LetterSpacingTables"/> to CyrillicPlus's font assets (Russian mode only, step
    /// 18). TextMeshPro applies a font asset's pair adjustments on every text with kerning on, which is every text of the
    /// game that can show Russian (checked in game: menus, HUD, posters drawn by the TMPTextureGenerator, 3D labels; the
    /// texts with kerning off are the elevator's digits and the Rewired mapper's LiberationSans labels, whose font has no
    /// touching pair).
    ///
    /// CyrillicPlus makes its font assets ("&lt;game font&gt;_$cyrp", run-time objects that are never saved) in its Start and
    /// again for fonts first met in the Logo, Warnings and MainMenu scenes. So the fonts are looked up once after the first
    /// frame and after every scene load (this handler is registered after CyrillicPlus's own, which the soft dependency
    /// guarantees). Each font asset is handled once per session; a record that is already there is left as it is, so a
    /// second pass (or another mod's record) never changes a value. Fonts or glyphs that differ from the measurement
    /// (another CyrillicPlus version, CyrillicPlus missing) are skipped with a verbose log line. Nothing is written to any
    /// file: the records live in the run-time font assets and end with the session.
    /// </summary>
    internal static class LetterSpacing
    {
        private static readonly HashSet<int> Done = new HashSet<int>();
        private static Dictionary<string, LetterSpacingFont>? _fonts;
        private static bool _registered;
        private static bool _warnedNoLookup;

        // TMP_FontFeatureTable keeps a lookup of its records that TMP_Text reads; TMP_FontAsset rebuilds it from the record
        // list in this method (TextMeshPro 3.0: InitializeGlyphPaidAdjustmentRecordsLookupDictionary, sic).
        private static readonly MethodInfo? RebuildLookup = AccessTools.Method(typeof(TMP_FontAsset), "InitializeGlyphPaidAdjustmentRecordsLookupDictionary");

        /// <summary>Called once from the plugin's Awake in Russian mode.</summary>
        public static void Register(MonoBehaviour host)
        {
            if (_registered) return;
            _registered = true;
            SceneManager.sceneLoaded += (scene, mode) => ApplyAll("scene " + scene.name);
            host.StartCoroutine(AfterFirstFrame());
        }

        private static IEnumerator AfterFirstFrame()
        {
            // CyrillicPlus cooks its fonts in its Start, which runs before the first frame's Update.
            yield return null;
            ApplyAll("start-up");
        }

        public static void ApplyAll(string moment)
        {
            try
            {
                if (RebuildLookup == null)
                {
                    if (!_warnedNoLookup) Logger.Warning("Letter spacing: TextMeshPro's pair lookup could not be found (TextMeshPro update?); Cyrillic letters keep the font's spacing.");
                    _warnedNoLookup = true;
                    return;
                }

                if (_fonts == null)
                {
                    _fonts = new Dictionary<string, LetterSpacingFont>(StringComparer.Ordinal);
                    foreach (LetterSpacingFont font in LetterSpacingTables.Fonts) _fonts[font.FontName] = font;
                }

                foreach (TMP_FontAsset asset in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (asset == null || Done.Contains(asset.GetInstanceID())) continue;
                    string? baseName = LetterSpacingPlan.CyrillicPlusBaseName(asset.name);
                    if (baseName == null) continue;
                    Done.Add(asset.GetInstanceID());
                    if (!_fonts.TryGetValue(baseName, out LetterSpacingFont font)) continue;
                    Apply(asset, font, moment);
                }
            }
            catch (Exception e)
            {
                // A font that cannot be adjusted keeps its spacing; nothing else depends on this.
                Logger.Error("Letter spacing: the pair adjustments could not be added.", e);
            }
        }

        private static void Apply(TMP_FontAsset asset, LetterSpacingFont font, string moment)
        {
            Dictionary<uint, TMP_Character> characters = asset.characterLookupTable;
            if (characters == null || asset.fontFeatureTable == null || asset.fontFeatureTable.glyphPairAdjustmentRecords == null)
            {
                Logger.Info($"Letter spacing: {asset.name} has no character or pair table; skipped.");
                return;
            }

            List<SpacingPair> pairs = LetterSpacingPlan.Select(font, c => Fingerprint(characters, c), out int skipped);
            List<TMP_GlyphPairAdjustmentRecord> records = asset.fontFeatureTable.glyphPairAdjustmentRecords;
            var existing = new HashSet<uint>();
            foreach (TMP_GlyphPairAdjustmentRecord record in records)
            {
                existing.Add(Key(record.firstAdjustmentRecord.glyphIndex, record.secondAdjustmentRecord.glyphIndex));
            }

            int added = 0, kept = 0;
            foreach (SpacingPair pair in pairs)
            {
                uint first = characters[pair.First].glyphIndex, second = characters[pair.Second].glyphIndex;
                if (!existing.Add(Key(first, second)))
                {
                    kept++;
                    continue;
                }

                records.Add(new TMP_GlyphPairAdjustmentRecord(
                    new TMP_GlyphAdjustmentRecord(first, new TMP_GlyphValueRecord(0f, 0f, pair.ExtraAdvance, 0f)),
                    new TMP_GlyphAdjustmentRecord(second, new TMP_GlyphValueRecord(0f, 0f, 0f, 0f))));
                added++;
            }

            if (added > 0)
            {
                RebuildLookup!.Invoke(asset, null);
                Refresh(asset);
            }

            Logger.Info($"Letter spacing ({moment}): {asset.name}: {added} pair adjustments added" +
                        (kept > 0 ? $", {kept} already present (left as they are)" : "") +
                        (skipped > 0 ? $", {skipped} skipped (glyph missing or not as measured: another CyrillicPlus version?)" : "") + ".");
        }

        private static GlyphFingerprint? Fingerprint(Dictionary<uint, TMP_Character> characters, char c)
        {
            if (!characters.TryGetValue(c, out TMP_Character character) || character == null || character.glyph == null) return null;
            UnityEngine.TextCore.GlyphMetrics m = character.glyph.metrics;
            return new GlyphFingerprint(m.horizontalAdvance, m.width, m.horizontalBearingX);
        }

        /// <summary>TextMeshPro's lookup key of a pair: the second glyph's index in the high 16 bits.</summary>
        private static uint Key(uint first, uint second) => (second << 16) | first;

        /// <summary>Texts of this font that were laid out before the records existed are laid out again once.</summary>
        private static void Refresh(TMP_FontAsset asset)
        {
            foreach (TMP_Text text in Resources.FindObjectsOfTypeAll<TMP_Text>())
            {
                if (text == null || text.font != asset || !text.gameObject.scene.IsValid()) continue;
                if (text.isActiveAndEnabled) text.ForceMeshUpdate(false, true);
                else text.havePropertiesChanged = true;
            }
        }
    }
}
