# Translating and checking the mod's data

This page is for translators and for anyone who changes the mod's texts, posters, pictures or sounds. It describes
release 1.6.0.

## 1. Where things live

The repository holds **code only**. The translation data is kept outside it (in the team's working copy) and ships
in the release zip:

```
BepInEx/plugins/TWGSRussifier.dll                                   the mod
BALDI_Data/StreamingAssets/Modded/twgs.plus.russifier/              the mod's data folder
    Language/Russian/Subtitles_Russian.json                         every text: menus, subtitles, posters, item descriptions
    PosterFiles/<poster name>/PosterData.json                       position, size, font and colour of a poster's texts
    Textures/**/<game texture name>.png                             pictures that replace the game's own (same name, same size)
    Audios/**/<game sound name>.wav                                 sounds that replace the game's own (.wav, .ogg or .mp3)
```

Nothing else in that folder is read. Files the game no longer uses are kept in the work folder `assets\unused` with a
list (`UNUSED.md`) and are not shipped.

What belongs where:

| You want to change | Edit | Not here |
|---|---|---|
| A text (wording, a typo, line breaks, colour tags) | `Subtitles_Russian.json` | C# code |
| Where a poster's text sits, its size or font | `PosterFiles/<poster>/PosterData.json` | |
| A picture with English text | `Textures/<name>.png` | |
| A voice line | `Audios/<name>.wav` | |
| Which object on screen shows which text, its box size or position | C# tables (`TWGSRussifier/Tables/*.cs`), see section 3 | the JSON |

## 2. Texts: `Subtitles_Russian.json`

The file is the game's own localization format, loaded by the Dev API for the game's English language slot:

```json
{"items":[
{"key":"Name_Baldi","value":"Балди"},
{"key":"Comment: Menu text starts here","value":"COMMENT"},
{"key":"TWGS_Pause_ResumeButton","value":"Продолжить"}
]}
```

- **Keys.** A key the game itself uses (`Name_Baldi`, `Men_Warning`, `PST_BLT_Blah`, `Vfx_...`) replaces the game's
  English text. Keys that start with `TWGS_` are the mod's own: texts that the game shows without a key (baked into a
  screen), and the mod attaches them through the tables (section 3). Never rename a key without changing the code that
  uses it; the build script reports a key the code uses that is missing.
- **Comment lines** are items whose key starts with `Comment` and whose value is `COMMENT`. They only structure the file.
- **The file is UTF-8 with CRLF line endings.** Keep it that way (tools: Python with `newline=''`, or an editor that
  keeps CRLF). Every item stays on its own line; `\n` inside a value is a line break in the game.
- **Rich text.** Values may use TextMeshPro tags: `<color=red>...</color>`, `<b>...</b>`, `<line-height=93%>`.
- **Placeholders.** `{0}`, `{1}`... are filled by the game (a number, a name, a key name). Keep every placeholder the
  English text has; the build script compares them with the game's `Subtitles_En.json` when you give it that file. A
  literal brace is written `{{` or `}}`.
- **House rules** (the owner's): no long dash (`—`, `–`): use a hyphen with spaces (` - `); no quotation marks around
  game names; `#` for "number" (not `№`). The build script rejects long dashes and `№`.

### 2.1 Number-dependent words

Russian words after a number change their form (1 очко, 2 очка, 5 очков). Where the game puts a number into a text,
the value can choose the word with this markup (design: `design-plurals.md`):

```
[[i:one|few|many]]
```

- `i` is the number of the placeholder whose value decides (`0` for `{0}`).
- Exactly three forms, in the order one / few / many: 1, 21, 101 -> one; 2-4, 22-24 -> few; 0, 5-20, 25-30 -> many.
  A form may be empty; a form may not contain `{ } [ ] |`.
- The number itself is still printed by `{0}`; the markup only picks the word.

```
"Итог: {0} [[0:очко|очка|очков]]"          -> Итог: 1 очко / Итог: 3 очка / Итог: 12 очков
"[[0:Осталась|Осталось|Осталось]] {0} [[0:минута|минуты|минут]]"
```

Use it only in the keys the code supports: `Mgm_FinalScore` and `Mgm_Base_Perfect` (minigame results), and the subtitle
pieces `Vfx_NoL_MinutesLeft` (Mrs Pomp's minutes) and `Vfx_BAL_AllNotebooks_2` (all notebooks found), whose number
comes from the sound. Elsewhere the game shows the "many" form of each markup (today's text) and the markup never
reaches the screen. A single `[` or `]` (subtitle captions such as `[БДЫЩ]`) is plain text.

### 2.2 Names of keys and buttons

The controls screen and the texts that name a button (`Нажми {0} для прыжка!`) take the button's name from these
keys (design: `design-controls.md`):

| Key | Meaning | Example value |
|---|---|---|
| `TWGS_Input:<English name>` | the name of a key or mouse button, nominative | `TWGS_Input:Left Mouse Button` = `Левая Кнопка Мыши` |
| `TWGS_InputAcc:<English name>` | the same name in the accusative, for sentences ("Нажми ...") | `Левую Кнопку Мыши` |
| `TWGS_Input_Unbound` | shown instead of a name when an action has no binding at all (only if the code's guard for that case is switched on) | |
| `TWGS_Rewired_<field>` | a label or message of the control-mapper screen (`<field>` is the property or message name, for example `TWGS_Rewired_restoreDefaultsButtonLabel`) | |
| `TWGS_RewiredAction:<action>` | the name of an action in the control mapper (`:+` / `:-` after the name for the positive / negative half of an axis) | |
| `TWGS_RewiredActionCategory:<category>` | the name of an action category in the control mapper | |
| `TWGS_RewiredMapCategory:<category>` | the name of a map category (a page) in the control mapper | |

Rules: letters, digits and everything printed on a keycap stay as they are (E, Tab, Esc, F1); only words are
translated (Space -> Пробел, Up Arrow -> Стрелка Вверх). Every word of a key or button name starts with a capital letter.
A missing key keeps the game's English name, so gamepad and Steam Input names need no keys. The name `Menu` is never
looked up: the keyboard's context-menu key and a gamepad's Menu button share it, and gamepad names stay as they are.

## 3. How a text gets onto a game object: the C# tables

Texts the game shows **with** a key need nothing but the JSON. Texts the game shows **without** a key (baked into a
screen, or written in English by the game's code) are attached by the mod. Since 1.6.0 that is done by typed tables, one
file per group of screens in `TWGSRussifier/Tables/`:

```csharp
// TWGSRussifier/Tables/PauseTables.cs (shortened)
public static readonly BindingTable Pause = new BindingTable("pause",
    new BindingEntry("PauseScreen/Main/ResumeButton") { Key = "TWGS_Pause_ResumeButton" },
    new BindingEntry("PauseScreen/Main/PauseLabel") { Key = "TWGS_Pause_PauseLabel" },
    // Layout only: the game writes this text itself; the box is moved up for the longer Russian text.
    new BindingEntry("PauseScreen/QuitConfirm/Text") { AnchoredPosition = new Vector2(0f, 88f) })
{
    TranslateAtBind = true
};
```

- `BindingEntry(path)`: the object, as a path under the table's root object (the screen); `""` is the root itself.
- `Key`: the JSON key of its text. The mod puts the **game's own** `TextLocalizer` on the object with this key, so the
  game translates it exactly like its other texts, and it follows a language reload.
- `FormatArgs`: values for `{0}`, `{1}` when the text needs them (the text is then written once, formatted).
- Layout, all optional: `AnchoredPosition`, `SizeDelta`, `OffsetMin`, `OffsetMax` (the text box), `FontSize`,
  `Alignment`, `WordWrapping`, `AutoSizeMin` + `AutoSizeMax` (shrink a long text between two sizes).
- `TranslateAtBind` on a table: also write the text at once into objects that are still hidden.

Which table is applied when is decided in `TWGSRussifier/Patches/BindingHooks.cs` (on scene load for the main menu and
the credits; when the options menu, the pause screen, the elevator and the other screens wake). `API/BindingService.cs`
does the work. If a game update moves or renames an object, the BepInEx log says which table, path or key failed
(always written, once per table and path).

**To translate a new baked text:**

1. Find the object's path (the probe's text dump lists every text with its path).
2. Add a key with the Russian text to `Subtitles_Russian.json`, named `TWGS_<Screen>_<What>`.
3. Add a `BindingEntry` with that path and key to the table of that screen (or a new table and a hook for a new screen).
4. Run the build script (section 6): it fails if the key is missing from the JSON.
5. Check it in game, with a screenshot.

The other code that names keys (floor names in `Patches/FloorsPatch.cs`, the main-menu links, the notebook and
Mrs Pomp subtitle keys) names them as string literals; the build script checks those too.

## 4. Posters: `PosterFiles/<poster>/PosterData.json`

The folder name is the game's poster asset name (`BLT_Blah`, `Chk_Tut_Move`...). The file lists the poster's text
items **in the game's order**; item N changes the game's text item N:

```json
{"items":[{
  "textKey": "PST_BLT_Blah",
  "position": {"x": 65, "z": 58},
  "size": {"x": 128, "z": 144},
  "fontSize": 18,
  "color": {"r": 0.0, "g": 0.0, "b": 0.0, "a": 1.0},
  "fontName": "CyrillicPlus:ComicSansBold:15",
  "fallbackFontName": "COMIC_12_Pro",
  "fallbackFontSize": 12
}]}
```

| Field | Meaning |
|---|---|
| `textKey` | the key of the text in `Subtitles_Russian.json`. A value that is not a key is shown as it is (the lab zone numbers use `"1"`..`"4"`). |
| `position` | the text box's position on the 256x256 poster in pixels (the game sets it as the box's `anchoredPosition`: `x` to the right, `z` upwards) |
| `size` | the text box's width (`x`) and height (`z`) in pixels |
| `fontSize` | font size in points; the checker requires a whole number above 0 (stricter than the game, whose own default is 0) |
| `color` | text colour, each channel 0..1 |
| `fontName` | optional: a game font (`COMIC_18_Pro`) or `CyrillicPlus:<font>:<size>[:<render mode>]`, a font baked at exactly that size from CyrillicPlus 1.3 (`ComicSans`, `ComicSansBold`, `LiberationSans`, `SansSerif`) |
| `fallbackFontName`, `fallbackFontSize` | optional: used when `fontName` cannot be made (an older CyrillicPlus) |

Other fields written by the poster exporter (`font`, `style`, `alignment`) are not applied: `font` is ignored, and an
item whose `style` or `alignment` differs from the game's value is only listed in the log's `Posters:` summary line. An empty `items` list changes
nothing. Tutorial posters that name a control (the game marks them "show input") keep the game's text format
`<text with {0}>/<action>/<action>...`: the game splits the text at `/` and puts the control's name into `{0}`, so keep
the `/` parts exactly as they are. The owner's rule: poster text
stays inside the drawn frame, never on the brown border; check every changed poster with a render.

## 5. Pictures and sounds

- A texture replaces every game texture with the **same name** (case-sensitive), the **same size** and a copyable
  format. File: `Textures/<name>.png` (sub-folders are allowed; two files with one name are an error).
- A sound replaces the game's sound of the same name. File: `Audios/<name>.wav` (also `.ogg` or `.mp3`; one name, one
  file). The BepInEx log lists every file that matched nothing (with "Verbose Logging" on, the full report).

## 6. Checking with the build script

`tools/Build.ps1` in the repository checks the data before anything is released. For a data-only check (no .NET SDK
needed, Windows PowerShell 5.1 is enough):

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build.ps1 -DataOnly -DataDir <...>\twgs.plus.russifier
    [-EnglishFile <game>\BALDI_Data\StreamingAssets\Subtitles_En.json] [-ShowCodeKeys] [-WarningsAsErrors]
```

It reports, with file and line:

- **errors** (the release is refused): broken JSON, a duplicate key, a long dash or `№`, a malformed `{0}` or
  `[[0:...]]`, a key the code uses that is missing, a poster `textKey` like `PST_...`/`TWGS_...` that is missing, a bad
  poster field, a broken PNG, a WAV/OGG/MP3 that is not what its extension says, two pictures or sounds with one name,
  a file the mod does not read or that is on the unused list;
- **warnings**: a text whose placeholders differ from the game's English text, a `TWGS_` key nothing uses, a code key
  family with no key.

How the code keys are found: the script reads every `*.cs` file of the mod with a small C# lexer (comments are
skipped) and takes (1) the string after `Key =` (the tables), (2) every other string literal that starts with `TWGS_`,
(3) `TWGS_` literals ending in `_` or `:` and the start of `$"TWGS_..._{...}"` strings as key prefixes, and (4) other
literals shaped like a game key (`Vfx_BAL_AllNotebooks_2`) whose first part is a key family of the data or the game.
`-ShowCodeKeys` lists them all with file and line. Literals in capitals only (`TWGS_SOME_SWITCH`) are not keys, and a
developer marks any other non-key literal (an object name such as `"TWGS_ModInfo"`) with the comment
`// data-check: not a key` on the same line.

The full release build (developers) adds the DLL build and checks and the zip:

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build.ps1 -DataDir <...>\twgs.plus.russifier -EnglishFile <...>\Subtitles_En.json -Package -OutDir <folder>
```

It writes `TWGSRussifier_v<version>.zip` (the version comes from `TWGSRussifier/TWGSRussifier.csproj`) and a SHA-256
list of every file in it, and prints the SHA-256 of the DLL and the zip. It refuses to write into a game folder or
anywhere under `steamapps`.
