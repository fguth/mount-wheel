using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace MountSelector
{
    // F11 > Control Options > Export. Match stable GW2 action IDs because
    // names are localized. Exports describe a saved profile, not live controls.
    internal static class MountBindings
    {
        private const int MountDismount = 152;
        private static readonly Dictionary<int, string> Mounts = new Dictionary<int, string>
        {
            [MountDismount] = "dismount",
            [155] = "raptor", [156] = "springer", [157] = "skimmer",
            [158] = "jackal", [159] = "griffon", [161] = "roller_beetle",
            [169] = "warclaw", [170] = "skyscale", [203] = "turtle"
        };

        // F11 lists the individual actions in ID order. Neither the atlas
        // cells nor the player's clockwise layout determine settings order.
        internal static readonly Mount[] ControlOrder = Mounts
            .Where(action => action.Key != MountDismount).OrderBy(action => action.Key)
            .Select(action => Mount.All.Single(m => m.Id == action.Value)).ToArray();

        internal static IReadOnlyDictionary<string, string> Read(Stream input)
        {
            var candidates = new Dictionary<int, string[]>();
            var owners = new Dictionary<string, int>();
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 256 * 1024,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };
            using (var xml = XmlReader.Create(input, settings))
            {
                while (xml.Read())
                {
                    if (xml.NodeType == XmlNodeType.XmlDeclaration || xml.NodeType == XmlNodeType.EndElement) continue;
                    if (xml.NodeType != XmlNodeType.Element || xml.NamespaceURI.Length != 0)
                        throw new InvalidDataException("Expected a GW2 input bindings export.");
                    if (xml.Depth == 0 && xml.Name == "InputBindings") continue;
                    if (xml.Depth != 1 || xml.Name != "action" || !Number(xml["id"], out var id) || candidates.ContainsKey(id))
                        throw new InvalidDataException("Expected unique GW2 actions.");

                    // An exported secondary slot can exist without a primary.
                    var slots = new[] { Shortcut(xml, ""), Shortcut(xml, "2") };
                    candidates.Add(id, slots);
                    foreach (var key in slots)
                    {
                        if (key == null) continue;
                        // A shortcut shared with another action is ambiguous,
                        // even if the other action is outside the mount list.
                        owners[key] = owners.TryGetValue(key, out var previous) && previous != id ? -1 : id;
                    }
                }
            }

            var result = new Dictionary<string, string>();
            foreach (var mount in Mounts)
            {
                if (!candidates.TryGetValue(mount.Key, out var slots)) continue;
                foreach (var key in slots)
                {
                    if (key == null || owners[key] != mount.Key) continue;
                    result.Add(mount.Value, key);
                    break;
                }
            }
            // Some exports omit unchanged defaults. Do not resurrect X when
            // the user explicitly unbound 152, mapped it to a mouse button,
            // or reassigned X. An empty import must stay empty.
            if (result.Count > 0 && !candidates.ContainsKey(MountDismount) && !owners.ContainsKey("X"))
                result.Add("dismount", "X");
            return result;
        }

        private static bool Number(string value, out int number) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number);

        private static string Shortcut(XmlReader xml, string suffix)
        {
            if (xml["device" + suffix] != "Keyboard" || !Number(xml["button" + suffix], out var button) ||
                !Number(xml["mod" + suffix] ?? "0", out var mod) || mod > 7) return null;

            // GW2 exports physical positions and Shift as separate fields.
            // Keep the ANSI backslash (scan 0x2B) and ISO extra key (0x56)
            // distinct. As with letters, review the preview on other layouts.
            string key;
            if (button >= 48 && button <= 57) key = "D" + (char)button;
            else if (button >= 65 && button <= 90) key = ((char)button).ToString();
            else if (button >= 32 && button <= 43) key = "F" + (button - 31).ToString(CultureInfo.InvariantCulture);
            else if (button >= 95 && button <= 104) key = "NumPad" + (button - 95).ToString(CultureInfo.InvariantCulture);
            else key = button switch
            {
                3 => "OemQuotes",
                4 => "OemPipe",
                6 => "OemComma",
                7 => "OemMinus",
                8 => "OemPlus",
                10 => "OemOpenBrackets",
                12 => "OemPeriod",
                13 => "OemCloseBrackets",
                14 => "OemSemicolon",
                15 => "OemQuestion",
                17 => "OemTilde",
                91 => "Add",
                94 => "Multiply",
                106 => "Subtract",
                111 => "OemBackslash",
                _ => null
            };
            if (key == null) return null;

            // GW2 uses Shift=1, Ctrl=2, Alt=4. Blish HUD uses different bits.
            if ((mod & 4) != 0 && key == "F4") return null;
            return ((mod & 2) != 0 ? "Ctrl+" : "") + ((mod & 4) != 0 ? "Alt+" : "") +
                   ((mod & 1) != 0 ? "Shift+" : "") + key;
        }
    }
}
