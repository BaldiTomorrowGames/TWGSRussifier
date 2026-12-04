using System;
using MTM101BaldAPI.OptionsAPI;
using MTM101BaldAPI.UI;
using TMPro;
using TWGSRussifier.API;
using UnityEngine;

namespace TWGSRussifier.Options
{
    /// <summary>
    /// The mod's page in the game's options menu (decision 9): a two-state selector Русский / English, a short
    /// description, and a note that the change applies after a restart, shown only while the selected language
    /// differs from the running one. Built with the Dev API's options helpers (CustomOptionsCategory); it exists in
    /// both modes and its texts come from the active table (the Russian file, or the English texts of
    /// <see cref="LanguageTexts"/> added by <see cref="LanguageGate"/>).
    /// </summary>
    internal sealed class LanguageOptionsPage : CustomOptionsCategory
    {
        // Layout in the page's local space (the Dev API's own pages use the same frame: content between y 61 and
        // -166, x -176 .. 176; the page title's letters end at y 95). The text boxes stay 340 wide so their characters
        // keep clear of the panel's red frame (checked in game in step 9b: a 380 wide box put the description's first
        // and last letters on the frame).
        // The description and the restart note are drawn like the game's own options texts: a pixel font at its native
        // size (COMIC_18 at 18), no auto size, wrapped between words. A pixel font at any other size is resampled and
        // its letters look uneven (step 13 shrank the description to 16.3; owner's finding, step 14). At 18 the
        // description takes four lines in Russian and three in English (25 units each), so the label, the selector and
        // the note sit lower than before; measured in step 14 in both menus, both languages, 4:3 and 16:9.
        private static readonly Vector3 DescriptionPosition = new Vector3(0f, 36f);
        // The boxes are 4 units taller than the lines (4 x 25 and 2 x 25): with the exact height TMP reports the text as
        // overflowing. The texts are centred, so the extra height does not move a pixel.
        private static readonly Vector2 DescriptionSize = new Vector2(340f, 104f);
        private static readonly Vector3 LabelPosition = new Vector3(0f, -40f);
        private static readonly Vector3 SelectorPosition = new Vector3(0f, -78f);
        private const float SelectorHalfWidth = 95f;
        private static readonly Vector2 ValueSize = new Vector2(150f, 32f);
        private static readonly Vector3 RestartNotePosition = new Vector3(0f, -130f);
        private static readonly Vector2 RestartNoteSize = new Vector2(340f, 54f);
        private const BaldiFonts SmallTextFont = BaldiFonts.ComicSans18;
        // OWNER CHOICE: colour of the restart note (dark red, like a warning; the rest of the page is black).
        private static readonly Color RestartNoteColor = new Color(0.65f, 0f, 0f, 1f);

        private static bool _registered;

        private TextMeshProUGUI _valueText = null!;
        private GameObject _restartNote = null!;
        private GameLanguageMode _selected;

        /// <summary>Adds the page to every options menu (main menu and pause menu). Called once from the plugin's Awake.</summary>
        public static void Register()
        {
            if (_registered)
            {
                API.Logger.Error("The language page was registered twice; the second registration is ignored.");
                return;
            }

            _registered = true;
            CustomOptionsCore.OnMenuInitialize += OnMenuInitialize;
        }

        private static void OnMenuInitialize(OptionsMenu menu, CustomOptionsHandler handler)
        {
            // An exception here would stop the Dev API's event and leave later mods without their pages.
            try
            {
                handler.AddCategory<LanguageOptionsPage>(LanguageTexts.KeyPage);
            }
            catch (Exception e)
            {
                API.Logger.Error("The language page could not be added to the options menu.", e);
            }
        }

        public override void Build()
        {
            _selected = LanguageGate.Saved;

            TextMeshProUGUI description = CreateText("Description", LanguageTexts.KeyDescription, DescriptionPosition,
                SmallTextFont, TextAlignmentOptions.Center, DescriptionSize, Color.black);
            AtNativeSize(description);

            CreateText("Label", LanguageTexts.KeyLabel, LabelPosition, BaldiFonts.ComicSans24,
                TextAlignmentOptions.Center, new Vector2(300f, 32f), Color.black);

            CreateButton(Switch, menuArrowLeft, menuArrowLeftHighlight, "LanguageLeft",
                SelectorPosition + Vector3.left * SelectorHalfWidth);
            CreateButton(Switch, menuArrowRight, menuArrowRightHighlight, "LanguageRight",
                SelectorPosition + Vector3.right * SelectorHalfWidth);

            // The language names are not keys: each language is named in itself in both modes (Russian in Latin
            // letters when the fonts cannot draw Cyrillic).
            _valueText = CreateText("LanguageValue", SelectorName(), SelectorPosition,
                BaldiFonts.ComicSans24, TextAlignmentOptions.Center, ValueSize, Color.black, createLocalizer: false);
            _valueText.raycastTarget = true;
            StandardMenuButton valueButton = _valueText.gameObject.ConvertToButton<StandardMenuButton>();
            valueButton.underlineOnHigh = true;
            valueButton.OnPress.AddListener(Switch);

            TextMeshProUGUI note = CreateText("RestartNote", LanguageTexts.KeyRestartNote, RestartNotePosition,
                SmallTextFont, TextAlignmentOptions.Center, RestartNoteSize, RestartNoteColor);
            AtNativeSize(note);
            _restartNote = note.gameObject;

            Refresh();
        }

        /// <summary>The font's own size (CreateText sets it from the font), no auto size, wrapped between words.</summary>
        private static void AtNativeSize(TextMeshProUGUI text)
        {
            text.enableAutoSizing = false;
            text.fontSize = SmallTextFont.FontSize();
            text.enableWordWrapping = true;
        }

        private void Switch()
        {
            _selected = LanguageModeParser.Other(_selected);
            LanguageGate.Save(_selected);
            Refresh();
        }

        private void Refresh()
        {
            _valueText.text = SelectorName();
            // Shown only while the next start would use another language than this session.
            _restartNote.SetActive(_selected != LanguageGate.Current);
        }

        private string SelectorName()
        {
            return LanguageTexts.NameOf(_selected, CyrillicPlusBridge.CanDrawCyrillic);
        }
    }
}
