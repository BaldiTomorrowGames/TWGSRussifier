// Release data checker for TWGSRussifier, used by tools/Build.ps1 (compiled there with Add-Type) and by the unit tests.
//
// It is written in C# 5 on purpose: Windows PowerShell 5.1 compiles Add-Type sources with the .NET Framework compiler,
// which knows C# 5 only. So: no string interpolation, no "?.", no nameof, no expression-bodied members, no auto-property
// initialisers, no "out var". It uses only the .NET Framework 4.x / .NET 8 base library (no packages).
//
// What it checks (each problem is one Finding; errors stop packaging):
//   - layout: only the files the mod reads are shipped (Language/Russian/*.json, PosterFiles/<poster>/PosterData.json,
//     Textures/**/*.png, Audios/**/<supported extension>); anything else, and every file of the unused list, is an error;
//   - Language/Russian/*.json: strict JSON, UTF-8, {"items":[{"key":..,"value":..}]}, no duplicate keys (also across
//     files), no long dash or numero sign, well-formed {n} placeholders and [[i:one|few|many]] plural markup, the same
//     placeholders as the game's English text when the English file is given;
//   - the mod's C# sources: every key the code references exists (see CodeKeyScanner for how keys are collected);
//   - PosterFiles/*/PosterData.json: strict JSON, field types and ranges, every textKey exists;
//   - Textures: every file is a PNG whose chunks, CRCs and compressed image data are complete; no two files share a name;
//   - Audios: supported extension, the file starts like its format says, no two files share a name.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TWGSRussifier.Tools
{
    public enum Severity
    {
        Info = 0,
        Warning = 1,
        Error = 2,
    }

    public sealed class Finding
    {
        public Severity Severity;
        public string Code;
        public string Where;
        public string Message;

        public override string ToString()
        {
            return Severity.ToString().ToUpperInvariant() + " " + Code + " " + Where + ": " + Message;
        }
    }

    public sealed class CheckOptions
    {
        /// <summary>The mod's data folder (twgs.plus.russifier). Required.</summary>
        public string DataDir;

        /// <summary>The mod's C# source folder (repository\TWGSRussifier). Optional: without it the code keys are not checked.</summary>
        public string SourceDir;

        /// <summary>The game's Subtitles_En.json. Optional: enables the placeholder comparison and lets code and poster
        /// keys that the game itself defines count as present.</summary>
        public string EnglishFile;

        /// <summary>A list of files that must not be shipped (UNUSED.md: every `relative/path` in backticks). Optional.</summary>
        public string UnusedList;
    }

    public sealed class CodeKey
    {
        public string Key;
        public string Where;
        /// <summary>"table" (Key = "..."), "twgs" (a TWGS_ literal), "prefix" (a TWGS_ literal or interpolation head that
        /// ends a key family) or "game" (a literal of a family the game's keys use).</summary>
        public string Kind;
    }

    public sealed class CheckResult
    {
        public List<Finding> Findings = new List<Finding>();

        /// <summary>Files to ship, relative to the data folder, with '/' separators, in ordinal order.</summary>
        public List<string> ShipFiles = new List<string>();

        public List<CodeKey> CodeKeys = new List<CodeKey>();
        public List<string> Summary = new List<string>();

        public int Count(Severity severity)
        {
            int n = 0;
            foreach (Finding f in Findings) if (f.Severity == severity) n++;
            return n;
        }

        public void Add(Severity severity, string code, string where, string message)
        {
            Finding f = new Finding();
            f.Severity = severity;
            f.Code = code;
            f.Where = where;
            f.Message = message;
            Findings.Add(f);
        }
    }

    public static class DataCheck
    {
        public const string LanguageFolder = "Language/Russian";
        public const string PosterFolder = "PosterFiles";
        public const string PosterFileName = "PosterData.json";

        // Characters the owner does not want in Russian text: long dashes (a hyphen with spaces instead) and the numero
        // sign ('#' for "number"). U+2012 figure dash, U+2013 en dash, U+2014 em dash, U+2015 horizontal bar, U+2116 numero.
        private static readonly char[] ForbiddenChars = { '\u2012', '\u2013', '\u2014', '\u2015', '\u2116' };

        public static CheckResult Run(CheckOptions options)
        {
            CheckResult result = new CheckResult();
            if (options == null || string.IsNullOrEmpty(options.DataDir) || !Directory.Exists(options.DataDir))
            {
                result.Add(Severity.Error, "data-dir", options == null ? "-" : (options.DataDir ?? "-"), "the data folder does not exist");
                return result;
            }

            string dataDir = Path.GetFullPath(options.DataDir);

            ResourceNames names = ResourceNames.Read(options.SourceDir, result);
            List<string> files = ListFiles(dataDir);

            // Layout first: it decides which files are shipped and which are checked further.
            HashSet<string> unused = ReadUnusedList(options.UnusedList, result);
            List<string> languageFiles = new List<string>();
            List<string> posterFiles = new List<string>();
            List<string> textureFiles = new List<string>();
            List<string> audioFiles = new List<string>();
            foreach (string rel in files)
            {
                if (unused.Contains(rel))
                {
                    result.Add(Severity.Error, "unused-file", rel, "listed as unused (decision 5): move it to the work folder's assets\\unused");
                    continue;
                }

                string kind = Classify(rel, names);
                if (kind == null)
                {
                    string reason = Regex.IsMatch(rel, "^" + PosterFolder + "/[^/]+/PosterData_Index_[0-9]+\\.json$", RegexOptions.CultureInvariant)
                        ? "PosterData_Index_N.json files are not read by the mod (decision 5: they belong in assets\\unused)"
                        : "the mod does not read this file; it would not be shipped";
                    result.Add(Severity.Error, "unexpected-file", rel, reason);
                    continue;
                }

                result.ShipFiles.Add(rel);
                if (kind == "language") languageFiles.Add(rel);
                else if (kind == "poster") posterFiles.Add(rel);
                else if (kind == "texture") textureFiles.Add(rel);
                else if (kind == "audio") audioFiles.Add(rel);
            }

            result.ShipFiles.Sort(StringComparer.Ordinal);

            Dictionary<string, string> russian = CheckLanguage(dataDir, languageFiles, result);
            Dictionary<string, string> english = ReadEnglish(options.EnglishFile, result);
            if (english != null) ComparePlaceholders(russian, english, result);

            HashSet<string> posterKeys = CheckPosters(dataDir, posterFiles, russian, english, result);
            CheckTextures(dataDir, textureFiles, result);
            CheckAudio(dataDir, audioFiles, names, result);

            if (!string.IsNullOrEmpty(options.SourceDir))
            {
                List<string> known = new List<string>(russian.Keys);
                if (english != null) known.AddRange(english.Keys);
                result.CodeKeys = CodeKeyScanner.FilterGameKeys(CodeKeyScanner.Scan(options.SourceDir, result), known);
                CheckCodeKeys(result.CodeKeys, russian, english, posterKeys, result);
            }
            else
            {
                result.Add(Severity.Warning, "code-keys", "-", "no source folder given: the keys the code references were not checked");
            }

            result.Summary.Add(string.Format(CultureInfo.InvariantCulture,
                "data: {0} files to ship ({1} language, {2} poster data, {3} textures, {4} audio); {5} keys; {6} code keys",
                result.ShipFiles.Count, languageFiles.Count, posterFiles.Count, textureFiles.Count, audioFiles.Count, russian.Count,
                result.CodeKeys.Count));
            return result;
        }

        // ------------------------------------------------------------------ layout

        private static List<string> ListFiles(string dataDir)
        {
            List<string> list = new List<string>();
            foreach (string file in Directory.GetFiles(dataDir, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(dataDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                // Version control folders are never part of the data.
                if (rel.StartsWith(".git/", StringComparison.Ordinal) || rel.IndexOf("/.git/", StringComparison.Ordinal) >= 0 || rel == ".git") continue;
                list.Add(rel);
            }

            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static string Classify(string rel, ResourceNames names)
        {
            string[] parts = rel.Split(new char[] { '/' });
            if (parts.Length == 3 && rel.StartsWith(LanguageFolder + "/", StringComparison.Ordinal) && rel.EndsWith(".json", StringComparison.Ordinal)) return "language";
            if (parts.Length == 3 && parts[0] == PosterFolder && parts[2] == PosterFileName) return "poster";
            if (parts.Length >= 2 && parts[0] == names.TextureFolder && rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return "texture";
            if (parts.Length >= 2 && parts[0] == names.AudioFolder && names.AudioExtensions.Contains(Path.GetExtension(rel).ToLowerInvariant())) return "audio";
            return null;
        }

        private static HashSet<string> ReadUnusedList(string path, CheckResult result)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(path)) return set;
            if (!File.Exists(path))
            {
                result.Add(Severity.Warning, "unused-list", path, "the unused-files list does not exist; only the layout rules apply");
                return set;
            }

            // Only the first cell of a table row names an unused file; paths elsewhere in the text are explanations.
            foreach (Match m in Regex.Matches(File.ReadAllText(path, Encoding.UTF8), "^\\|\\s*`((?:Textures|Audios|PosterFiles|Language)/[^`]+)`\\s*\\|", RegexOptions.Multiline | RegexOptions.CultureInvariant))
            {
                string rel = m.Groups[1].Value.Replace('\\', '/');
                // Pattern lines such as `PosterFiles/<poster>/PosterData_Index_<N>.json` are covered by the layout rule.
                if (rel.IndexOf('<') >= 0) continue;
                set.Add(rel);
            }

            result.Summary.Add("unused list: " + set.Count + " named files (" + path + ")");
            return set;
        }

        // ------------------------------------------------------------------ language files

        private sealed class Entry
        {
            public string Key;
            public string Value;
            public string Where;
        }

        private static Dictionary<string, string> CheckLanguage(string dataDir, List<string> files, CheckResult result)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> firstSeen = new Dictionary<string, string>(StringComparer.Ordinal);
            if (files.Count == 0)
            {
                result.Add(Severity.Error, "language", LanguageFolder, "no translation file: the game would stay English");
                return values;
            }

            foreach (string rel in files)
            {
                string text = ReadUtf8(Path.Combine(dataDir, rel), rel, result);
                if (text == null) continue;
                CheckLineEndings(text, rel, result);

                List<Entry> entries = ReadLocalization(text, rel, result);
                if (entries == null) continue;

                foreach (Entry e in entries)
                {
                    string seen;
                    if (firstSeen.TryGetValue(e.Key, out seen))
                    {
                        result.Add(Severity.Error, "duplicate-key", e.Where, "key " + e.Key + " is already defined at " + seen + " (the later one wins in game)");
                    }
                    else
                    {
                        firstSeen[e.Key] = e.Where;
                    }

                    values[e.Key] = e.Value;
                    if (IsComment(e.Key)) continue;
                    CheckValue(e, result);
                }
            }

            return values;
        }

        /// <summary>The data file's own section markers ({"key":"Comment...","value":"COMMENT"}).</summary>
        public static bool IsComment(string key)
        {
            return key.StartsWith("Comment", StringComparison.Ordinal);
        }

        private static List<Entry> ReadLocalization(string text, string rel, CheckResult result)
        {
            JsonNode root;
            List<string> problems = new List<string>();
            try
            {
                root = Json.Parse(text, problems);
            }
            catch (JsonException e)
            {
                result.Add(Severity.Error, "json", rel + ":" + e.Line, e.Message);
                return null;
            }

            foreach (string p in problems) result.Add(Severity.Error, "json", rel + ":" + p.Split(new char[] { '|' }, 2)[0], p.Split(new char[] { '|' }, 2)[1]);

            JsonNode items = root.Kind == JsonKind.Object ? root.Get("items") : null;
            if (items == null || items.Kind != JsonKind.Array)
            {
                result.Add(Severity.Error, "language-shape", rel, "the root must be an object with an \"items\" array");
                return null;
            }

            List<Entry> list = new List<Entry>();
            foreach (JsonNode item in items.Items)
            {
                string where = rel + ":" + item.Line;
                JsonNode key = item.Kind == JsonKind.Object ? item.Get("key") : null;
                JsonNode value = item.Kind == JsonKind.Object ? item.Get("value") : null;
                if (key == null || key.Kind != JsonKind.String || value == null || value.Kind != JsonKind.String)
                {
                    result.Add(Severity.Error, "language-shape", where, "every item needs a string \"key\" and a string \"value\"");
                    continue;
                }

                if (key.Text.Length == 0 || key.Text.Trim() != key.Text)
                {
                    result.Add(Severity.Error, "key-name", where, "the key \"" + key.Text + "\" is empty or has spaces at its ends");
                    continue;
                }

                Entry e = new Entry();
                e.Key = key.Text;
                e.Value = value.Text;
                e.Where = where;
                list.Add(e);
            }

            return list;
        }

        private static void CheckValue(Entry e, CheckResult result)
        {
            string where = e.Where + " " + e.Key;
            int bad = e.Value.IndexOfAny(ForbiddenChars);
            if (bad >= 0)
            {
                char c = e.Value[bad];
                string what = c == '\u2116' ? "the numero sign (use '#')" : "a long dash U+" + ((int)c).ToString("X4", CultureInfo.InvariantCulture) + " (use a hyphen with spaces)";
                result.Add(Severity.Error, "forbidden-char", where, "contains " + what + " at " + Excerpt(e.Value, bad));
            }

            string error;
            Placeholders.Parse(e.Value, out error);
            if (error != null) result.Add(Severity.Error, "placeholder", where, error);

            PluralMarkup.Check(e.Value, out error);
            if (error != null) result.Add(Severity.Error, "plural-markup", where, error);
        }

        private static void CheckLineEndings(string text, string rel, CheckResult result)
        {
            int crlf = 0, lf = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n') continue;
                if (i > 0 && text[i - 1] == '\r') crlf++;
                else lf++;
            }

            if (crlf > 0 && lf > 0)
            {
                result.Add(Severity.Warning, "line-endings", rel, "mixed line endings (" + crlf + " CRLF, " + lf + " LF); the file is kept in CRLF");
            }
        }

        private static string ReadUtf8(string path, string rel, CheckResult result)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int start = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                start = 3;
                result.Add(Severity.Info, "bom", rel, "starts with a UTF-8 byte order mark");
            }

            try
            {
                return new UTF8Encoding(false, true).GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                result.Add(Severity.Error, "encoding", rel, "not valid UTF-8");
                return null;
            }
        }

        private static Dictionary<string, string> ReadEnglish(string path, CheckResult result)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!File.Exists(path))
            {
                result.Add(Severity.Warning, "english", path, "the English file does not exist; placeholders are not compared");
                return null;
            }

            CheckResult scratch = new CheckResult();
            string text = ReadUtf8(path, "english", scratch);
            List<Entry> entries = text == null ? null : ReadLocalization(text, "english", scratch);
            if (entries == null)
            {
                result.Add(Severity.Warning, "english", path, "the English file could not be read; placeholders are not compared");
                return null;
            }

            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Entry e in entries) map[e.Key] = e.Value;
            result.Summary.Add("english: " + map.Count + " keys (" + path + ")");
            return map;
        }

        private static void ComparePlaceholders(Dictionary<string, string> russian, Dictionary<string, string> english, CheckResult result)
        {
            List<string> keys = new List<string>(russian.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                string en;
                if (IsComment(key) || !english.TryGetValue(key, out en)) continue;
                string e1, e2;
                SortedSet<int> ru = Placeholders.Parse(russian[key], out e1);
                SortedSet<int> eng = Placeholders.Parse(en, out e2);
                if (e1 != null || e2 != null) continue;
                if (!ru.SetEquals(eng))
                {
                    result.Add(Severity.Warning, "placeholder-mismatch", key,
                        "the game's English text has {" + string.Join("}, {", eng.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray()) + "}" +
                        ", the translation has {" + string.Join("}, {", ru.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray()) + "}");
                }
            }
        }

        private static string Excerpt(string value, int index)
        {
            int from = Math.Max(0, index - 20);
            int len = Math.Min(value.Length - from, 40);
            return "\"" + value.Substring(from, len).Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        }

        // ------------------------------------------------------------------ posters

        private static HashSet<string> CheckPosters(string dataDir, List<string> files, Dictionary<string, string> russian, Dictionary<string, string> english, CheckResult result)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            int items = 0, empty = 0;
            foreach (string rel in files)
            {
                string text = ReadUtf8(Path.Combine(dataDir, rel), rel, result);
                if (text == null) continue;

                JsonNode root;
                List<string> problems = new List<string>();
                try
                {
                    root = Json.Parse(text, problems);
                }
                catch (JsonException e)
                {
                    result.Add(Severity.Error, "json", rel + ":" + e.Line, e.Message);
                    continue;
                }

                foreach (string p in problems) result.Add(Severity.Error, "json", rel + ":" + p.Split(new char[] { '|' }, 2)[0], p.Split(new char[] { '|' }, 2)[1]);

                JsonNode list = root.Kind == JsonKind.Object ? root.Get("items") : null;
                if (list == null || list.Kind != JsonKind.Array)
                {
                    result.Add(Severity.Error, "poster-shape", rel, "the root must be an object with an \"items\" array");
                    continue;
                }

                if (list.Items.Count == 0)
                {
                    empty++;
                    result.Add(Severity.Info, "poster-empty", rel, "no items: the file changes nothing (the poster has no text, or keeps the game's)");
                }

                foreach (JsonNode item in list.Items)
                {
                    items++;
                    string where = rel + ":" + item.Line;
                    if (item.Kind != JsonKind.Object)
                    {
                        result.Add(Severity.Error, "poster-shape", where, "every item must be an object");
                        continue;
                    }

                    JsonNode textKey = item.Get("textKey");
                    if (textKey == null || textKey.Kind != JsonKind.String || textKey.Text.Length == 0)
                    {
                        result.Add(Severity.Error, "poster-key", where, "textKey is missing or empty");
                    }
                    else
                    {
                        keys.Add(textKey.Text);
                        CheckPosterKey(textKey.Text, where, russian, english, result);
                    }

                    CheckVector(item, "position", where, false, result);
                    CheckVector(item, "size", where, true, result);

                    JsonNode fontSize = item.Get("fontSize");
                    if (fontSize == null || fontSize.Kind != JsonKind.Number || !IsWhole(fontSize.Number) || fontSize.Number <= 0)
                        result.Add(Severity.Error, "poster-field", where, "fontSize must be a whole number above 0");

                    JsonNode color = item.Get("color");
                    if (color == null || color.Kind != JsonKind.Object)
                    {
                        result.Add(Severity.Error, "poster-field", where, "color must be an object with r, g, b, a");
                    }
                    else
                    {
                        foreach (string c in new string[] { "r", "g", "b", "a" })
                        {
                            JsonNode v = color.Get(c);
                            if (v == null || v.Kind != JsonKind.Number || v.Number < 0 || v.Number > 1)
                                result.Add(Severity.Error, "poster-field", where, "color." + c + " must be a number from 0 to 1");
                        }
                    }

                    CheckFontName(item.Get("fontName"), "fontName", where, result);
                    CheckFontName(item.Get("fallbackFontName"), "fallbackFontName", where, result);
                    JsonNode fallbackSize = item.Get("fallbackFontSize");
                    if (fallbackSize != null && (fallbackSize.Kind != JsonKind.Number || !IsWhole(fallbackSize.Number) || fallbackSize.Number < 0))
                        result.Add(Severity.Error, "poster-field", where, "fallbackFontSize must be a whole number, 0 or more");
                }
            }

            result.Summary.Add("posters: " + files.Count + " files (" + empty + " without items), " + items + " text items, " + keys.Count + " distinct keys");
            return keys;
        }

        // The game shows a poster's textKey as it is when no text has that key (LocalizationManager.GetLocalizedText
        // returns the key), so the lab zone numbers ("1".."4") and the price "250" are plain texts, not missing keys.
        private static void CheckPosterKey(string key, string where, Dictionary<string, string> russian, Dictionary<string, string> english, CheckResult result)
        {
            if (russian.ContainsKey(key)) return;
            if (english != null && english.ContainsKey(key))
            {
                result.Add(Severity.Warning, "poster-key", where, "textKey " + key + " has no translation: the poster shows the game's English text");
                return;
            }

            if (key.StartsWith("PST_", StringComparison.Ordinal) || key.StartsWith("TWGS_", StringComparison.Ordinal))
            {
                result.Add(Severity.Error, "poster-key", where, "textKey " + key + " does not exist" + (english == null ? " in the translation" : " in the translation or in the game"));
                return;
            }

            if (Regex.IsMatch(key, "^[A-Za-z][A-Za-z0-9]*_[A-Za-z0-9_]+$", RegexOptions.CultureInvariant))
            {
                result.Add(Severity.Warning, "poster-key", where, "textKey " + key + " looks like a key but has no text" + (english == null ? " in the translation" : " in the translation or in the game") + "; the poster shows \"" + key + "\" as it is");
                return;
            }

            result.Add(Severity.Info, "poster-literal", where, "textKey \"" + key + "\" is not a key: the poster shows it as it is");
        }

        private static void CheckVector(JsonNode item, string name, string where, bool positive, CheckResult result)
        {
            JsonNode v = item.Get(name);
            if (v == null || v.Kind != JsonKind.Object)
            {
                result.Add(Severity.Error, "poster-field", where, name + " must be an object with x and z");
                return;
            }

            foreach (string axis in new string[] { "x", "z" })
            {
                JsonNode n = v.Get(axis);
                if (n == null || n.Kind != JsonKind.Number || !IsWhole(n.Number) || (positive && n.Number <= 0))
                    result.Add(Severity.Error, "poster-field", where, name + "." + axis + " must be a whole number" + (positive ? " above 0" : ""));
            }
        }

        private static void CheckFontName(JsonNode node, string field, string where, CheckResult result)
        {
            if (node == null) return;
            if (node.Kind != JsonKind.String)
            {
                result.Add(Severity.Error, "poster-field", where, field + " must be a string");
                return;
            }

            string s = node.Text;
            if (s.Length == 0) return;
            if (s.StartsWith("CyrillicPlus:", StringComparison.Ordinal))
            {
                // PosterFonts.Resolve: "CyrillicPlus:<font>:<size>" or "CyrillicPlus:<font>:<size>:<render mode>".
                if (!Regex.IsMatch(s, "^CyrillicPlus:[A-Za-z0-9_]+:[0-9]+(:[A-Za-z0-9_]+)?$", RegexOptions.CultureInvariant))
                    result.Add(Severity.Error, "poster-field", where, field + " \"" + s + "\" is not of the form CyrillicPlus:<font>:<size>[:<render mode>]");
            }
            else if (!Regex.IsMatch(s, "^[A-Za-z0-9_ ()-]+$", RegexOptions.CultureInvariant))
            {
                result.Add(Severity.Error, "poster-field", where, field + " \"" + s + "\" is not a font asset name");
            }
        }

        private static bool IsWhole(double d)
        {
            return !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;
        }

        // ------------------------------------------------------------------ textures and audio

        private static void CheckTextures(string dataDir, List<string> files, CheckResult result)
        {
            Dictionary<string, string> byName = new Dictionary<string, string>(StringComparer.Ordinal);
            long bytes = 0;
            foreach (string rel in files)
            {
                string name = Path.GetFileNameWithoutExtension(rel);
                string other;
                if (byName.TryGetValue(name, out other))
                    result.Add(Severity.Error, "texture-name", rel, "the same name as " + other + ": the mod uses one of them and ignores the other");
                else
                    byName[name] = rel;

                if (!rel.EndsWith(".png", StringComparison.Ordinal))
                    result.Add(Severity.Error, "texture-name", rel, "the extension must be lower-case .png (the mod searches *.png)");

                byte[] data = File.ReadAllBytes(Path.Combine(dataDir, rel));
                bytes += data.Length;
                PngInfo info;
                string problem = Png.Check(data, out info);
                if (problem != null) result.Add(Severity.Error, "png", rel, problem);
            }

            result.Summary.Add("textures: " + files.Count + " PNG files, " + bytes + " bytes");
        }

        private static void CheckAudio(string dataDir, List<string> files, ResourceNames names, CheckResult result)
        {
            Dictionary<string, string> byName = new Dictionary<string, string>(StringComparer.Ordinal);
            long bytes = 0;
            foreach (string rel in files)
            {
                string name = Path.GetFileNameWithoutExtension(rel);
                string other;
                if (byName.TryGetValue(name, out other))
                    result.Add(Severity.Error, "audio-name", rel, "the same name as " + other + ": the mod plays one of them and ignores the other");
                else
                    byName[name] = rel;

                string path = Path.Combine(dataDir, rel);
                bytes += new FileInfo(path).Length;
                string problem = Audio.Check(path, Path.GetExtension(rel).ToLowerInvariant());
                if (problem != null) result.Add(Severity.Error, "audio", rel, problem);
            }

            result.Summary.Add("audio: " + files.Count + " files (" + string.Join(", ", names.AudioExtensions.ToArray()) + "), " + bytes + " bytes");
        }

        // ------------------------------------------------------------------ code keys

        private static void CheckCodeKeys(List<CodeKey> codeKeys, Dictionary<string, string> russian, Dictionary<string, string> english, HashSet<string> posterKeys, CheckResult result)
        {
            List<string> prefixes = new List<string>();
            HashSet<string> exact = new HashSet<string>(StringComparer.Ordinal);
            int missing = 0;
            foreach (CodeKey k in codeKeys)
            {
                if (k.Kind == "prefix")
                {
                    prefixes.Add(k.Key);
                    bool any = false;
                    foreach (string key in russian.Keys)
                    {
                        if (key.StartsWith(k.Key, StringComparison.Ordinal)) { any = true; break; }
                    }

                    if (!any && english != null)
                    {
                        foreach (string key in english.Keys)
                        {
                            if (key.StartsWith(k.Key, StringComparison.Ordinal)) { any = true; break; }
                        }
                    }

                    if (!any) result.Add(Severity.Warning, "code-prefix", k.Where, "no key starts with " + k.Key);
                    continue;
                }

                exact.Add(k.Key);
                if (russian.ContainsKey(k.Key)) continue;

                bool inEnglish = english != null && english.ContainsKey(k.Key);
                if (k.Kind == "table" || k.Kind == "twgs")
                {
                    if (inEnglish && !k.Key.StartsWith("TWGS_", StringComparison.Ordinal))
                    {
                        result.Add(Severity.Warning, "code-key", k.Where, "key " + k.Key + " has no translation: the game's English text is shown");
                    }
                    else
                    {
                        missing++;
                        result.Add(Severity.Error, "code-key", k.Where, "key " + k.Key + " does not exist in the translation");
                    }
                }
                else if (!inEnglish)
                {
                    result.Add(Severity.Warning, "code-key", k.Where, "the literal " + k.Key + " looks like a game key but exists neither in the translation nor in the English file");
                }
            }

            // TWGS_ keys nobody uses: candidates for removal (or keys that a coming stage will use).
            List<string> orphans = new List<string>();
            foreach (string key in russian.Keys)
            {
                if (!key.StartsWith("TWGS_", StringComparison.Ordinal) || exact.Contains(key) || posterKeys.Contains(key)) continue;
                bool covered = false;
                foreach (string p in prefixes)
                {
                    if (key.StartsWith(p, StringComparison.Ordinal)) { covered = true; break; }
                }

                if (!covered) orphans.Add(key);
            }

            orphans.Sort(StringComparer.Ordinal);
            if (orphans.Count > 0)
                result.Add(Severity.Warning, "orphan-keys", LanguageFolder, orphans.Count + " TWGS_ keys are used neither by the code nor by a poster: " + string.Join(", ", orphans.ToArray()));

            result.Summary.Add("code keys: " + exact.Count + " exact, " + prefixes.Count + " prefixes, " + missing + " missing, " + orphans.Count + " unused TWGS_ keys");
        }
    }

    // ====================================================================== resource names from the code

    /// <summary>Folder names and audio extensions, read from Tables/ResourceTables.cs so that the checker and the mod agree.</summary>
    public sealed class ResourceNames
    {
        public string TextureFolder = "Textures";
        public string AudioFolder = "Audios";
        public List<string> AudioExtensions = new List<string>(new string[] { ".wav", ".ogg", ".mp3" });

        public static ResourceNames Read(string sourceDir, CheckResult result)
        {
            ResourceNames names = new ResourceNames();
            string path = string.IsNullOrEmpty(sourceDir) ? null : Path.Combine(sourceDir, Path.Combine("Tables", "ResourceTables.cs"));
            if (path == null || !File.Exists(path))
            {
                result.Add(Severity.Warning, "resource-tables", path ?? "-", "ResourceTables.cs not found: using Textures, Audios and .wav/.ogg/.mp3");
                return names;
            }

            string text = File.ReadAllText(path, Encoding.UTF8);
            Match m = Regex.Match(text, "TextureFolder\\s*=\\s*\"([^\"]+)\"");
            if (m.Success) names.TextureFolder = m.Groups[1].Value;
            m = Regex.Match(text, "AudioFolder\\s*=\\s*\"([^\"]+)\"");
            if (m.Success) names.AudioFolder = m.Groups[1].Value;
            m = Regex.Match(text, "AudioExtensions\\s*=\\s*(?:new\\s*string\\s*\\[\\s*\\]\\s*)?\\{([^}]*)\\}");
            if (m.Success)
            {
                List<string> ext = new List<string>();
                foreach (Match e in Regex.Matches(m.Groups[1].Value, "\"(\\.[A-Za-z0-9]+)\"")) ext.Add(e.Groups[1].Value.ToLowerInvariant());
                if (ext.Count > 0) names.AudioExtensions = ext;
            }
            else
            {
                result.Add(Severity.Warning, "resource-tables", path, "AudioExtensions not found: using .wav/.ogg/.mp3");
            }

            return names;
        }
    }

    // ====================================================================== C# key scanner

    /// <summary>
    /// Collects the localization keys the mod's C# code references, with a small C# lexer (comments, character
    /// literals, regular, verbatim and interpolated strings are told apart; preprocessor lines are read as code, so
    /// DEBUG-only keys count as well).
    ///
    /// Rules, in order:
    ///  1. "table": the string after <c>Key =</c> inside an object initialiser (after "{" or ","), the key of a
    ///     BindingEntry in Tables\*.cs and anywhere else (a field or constant named Key is not one);
    ///  2. "twgs": every other complete string literal that starts with TWGS_;
    ///  3. "prefix": a TWGS_ literal that ends with '_' or ':' (a key family completed at run time), and the constant
    ///     head of an interpolated string that starts with TWGS_ ($"TWGS_Floor_EndlessName_{...}");
    ///  4. "game": any other literal shaped like a game key (Family_Name, letters, digits and '_' only); the checker
    ///     keeps only those whose family (the text before the first '_') is used by some key of the data or of the
    ///     game's English file, so object names such as "StartTest_1" are not mistaken for keys.
    /// Not keys: literals written in capitals only (TWGS_SOME_SWITCH: environment variables and constants), and every
    /// literal on a line that carries the comment <c>data-check: not a key</c> (object names such as "TWGS_ModInfo").
    /// </summary>
    public static class CodeKeyScanner
    {
        private static readonly Regex TwgsKey = new Regex("^TWGS_[A-Za-z0-9_:@.]*$", RegexOptions.CultureInvariant);
        private static readonly Regex GameKeyShape = new Regex("^[A-Za-z][A-Za-z0-9]*_[A-Za-z0-9_]+$", RegexOptions.CultureInvariant);

        /// <summary>A comment that marks every string literal of its line as "not a localization key".</summary>
        public const string NotAKeyMarker = "data-check: not a key";

        public static List<CodeKey> Scan(string sourceDir, CheckResult result)
        {
            List<CodeKey> keys = new List<CodeKey>();
            if (!Directory.Exists(sourceDir))
            {
                result.Add(Severity.Error, "code-keys", sourceDir, "the source folder does not exist");
                return keys;
            }

            string root = Path.GetFullPath(sourceDir);
            List<string> files = new List<string>(Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories));
            files.Sort(StringComparer.Ordinal);
            foreach (string file in files)
            {
                string rel = file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                if (rel.StartsWith("bin/", StringComparison.Ordinal) || rel.StartsWith("obj/", StringComparison.Ordinal)) continue;
                keys.AddRange(ScanText(File.ReadAllText(file, Encoding.UTF8), rel));
            }

            return keys;
        }

        /// <summary>Keys of one source text (rules 1-4; rule 4 is filtered later by the caller's key families).</summary>
        public static List<CodeKey> ScanText(string text, string rel)
        {
            List<CodeKey> keys = new List<CodeKey>();
            List<Token> tokens = Lex(text);
            HashSet<int> skipLines = new HashSet<int>();
            string[] lines = text.Split(new char[] { '\n' });
            for (int l = 0; l < lines.Length; l++) if (lines[l].IndexOf(NotAKeyMarker, StringComparison.Ordinal) >= 0) skipLines.Add(l + 1);

            for (int i = 0; i < tokens.Count; i++)
            {
                Token t = tokens[i];
                if (t.Kind != 's' && t.Kind != 'i') continue;
                if (skipLines.Contains(t.Line)) continue;
                if (Regex.IsMatch(t.Text, "^[A-Z0-9_]+$", RegexOptions.CultureInvariant)) continue;
                string where = rel + ":" + t.Line;

                if (t.Kind == 'i')
                {
                    if (t.Text.StartsWith("TWGS_", StringComparison.Ordinal) && t.Text.Length > 5) keys.Add(Make(t.Text, where, "prefix"));
                    continue;
                }

                bool isTableKey = i >= 3 && tokens[i - 1].Kind == 'p' && tokens[i - 1].Text == "=" && tokens[i - 2].Kind == 'w' && tokens[i - 2].Text == "Key"
                    && tokens[i - 3].Kind == 'p' && (tokens[i - 3].Text == "{" || tokens[i - 3].Text == ",");
                if (isTableKey)
                {
                    keys.Add(Make(t.Text, where, "table"));
                }
                else if (TwgsKey.IsMatch(t.Text) && t.Text.Length > 5)
                {
                    bool prefix = t.Text.EndsWith("_", StringComparison.Ordinal) || t.Text.EndsWith(":", StringComparison.Ordinal);
                    keys.Add(Make(t.Text, where, prefix ? "prefix" : "twgs"));
                }
                else if (GameKeyShape.IsMatch(t.Text))
                {
                    keys.Add(Make(t.Text, where, t.Text.EndsWith("_", StringComparison.Ordinal) ? "game-prefix" : "game"));
                }
            }

            return keys;
        }

        /// <summary>Keeps rule-4 literals only when their family is used by the data or the English file; game
        /// prefixes become ordinary prefixes.</summary>
        public static List<CodeKey> FilterGameKeys(List<CodeKey> keys, IEnumerable<string> dataKeys)
        {
            HashSet<string> families = new HashSet<string>(StringComparer.Ordinal);
            foreach (string k in dataKeys)
            {
                int u = k.IndexOf('_');
                if (u > 0) families.Add(k.Substring(0, u));
            }

            List<CodeKey> kept = new List<CodeKey>();
            foreach (CodeKey k in keys)
            {
                if (k.Kind != "game" && k.Kind != "game-prefix")
                {
                    kept.Add(k);
                    continue;
                }

                string family = k.Key.Substring(0, k.Key.IndexOf('_'));
                if (!families.Contains(family)) continue;
                if (k.Kind == "game-prefix") k.Kind = "prefix";
                kept.Add(k);
            }

            return kept;
        }

        private static CodeKey Make(string key, string where, string kind)
        {
            CodeKey k = new CodeKey();
            k.Key = key;
            k.Where = where;
            k.Kind = kind;
            return k;
        }

        private struct Token
        {
            // 'w' word, 'p' punctuation, 's' string literal (Text = value), 'i' interpolated string (Text = constant head)
            public char Kind;
            public string Text;
            public int Line;
        }

        private static List<Token> Lex(string s)
        {
            List<Token> tokens = new List<Token>();
            int i = 0, line = 1;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') { line++; i++; continue; }
                if (char.IsWhiteSpace(c)) { i++; continue; }

                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    continue;
                }

                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    i += 2;
                    while (i < s.Length && !(s[i] == '*' && i + 1 < s.Length && s[i + 1] == '/'))
                    {
                        if (s[i] == '\n') line++;
                        i++;
                    }

                    i += 2;
                    continue;
                }

                int startLine = line;
                if (c == '"' || (c == '@' && i + 1 < s.Length && s[i + 1] == '"'))
                {
                    bool verbatim = c == '@';
                    i += verbatim ? 2 : 1;
                    StringBuilder sb = new StringBuilder();
                    ReadString(s, ref i, ref line, verbatim, false, sb);
                    tokens.Add(Tok('s', sb.ToString(), startLine));
                    continue;
                }

                if (c == '$' && i + 1 < s.Length && (s[i + 1] == '"' || (s[i + 1] == '@' && i + 2 < s.Length && s[i + 2] == '"')))
                {
                    bool verbatim = s[i + 1] == '@';
                    i += verbatim ? 3 : 2;
                    StringBuilder head = new StringBuilder();
                    ReadString(s, ref i, ref line, verbatim, true, head);
                    tokens.Add(Tok('i', head.ToString(), startLine));
                    continue;
                }

                if (c == '@' && i + 2 < s.Length && s[i + 1] == '$' && s[i + 2] == '"')
                {
                    i += 3;
                    StringBuilder head = new StringBuilder();
                    ReadString(s, ref i, ref line, true, true, head);
                    tokens.Add(Tok('i', head.ToString(), startLine));
                    continue;
                }

                if (c == '\'')
                {
                    i++;
                    while (i < s.Length && s[i] != '\'')
                    {
                        if (s[i] == '\\') i++;
                        i++;
                    }

                    i++;
                    tokens.Add(Tok('p', "'", startLine));
                    continue;
                }

                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    int start = i;
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                    tokens.Add(Tok('w', s.Substring(start, i - start), startLine));
                    continue;
                }

                // Two-character operators that contain '=' must not look like an assignment.
                if (i + 1 < s.Length && s[i + 1] == '=' && "=!<>+-*/%&|^?".IndexOf(c) >= 0)
                {
                    tokens.Add(Tok('p', s.Substring(i, 2), startLine));
                    i += 2;
                    continue;
                }

                if (c == '=' && i + 1 < s.Length && s[i + 1] == '>')
                {
                    tokens.Add(Tok('p', "=>", startLine));
                    i += 2;
                    continue;
                }

                tokens.Add(Tok('p', c.ToString(), startLine));
                i++;
            }

            return tokens;
        }

        private static Token Tok(char kind, string text, int line)
        {
            Token t = new Token();
            t.Kind = kind;
            t.Text = text;
            t.Line = line;
            return t;
        }

        /// <summary>Reads a string literal body after its opening quote. For an interpolated string only the constant
        /// text before the first hole goes into <paramref name="sb"/>; holes are skipped with their nested strings.</summary>
        private static void ReadString(string s, ref int i, ref int line, bool verbatim, bool interpolated, StringBuilder sb)
        {
            bool inHead = true;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') line++;
                if (verbatim && c == '"')
                {
                    if (i + 1 < s.Length && s[i + 1] == '"')
                    {
                        if (inHead) sb.Append('"');
                        i += 2;
                        continue;
                    }

                    i++;
                    return;
                }

                if (!verbatim && c == '"')
                {
                    i++;
                    return;
                }

                if (!verbatim && c == '\\' && i + 1 < s.Length)
                {
                    if (inHead) sb.Append(Unescape(s[i + 1]));
                    i += 2;
                    continue;
                }

                if (interpolated && c == '{')
                {
                    if (i + 1 < s.Length && s[i + 1] == '{')
                    {
                        if (inHead) sb.Append('{');
                        i += 2;
                        continue;
                    }

                    inHead = false;
                    SkipHole(s, ref i, ref line);
                    continue;
                }

                if (interpolated && c == '}' && i + 1 < s.Length && s[i + 1] == '}')
                {
                    if (inHead) sb.Append('}');
                    i += 2;
                    continue;
                }

                if (inHead) sb.Append(c);
                i++;
            }
        }

        private static void SkipHole(string s, ref int i, ref int line)
        {
            int depth = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') line++;
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        i++;
                        return;
                    }
                }
                else if (c == '"')
                {
                    i++;
                    StringBuilder ignored = new StringBuilder();
                    ReadString(s, ref i, ref line, false, false, ignored);
                    continue;
                }
                else if (c == '\'')
                {
                    i++;
                    while (i < s.Length && s[i] != '\'')
                    {
                        if (s[i] == '\\') i++;
                        i++;
                    }
                }

                i++;
            }
        }

        private static char Unescape(char c)
        {
            switch (c)
            {
                case 'n': return '\n';
                case 'r': return '\r';
                case 't': return '\t';
                case '0': return '\0';
                default: return c;
            }
        }
    }

    // ====================================================================== placeholders and plural markup

    public static class Placeholders
    {
        /// <summary>The argument indices of a composite format string ({0}, {1,5}, {2:F1}); {{ and }} are literal braces.
        /// <paramref name="error"/> describes the first malformed brace (string.Format would throw on it).</summary>
        public static SortedSet<int> Parse(string s, out string error)
        {
            SortedSet<int> set = new SortedSet<int>();
            error = null;
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '{')
                {
                    if (i + 1 < s.Length && s[i + 1] == '{') { i += 2; continue; }
                    Match m = Regex.Match(s.Substring(i), "^\\{([0-9]{1,6}) *(, *-?[0-9]{1,6} *)?(:[^{}]*)?\\}", RegexOptions.CultureInvariant);
                    if (!m.Success)
                    {
                        error = "malformed placeholder at " + Near(s, i) + " (use {0}, {1}...; a literal brace is {{ or }})";
                        return set;
                    }

                    set.Add(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
                    i += m.Length;
                    continue;
                }

                if (c == '}')
                {
                    if (i + 1 < s.Length && s[i + 1] == '}') { i += 2; continue; }
                    error = "a lone } at " + Near(s, i) + " (a literal brace is }})";
                    return set;
                }

                i++;
            }

            return set;
        }

        public static string Near(string s, int i)
        {
            int from = Math.Max(0, i - 15);
            int len = Math.Min(s.Length - from, 30);
            return "\"" + s.Substring(from, len).Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        }
    }

    /// <summary>The plural markup of design-plurals.md 2.2: [[i:one|few|many]], i = argument index, exactly three forms,
    /// a form may be empty and may not contain { } [ ] |. A single [ or ] is plain text.</summary>
    public static class PluralMarkup
    {
        private static readonly Regex Token = new Regex("^\\[\\[([0-9]{1,2}):([^{}\\[\\]|]*)\\|([^{}\\[\\]|]*)\\|([^{}\\[\\]|]*)\\]\\]", RegexOptions.CultureInvariant);

        /// <summary>Number of markup tokens; <paramref name="error"/> describes the first malformed one.</summary>
        public static int Check(string s, out string error)
        {
            error = null;
            int count = 0;
            int i = s.IndexOf("[[", StringComparison.Ordinal);
            while (i >= 0)
            {
                Match m = Token.Match(s.Substring(i));
                if (!m.Success)
                {
                    error = "malformed plural markup at " + Placeholders.Near(s, i) + " (expected [[0:one|few|many]])";
                    return count;
                }

                count++;
                i = s.IndexOf("[[", i + m.Length, StringComparison.Ordinal);
            }

            int stray = s.IndexOf("]]", StringComparison.Ordinal);
            if (count == 0 && stray >= 0) error = "]] without [[ at " + Placeholders.Near(s, stray);
            return count;
        }
    }

    // ====================================================================== PNG

    public sealed class PngInfo
    {
        public int Width;
        public int Height;
        public int BitDepth;
        public int ColorType;
        public bool Interlaced;
    }

    public static class Png
    {
        private static uint[] crcTable;

        /// <summary>Null when the PNG is complete and its image data inflates to exactly the size its header promises;
        /// otherwise the first problem found.</summary>
        public static string Check(byte[] b, out PngInfo info)
        {
            info = null;
            byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            if (b.Length < 8) return "too short for a PNG";
            for (int k = 0; k < 8; k++) if (b[k] != sig[k]) return "not a PNG (wrong signature)";

            int pos = 8;
            bool first = true, sawEnd = false, sawPalette = false;
            MemoryStream idat = new MemoryStream();
            PngInfo h = null;
            while (pos < b.Length)
            {
                if (pos + 12 > b.Length) return "truncated chunk at byte " + pos;
                uint len = ReadBE(b, pos);
                if (len > int.MaxValue || pos + 12 + (long)len > b.Length) return "truncated chunk at byte " + pos;
                string type = Encoding.ASCII.GetString(b, pos + 4, 4);
                uint crc = ReadBE(b, pos + 8 + (int)len);
                if (Crc(b, pos + 4, (int)len + 4) != crc) return "bad CRC in chunk " + type + " at byte " + pos;

                if (first)
                {
                    if (type != "IHDR" || len != 13) return "the first chunk is not IHDR";
                    h = new PngInfo();
                    h.Width = (int)ReadBE(b, pos + 8);
                    h.Height = (int)ReadBE(b, pos + 12);
                    h.BitDepth = b[pos + 16];
                    h.ColorType = b[pos + 17];
                    if (b[pos + 18] != 0 || b[pos + 19] != 0) return "unknown compression or filter method";
                    if (b[pos + 20] > 1) return "unknown interlace method";
                    h.Interlaced = b[pos + 20] == 1;
                    first = false;
                }
                else if (type == "PLTE") sawPalette = true;
                else if (type == "IDAT") idat.Write(b, pos + 8, (int)len);
                else if (type == "IEND")
                {
                    sawEnd = true;
                    pos += 12 + (int)len;
                    break;
                }

                pos += 12 + (int)len;
            }

            if (h == null) return "no IHDR chunk";
            if (!sawEnd) return "no IEND chunk (file truncated?)";
            if (h.Width <= 0 || h.Height <= 0) return "zero or negative image size";

            int channels;
            switch (h.ColorType)
            {
                case 0: channels = 1; if (h.BitDepth != 1 && h.BitDepth != 2 && h.BitDepth != 4 && h.BitDepth != 8 && h.BitDepth != 16) return "invalid bit depth"; break;
                case 2: channels = 3; if (h.BitDepth != 8 && h.BitDepth != 16) return "invalid bit depth"; break;
                case 3: channels = 1; if (h.BitDepth > 8) return "invalid bit depth"; if (!sawPalette) return "palette image without PLTE"; break;
                case 4: channels = 2; if (h.BitDepth != 8 && h.BitDepth != 16) return "invalid bit depth"; break;
                case 6: channels = 4; if (h.BitDepth != 8 && h.BitDepth != 16) return "invalid bit depth"; break;
                default: return "invalid colour type " + h.ColorType;
            }

            if (idat.Length < 2) return "no image data";
            long expected = ExpectedBytes(h, channels * h.BitDepth);
            byte[] z = idat.ToArray();
            if ((z[0] & 0x0F) != 8 || ((z[0] << 8) | z[1]) % 31 != 0) return "image data is not a zlib stream";

            long got = 0;
            long rowBytes = (h.Width * (long)channels * h.BitDepth + 7) / 8 + 1;
            try
            {
                using (DeflateStream d = new DeflateStream(new MemoryStream(z, 2, z.Length - 2), CompressionMode.Decompress))
                {
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = d.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (!h.Interlaced)
                        {
                            // Every row starts with a filter type 0..4.
                            for (int k = 0; k < n; k++)
                            {
                                if ((got + k) % rowBytes == 0 && buf[k] > 4) return "invalid row filter " + buf[k] + " in row " + ((got + k) / rowBytes);
                            }
                        }

                        got += n;
                        if (got > expected) break;
                    }
                }
            }
            catch (InvalidDataException e)
            {
                return "image data does not inflate: " + e.Message;
            }

            if (got != expected) return "image data inflates to " + got + " bytes, the header needs " + expected;
            info = h;
            return null;
        }

        private static long ExpectedBytes(PngInfo h, int bitsPerPixel)
        {
            if (!h.Interlaced) return h.Height * ((h.Width * (long)bitsPerPixel + 7) / 8 + 1);
            int[] x0 = { 0, 4, 0, 2, 0, 1, 0 }, y0 = { 0, 0, 4, 0, 2, 0, 1 }, dx = { 8, 8, 4, 4, 2, 2, 1 }, dy = { 8, 8, 8, 4, 4, 2, 2 };
            long total = 0;
            for (int p = 0; p < 7; p++)
            {
                long w = (h.Width - x0[p] + dx[p] - 1) / dx[p];
                long rows = (h.Height - y0[p] + dy[p] - 1) / dy[p];
                if (w <= 0 || rows <= 0) continue;
                total += rows * ((w * bitsPerPixel + 7) / 8 + 1);
            }

            return total;
        }

        private static uint ReadBE(byte[] b, int p)
        {
            return ((uint)b[p] << 24) | ((uint)b[p + 1] << 16) | ((uint)b[p + 2] << 8) | b[p + 3];
        }

        private static uint Crc(byte[] b, int offset, int count)
        {
            if (crcTable == null)
            {
                uint[] t = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    t[n] = c;
                }

                crcTable = t;
            }

            uint crc = 0xFFFFFFFFu;
            for (int k = offset; k < offset + count; k++) crc = crcTable[(crc ^ b[k]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }
    }

    // ====================================================================== audio

    public static class Audio
    {
        /// <summary>Null when the file starts the way its extension says (RIFF/WAVE with a PCM or float "fmt " chunk and a
        /// "data" chunk; OggS; an MP3 frame or ID3 tag); otherwise the problem.</summary>
        public static string Check(string path, string extension)
        {
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                byte[] head = new byte[12];
                int n = f.Read(head, 0, head.Length);
                if (extension == ".ogg") return n >= 4 && Encoding.ASCII.GetString(head, 0, 4) == "OggS" ? null : "not an Ogg file (no OggS)";
                if (extension == ".mp3")
                {
                    if (n >= 3 && Encoding.ASCII.GetString(head, 0, 3) == "ID3") return null;
                    return n >= 2 && head[0] == 0xFF && (head[1] & 0xE0) == 0xE0 ? null : "not an MP3 file (no ID3 tag or frame sync)";
                }

                if (extension != ".wav") return "unsupported extension " + extension;
                if (n < 12 || Encoding.ASCII.GetString(head, 0, 4) != "RIFF" || Encoding.ASCII.GetString(head, 8, 4) != "WAVE") return "not a WAV file (no RIFF/WAVE header)";

                bool fmt = false;
                long pos = 12;
                byte[] ch = new byte[8];
                while (pos + 8 <= f.Length)
                {
                    f.Position = pos;
                    if (f.Read(ch, 0, 8) < 8) break;
                    string id = Encoding.ASCII.GetString(ch, 0, 4);
                    long size = BitConverter.ToUInt32(ch, 4);
                    if (id == "fmt ")
                    {
                        byte[] fb = new byte[16];
                        if (size < 16 || f.Read(fb, 0, 16) < 16) return "short fmt chunk";
                        int format = BitConverter.ToUInt16(fb, 0);
                        int channels = BitConverter.ToUInt16(fb, 2);
                        int rate = BitConverter.ToInt32(fb, 4);
                        if (format != 1 && format != 3 && format != 0xFFFE) return "WAV encoding " + format + " (only PCM or float WAV is safe)";
                        if (channels <= 0 || rate <= 0) return "WAV without channels or sample rate";
                        fmt = true;
                    }
                    else if (id == "data")
                    {
                        if (!fmt) return "WAV data chunk before its fmt chunk";
                        if (pos + 8 + size > f.Length) return "WAV data chunk runs past the end of the file (truncated?)";
                        return null;
                    }

                    pos += 8 + size + (size & 1);
                }

                return fmt ? "WAV without a data chunk" : "WAV without a fmt chunk";
            }
        }
    }

    // ====================================================================== strict JSON

    public enum JsonKind
    {
        Object,
        Array,
        String,
        Number,
        Bool,
        Null,
    }

    public sealed class JsonNode
    {
        public JsonKind Kind;
        public int Line;
        public string Text;
        public double Number;
        public bool Bool;
        public List<KeyValuePair<string, JsonNode>> Members;
        public List<JsonNode> Items;

        /// <summary>The first member of that name (duplicates are reported by the parser).</summary>
        public JsonNode Get(string name)
        {
            if (Members == null) return null;
            foreach (KeyValuePair<string, JsonNode> m in Members) if (m.Key == name) return m.Value;
            return null;
        }
    }

    public sealed class JsonException : Exception
    {
        public int Line;

        public JsonException(string message, int line) : base(message)
        {
            Line = line;
        }
    }

    /// <summary>A strict RFC 8259 parser that keeps line numbers and reports duplicate member names
    /// ("line|message" entries in <c>problems</c>) instead of silently keeping one of them.</summary>
    public static class Json
    {
        public static JsonNode Parse(string text, List<string> problems)
        {
            int i = 0, line = 1;
            Skip(text, ref i, ref line);
            JsonNode node = Value(text, ref i, ref line, problems, 0);
            Skip(text, ref i, ref line);
            if (i < text.Length) throw new JsonException("unexpected text after the end of the JSON value", line);
            return node;
        }

        private static void Skip(string s, ref int i, ref int line)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\n') line++;
                else if (c != ' ' && c != '\t' && c != '\r') return;
                i++;
            }
        }

        private static JsonNode Value(string s, ref int i, ref int line, List<string> problems, int depth)
        {
            if (depth > 64) throw new JsonException("nested too deeply", line);
            if (i >= s.Length) throw new JsonException("unexpected end of file", line);
            JsonNode node = new JsonNode();
            node.Line = line;
            char c = s[i];
            if (c == '{')
            {
                node.Kind = JsonKind.Object;
                node.Members = new List<KeyValuePair<string, JsonNode>>();
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                i++;
                Skip(s, ref i, ref line);
                if (i < s.Length && s[i] == '}') { i++; return node; }
                while (true)
                {
                    Skip(s, ref i, ref line);
                    if (i < s.Length && s[i] == '}') throw new JsonException("a comma after the last member", line);
                    if (i >= s.Length || s[i] != '"') throw new JsonException("expected a member name in quotes", line);
                    int nameLine = line;
                    string name = Str(s, ref i, ref line);
                    if (!seen.Add(name)) problems.Add(nameLine + "|duplicate member name \"" + name + "\" in one object");
                    Skip(s, ref i, ref line);
                    if (i >= s.Length || s[i] != ':') throw new JsonException("expected ':' after a member name", line);
                    i++;
                    Skip(s, ref i, ref line);
                    node.Members.Add(new KeyValuePair<string, JsonNode>(name, Value(s, ref i, ref line, problems, depth + 1)));
                    Skip(s, ref i, ref line);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return node; }
                    if (i >= s.Length) throw new JsonException("unexpected end of file (an object is not closed)", line);
                    throw new JsonException("expected ',' or '}' (a missing comma or quote?)", line);
                }
            }

            if (c == '[')
            {
                node.Kind = JsonKind.Array;
                node.Items = new List<JsonNode>();
                i++;
                Skip(s, ref i, ref line);
                if (i < s.Length && s[i] == ']') { i++; return node; }
                while (true)
                {
                    Skip(s, ref i, ref line);
                    if (i < s.Length && s[i] == ']') throw new JsonException("a comma after the last item", line);
                    node.Items.Add(Value(s, ref i, ref line, problems, depth + 1));
                    Skip(s, ref i, ref line);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return node; }
                    if (i >= s.Length) throw new JsonException("unexpected end of file (an array is not closed)", line);
                    throw new JsonException("expected ',' or ']' (a missing comma?)", line);
                }
            }

            if (c == '"')
            {
                node.Kind = JsonKind.String;
                node.Text = Str(s, ref i, ref line);
                return node;
            }

            if (Word(s, ref i, "true")) { node.Kind = JsonKind.Bool; node.Bool = true; return node; }
            if (Word(s, ref i, "false")) { node.Kind = JsonKind.Bool; return node; }
            if (Word(s, ref i, "null")) { node.Kind = JsonKind.Null; return node; }

            Match m = Regex.Match(s.Substring(i, Math.Min(64, s.Length - i)), "^-?(0|[1-9][0-9]*)(\\.[0-9]+)?([eE][+-]?[0-9]+)?", RegexOptions.CultureInvariant);
            if (m.Success && m.Length > 0)
            {
                node.Kind = JsonKind.Number;
                node.Number = double.Parse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                i += m.Length;
                return node;
            }

            throw new JsonException("unexpected character '" + c + "'", line);
        }

        private static bool Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false;
            i += w.Length;
            return true;
        }

        private static string Str(string s, ref int i, ref int line)
        {
            int startLine = line;
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '"') { i++; return sb.ToString(); }
                if (c < 0x20)
                {
                    throw new JsonException("a raw control character (code " + (int)c + ") inside a string; write it as \\n, \\t...", line);
                }

                if (c == '\\')
                {
                    if (i + 1 >= s.Length) break;
                    char e = s[i + 1];
                    i += 2;
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length || !Regex.IsMatch(s.Substring(i, 4), "^[0-9A-Fa-f]{4}$")) throw new JsonException("bad \\u escape", line);
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default:
                            throw new JsonException("unknown escape \\" + e, line);
                    }

                    continue;
                }

                sb.Append(c);
                i++;
            }

            throw new JsonException("a string that starts on line " + startLine + " is not closed", line);
        }
    }
}
