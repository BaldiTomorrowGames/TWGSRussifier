using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using MTM101BaldAPI.AssetTools;
using TWGSRussifier.Tables;
using UnityEngine;

namespace TWGSRussifier.API
{
    /// <summary>
    /// Replaces game sounds with the mod's audio files. Every file is loaded once into a clip cache at the end of
    /// loading; afterwards only references are changed, never the disk read:
    ///   SoundObject.soundClip, matched by the sound object's name or by its clip's name;
    ///   AudioSource.clip, matched by the clip's name (main-menu exit phrase, name-entry greeting);
    ///   serialized AudioClip / AudioClip[] fields of the game's components and assets (NameManager.audWelcome ...).
    /// Names are compared case-insensitively, after <see cref="ClipNames.ForMatching"/> (a Time Acceleration suffix is
    /// ignored). Only clips that come from the game's assets are swapped.
    /// </summary>
    internal sealed class SoundReplacer
    {
        internal sealed class Entry
        {
            public string Name = string.Empty;
            public string File = string.Empty;
            public AudioClip Clip = null!;
            public readonly HashSet<string> SoundObjects = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> References = new HashSet<string>(StringComparer.Ordinal);
            public string? FirstMatch;
        }

        private sealed class ClipField
        {
            public FieldInfo Field = null!;
            public bool IsArray;
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<int> _ownIds = new HashSet<int>();
        private List<KeyValuePair<Type, ClipField[]>>? _clipHolders;

        public IEnumerable<Entry> Entries => _entries.Values;
        public int FileCount => _entries.Count;
        public readonly List<string> LoadProblems = new List<string>();

        public void Load(string folder, string dataRoot)
        {
            string[] files = Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories);
            // Preferred extension first, then by path, so the choice between two files of one name is stable.
            var ordered = files
                .Select(f => new { File = f, Rank = Array.IndexOf(ResourceTables.AudioExtensions, Path.GetExtension(f).ToLowerInvariant()) })
                .OrderBy(x => x.Rank < 0 ? int.MaxValue : x.Rank)
                .ThenBy(x => x.File, StringComparer.Ordinal)
                .ToList();

            foreach (var item in ordered)
            {
                string rel = ResourceService.Relative(dataRoot, item.File);
                if (item.Rank < 0)
                {
                    Note($"Audio file {rel} ignored: the supported extensions are {string.Join(", ", ResourceTables.AudioExtensions)}.");
                    continue;
                }

                string name = Path.GetFileNameWithoutExtension(item.File);
                if (_entries.TryGetValue(name, out Entry existing))
                {
                    Note($"Audio file {rel} ignored: {existing.File} has the same name and is used.");
                    continue;
                }

                AudioClip clip;
                try
                {
                    clip = AssetLoader.AudioClipFromFile(item.File);
                }
                catch (Exception e)
                {
                    Note($"Audio file {rel} could not be loaded ({e.GetType().Name}: {e.Message}); the game's sound stays.");
                    continue;
                }

                if (clip == null)
                {
                    Note($"Audio file {rel} could not be loaded; the game's sound stays.");
                    continue;
                }

                // A readable file whose content the audio decoder cannot read still gives a clip, with no samples
                // (AssetLoader.AudioClipFromFile throws only when the file request fails). Only the clip's own getters
                // are asked: GetData fails for valid 32-bit integer WAVs, which must keep working.
                if (clip.samples <= 0 || clip.length <= 0f)
                {
                    Note($"Audio file {rel} decoded to an empty clip ({clip.samples} samples, {clip.length.ToString("0.00", CultureInfo.InvariantCulture)} s); the game's sound stays.");
                    UnityEngine.Object.Destroy(clip);
                    continue;
                }

                clip.name = name;
                clip.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                _ownIds.Add(clip.GetInstanceID());
                _entries.Add(name, new Entry { Name = name, File = rel, Clip = clip });
            }
        }

        /// <summary>Applies the cache to everything loaded now. Returns the number of references changed.</summary>
        public int ApplyAll(string where)
        {
            if (_entries.Count == 0) return 0;
            int changed = 0;

            foreach (SoundObject sound in Resources.FindObjectsOfTypeAll<SoundObject>())
            {
                if (sound == null) continue;
                Entry? entry = Find(sound.name);
                if (entry == null && sound.soundClip != null && !IsOwn(sound.soundClip)) entry = Find(sound.soundClip.name);
                if (entry == null) continue;

                Matched(entry, where);
                entry.SoundObjects.Add(sound.name);
                if (sound.soundClip != entry.Clip)
                {
                    sound.soundClip = entry.Clip;
                    changed++;
                }
            }

            foreach (AudioSource source in Resources.FindObjectsOfTypeAll<AudioSource>())
            {
                if (source == null || source.clip == null || IsOwn(source.clip) || Find(source.clip.name) == null) continue;
                AudioClip? swap = Swap(source.clip, where, "AudioSource " + Describe(source));
                if (swap == null) continue;

                changed++;
                if (!source.isPlaying)
                {
                    source.clip = swap;
                    continue;
                }

                // The source is busy. isPlaying is also true while it plays only a one-shot of another clip (its own
                // clip then stands at 0), so Play() is called only when its own clip is what plays: the playhead has
                // left 0. Otherwise Play() would start the newly assigned clip although nothing asked for it.
                float time = source.time;
                bool ownClipPlaying = time > 0f || source.timeSamples > 0;
                source.clip = swap;
                if (!ownClipPlaying)
                {
                    Logger.Info($"AudioSource {Describe(source)} is playing but its own clip stands at 0 s (a one-shot); clip {swap.name} assigned without Play.");
                    continue;
                }

                if (time >= swap.length)
                {
                    // The game's clip had already played past the end of the mod's clip: nothing is left to play.
                    Logger.Info($"AudioSource {Describe(source)} was at {time:0.00} s, past the end of {swap.name} ({swap.length:0.00} s); assigned without Play.");
                    continue;
                }

                // Keep it playing from the same moment, so a phrase that started in Awake does not restart.
                source.Play();
                source.time = time;
                Logger.Info($"AudioSource {Describe(source)} kept playing {swap.name} from {time:0.00} s.");
            }

            foreach (KeyValuePair<Type, ClipField[]> holder in ClipHolders())
            {
                foreach (UnityEngine.Object obj in Resources.FindObjectsOfTypeAll(holder.Key))
                {
                    if (obj == null) continue;
                    foreach (ClipField f in holder.Value)
                    {
                        changed += f.IsArray ? SwapArray(obj, f.Field, where) : SwapField(obj, f.Field, where);
                    }
                }
            }

            return changed;
        }

        private int SwapField(UnityEngine.Object obj, FieldInfo field, string where)
        {
            AudioClip? swap = Swap(field.GetValue(obj) as AudioClip, where, field.DeclaringType!.Name + "." + field.Name);
            if (swap == null) return 0;
            field.SetValue(obj, swap);
            return 1;
        }

        private int SwapArray(UnityEngine.Object obj, FieldInfo field, string where)
        {
            if (!(field.GetValue(obj) is AudioClip[] clips)) return 0;
            int changed = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip? swap = Swap(clips[i], where, field.DeclaringType!.Name + "." + field.Name + "[]");
                if (swap == null) continue;
                clips[i] = swap;
                changed++;
            }

            return changed;
        }

        /// <summary>The mod's clip for a game clip, or null when the clip is none, already the mod's, or has no file.</summary>
        private AudioClip? Swap(AudioClip? clip, string where, string holder)
        {
            if (clip == null || IsOwn(clip)) return null;
            Entry? entry = Find(clip.name);
            if (entry == null) return null;
            Matched(entry, where);
            entry.References.Add(holder);
            return entry.Clip;
        }

        private Entry? Find(string? name)
        {
            // A clip renamed by Time Acceleration ("..._TimeAcceleration_x3") is looked up by its original name.
            string? key = ClipNames.ForMatching(name);
            return key != null && _entries.TryGetValue(key, out Entry entry) ? entry : null;
        }

        private bool IsOwn(AudioClip clip) => _ownIds.Contains(clip.GetInstanceID());

        private static void Matched(Entry entry, string where)
        {
            if (entry.FirstMatch == null) entry.FirstMatch = where;
        }

        /// <summary>
        /// The game's MonoBehaviour and ScriptableObject types (SoundObject excepted) with serialized AudioClip or
        /// AudioClip[] fields, each with the fields it declares itself. Found once by reflection.
        /// </summary>
        private List<KeyValuePair<Type, ClipField[]>> ClipHolders()
        {
            if (_clipHolders != null) return _clipHolders;
            _clipHolders = new List<KeyValuePair<Type, ClipField[]>>();
            Type[] types;
            try
            {
                types = typeof(SoundObject).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                types = e.Types.Where(t => t != null).ToArray();
                Logger.Warning($"Some game types could not be read while looking for sound fields: {e.LoaderExceptions.FirstOrDefault()?.Message}");
            }

            foreach (Type type in types)
            {
                if (type == typeof(SoundObject) || type.IsGenericTypeDefinition) continue;
                if (!typeof(MonoBehaviour).IsAssignableFrom(type) && !typeof(ScriptableObject).IsAssignableFrom(type)) continue;

                ClipField[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(f => (f.FieldType == typeof(AudioClip) || f.FieldType == typeof(AudioClip[])) && IsSerialized(f))
                    .Select(f => new ClipField { Field = f, IsArray = f.FieldType.IsArray })
                    .ToArray();
                if (fields.Length > 0) _clipHolders.Add(new KeyValuePair<Type, ClipField[]>(type, fields));
            }

            Logger.Info("Sound fields replaced by name: " + string.Join(", ",
                _clipHolders.SelectMany(h => h.Value.Select(f => h.Key.Name + "." + f.Field.Name)).ToArray()));
            return _clipHolders;
        }

        private static bool IsSerialized(FieldInfo field)
        {
            if (field.IsInitOnly || field.IsNotSerialized) return false;
            return field.IsPublic || field.GetCustomAttributes(typeof(SerializeField), false).Length > 0;
        }

        private static string Describe(AudioSource source)
        {
            Transform t = source.transform;
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }

        private void Note(string message)
        {
            LoadProblems.Add(message);
            Logger.Warning(message);
        }
    }
}
