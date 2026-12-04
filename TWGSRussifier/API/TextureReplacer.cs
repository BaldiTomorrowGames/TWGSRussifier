using System;
using System.Collections.Generic;
using System.IO;
using MTM101BaldAPI.AssetTools;
using TWGSRussifier.Tables;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Replaces the pixels of game textures with the mod's PNG files (by texture name). Every file is read from disk
    /// once; the loaded image and its copies converted to the game textures' formats are kept, so a texture that Unity
    /// reloads with a scene (main-menu buttons, the credits picture) is replaced again without touching the disk.
    /// </summary>
    internal sealed class TextureReplacer
    {
        private const string OwnSuffix = " (TWGSRussifier)";

        internal sealed class Entry
        {
            public string Name = string.Empty;
            public string File = string.Empty;
            public Texture2D Source = null!;
            public readonly Dictionary<TextureFormat, Texture2D> ByFormat = new Dictionary<TextureFormat, Texture2D>();
            /// <summary>Instance ids of the game textures this file has replaced at least once.</summary>
            public readonly HashSet<int> ReplacedIds = new HashSet<int>();
            /// <summary>Scene (or "loading") where the file first replaced a game texture; null while it has replaced none.</summary>
            public string? FirstMatch;
            /// <summary>True once a game texture of this name was found, whether or not it could be replaced.</summary>
            public bool NameFound;
            /// <summary>Reasons a game texture of this name was not replaced (size, format, mipmaps), without repeats.</summary>
            public readonly HashSet<string> Rejects = new HashSet<string>(StringComparer.Ordinal);
            /// <summary>Texture formats the file could not be converted to; not tried again.</summary>
            public readonly HashSet<TextureFormat> FailedFormats = new HashSet<TextureFormat>();
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly HashSet<int> _ownIds = new HashSet<int>();
        /// <summary>Instance ids of every game texture written so far (the first pass, then scene-only textures).</summary>
        private readonly HashSet<int> _knownTargets = new HashSet<int>();
        /// <summary>
        /// Instance ids of game textures the first pass matched by name but could not write (size, mipmaps, format).
        /// The reason was logged then; later passes skip them quietly instead of counting them as textures that
        /// appeared after loading.
        /// </summary>
        private readonly HashSet<int> _refusedAtFirstPass = new HashSet<int>();
        private bool _firstPassDone;

        public IEnumerable<Entry> Entries => _entries.Values;
        public int FileCount => _entries.Count;
        /// <summary>Files that found game textures of their name but replaced none of them (size, format, mipmaps ...).</summary>
        public IEnumerable<Entry> Rejected
        {
            get
            {
                foreach (Entry e in _entries.Values)
                {
                    if (e.FirstMatch == null && e.NameFound) yield return e;
                }
            }
        }
        public readonly List<string> LoadProblems = new List<string>();

        /// <summary>Reads every PNG under the folder once. Problems are logged as warnings and listed in the report.</summary>
        public void Load(string folder, string dataRoot)
        {
            string[] files = Directory.GetFiles(folder, "*.png", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string rel = ResourceService.Relative(dataRoot, file);
                if (_entries.TryGetValue(name, out Entry existing))
                {
                    Note($"Texture file {rel} ignored: {existing.File} has the same name and is used.");
                    continue;
                }

                Texture2D source;
                try
                {
                    source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!source.LoadImage(File.ReadAllBytes(file)))
                    {
                        UnityEngine.Object.Destroy(source);
                        Note($"Texture file {rel} could not be decoded as PNG; it is not used.");
                        continue;
                    }
                }
                catch (Exception e)
                {
                    Note($"Texture file {rel} could not be read ({e.GetType().Name}: {e.Message}); it is not used.");
                    continue;
                }

                Keep(source, name);
                var entry = new Entry { Name = name, File = rel, Source = source };
                entry.ByFormat[source.format] = source;
                _entries.Add(name, entry);
            }
        }

        /// <summary>
        /// Replaces every loaded game texture whose name has a file. Returns the number of game textures written.
        ///
        /// The first call (the end of loading) takes every texture of a matching name: these are the game's textures.
        /// Later calls (after scene loads, when Unity has reloaded a scene's textures with their original pixels) write
        /// only into the textures replaced before (same instance id) and into textures of
        /// <see cref="ResourceTables.SceneOnlyTextures"/> (game textures that exist only in their own scene). A texture
        /// created later with a mod file's name (another mod's or a user's file, for example a Level Studio poster
        /// named like a mod texture) is not the game's and is left alone; <see cref="SkippedLater"/> counts them.
        /// </summary>
        public int ApplyAll(string where)
        {
            int written = 0;
            SkippedLater = 0;
            SkippedNames.Clear();
            if (_entries.Count == 0) return 0;

            bool firstPass = !_firstPassDone;
            _firstPassDone = true;
            foreach (Texture2D target in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (target == null) continue;
                int id = target.GetInstanceID();
                if (_ownIds.Contains(id)) continue;
                if (!_entries.TryGetValue(target.name, out Entry entry)) continue;
                if (!firstPass && _refusedAtFirstPass.Contains(id)) continue;
                if (!firstPass && !_knownTargets.Contains(id) && !ResourceTables.SceneOnlyTextures.ContainsKey(entry.Name))
                {
                    SkippedLater++;
                    SkippedNames.Add(entry.Name);
                    continue;
                }

                entry.NameFound = true;
                if (!Replace(entry, target))
                {
                    if (firstPass) _refusedAtFirstPass.Add(id);
                    continue;
                }
                _knownTargets.Add(id);
                written++;
                // A file counts as used only once a replacement succeeded; a file whose every game texture refused
                // it is reported as rejected.
                if (entry.FirstMatch == null) entry.FirstMatch = where;
            }

            return written;
        }

        /// <summary>Textures the last <see cref="ApplyAll"/> left alone because they appeared after loading.</summary>
        public int SkippedLater { get; private set; }

        /// <summary>The names of those textures (sorted for the log).</summary>
        public readonly SortedSet<string> SkippedNames = new SortedSet<string>(StringComparer.Ordinal);

        private bool Replace(Entry entry, Texture2D target)
        {
            if (target.width != entry.Source.width || target.height != entry.Source.height)
            {
                Reject(entry, $"size: the game's texture is {target.width}x{target.height}, the file is {entry.Source.width}x{entry.Source.height}");
                return false;
            }

            if (target.mipmapCount != 1)
            {
                Reject(entry, $"the game's texture has {target.mipmapCount} mipmap levels, the file has 1");
                return false;
            }

            Texture2D? source = SourceIn(entry, target.format);
            if (source == null) return false;

            try
            {
                if (!AssetLoader.ReplaceTexture(target, source))
                {
                    Reject(entry, $"the Dev API refused the copy into {target.format}");
                    return false;
                }
            }
            catch (Exception e)
            {
                Reject(entry, $"the copy into {target.format} failed ({e.GetType().Name}: {e.Message})");
                return false;
            }

            entry.ReplacedIds.Add(target.GetInstanceID());
            return true;
        }

        private Texture2D? SourceIn(Entry entry, TextureFormat format)
        {
            if (entry.ByFormat.TryGetValue(format, out Texture2D converted)) return converted;
            // A format that failed once fails again; do not convert (and allocate a copy) on every scene load.
            if (entry.FailedFormats.Contains(format)) return null;

            Texture2D? copy = null;
            try
            {
                // AttemptConvertTo destroys its input, so it gets a copy of the kept image.
                copy = new Texture2D(entry.Source.width, entry.Source.height, entry.Source.format, false);
                copy.SetPixels32(entry.Source.GetPixels32());
                copy.Apply();
                converted = AssetLoader.AttemptConvertTo(copy, format);
            }
            catch (Exception e)
            {
                // The copy may already be destroyed by AttemptConvertTo (Unity's null check covers that).
                if (copy != null) UnityEngine.Object.Destroy(copy);
                entry.FailedFormats.Add(format);
                Reject(entry, $"conversion to {format} failed ({e.GetType().Name}: {e.Message})");
                return null;
            }

            Keep(converted, entry.Name);
            entry.ByFormat[format] = converted;
            return converted;
        }

        private void Keep(Texture2D texture, string name)
        {
            // Renamed so that nothing that looks textures up by name (this class, the Dev API, other mods) takes the
            // mod's copy for the game's texture; kept across scene changes.
            texture.name = name + OwnSuffix;
            texture.filterMode = FilterMode.Point;
            texture.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            _ownIds.Add(texture.GetInstanceID());
        }

        private static void Reject(Entry entry, string reason)
        {
            if (entry.Rejects.Add(reason))
            {
                Logger.Warning($"Texture '{entry.Name}' ({entry.File}) not replaced: {reason}.");
            }
        }

        private void Note(string message)
        {
            LoadProblems.Add(message);
            Logger.Warning(message);
        }
    }
}
