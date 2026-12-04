using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TWGSRussifier.Tables;
using UnityEngine.SceneManagement;

namespace TWGSRussifier.API
{
    /// <summary>
    /// The mod's textures and sounds. <see cref="LoadAndApply"/> is the single entry point (called once from the Dev
    /// API's assets-loaded event): it reads every file once, applies it to everything loaded, writes the resource
    /// report and then applies the same files again after every scene load, because Unity reloads a scene's own assets
    /// (main-menu buttons, the credits picture, sound objects) with their original data. After the first pass only the
    /// textures written then and the scene-only textures are written again (see <see cref="TextureReplacer.ApplyAll"/>).
    /// </summary>
    internal static class ResourceService
    {
        private static TextureReplacer? _textures;
        private static SoundReplacer? _sounds;
        private static bool _started;

        /// <summary>
        /// Loads and applies the textures and sounds; yields the loading-screen captions of its two steps.
        /// </summary>
        public static IEnumerable<string> LoadAndApply(string modPath)
        {
            if (_started)
            {
                Logger.Error("The resource service was started twice; the second start is ignored.");
                yield break;
            }

            _started = true;

            yield return "Загрузка текстур...";
            int texturesWritten = Guarded("textures", () => StartTextures(modPath));

            yield return "Загрузка звуков...";
            int soundsChanged = Guarded("sounds", () => StartSounds(modPath));

            Guarded("report", () => { Report(texturesWritten, soundsChanged); return 0; });

            if (_textures != null || _sounds != null)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
        }

        private static int Guarded(string what, Func<int> step)
        {
            try
            {
                return step();
            }
            catch (Exception e)
            {
                Logger.Error($"The mod's {what} could not be loaded or applied.", e);
                return 0;
            }
        }

        private static int StartTextures(string modPath)
        {
            if (!ConfigManager.AreTexturesEnabled())
            {
                Logger.Info("Texture replacement is off in the config.");
                return 0;
            }

            string folder = Path.Combine(modPath, ResourceTables.TextureFolder);
            if (!Directory.Exists(folder))
            {
                Logger.Warning($"Texture folder not found: {folder}. Textures are not replaced.");
                return 0;
            }

            var textures = new TextureReplacer();
            textures.Load(folder, modPath);
            _textures = textures;
            return textures.ApplyAll("loading");
        }

        private static int StartSounds(string modPath)
        {
            if (!ConfigManager.AreSoundsEnabled())
            {
                Logger.Info("Sound replacement is off in the config.");
                return 0;
            }

            string folder = Path.Combine(modPath, ResourceTables.AudioFolder);
            if (!Directory.Exists(folder))
            {
                Logger.Warning($"Audio folder not found: {folder}. Sounds are not replaced.");
                return 0;
            }

            var sounds = new SoundReplacer();
            sounds.Load(folder, modPath);
            _sounds = sounds;
            return sounds.ApplyAll("loading");
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string where = "scene " + scene.name;
            try
            {
                var before = Unmatched();
                int textures = _textures?.ApplyAll(where) ?? 0;
                int sounds = _sounds?.ApplyAll(where) ?? 0;
                var now = Unmatched();
                Logger.Info($"Scene {scene.name} loaded: {textures} game textures written, {sounds} sound references changed.");
                if (_textures != null && _textures.SkippedLater > 0)
                {
                    // Not the game's: created after loading (another mod's or a user's texture with a mod file's name).
                    Logger.Info($"Scene {scene.name}: {_textures.SkippedLater} textures named like mod files appeared after loading and were left alone: " +
                                string.Join(", ", _textures.SkippedNames) + ".");
                }

                foreach (string file in before.Except(now))
                {
                    Logger.Info($"{file} matched for the first time in scene {scene.name}.");
                }

                if (_textures != null)
                {
                    foreach (TextureReplacer.Entry e in _textures.Entries)
                    {
                        // A rejected file (name found) already got its reasons as warnings.
                        if (e.FirstMatch == null && !e.NameFound && ResourceTables.SceneOnlyTextures.TryGetValue(e.Name, out string sceneName) &&
                            string.Equals(sceneName, scene.name, StringComparison.Ordinal))
                        {
                            Logger.Warning($"{e.File} matches no game texture although its scene {scene.name} is loaded.");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.Error($"Textures and sounds could not be applied after loading scene {scene.name}.", e);
            }
        }

        private static HashSet<string> Unmatched()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (_textures != null) foreach (TextureReplacer.Entry e in _textures.Entries) if (e.FirstMatch == null) set.Add(e.File);
            if (_sounds != null) foreach (SoundReplacer.Entry e in _sounds.Entries) if (e.FirstMatch == null) set.Add(e.File);
            return set;
        }

        /// <summary>The verbose per-file report, the always-written summary, and one warning for files that matched nothing.</summary>
        private static void Report(int texturesWritten, int soundsChanged)
        {
            var unmatched = new List<string>();
            var later = new List<string>();
            var problems = new List<string>();

            if (_textures != null)
            {
                problems.AddRange(_textures.LoadProblems);
                var sb = new StringBuilder("Texture report (file: game textures replaced, rejects):");
                foreach (TextureReplacer.Entry e in _textures.Entries.OrderBy(e => e.File, StringComparer.Ordinal))
                {
                    sb.Append("\n  ").Append(e.File).Append(": ").Append(e.ReplacedIds.Count);
                    if (e.Rejects.Count > 0) sb.Append("; ").Append(string.Join("; ", e.Rejects.ToArray()));
                    if (e.FirstMatch == null && e.NameFound)
                    {
                        sb.Append(" (rejected by every game texture of its name)");
                    }
                    else if (e.FirstMatch == null)
                    {
                        if (ResourceTables.SceneOnlyTextures.TryGetValue(e.Name, out string scene))
                        {
                            sb.Append(" (expected with scene ").Append(scene).Append(')');
                            later.Add(e.File);
                        }
                        else
                        {
                            sb.Append(" (matches no game texture)");
                            unmatched.Add(e.File);
                        }
                    }
                }

                Logger.Info(sb.ToString());
            }

            if (_sounds != null)
            {
                problems.AddRange(_sounds.LoadProblems);
                var sb = new StringBuilder("Sound report (file: sound objects; other references):");
                foreach (SoundReplacer.Entry e in _sounds.Entries.OrderBy(e => e.File, StringComparer.Ordinal))
                {
                    sb.Append("\n  ").Append(e.File).Append(": ")
                        .Append(e.SoundObjects.Count > 0 ? string.Join(",", e.SoundObjects.OrderBy(x => x, StringComparer.Ordinal).ToArray()) : "-")
                        .Append("; ")
                        .Append(e.References.Count > 0 ? string.Join(",", e.References.OrderBy(x => x, StringComparer.Ordinal).ToArray()) : "-");
                    if (e.FirstMatch == null)
                    {
                        sb.Append(" (matches no game sound)");
                        unmatched.Add(e.File);
                    }
                }

                Logger.Info(sb.ToString());
            }

            int textureFiles = _textures?.FileCount ?? 0;
            int textureUsed = _textures?.Entries.Count(e => e.FirstMatch != null) ?? 0;
            string[] textureRejected = _textures?.Rejected.Select(e => e.File).OrderBy(f => f, StringComparer.Ordinal).ToArray() ?? new string[0];
            int textureInstances = _textures?.Entries.Sum(e => e.ReplacedIds.Count) ?? 0;
            int soundFiles = _sounds?.FileCount ?? 0;
            int soundUsed = _sounds?.Entries.Count(e => e.FirstMatch != null) ?? 0;
            int soundObjects = _sounds?.Entries.Sum(e => e.SoundObjects.Count) ?? 0;
            int soundRefs = _sounds?.Entries.Sum(e => e.References.Count) ?? 0;

            Logger.ForceInfo(
                $"Resources: textures {(_textures == null ? "off" : $"{textureUsed} of {textureFiles} files used, {textureRejected.Length} rejected, {textureInstances} game textures replaced")}; " +
                $"sounds {(_sounds == null ? "off" : $"{soundUsed} of {soundFiles} files used, {soundObjects} sound objects and {soundRefs} other references replaced")}; " +
                $"{unmatched.Count} files match nothing, {later.Count} wait for their scene, {problems.Count} file problems.");
            Logger.Debug($"First pass: {texturesWritten} texture copies, {soundsChanged} sound references changed.");

            if (unmatched.Count > 0)
            {
                Logger.Warning($"Mod files that match nothing in the game ({unmatched.Count}): {string.Join(", ", unmatched.ToArray())}");
            }

            if (textureRejected.Length > 0)
            {
                // The reasons were logged per file when the game textures refused them.
                Logger.Warning($"Texture files not used because every game texture of their name refused them ({textureRejected.Length}): {string.Join(", ", textureRejected)}");
            }
        }

        internal static string Relative(string root, string file)
        {
            string rel = file.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? file.Substring(root.Length) : file;
            return rel.TrimStart('\\', '/').Replace('\\', '/');
        }
    }
}
