using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using TWGSRussifier.API;
using UnityEngine;
using UnityEngine.UI;
using GameInputManager = global::InputManager;
using RwControlMapper = Rewired.UI.ControlMapper.ControlMapper;
using RwLanguageData = Rewired.UI.ControlMapper.LanguageData;
using RwThemeSettings = Rewired.UI.ControlMapper.ThemeSettings;

namespace TWGSRussifier.Patches
{
    /// <summary>
    /// Russian input names and the Rewired control mapper (design-controls.md, owner's decisions "Controls menu").
    ///
    /// These patches are applied by <see cref="Apply"/>, one target at a time, and not by Harmony.PatchAll: the classes carry
    /// no [HarmonyPatch] attribute. A target that is missing or fails (another game build, another Rewired) is logged as one
    /// error and that part stays English; the rest of the mod is not affected.
    ///
    /// No member of Rewired_Core.dll is used at compile time (the mod does not reference it). Rewired types are reached by
    /// name through reflection, and the LanguageData overloads that take Rewired types are selected by name.
    ///
    /// Targets (checked against decomp-0147):
    /// - InputManager.GetInputButtonName(string actionSet, bool showAll, params string[] ids), instance, public
    ///   (InputManager.cs:319); the 3-argument overload (:314) only calls it. Callers: Jumprope.Start (:87, a sentence),
    ///   TextTextureGenerator.LoadPosterData (:94-104, posters, after a colon), WarningScreen.Start (Steam Input only).
    /// - Jumprope.Start(), private (Jumprope.cs:70): accusative scope + hint layout.
    /// - TextTextureGenerator.LoadPosterData(PosterObject), public (TextTextureGenerator.cs:76): poster-list scope, so a
    ///   multi-word name in a list of several names is not broken across lines (InputNames.KeepPosterListNamesWhole).
    /// - Rewired.UI.ControlMapper.LanguageData: string getters (LanguageData.cs:258-352), message templates (:385-442),
    ///   GetElementIdentifierName x3 and ModifierKeyFlagsToString (:458-505, :559), GetActionName x2 (:507-542),
    ///   GetMapCategoryName / GetActionCategoryName (:544-552). All public overrides, instance.
    /// - Rewired.UI.ControlMapper.ControlMapper.PollKeyboardForAssignment(out .., out .., out .., out string label), private
    ///   (ControlMapper.cs:5880), and Initialize(), private (:3565; prefix and postfix: the layout of MapperLayout).
    /// - Rewired.UI.ControlMapper.ThemeSettings.Apply(string, TMP_Text), private (ThemeSettings.cs:836): line spacing of
    ///   the grid texts after the theme has set it (MapperLayout).
    /// Not patched: the glyph text path (Rewired.Glyphs) - stage-0 probe P11 found no glyph component on the grid field
    /// and calibration axis-button prefabs, so it is never used in 0.14.7.
    /// </summary>
    internal static class InputNamePatches
    {
        /// <summary>
        /// OWNER CHOICE (question P5 in prep-controls-report.md). The game's GetInputButtonName throws a
        /// NullReferenceException (InputManager.cs:410) when showAll is false and the action has no binding at all
        /// (stage-0 probe P5: 9 actions in the default maps; Interact if the player removes all its bindings, which
        /// then breaks the jump-rope minigame in the game itself). false: the game's behaviour is kept (the exception
        /// propagates). true: the call returns <c>TWGS_Input_Unbound</c> and one warning is logged.
        /// </summary>
        internal static readonly bool GuardUnboundAction = false;

        internal const string UnboundKey = "TWGS_Input_Unbound";
        internal const string LabelKeyPrefix = "TWGS_Rewired_";
        internal const string ActionKeyPrefix = "TWGS_RewiredAction:";
        internal const string ActionCategoryKeyPrefix = "TWGS_RewiredActionCategory:";
        internal const string MapCategoryKeyPrefix = "TWGS_RewiredMapCategory:";

        private static readonly string[] MessageMethods =
        {
            "GetControllerAssignmentConflictWindowMessage", "GetJoystickElementAssignmentPollingWindowMessage",
            "GetJoystickElementAssignmentPollingWindowMessage_FullAxisFieldOnly", "GetKeyboardElementAssignmentPollingWindowMessage",
            "GetMouseElementAssignmentPollingWindowMessage", "GetMouseElementAssignmentPollingWindowMessage_FullAxisFieldOnly",
            "GetElementAlreadyInUseBlocked", "GetElementAlreadyInUseCanReplace", "GetMouseAssignmentConflictWindowMessage",
            "GetCalibrateAxisStep1WindowMessage", "GetCalibrateAxisStep2WindowMessage",
        };

        private static int _applied;
        private static int _failed;

        /// <summary>Applies every input patch. Call once after the main PatchAll, in Russian mode only.</summary>
        internal static void Apply(Harmony harmony)
        {
            InputNames.SetLookup(GameText.TryGet);
            _applied = 0;
            _failed = 0;

            Patch(harmony, "InputManager.GetInputButtonName",
                AccessTools.DeclaredMethod(typeof(GameInputManager), "GetInputButtonName", new[] { typeof(string), typeof(bool), typeof(string[]) }),
                postfix: nameof(ButtonNamePostfix), finalizer: GuardUnboundAction ? nameof(ButtonNameFinalizer) : null);

            Patch(harmony, "Jumprope.Start", AccessTools.DeclaredMethod(typeof(Jumprope), "Start", Type.EmptyTypes),
                prefix: nameof(JumpropeStartPrefix), postfix: nameof(JumpropeStartPostfix), finalizer: nameof(JumpropeStartFinalizer));

            Patch(harmony, "TextTextureGenerator.LoadPosterData",
                AccessTools.DeclaredMethod(typeof(TextTextureGenerator), "LoadPosterData", new[] { typeof(PosterObject) }),
                prefix: nameof(PosterDataPrefix), finalizer: nameof(PosterDataFinalizer));

            Type languageType = typeof(RwLanguageData);
            foreach (MethodInfo getter in AccessTools.GetDeclaredMethods(languageType))
            {
                if (getter.Name.StartsWith("get_", StringComparison.Ordinal) && getter.ReturnType == typeof(string) && getter.GetParameters().Length == 0)
                {
                    LabelKeys[getter.Name] = LabelKeyPrefix + getter.Name.Substring(4);
                    Patch(harmony, "LanguageData." + getter.Name, getter, postfix: nameof(LabelPostfix));
                }
            }

            foreach (string name in MessageMethods)
            {
                MethodInfo? method = AccessTools.DeclaredMethod(languageType, name);
                MessageKeys[name] = LabelKeyPrefix + name.Substring(3);
                Patch(harmony, "LanguageData." + name, method, postfix: nameof(MessagePostfix));
            }

            PatchAllNamed(harmony, languageType, "GetElementIdentifierName", 3, nameof(ElementNamePostfix));
            PatchAllNamed(harmony, languageType, "ModifierKeyFlagsToString", 1, nameof(ElementNamePostfix));
            PatchAllNamed(harmony, languageType, "GetActionName", 2, nameof(ActionNamePostfix));
            Patch(harmony, "LanguageData.GetMapCategoryName", AccessTools.DeclaredMethod(languageType, "GetMapCategoryName", new[] { typeof(int) }),
                postfix: nameof(MapCategoryPostfix));
            Patch(harmony, "LanguageData.GetActionCategoryName", AccessTools.DeclaredMethod(languageType, "GetActionCategoryName", new[] { typeof(int) }),
                postfix: nameof(ActionCategoryPostfix));

            Patch(harmony, "ControlMapper.PollKeyboardForAssignment", AccessTools.DeclaredMethod(typeof(RwControlMapper), "PollKeyboardForAssignment"),
                postfix: nameof(PollingLabelPostfix));
            Patch(harmony, "ControlMapper.Initialize", AccessTools.DeclaredMethod(typeof(RwControlMapper), "Initialize", Type.EmptyTypes),
                prefix: nameof(MapperInitializePrefix), postfix: nameof(MapperInitializePostfix));
            Patch(harmony, "ThemeSettings.Apply(string, TMP_Text)",
                AccessTools.DeclaredMethod(typeof(RwThemeSettings), "Apply", new[] { typeof(string), typeof(TMP_Text) }),
                postfix: nameof(ThemeTextPostfix));

            if (_failed > 0)
                API.Logger.Error($"Input names: {_failed} of {_applied + _failed} patches could not be applied (see the errors above); those texts stay English.");
            else
                API.Logger.Info($"Input names: {_applied} patches applied.");
        }

        private static void PatchAllNamed(Harmony harmony, Type type, string name, int expected, string postfix)
        {
            int found = 0;
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (method.Name != name || method.ReturnType != typeof(string)) continue;
                found++;
                Patch(harmony, type.Name + "." + name + "(" + method.GetParameters().Length + " args)", method, postfix: postfix);
            }

            if (found != expected)
                API.Logger.Warning($"Input names: {type.FullName}.{name} has {found} overloads, expected {expected}; check the game version.");
        }

        private static void Patch(Harmony harmony, string what, MethodBase? original, string? prefix = null, string? postfix = null, string? finalizer = null)
        {
            if (original == null)
            {
                _failed++;
                API.Logger.Error($"Input names: {what} was not found; that text stays as the game shows it.");
                return;
            }

            try
            {
                harmony.Patch(original,
                    prefix: prefix == null ? null : new HarmonyMethod(typeof(InputNamePatches), prefix),
                    postfix: postfix == null ? null : new HarmonyMethod(typeof(InputNamePatches), postfix),
                    finalizer: finalizer == null ? null : new HarmonyMethod(typeof(InputNamePatches), finalizer));
                _applied++;
            }
            catch (Exception e)
            {
                _failed++;
                API.Logger.Error($"Input names: the patch on {what} could not be applied; that text stays as the game shows it.", e);
            }
        }

        // ----- InputManager.GetInputButtonName -----

        private static void ButtonNamePostfix(ref string __result)
        {
            __result = InputNames.TranslateList(__result)!;
        }

        private static bool _unboundWarned;

        private static Exception? ButtonNameFinalizer(Exception? __exception, string[] ids, ref string __result)
        {
            if (!(__exception is NullReferenceException)) return __exception;
            if (!_unboundWarned)
            {
                _unboundWarned = true;
                API.Logger.Warning($"InputManager.GetInputButtonName failed for '{(ids != null && ids.Length > 0 ? ids[0] : "?")}' " +
                                   $"(no binding: {__exception.Message}); showing {UnboundKey} instead. Further cases are not logged.");
            }
            __result = GameText.TryGet(UnboundKey, out string text) ? text : string.Empty;
            return null;
        }

        // ----- TextTextureGenerator.LoadPosterData: poster lists keep multi-word names on one line -----

        private static void PosterDataPrefix()
        {
            InputNames.BeginPosterList();
        }

        // Runs on success and on an exception (rethrown unchanged), so the scope never leaks into a later call.
        private static void PosterDataFinalizer()
        {
            InputNames.EndPosterList();
        }

        // ----- Jumprope.Start: the only GetInputButtonName call inside a "press {0}" sentence -----

        // Resolved lazily in the postfix, not in the static initializer: a renamed game field must not throw a
        // TypeInitializationException out of Apply (it would abort the plugin's Awake). A missing field only switches
        // the hint fit off, with one error line.
        private static AccessTools.FieldRef<Jumprope, TMP_Text>? _instructionsTmp;
        private static AccessTools.FieldRef<Jumprope, Canvas>? _textCanvas;
        private static AccessTools.FieldRef<Jumprope, UnityEngine.UI.CanvasScaler>? _textScaler;
        private static bool _jumpropeFieldsResolved;

        private static bool ResolveJumpropeFields()
        {
            if (_jumpropeFieldsResolved) return _instructionsTmp != null && _textCanvas != null;
            _jumpropeFieldsResolved = true;
            try
            {
                _instructionsTmp = AccessTools.FieldRefAccess<Jumprope, TMP_Text>("instructionsTmp");
                _textCanvas = AccessTools.FieldRefAccess<Jumprope, Canvas>("textCanvas");
                _textScaler = AccessTools.FieldRefAccess<Jumprope, UnityEngine.UI.CanvasScaler>("textScaler");
                return true;
            }
            catch (Exception e)
            {
                _instructionsTmp = null;
                _textCanvas = null;
                _textScaler = null;
                API.Logger.Error("Input names: Jumprope.instructionsTmp or textCanvas was not found; the jump-rope hint keeps the game's layout.", e);
                return false;
            }
        }

        private static void JumpropeStartPrefix()
        {
            InputNames.BeginAccusative();
        }

        // A void finalizer without __exception runs on success and on an exception, and rethrows the exception unchanged.
        private static void JumpropeStartFinalizer()
        {
            InputNames.EndAccusative();
        }

        /// <summary>Fits the hint after Start has written it (stage-0 P8: 460x64 box, a third line overflows).</summary>
        private static void JumpropeStartPostfix(Jumprope __instance)
        {
            if (JumpropeHintLayout.Current == JumpropeHintLayout.Policy.Keep || !ResolveJumpropeFields()) return;
            TMP_Text tmp = _instructionsTmp!(__instance);
            if (tmp == null) return;

            RectTransform box = tmp.rectTransform;
            float boxWidth = box.rect.width;
            float lineWidth = tmp.GetPreferredValues(tmp.text).x;
            if (lineWidth <= boxWidth) return;

            float canvasWidth = HintCanvasWidth(__instance);

            JumpropeHintLayout.Result fit = JumpropeHintLayout.Decide(JumpropeHintLayout.Current, lineWidth, boxWidth, canvasWidth);
            if (fit.Width > boxWidth) box.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fit.Width);
            if (fit.Shrink)
            {
                tmp.fontSizeMax = tmp.fontSize;
                tmp.fontSizeMin = Math.Min(JumpropeHintLayout.MinFontSize, tmp.fontSize);
                tmp.enableAutoSizing = true;
            }

            API.Logger.Info($"Jump-rope hint: line {lineWidth:0.#} px, box {boxWidth:0.#} -> {fit.Width:0.#} px, canvas {canvasWidth:0.#} px, " +
                            $"auto size {(fit.Shrink ? "on" : "off")}.");
        }

        /// <summary>
        /// The hint canvas's width in canvas units: the pixel width of the camera it is drawn with divided by the scale
        /// factor Jumprope.Start gave its CanvasScaler (resolutionY / 360, ConstantPixelSize), so it does not depend on
        /// whether the scaler has already been applied to the canvas rect. Falls back to the canvas rect (after
        /// Canvas.ForceUpdateCanvases) when there is no camera or no positive factor. Both give 640 (16:9, 2560x1440,
        /// factor 4) and 480 (4:3, 1920x1440, factor 4) in the step-9a runs; 0 when nothing can be measured.
        /// </summary>
        private static float HintCanvasWidth(Jumprope rope)
        {
            Canvas canvas = _textCanvas!(rope);
            if (canvas == null) return 0f;
            UnityEngine.UI.CanvasScaler? scaler = _textScaler != null ? _textScaler(rope) : null;
            Camera camera = canvas.worldCamera;
            if (scaler != null && scaler.scaleFactor > 0f && camera != null && camera.pixelWidth > 0)
            {
                return camera.pixelWidth / scaler.scaleFactor;
            }

            if (canvas.transform is RectTransform canvasRect)
            {
                Canvas.ForceUpdateCanvases();
                return canvasRect.rect.width;
            }

            return 0f;
        }

        // ----- Rewired control mapper: LanguageData -----

        private static readonly Dictionary<string, string> LabelKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> MessageKeys = new Dictionary<string, string>(StringComparer.Ordinal);

        private static void LabelPostfix(MethodBase __originalMethod, ref string __result)
        {
            if (LabelKeys.TryGetValue(__originalMethod.Name, out string key) && GameText.TryGet(key, out string text)) __result = text;
        }

        /// <summary>
        /// Message templates: the Russian template is formatted with the method's string arguments in order
        /// (LanguageData.cs:385-442 pass exactly those to string.Format). A template may leave an argument out.
        /// </summary>
        private static void MessagePostfix(MethodBase __originalMethod, object[] __args, ref string __result)
        {
            if (!MessageKeys.TryGetValue(__originalMethod.Name, out string key)) return;
            if (__originalMethod.Name == "GetElementAlreadyInUseCanReplace" && __args.Length > 1 && __args[1] is bool allow && allow)
                key += "_ConflictAllowed";                                         // LanguageData.cs:420-427
            if (!GameText.TryGet(key, out string template)) return;

            var values = new List<object?>();
            foreach (object? arg in __args)
            {
                if (arg is string s) values.Add(s);
            }

            try
            {
                __result = string.Format(template, values.ToArray());
            }
            catch (FormatException e)
            {
                API.Logger.Error($"Input names: the text of {key} is not a valid template ({e.Message}); the English message is shown.");
            }
        }

        /// <summary>Binding cells, the conflict dialog, calibration axis names and modifier words. Nominative.</summary>
        private static void ElementNamePostfix(ref string __result)
        {
            __result = InputNames.TranslateCombo(__result, false)!;
        }

        /// <summary>Action rows and window titles, by the action's Rewired name (InputManager.cs:543-580), not its English text.</summary>
        private static void ActionNamePostfix(object[] __args, ref string __result)
        {
            if (__args.Length == 0 || !(__args[0] is int actionId)) return;
            string? name = RewiredNames.ActionName(actionId);
            if (name == null) return;

            string suffix = string.Empty;
            if (__args.Length > 1 && __args[1] != null)
            {
                string range = __args[1].ToString();                              // Rewired.AxisRange: Full, Positive, Negative
                if (range == "Positive") suffix = ":+";
                else if (range == "Negative") suffix = ":-";
            }

            if (GameText.TryGet(ActionKeyPrefix + name + suffix, out string text)) __result = text;
        }

        private static void MapCategoryPostfix(object[] __args, ref string __result)
        {
            if (__args.Length == 0 || !(__args[0] is int id)) return;
            string? name = RewiredNames.MapCategoryName(id);
            if (name != null && GameText.TryGet(MapCategoryKeyPrefix + name, out string text)) __result = text;
        }

        private static void ActionCategoryPostfix(object[] __args, ref string __result)
        {
            if (__args.Length == 0 || !(__args[0] is int id)) return;
            string? name = RewiredNames.ActionCategoryName(id);
            if (name != null && GameText.TryGet(ActionCategoryKeyPrefix + name, out string text)) __result = text;
        }

        /// <summary>
        /// The live label of the "press a key" window while a modifier is held (ControlMapper.cs:5939, Rewired's static
        /// Keyboard.GetKeyName, not through LanguageData). Runs every frame while that window is open; the label is
        /// usually empty and then returns at once.
        /// </summary>
        private static void PollingLabelPostfix(ref string label)
        {
            if (!string.IsNullOrEmpty(label)) label = InputNames.TranslateCombo(label, false)!;
        }

        /// <summary>The label patches need the asset to be LanguageData (stage-0 P2: LanguageData "DefaultEnglish").</summary>
        private static void MapperInitializePostfix(RwControlMapper __instance)
        {
            object language = __instance.language;
            if (language != null && language.GetType() != typeof(RwLanguageData))
                API.Logger.Error($"Input names: the control mapper uses {language.GetType().FullName}, not LanguageData; its labels stay English.");
            ApplyGridTextLayout(__instance);
        }

        // ----- Rewired control mapper: layout for the longer Russian names (MapperLayout) -----

        // Resolved lazily (see ResolveJumpropeFields): a renamed field only leaves the game's layout, with one error line.
        private static AccessTools.FieldRef<RwControlMapper, int>? _rowHeight;
        private static AccessTools.FieldRef<RwControlMapper, bool>? _mapperInitialized;
        private static bool _layoutFieldsResolved;
        private static bool _rowHeightWarned;
        private static readonly MapperGridBuilds GridBuilds = new MapperGridBuilds();

        private static bool ResolveLayoutFields()
        {
            if (_layoutFieldsResolved) return _rowHeight != null && _mapperInitialized != null;
            _layoutFieldsResolved = true;
            try
            {
                _rowHeight = AccessTools.FieldRefAccess<RwControlMapper, int>("_inputRowHeight");
                _mapperInitialized = AccessTools.FieldRefAccess<RwControlMapper, bool>("initialized");
                return true;
            }
            catch (Exception e)
            {
                _rowHeight = null;
                _mapperInitialized = null;
                API.Logger.Error("Input names: ControlMapper._inputRowHeight or initialized was not found; the control mapper keeps the game's layout.", e);
                return false;
            }
        }

        /// <summary>
        /// Before the mapper builds its grid (ControlMapper.Initialize: Draw, CreateInputGrid, ControlMapper.cs:3655-3656),
        /// sets the row height for the longer Russian names. Runs on every Initialize call; does nothing once the mapper is
        /// initialized (Initialize then returns at once) or when the row height is not the game's known value. A mapper
        /// that is not initialized builds a new grid (its first one, or again after Reset/ClearCompletely, with the row
        /// height already set), so the postfix lays that grid out again.
        /// </summary>
        private static void MapperInitializePrefix(RwControlMapper __instance)
        {
            if (!ResolveLayoutFields() || _mapperInitialized!(__instance)) return;
            GridBuilds.GridBuildStarting(__instance.GetInstanceID());
            ref int row = ref _rowHeight!(__instance);
            int wanted = MapperLayout.RowHeightFor(row);
            if (wanted != row)
            {
                row = wanted;
                return;
            }

            if (row != MapperLayout.RowHeight && !_rowHeightWarned)
            {
                _rowHeightWarned = true;
                API.Logger.Warning($"Input names: the control mapper's row height is {row}, not the game's {MapperLayout.GameRowHeight}; " +
                                   "its layout is left as it is (long names may wrap in a smaller font).");
            }
        }

        // Grids laid out for Russian texts (References.inputGridInnerGroup of each initialized mapper). The theme postfix
        // only changes texts under one of them. Destroyed grids (scene unloaded) compare equal to null and are dropped.
        private static readonly List<Transform> LaidOutGrids = new List<Transform>();

        /// <summary>
        /// Once per grid build, after the mapper has built its grid (ControlMapper.cs:3655-3656, 4796-5133): grid cell texts
        /// centred on their ink with a bottom margin, the line spacing of every grid text (the theme sets it again later,
        /// see <see cref="ThemeTextPostfix"/>), and the controller buttons' cell width and text margins. Not per frame: the
        /// grid is built only by Initialize (again after Reset), Redraw only sets the texts. On a rebuild the old columns
        /// are destroyed only at the end of the frame, so they are still counted (and set again) here.
        /// </summary>
        private static void ApplyGridTextLayout(RwControlMapper mapper)
        {
            if (!ResolveLayoutFields() || !_mapperInitialized!(mapper) || _rowHeight!(mapper) != MapperLayout.RowHeight) return;
            if (!GridBuilds.TryClaim(mapper.GetInstanceID())) return;

            Transform? grid;
            Button? assign;
            try
            {
                object? references = Traverse.Create(mapper).Field("references").GetValue();
                grid = references == null ? null : Traverse.Create(references).Property("inputGridInnerGroup").GetValue<Transform>();
                assign = references == null ? null : Traverse.Create(references).Property("assignControllerButton").GetValue<Button>();
            }
            catch (Exception e)
            {
                API.Logger.Error("Input names: the control mapper's input grid was not found; its texts keep the game's layout.", e);
                return;
            }

            if (grid == null)
            {
                API.Logger.Error("Input names: the control mapper's input grid was not found; its texts keep the game's layout.");
                return;
            }

            LaidOutGrids.RemoveAll(g => g == null);
            if (!LaidOutGrids.Contains(grid)) LaidOutGrids.Add(grid);
            int cells = 0, labels = 0;
            foreach (TMP_Text text in grid.GetComponentsInChildren<TMP_Text>(true))
            {
                text.lineSpacing = MapperLayout.LineSpacing;
                if (OnSelectable(text.transform, grid))
                {
                    // A grid cell (InputGridFieldButton): centred on its ink, a little above the middle of its rect.
                    text.alignment = TextAlignmentOptions.Midline;
                    Vector4 margin = text.margin;
                    margin.w = MapperLayout.CellBottomMargin;
                    text.margin = margin;
                    cells++;
                }
                else
                {
                    // An action or category label (CreateInputActionLabels, ControlMapper.cs:4881-5000): its text is set
                    // once, when the grid is built.
                    string? kept = MapperLayout.KeepHyphenatedWordsWhole(text.text);
                    if (kept != text.text) text.text = kept;
                    labels++;
                }
            }

            string buttons = LayOutControllerButtons(assign);
            API.Logger.Info($"Control mapper: rows {MapperLayout.GameRowHeight} -> {MapperLayout.RowHeight} units, line spacing " +
                            $"{MapperLayout.LineSpacing:0.#}, {cells} cells centred, {labels} labels; {buttons}.");
        }

        /// <summary>
        /// Whether a grid text sits on a Selectable (a grid cell button) between it and the grid. Walks the parents itself:
        /// the grid is hidden when it is built (InputGrid.HideAll), and GetComponentInParent skips inactive objects.
        /// </summary>
        private static bool OnSelectable(Transform text, Transform grid)
        {
            for (Transform p = text.parent; p != null && p != grid; p = p.parent)
            {
                if (p.GetComponent<Selectable>() != null) return true;
            }

            return false;
        }

        /// <summary>The controller buttons' grid (Remove, Calibrate, Assign Controller): wider cells, text side margins.</summary>
        private static string LayOutControllerButtons(Button? assign)
        {
            GridLayoutGroup? layout = assign != null && assign.transform.parent != null ? assign.transform.parent.GetComponent<GridLayoutGroup>() : null;
            if (layout == null)
            {
                API.Logger.Error("Input names: the control mapper's controller button grid was not found; \"Assign Controller\" keeps the game's width.");
                return "controller buttons unchanged";
            }

            Vector2 cell = layout.cellSize;
            float width = MapperLayout.ButtonCellWidthFor(cell.x);
            bool rebuilt = MapperLayout.IsLaidOutButtonCellWidth(cell.x);
            if (width == cell.x && !rebuilt)
            {
                API.Logger.Warning($"Input names: the control mapper's controller buttons are {cell.x:0.#} units wide, not the game's " +
                                   $"{MapperLayout.GameButtonCellWidth:0}; they keep their layout.");
                return "controller buttons unchanged";
            }

            layout.cellSize = new Vector2(width, cell.y);
            foreach (TMP_Text text in layout.GetComponentsInChildren<TMP_Text>(true))
            {
                Vector4 margin = text.margin;
                margin.x = MapperLayout.ButtonTextMargin;
                margin.z = MapperLayout.ButtonTextMargin;
                text.margin = margin;
            }

            return rebuilt ? $"controller buttons already {width:0} units" : $"controller buttons {cell.x:0} -> {width:0} units";
        }

        /// <summary>
        /// ThemeSettings.Apply(string, TMP_Text), private (ThemeSettings.cs:836): the mapper's theme sets every themed
        /// text's line spacing (to 1) when the element starts (ThemedElement.Start), after the grid was built. For a text
        /// of a grid laid out for Russian texts the line spacing is set to <see cref="MapperLayout.LineSpacing"/> again.
        /// Runs once per themed text when it starts (and when the theme is applied again), not per frame.
        /// </summary>
        private static void ThemeTextPostfix(TMP_Text item)
        {
            if (item == null || LaidOutGrids.Count == 0) return;
            Transform t = item.transform;
            foreach (Transform grid in LaidOutGrids)
            {
                if (grid != null && t.IsChildOf(grid))
                {
                    item.lineSpacing = MapperLayout.LineSpacing;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Rewired action and category names by id, through reflection (the mod has no compile-time reference to
    /// Rewired_Core). Same calls as LanguageData.cs:509-552: ReInput.mapping.GetAction(int) / GetMapCategory(int) /
    /// GetActionCategory(int), then the public "name". A failure is logged once and returns null (English stays).
    /// </summary>
    internal static class RewiredNames
    {
        private static bool _resolved;
        private static bool _failedLogged;
        private static Func<object?>? _mapping;
        private static readonly Dictionary<string, MethodInfo?> Methods = new Dictionary<string, MethodInfo?>(StringComparer.Ordinal);
        private static readonly Dictionary<Type, PropertyInfo?> NameProperties = new Dictionary<Type, PropertyInfo?>();

        internal static string? ActionName(int id) => NameOf("GetAction", id);

        internal static string? MapCategoryName(int id) => NameOf("GetMapCategory", id);

        internal static string? ActionCategoryName(int id) => NameOf("GetActionCategory", id);

        private static string? NameOf(string getter, int id)
        {
            object? mapping = Mapping();
            if (mapping == null) return null;

            if (!Methods.TryGetValue(getter, out MethodInfo? method))
            {
                method = mapping.GetType().GetMethod(getter, BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
                Methods[getter] = method;
                if (method == null) Fail($"ReInput.mapping.{getter}(int) not found");
            }
            if (method == null) return null;

            object? item = method.Invoke(mapping, new object[] { id });
            if (item == null) return null;

            Type type = item.GetType();
            if (!NameProperties.TryGetValue(type, out PropertyInfo? nameProperty))
            {
                nameProperty = type.GetProperty("name", BindingFlags.Public | BindingFlags.Instance);
                NameProperties[type] = nameProperty;
                if (nameProperty == null) Fail($"{type.FullName}.name not found");
            }
            return nameProperty?.GetValue(item, null) as string;
        }

        private static object? Mapping()
        {
            if (!_resolved)
            {
                _resolved = true;
                Type? reInput = AccessTools.TypeByName("Rewired.ReInput");
                PropertyInfo? property = reInput?.GetProperty("mapping", BindingFlags.Public | BindingFlags.Static);
                FieldInfo? field = property == null ? reInput?.GetField("mapping", BindingFlags.Public | BindingFlags.Static) : null;
                if (property != null) _mapping = () => property.GetValue(null, null);
                else if (field != null) _mapping = () => field.GetValue(null);
                else Fail("Rewired.ReInput.mapping not found");
            }
            return _mapping?.Invoke();
        }

        private static void Fail(string what)
        {
            if (_failedLogged) return;
            _failedLogged = true;
            API.Logger.Error($"Input names: {what}; control mapper action and category names stay English.");
        }
    }
}
