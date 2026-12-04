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
        // -166, x -176 .. 176). The text boxes stay 340 wide so their characters keep clear of the panel's red frame
        // (checked in game in step 9b: a 380 wide box put the description's first and last letters on the frame).
        private static readonly Vector3 DescriptionPosition = new Vector3(0f, 45f);
        private static readonly Vector2 DescriptionSize = new Vector2(340f, 70f);
        private static readonly Vector3 LabelPosition = new Vector3(0f, -15f);
        private static readonly Vector3 SelectorPosition = new Vector3(0f, -55f);
        private const float SelectorHalfWidth = 95f;
        private static readonly Vector2 ValueSize = new Vector2(150f, 32f);
        private static readonly Vector3 RestartNotePosition = new Vector3(0f, -115f);
        private static readonly Vector2 RestartNoteSize = new Vector2(340f, 56f);
        // The description keeps its two lines (one per language) and shrinks to the box's width instead of wrapping;
        // the restart note wraps and shrinks only if its wrapped lines would not fit the box.
        private const float MaxFontSize = 18f;
        private const float MinFontSize = 12f;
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
                BaldiFonts.ComicSans18, TextAlignmentOptions.Center, DescriptionSize, Color.black);
            FitInBox(description, wrap: false);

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
                BaldiFonts.ComicSans18, TextAlignmentOptions.Center, RestartNoteSize, RestartNoteColor);
            FitInBox(note, wrap: true);
            _restartNote = note.gameObject;

            Refresh();
        }

        private static void FitInBox(TextMeshProUGUI text, bool wrap)
        {
            text.enableWordWrapping = wrap;
            text.fontSizeMin = MinFontSize;
            text.fontSizeMax = MaxFontSize;
            text.enableAutoSizing = true;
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
