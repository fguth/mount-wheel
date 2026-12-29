using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Xml;
using Blish_HUD.Input;
using Microsoft.Xna.Framework.Input;
using KeyboardKey = Microsoft.Xna.Framework.Input.Keys;

namespace MountSelector
{
    internal sealed class Profile
    {
        private const int MaxBytes = 256 * 1024;
        private const string Missing = "Export controls in GW2 first.";
        internal readonly string Message;
        internal readonly IReadOnlyDictionary<string, KeyBinding> Keys;
        private readonly MountBindings.RetainedKeys _retained;

        private Profile(string message, Dictionary<string, KeyBinding> keys = null, MountBindings.RetainedKeys retained = null)
        {
            Message = message;
            Keys = keys ?? new Dictionary<string, KeyBinding>();
            _retained = retained;
        }

        internal KeyBinding Preview(string id, KeyBinding saved)
        {
            if (!Keys.TryGetValue(id, out var key))
            {
                var mod = saved.ModifierKeys;
                var chord = MountBindings.Format(saved.PrimaryKey.ToString(), (mod & ModifierKeys.Ctrl) != 0,
                    (mod & ModifierKeys.Alt) != 0, (mod & ModifierKeys.Shift) != 0);
                if (_retained?.Keep(id, chord) != true) return new KeyBinding();
                key = saved;
            }
            // The editor mutates its copy before Apply or Cancel is pressed.
            return new KeyBinding(key.ModifierKeys, key.PrimaryKey);
        }

        // Called only on request. Never fall back to an older profile when
        // the latest export is incomplete, invalid or has no wheel bindings.
        internal static Profile ReadLatest()
        {
            try
            {
                var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(documents)) return new Profile(Missing);
                var folder = new DirectoryInfo(documents);
                foreach (var child in new[] { "Guild Wars 2", "InputBinds" })
                {
                    if (!folder.Exists || Linked(folder)) return new Profile(Missing);
                    folder = new DirectoryInfo(Path.Combine(folder.FullName, child));
                }
                if (!folder.Exists || Linked(folder)) return new Profile(Missing);

                FileInfo latest = null;
                foreach (var file in folder.EnumerateFiles("*", SearchOption.TopDirectoryOnly))
                {
                    if (!file.Extension.Equals(".xml", StringComparison.OrdinalIgnoreCase) || Linked(file)) continue;
                    if (latest == null || file.LastWriteTimeUtc > latest.LastWriteTimeUtc ||
                        (file.LastWriteTimeUtc == latest.LastWriteTimeUtc && string.CompareOrdinal(file.Name, latest.Name) < 0))
                        latest = file;
                }
                if (latest == null) return new Profile(Missing);

                latest.Refresh();
                if (!latest.Exists || Linked(latest)) return new Profile("Export changed. Try again.");
                byte[] data;
                using (var reader = new BinaryReader(latest.OpenRead())) data = reader.ReadBytes(MaxBytes + 1);
                if (data.Length > MaxBytes) return new Profile("Export too large. Re-export in GW2.");
                using var input = new MemoryStream(data, writable: false);
                var keys = new Dictionary<string, KeyBinding>();
                var bindings = MountBindings.Read(input, out var retained);
                foreach (var pair in bindings)
                {
                    var parts = pair.Value.Split('+');
                    int last = parts.Length - 1;
                    var flags = ModifierKeys.None;
                    if (last > 0 && !Enum.TryParse(string.Join(",", parts, 0, last), out flags)) continue;
                    if (Enum.TryParse(parts[last], out KeyboardKey key) && key != KeyboardKey.None)
                        keys.Add(pair.Key, new KeyBinding(flags, key));
                }
                if (keys.Count == 0) return new Profile("No usable wheel shortcuts found.");
                int mounts = MountBindings.ControlOrder.Count(m => keys.ContainsKey(m.Id));
                int skills = MountBindings.MasteryOrder.Count(m => keys.ContainsKey(m.Id));
                var actions = new List<string>();
                if (mounts > 0) actions.Add($"{mounts} mount{(mounts == 1 ? "" : "s")}");
                if (skills > 0) actions.Add($"{skills} skill{(skills == 1 ? "" : "s")}");
                var summary = actions.Count == 0 ? "Dismount only" : string.Join(" + ", actions);
                return new Profile($"{ShortName(latest)} · {summary}", keys, retained);
            }
            catch (Exception error) when (error is XmlException || error is InvalidDataException)
            {
                return new Profile("Invalid file. Re-export in GW2.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is SecurityException || error is ArgumentException || error is NotSupportedException)
            {
                return new Profile("Can't read export. Try again.");
            }
        }

        private static bool Linked(FileSystemInfo entry) => (entry.Attributes & FileAttributes.ReparsePoint) != 0;

        private static string ShortName(FileInfo file)
        {
            var name = Path.GetFileNameWithoutExtension(file.Name);
            var letters = name.Substring(0, Math.Min(name.Length, 20)).ToCharArray();
            for (var i = 0; i < letters.Length; i++)
                if (!char.IsLetterOrDigit(letters[i]) && " ._-".IndexOf(letters[i]) < 0) letters[i] = '_';
            return new string(letters) + (name.Length > letters.Length ? "…" : "") + ".xml";
        }
    }
}
