using TMPro;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// A named list of <see cref="BindingEntry"/> items for one screen (one root object). The tables themselves live in
    /// <c>Tables\</c>, one file per screen group (owner's decision 1: tables that describe the game are code).
    /// </summary>
    internal sealed class BindingTable
    {
        public BindingTable(string name, params BindingEntry[] entries)
        {
            Name = name;
            Entries = entries;
        }

        /// <summary>Short name used in log messages ("options", "elevator", ...).</summary>
        public string Name { get; }

        /// <summary>Applied in this order. Each entry is independent of the others.</summary>
        public BindingEntry[] Entries { get; }

        /// <summary>
        /// When set, a keyed text whose localizer has not woken yet is also written at bind time, so the inactive object
        /// already holds its translation (as the screen did in 1.5.5). The localizer still translates again in its Start.
        /// Off by default: then a sleeping text keeps the prefab's text until its object is first shown, like the game's
        /// own texts.
        /// </summary>
        public bool TranslateAtBind { get; set; }
    }

    /// <summary>
    /// A table whose root is a root object of a scene, found by name when the scene is loaded
    /// (<see cref="BindingService.ApplyToScene"/>).
    /// </summary>
    internal sealed class SceneRootBinding
    {
        public SceneRootBinding(string rootName, BindingTable table)
        {
            RootName = rootName;
            Table = table;
        }

        public string RootName { get; }
        public BindingTable Table { get; }
    }

    /// <summary>
    /// One object under a table's root: an optional localization key for its text and optional layout values.
    /// Only the values that are set are applied. Rect values are applied in the order anchoredPosition, sizeDelta,
    /// offsetMin, offsetMax (offsetMin/offsetMax are computed from the first two, so the order matters).
    /// </summary>
    internal sealed class BindingEntry
    {
        public BindingEntry(string path)
        {
            Path = path;
        }

        /// <summary>Path relative to the root, as for <see cref="Transform.Find(string)"/> (inactive objects are found).
        /// An empty path is the root itself.</summary>
        public string Path { get; }

        /// <summary>Localization key of the object's text. The game's own <c>TextLocalizer</c> is attached (or re-keyed)
        /// so that the game translates the text itself, at the moment it translates every other text.</summary>
        public string? Key { get; set; }

        /// <summary>Values for {0}, {1}... of the key's text. A formatted text cannot be left to the game's
        /// TextLocalizer (it would write the unformatted text), so it is written once, directly, at bind time.</summary>
        public object[]? FormatArgs { get; set; }

        public Vector2? AnchoredPosition { get; set; }

        /// <summary>
        /// A relative move of anchoredPosition, applied only when the object is at <see cref="KnownAnchoredPosition"/>
        /// (the game's own value; <see cref="LayoutShift"/>). At any other position nothing is moved and one warning
        /// with the found value is logged. Both must be set; not combined with <see cref="AnchoredPosition"/>.
        /// </summary>
        public Vector2? AnchoredShift { get; set; }
        public Vector2? KnownAnchoredPosition { get; set; }

        public Vector2? SizeDelta { get; set; }
        public Vector2? OffsetMin { get; set; }
        public Vector2? OffsetMax { get; set; }

        public float? FontSize { get; set; }
        public TextAlignmentOptions? Alignment { get; set; }
        public bool? WordWrapping { get; set; }

        /// <summary>TextMeshPro line spacing, set to this fixed value (never added to the current one), so applying the
        /// table again leaves it unchanged.</summary>
        public float? LineSpacing { get; set; }

        /// <summary>When both are set, the text auto-sizes between these font sizes (for texts the game writes from code
        /// whose Russian form may be longer than the box).</summary>
        public float? AutoSizeMin { get; set; }
        public float? AutoSizeMax { get; set; }

        public bool HasAutoSize => AutoSizeMin.HasValue && AutoSizeMax.HasValue;
        public bool HasRect => AnchoredPosition.HasValue || AnchoredShift.HasValue || KnownAnchoredPosition.HasValue
                               || SizeDelta.HasValue || OffsetMin.HasValue || OffsetMax.HasValue;
        public bool HasText => Key != null || FontSize.HasValue || Alignment.HasValue || WordWrapping.HasValue || LineSpacing.HasValue
                               || AutoSizeMin.HasValue || AutoSizeMax.HasValue;
    }
}
