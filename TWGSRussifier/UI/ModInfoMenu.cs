using System;
using MTM101BaldAPI.UI;
using TMPro;
using TWGSRussifier.API;
using UnityEngine;
using UnityEngine.UI;

namespace TWGSRussifier.UI
{
    /// <summary>
    /// The mod's own element in the main menu (owner decision 6): the button "TWGSRussifier V{version}" with its link
    /// list, and the update notice. It is a separate object, <c>Menu/TWGS_ModInfo</c>; the Dev API keeps its own label
    /// (<c>Menu/Reminder</c>, "Modding API ...") untouched.
    ///
    /// Built once per main-menu scene by <see cref="Patches.MainMenuPatch"/> (postfix on MainMenu.Start, after the
    /// Dev API's postfix). The component sits on the container, a child of <c>Menu</c>, so its OnEnable runs whenever
    /// the menu is shown again: that closes the link list, refreshes the texts and starts the update check the first
    /// time. No per-frame work.
    ///
    /// Hierarchy (names are what the tours address):
    ///   Menu/TWGS_ModInfo                      container, stretched over Menu, no graphic (does not catch clicks)
    ///   Menu/TWGS_ModInfo/ModInfo              button text (StandardMenuButton), toggles the list
    ///   Menu/TWGS_ModInfo/ModInfo/DropdownArrow/Triangle
    ///   Menu/TWGS_ModInfo/UpdateNotice         "update available" (StandardMenuButton), inactive unless an update exists
    ///   Menu/TWGS_ModInfo/SocialLinksPanel     the list (dark panel), inactive while closed
    ///   Menu/TWGS_ModInfo/SocialLinksPanel/TelegramButton ... GithubButton
    /// </summary>
    internal sealed class ModInfoMenu : MonoBehaviour
    {
        public const string RootName = "TWGS_ModInfo"; // data-check: not a key (an object name)
        public const string ButtonName = "ModInfo";
        public const string ArrowName = "DropdownArrow";
        public const string PanelName = "SocialLinksPanel";
        public const string NoticeName = "UpdateNotice";

        // ----- Layout, in canvas units. The menu canvas scales 480 x 360 with "Expand": on a wider screen the canvas
        // gets wider and the game's 4:3 picture stays centred. So every element is anchored at the canvas centre; the
        // constants below are written from the top-left corner of the 4:3 area (as UIHelpers' correctPosition does)
        // and converted by FromTopLeft. Values reproduce 1.5.5 on a 4:3 screen; see the report. -----
        private static readonly Vector2 HalfMenu = new Vector2(240f, 180f);
        /// <summary>Sibling index of the container inside Menu: 1.5.5 put its button at 15 and the list at 16.</summary>
        private const int SiblingIndex = 15;
        /// <summary>Button rect: 134 x 20 with its left edge 1 unit from Menu's left and its top on Menu's top edge.
        /// The pivot is the centre (the arrow offsets below are measured from it).</summary>
        private static readonly Vector2 ButtonSize = new Vector2(134f, 20f);
        private static readonly Vector2 ButtonCentreFromTopLeft = new Vector2(1f + 67f, -10f);
        private static readonly Color FallbackTextColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        /// <summary>The arrow: 8 x 8, 5 units right of the last character, 2.4 units above the button's centre.</summary>
        private static readonly Vector2 ArrowSize = new Vector2(8f, 8f);
        private const float ArrowGap = 5f;
        private const float ArrowRaise = 2.4f;
        private static readonly Color ArrowColor = new Color(0.5f, 0.5f, 0.5f, 1f);
        private const float ArrowOpenRotation = -90f;
        /// <summary>The list: 130 wide, centre at (145, -116) from Menu's top-left; rows of 30, every 35, 10 from the top.</summary>
        private static readonly Vector2 PanelCentreFromTopLeft = new Vector2(145f, -116f);
        private const float PanelWidth = 130f;
        private const float RowHeight = 30f;
        private const float RowStep = 35f;
        private const float PanelPadding = 20f;
        private static readonly Color PanelColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
        private const float LinkFontSize = 16f;
        /// <summary>OWNER CHOICE (where the update notice goes): default is the right column, just under the Dev API
        /// label, in the width of the game's own reminder (100). Without a Dev API label it takes the reminder's place
        /// of 1.5.5 (top-left at 383, -110).</summary>
        private static readonly Vector2 NoticeSize = new Vector2(100f, 50f);
        private const float NoticeGapBelowLabel = 2f;
        private static readonly Vector2 NoticeFallbackTopLeft = new Vector2(383f, -110f);

        private TextMeshProUGUI _button = null!;
        private RectTransform _arrow = null!;
        private GameObject _panel = null!;
        private TextMeshProUGUI _notice = null!;
        private TextMeshProUGUI[] _linkTexts = Array.Empty<TextMeshProUGUI>();
        private TMP_Text? _apiLabel;
        private bool _initialized;
        private bool _noticePlaced;
        private bool _formatWarned;
        private static bool _noHostWarned;
        private string _placedButtonText = string.Empty;

        public bool LinksOpen => _panel != null && _panel.activeSelf;

        // ----- building -----

        /// <summary>Builds the element under <paramref name="menu"/> unless it is already there.</summary>
        internal static void Build(Transform menu)
        {
            if (menu.Find(RootName) != null) return;

            GameObject root = new GameObject(RootName, typeof(RectTransform));
            root.layer = LayerMask.NameToLayer("UI");
            RectTransform rootRect = (RectTransform)root.transform;
            rootRect.SetParent(menu, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootRect.SetSiblingIndex(SiblingIndex);

            try
            {
                // Read-only: the Dev API's label (the game's "Reminder" object). Its colour is the menu's small-text
                // colour, and the update notice is placed under it.
                TMP_Text? apiLabel = menu.Find("Reminder")?.GetComponent<TMP_Text>();
                Color textColor = apiLabel != null ? apiLabel.color : FallbackTextColor;

                TextMeshProUGUI button = CreateButtonText(rootRect, textColor);
                RectTransform arrow = CreateArrow(button.rectTransform);
                TextMeshProUGUI notice = CreateNotice(rootRect, textColor);
                GameObject panel = CreatePanel(rootRect, out TextMeshProUGUI[] linkTexts);

                ModInfoMenu component = root.AddComponent<ModInfoMenu>();
                component.Initialize(button, arrow, panel, notice, linkTexts, apiLabel);
            }
            catch (Exception)
            {
                // A half-built element must not stay in the menu; the exception still reaches the caller's log.
                Destroy(root);
                throw;
            }
        }

        private static TextMeshProUGUI CreateButtonText(RectTransform parent, Color color)
        {
            TextMeshProUGUI text = UIHelpers.CreateText<TextMeshProUGUI>(BaldiFonts.ComicSans12, string.Empty, parent, Vector3.zero);
            text.name = ButtonName;
            RectTransform r = text.rectTransform;
            Place(r, new Vector2(0.5f, 0.5f), FromTopLeft(ButtonCentreFromTopLeft), ButtonSize);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableWordWrapping = false;
            text.color = color;
            text.raycastTarget = true;

            StandardMenuButton button = text.gameObject.ConvertToButton<StandardMenuButton>(true);
            button.underlineOnHigh = true;
            return text;
        }

        private static RectTransform CreateArrow(RectTransform button)
        {
            GameObject arrowObject = new GameObject(ArrowName, typeof(RectTransform));
            arrowObject.layer = button.gameObject.layer;
            RectTransform arrow = (RectTransform)arrowObject.transform;
            arrow.SetParent(button, false);
            // Anchored at the button's pivot, so that anchoredPosition is in the text's own coordinates.
            arrow.anchorMin = button.pivot;
            arrow.anchorMax = button.pivot;
            arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.sizeDelta = ArrowSize;

            GameObject triangleObject = new GameObject("Triangle", typeof(RectTransform));
            triangleObject.layer = button.gameObject.layer;
            RectTransform triangle = (RectTransform)triangleObject.transform;
            triangle.SetParent(arrow, false);
            triangle.anchorMin = Vector2.zero;
            triangle.anchorMax = Vector2.one;
            triangle.sizeDelta = Vector2.zero;
            TriangleGraphic graphic = triangleObject.AddComponent<TriangleGraphic>();
            graphic.color = ArrowColor;
            // The arrow lies inside the button's rect; it must not hide the button from the cursor (the cursor only
            // looks at the topmost graphic).
            graphic.raycastTarget = false;
            return arrow;
        }

        private static TextMeshProUGUI CreateNotice(RectTransform parent, Color color)
        {
            TextMeshProUGUI text = UIHelpers.CreateText<TextMeshProUGUI>(BaldiFonts.ComicSans12, string.Empty, parent, Vector3.zero);
            text.name = NoticeName;
            RectTransform r = text.rectTransform;
            Place(r, new Vector2(0f, 1f), FromTopLeft(NoticeFallbackTopLeft), NoticeSize);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableWordWrapping = true;
            text.color = color;
            text.raycastTarget = true;

            StandardMenuButton button = text.gameObject.ConvertToButton<StandardMenuButton>(true);
            button.underlineOnHigh = true;
            button.OnPress.AddListener(() => Patches.MainMenuPatch.OpenLink(UpdateChecker.GetReleasesPageUrl()));
            text.gameObject.SetActive(false);
            return text;
        }

        private static GameObject CreatePanel(RectTransform parent, out TextMeshProUGUI[] linkTexts)
        {
            GameObject panel = new GameObject(PanelName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.layer = parent.gameObject.layer;
            RectTransform r = (RectTransform)panel.transform;
            r.SetParent(parent, false);
            Place(r, new Vector2(0.5f, 0.5f), FromTopLeft(PanelCentreFromTopLeft),
                new Vector2(PanelWidth, ModInfoTable.Links.Count * RowStep + PanelPadding));
            panel.GetComponent<Image>().color = PanelColor;

            linkTexts = new TextMeshProUGUI[ModInfoTable.Links.Count];
            for (int i = 0; i < ModInfoTable.Links.Count; i++)
            {
                linkTexts[i] = CreateLink(r, ModInfoTable.Links[i], i);
            }

            panel.SetActive(false);
            return panel;
        }

        private static TextMeshProUGUI CreateLink(RectTransform panel, ModInfoLink link, int index)
        {
            TextMeshProUGUI text = UIHelpers.CreateText<TextMeshProUGUI>(BaldiFonts.ComicSans24, string.Empty, panel, Vector3.zero);
            text.name = link.ObjectName;
            RectTransform r = text.rectTransform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 1f);
            r.anchoredPosition = new Vector2(0f, -PanelPadding / 2f - index * RowStep);
            r.sizeDelta = new Vector2(0f, RowHeight);
            text.fontSize = LinkFontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.raycastTarget = true;

            StandardMenuButton button = text.gameObject.ConvertToButton<StandardMenuButton>(true);
            button.underlineOnHigh = true;
            string url = link.Url;
            button.OnPress.AddListener(() => OnLinkPressed(panel, url));
            return text;
        }

        private static void OnLinkPressed(RectTransform panel, string url)
        {
            // Close the list first: a link click always closes it, even if opening the page fails.
            ModInfoMenu? owner = panel.GetComponentInParent<ModInfoMenu>();
            if (owner != null) owner.SetLinksOpen(false);
            Patches.MainMenuPatch.OpenLink(url);
        }

        private void Initialize(TextMeshProUGUI button, RectTransform arrow, GameObject panel, TextMeshProUGUI notice,
            TextMeshProUGUI[] linkTexts, TMP_Text? apiLabel)
        {
            _button = button;
            _arrow = arrow;
            _panel = panel;
            _notice = notice;
            _linkTexts = linkTexts;
            _apiLabel = apiLabel;
            _button.GetComponent<StandardMenuButton>().OnPress.AddListener(ToggleLinks);
            UpdateChecker.Finished += OnUpdateCheckFinished;
            _initialized = true;
            // OnEnable already ran (the object was active) before the fields were set: do its work now.
            OnShown();
        }

        // ----- life cycle -----

        private void OnEnable()
        {
            if (_initialized) OnShown();
        }

        private void OnDestroy()
        {
            UpdateChecker.Finished -= OnUpdateCheckFinished;
        }

        /// <summary>The menu is shown (scene start or return from another menu screen).</summary>
        private void OnShown()
        {
            RefreshTexts();
            SetLinksOpen(false);
            // Also when the notice is already up (shown while the menu was hidden): this is where it gets its place.
            if (UpdateChecker.IsUpdateAvailable || _notice.gameObject.activeSelf) ShowUpdateNotice();
            if (TPPlugin.Instance != null)
            {
                UpdateChecker.StartOnce(TPPlugin.Instance);
            }
            else if (!_noHostWarned)
            {
                _noHostWarned = true;
                API.Logger.Warning("Main menu: the plugin object is missing, so the update check cannot start.");
            }
        }

        private void OnUpdateCheckFinished()
        {
            if (this != null && UpdateChecker.IsUpdateAvailable) ShowUpdateNotice();
        }

        // ----- behaviour -----

        public void ToggleLinks()
        {
            SetLinksOpen(!LinksOpen);
        }

        public void SetLinksOpen(bool open)
        {
            _panel.SetActive(open);
            _arrow.localRotation = Quaternion.Euler(0f, 0f, open ? ArrowOpenRotation : 0f);
        }

        /// <summary>Shows the update notice (called when the check found a newer release; a tour may call it to
        /// look at the notice without a network answer).</summary>
        public void ShowUpdateNotice()
        {
            _notice.text = Text(ModInfoTable.UpdateKey, ModInfoTable.UpdateFallback);
            // Placed for good only once the place is known; while the menu is hidden (the player went on to Play,
            // Options or About before GitHub answered) the label cannot be measured, and the next OnShown retries.
            if (!_noticePlaced) _noticePlaced = PlaceNotice();

            _notice.gameObject.SetActive(true);
        }

        private void RefreshTexts()
        {
            string template = Text(ModInfoTable.ButtonKey, ModInfoTable.ButtonFallback);
            string buttonText = ModInfoTable.FormatButton(template, RussifierTemp.ModVersion, out string error);
            if (error.Length > 0 && !_formatWarned)
            {
                API.Logger.Warning("Main menu: " + error + "; shown unformatted.");
                _formatWarned = true;
            }

            _button.text = buttonText;
            for (int i = 0; i < _linkTexts.Length; i++)
            {
                ModInfoLink link = ModInfoTable.Links[i];
                _linkTexts[i].text = Text(link.Key, link.FallbackText);
            }

            if (_notice.gameObject.activeSelf) _notice.text = Text(ModInfoTable.UpdateKey, ModInfoTable.UpdateFallback);

            // The arrow follows the end of the text. Placed only when the text changed, never every frame.
            if (buttonText != _placedButtonText)
            {
                PlaceArrow();
                _placedButtonText = buttonText;
            }
        }

        private void PlaceArrow()
        {
            _button.ForceMeshUpdate();
            TMP_TextInfo info = _button.textInfo;
            float x = info.characterCount > 0 ? info.characterInfo[info.characterCount - 1].topRight.x : 0f;
            _arrow.anchoredPosition = new Vector2(x + ArrowGap, ArrowRaise);
        }

        /// <summary>Puts the notice just under the Dev API label: below both its text and its rect (the label is a
        /// button, and the cursor only sees the topmost graphic, so the two must not overlap).
        /// Returns true when the place is final: placed under a measurable label, or the fallback place because there
        /// is no visible label to avoid (none, switched off by itself, or empty). Returns false when the label exists
        /// but cannot be measured now because the menu itself is hidden: the caller must try again when it is shown.</summary>
        private bool PlaceNotice()
        {
            switch (ModInfoTable.NoticePlacementFor(_apiLabel != null, _apiLabel != null && _apiLabel.gameObject.activeSelf,
                        _apiLabel != null && _apiLabel.gameObject.activeInHierarchy, _apiLabel != null ? _apiLabel.text : null))
            {
                case NoticePlacement.Fallback:
                    return true; // keeps the fallback place set when it was built; nothing visible to overlap
                case NoticePlacement.Retry:
                    return false;
            }

            TMP_Text label = _apiLabel!;

            label.ForceMeshUpdate();
            Bounds bounds = label.textBounds;
            Rect labelRect = label.rectTransform.rect;
            float left = Mathf.Min(bounds.min.x, labelRect.xMin);
            float bottom = Mathf.Min(bounds.min.y, labelRect.yMin);
            Vector3 world = label.rectTransform.TransformPoint(new Vector3(left, bottom, 0f));

            RectTransform root = (RectTransform)transform;
            Vector3 local = root.InverseTransformPoint(world);
            // The notice is anchored at the container's centre, which is the container's local origin.
            _notice.rectTransform.anchoredPosition = new Vector2(local.x, local.y - NoticeGapBelowLabel);
            return true;
        }

        /// <summary>A point given from the top-left corner of the 4:3 area (y down is negative) as an offset from the
        /// canvas centre.</summary>
        private static Vector2 FromTopLeft(Vector2 fromTopLeft)
        {
            return new Vector2(fromTopLeft.x - HalfMenu.x, fromTopLeft.y + HalfMenu.y);
        }

        private static void Place(RectTransform r, Vector2 pivot, Vector2 fromCentre, Vector2 size)
        {
            r.anchorMin = new Vector2(0.5f, 0.5f);
            r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = pivot;
            r.sizeDelta = size;
            r.anchoredPosition = fromCentre;
        }

        private static string Text(string key, string fallback)
        {
            LocalizationManager? manager = Singleton<LocalizationManager>.Instance;
            string localized = manager != null ? manager.GetLocalizedText(key) : key;
            return ModInfoTable.TextOrFallback(key, localized, fallback);
        }
    }
}
