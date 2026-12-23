using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace MountSelector
{
    internal static class ImportChecks
    {
        private static IReadOnlyDictionary<string, string> Parse(string xml)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
            var result = MountBindings.Read(stream);
            if (!stream.CanRead) throw new Exception("Importer closed the caller's stream");
            return result;
        }

        private static IReadOnlyDictionary<string, string> Profile(string actions) =>
            Parse("<InputBindings>" + actions + "</InputBindings>");

        private static void Invalid(string xml)
        {
            try { Parse(xml); }
            catch (XmlException) { return; }
            catch (InvalidDataException) { return; }
            throw new Exception("Expected invalid input bindings to be rejected");
        }

        private static void Expect(bool ok, string message)
        {
            if (!ok) throw new Exception("Import failed for " + message);
        }

        internal static void Run()
        {
            var all = Profile("""
                <!-- Localized labels do not affect action IDs. -->
                <action name="Rapace" id="155" device="Keyboard" button="49" mod="2"/>
                <action id="156" device="Keyboard" button="48" mod="1"/>
                <action id="157" device="Keyboard" button="90" mod="4"/>
                <action id="158" device="Keyboard" button="65" mod="7"/>
                <action id="159" device="Keyboard" button="32" mod="3"/>
                <action id="161" device="Keyboard" button="43" mod="5"/>
                <action id="169" device="Keyboard" button="104" mod="6"/>
                <action id="170" device="Keyboard" button="95"/>
                <action id="203" device2="Keyboard" button2="57" mod2="0"/>
                <action id="152" name="Mount/Dismount" device="Keyboard" button="88"/>
                <action id="208" name="Skyscale Leap" device="Keyboard" button="86"/>
                """);
            Expect(all.Count == 10 && all["dismount"] == "X", "specific and generic toggles");
            Expect(all["raptor"] == "Ctrl+D1" && all["springer"] == "Shift+D0", "number row");
            Expect(all["skimmer"] == "Alt+Z" && all["jackal"] == "Ctrl+Alt+Shift+A", "letters");
            Expect(all["griffon"] == "Ctrl+Shift+F1" && all["roller_beetle"] == "Alt+Shift+F12", "function keys");
            Expect(all["warclaw"] == "Ctrl+Alt+NumPad9" && all["skyscale"] == "NumPad0", "keypad");
            Expect(all["turtle"] == "D9", "secondary only");

            var backslash = Profile("""
                <action id="157" device="Keyboard" button="4" mod="1"/>
                <action id="158" device2="Keyboard" button2="111" mod2="1"/>
                <action id="159" device="Keyboard" button="4"/>
                """);
            Expect(backslash["skimmer"] == "Shift+OemPipe", "Skimmer on Shift + ANSI backslash");
            Expect(backslash["jackal"] == "Shift+OemBackslash", "Shift + ISO backslash in secondary slot");
            Expect(backslash["griffon"] == "OemPipe", "unmodified backslash is a distinct shortcut");

            var conflicting = Profile("""
                <action id="157" device="Keyboard" button="111" mod="1" device2="Keyboard" button2="4" mod2="1"/>
                <action id="0" device="Keyboard" button="111" mod="1"/>
                """);
            Expect(conflicting["skimmer"] == "Shift+OemPipe", "conflicting ISO key falls back to ANSI key");

            foreach (var (button, name) in new[]
            {
                (3, "OemQuotes"), (6, "OemComma"), (7, "OemMinus"), (8, "OemPlus"),
                (10, "OemOpenBrackets"), (12, "OemPeriod"), (13, "OemCloseBrackets"),
                (14, "OemSemicolon"), (15, "OemQuestion"), (17, "OemTilde"), (111, "OemBackslash")
            })
                Expect(Profile($"<action id='157' device='Keyboard' button='{button}' mod='3'/>")["skimmer"]
                    == "Ctrl+Shift+" + name, "punctuation key " + name);

            var fallback = Profile("""
                <action id="155" device="Keyboard" button="51" device2="Keyboard" button2="91"/>
                <action id="156" device="Keyboard" button="52" device2="Keyboard" button2="94"/>
                <action id="157" device="Keyboard" button="52"/>
                <action id="158" device="Mouse" button="3" mod="2" device2="Keyboard" button2="106" mod2="1"/>
                <action id="159" device="Keyboard" button="68" device2="Keyboard" button2="67"/>
                <action id="161" device="Keyboard" button="53" device2="Keyboard" button2="53"/>
                <action id="0" device2="Keyboard" button2="51"/>
                """);
            Expect(fallback.Count == 6 && !fallback.ContainsKey("skimmer"), "ambiguous mount is omitted");
            Expect(fallback["dismount"] == "X", "omitted default when X is free");
            Expect(fallback["raptor"] == "Add" && fallback["springer"] == "Multiply", "conflicts with any action");
            Expect(fallback["jackal"] == "Shift+Subtract", "independent secondary fields");
            Expect(fallback["griffon"] == "D" && fallback["roller_beetle"] == "D5", "primary preference");

            const string raptor = "<action id='155' device='Keyboard' button='49'/>";
            Expect(!Profile(raptor + "<action id='152'/>").ContainsKey("dismount"), "explicitly unbound");
            Expect(!Profile(raptor + "<action id='152' device='Mouse' button='3'/>").ContainsKey("dismount"),
                "unsupported generic action never falls back to X");
            Expect(!Profile(raptor + "<action id='52' device='Keyboard' button='88'/>").ContainsKey("dismount"),
                "omitted default conflicts with another action");
            Expect(!Profile(raptor + "<action id='152' device='Keyboard' button='49'/>").ContainsKey("dismount"),
                "shared individual key");
            Expect(Profile(raptor + "<action id='152' device='Keyboard' button='49' device2='Keyboard' button2='83' mod2='1'/>")
                ["dismount"] == "Shift+S", "use conflict-free secondary generic");
            Expect(Profile("<action id='152' device='Keyboard' button='88' mod='4'/>")["dismount"] == "Alt+X",
                "custom generic key");
            Expect(Profile("").Count == 0, "empty profile has no inferred defaults");

            foreach (var fields in new[]
            {
                "device='None'", "device='Mouse' button='1'", "device='Keyboard'", "button='49'",
                "device='Keyboard' button='48' mod='8'", "device='Keyboard' button='48' mod='-1'",
                "device='Keyboard' button='48' mod='Shift'", "device='Keyboard' button='2147483648'",
                "device='Keyboard' button='35' mod='4'", "device='Keyboard' button='35' mod='7'",
                "device='Keyboard' button='2'", "device='Keyboard' button='109'", "device='Keyboard' button='44'"
            })
                Expect(Profile($"<action id='155' {fields}/>").Count == 0, fields);

            Invalid("<Other/>");
            Invalid("<InputBindings xmlns='other'/>");
            Invalid("<InputBindings><action id='155'/><action id='155'/></InputBindings>");
            Invalid("<InputBindings><action id='155'><action id='156'/></action></InputBindings>");
            Invalid("<InputBindings><action id='unknown'/></InputBindings>");
            Invalid("<InputBindings><action id='155' device='Keyboard' button='49'/>");
            Invalid("<!DOCTYPE InputBindings [<!ENTITY x '49'>]><InputBindings/>");
            Invalid("<InputBindings><!--" + new string('a', 262144) + "--></InputBindings>");
        }
    }
}
