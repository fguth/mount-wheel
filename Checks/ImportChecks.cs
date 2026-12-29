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

        private static MountBindings.RetainedKeys Retain(string actions)
        {
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(
                "<InputBindings>" + actions + "</InputBindings>"));
            MountBindings.Read(input, out var retained);
            return retained;
        }

        private static void Fishing()
        {
            const string fishing = "<action id='204' name='Pêche' device='Keyboard' button='7' mod='2'/>";
            const string skiff = "<action id='205' device='Keyboard' button='48' mod='2'/>";
            const string raptor = "<action id='155' device='Keyboard' button='49'/>";
            const string shared = "<action id='196' name='Start Fishing' device='Keyboard' button='7' mod='2'/>";
            Expect(Array.TrueForAll(MountBindings.ControlOrder, m => m.Id != "fishing"),
                "Fishing stays outside the mount order");
            var fishOnly = Profile(fishing);
            Expect(fishOnly.Count == 1 && fishOnly["fishing"] == "Ctrl+OemMinus",
                "Start Fishing on Ctrl+minus, no default dismount");
            var partial = Retain(fishing);
            Expect(partial.Keep("raptor", "Ctrl+D1") && partial.Keep("dismount", "Alt+X") &&
                partial.Keep("skiff", "Ctrl+D0") && !partial.Keep("skiff", "Ctrl+OemMinus"),
                "Fishing-only export preserves independent bindings");
            Expect(Retain(skiff).Keep("fishing", "Ctrl+OemMinus") &&
                Retain(raptor).Keep("fishing", "Ctrl+OemMinus") &&
                !Retain(raptor + shared).Keep("fishing", "Ctrl+OemMinus"),
                "preserve omitted Fishing unless the shortcut was reassigned");
            Expect(!Retain(skiff + "<action id='204'/>").Keep("fishing", "Ctrl+OemMinus") &&
                !Retain(fishing + "<action id='205'/>").Keep("skiff", "Ctrl+D0"),
                "explicitly unbinding one mastery clears its own row");
            var both = Profile(fishing + skiff);
            Expect(both.Count == 2 && both["fishing"] == "Ctrl+OemMinus" && both["skiff"] == "Ctrl+D0" &&
                Retain(fishing + skiff).Keep("raptor", "Ctrl+D1"), "both masteries without mount shortcuts");
            var all = Profile(fishing + skiff + raptor);
            Expect(all.Count == 4 && all["raptor"] == "D1" && all["dismount"] == "X" &&
                all["fishing"] == "Ctrl+OemMinus" && all["skiff"] == "Ctrl+D0", "both masteries with mounts");
            Expect(Profile(shared).Count == 0 && Profile(shared + fishing).Count == 0,
                "shared mastery action never implies Fishing and can conflict");
            Expect(Profile(skiff + "<action id='204' device='Keyboard' button='48' mod='2'/>").Count == 0,
                "Skiff and Fishing cannot share a key");
            var secondary = Profile(shared +
                "<action id='204' device='Keyboard' button='7' mod='2' device2='Keyboard' button2='57' mod2='2'/>");
            Expect(secondary["fishing"] == "Ctrl+D9", "conflicting Fishing primary falls back to Ctrl+9");
            Expect(!Profile(raptor + "<action id='204' device='Keyboard' button='88'/>").ContainsKey("dismount"),
                "Fishing taking X prevents default dismount collision");
        }

        private static void Skiff()
        {
            const string summon = "<action id='205' name='Esquif' device='Keyboard' button='75' mod='2'/>";
            const string mastery = "<action id='196' name='Summon Skiff' device='Keyboard' button='74'/>";
            const string raptor = "<action id='155' device='Keyboard' button='49'/>";
            Expect(Array.TrueForAll(MountBindings.ControlOrder, m => m.Id != "skiff") &&
                MountBindings.ControlOrder.Length == 9, "Skiff stays outside the mount order");
            Expect(Profile(mastery).Count == 0, "generic mastery key never assumes Skiff");
            var justSkiff = Profile(mastery + summon);
            Expect(justSkiff.Count == 1 && justSkiff["skiff"] == "Ctrl+K", "Skiff alone adds no fallback X");
            var partial = Retain(mastery + summon);
            Expect(partial.Keep("raptor", "Ctrl+D1") && partial.Keep("dismount", "Alt+X"),
                "Skiff-only preview preserves saved mount and dismount shortcuts");
            Expect(!partial.Keep("skiff", "B") && !partial.Keep("raptor", "Ctrl+K") &&
                !partial.Keep("dismount", "J"), "Skiff and other game actions supersede saved keys");
            const string zero = " device='Keyboard' button='48' mod='2'/>";
            Expect(Profile("<action id='205'" + zero)["skiff"] == "Ctrl+D0", "Summon Skiff on Ctrl+0");
            var reassigned = Retain(raptor + "<action id='0'" + zero);
            Expect(!reassigned.Keep("skiff", "Ctrl+D0") && reassigned.Keep("skiff", "D0"),
                "omit Skiff but reassign its key to another action");
            var combined = Profile(raptor + summon);
            Expect(combined["raptor"] == "D1" && combined["dismount"] == "X" &&
                combined["skiff"] == "Ctrl+K", "combined Skiff and mounts");
            Expect(!Retain(raptor + summon).Keep("jackal", "V"),
                "full mount export still clears blank mount rows");
            Expect(Profile("<action id='205' device='Mouse' button='3' device2='Keyboard' button2='76' mod2='1'/>")
                ["skiff"] == "Shift+L", "secondary Skiff binding");
            Expect(Profile(mastery + "<action id='205' device='Keyboard' button='74' device2='Keyboard' button2='66'/>")
                ["skiff"] == "B", "Skiff skips a conflicting generic mastery shortcut");
            Expect(Profile("<action id='205' device='Keyboard' button='66' device2='Keyboard' button2='67'/>")
                ["skiff"] == "B", "Skiff prefers the first usable slot");
            Expect(Profile(raptor + "<action id='205' device='Keyboard' button='49'/>").Count == 0,
                "Skiff and Raptor cannot share a shortcut");
            Expect(!Profile(raptor + "<action id='205' device='Keyboard' button='88'/>").ContainsKey("dismount"),
                "Skiff taking X prevents a default dismount collision");
            foreach (var action in new[] { "", "<action id='205'/>" })
            {
                Expect(Retain(raptor + action).Keep("skiff", "B") == (action.Length == 0),
                    "omit Skiff to retain it, explicitly unbind it to clear it");
            }
        }

        private static void JadeAndRift()
        {
            Expect(string.Join(",", Array.ConvertAll(MountBindings.MasteryOrder, m => m.Id)) == "fishing,skiff,jade,rift",
                "mastery shortcuts follow F11 order independently of wheel positions");
            const string jade = "<action id='206' name='Jade-Wegmarke' device='Keyboard' button='74' mod='4'/>";
            const string rift = "<action id='207' device='Mouse' button='3' device2='Keyboard' button2='82' mod2='2'/>";
            const string raptor = "<action id='155' device='Keyboard' button='49'/>";
            const string water = "<action id='204' device='Keyboard' button='7' mod='2'/>" +
                                 "<action id='205' device='Keyboard' button='48' mod='2'/>";
            const string shared = "<action id='196' name='Scan for Rift' device='Keyboard' button='82' mod='2'/>";
            var pair = Profile(jade + rift);
            Expect(pair.Count == 2 && pair["jade"] == "Alt+J" && pair["rift"] == "Ctrl+R",
                "dedicated Jade and Rift actions, including a secondary keyboard slot");
            var punctuation = Profile("<action id='206' device='Keyboard' button='14' mod='2'/>" +
                                      "<action id='207' device='Keyboard' button='3' mod='2'/>");
            Expect(punctuation["jade"] == "Ctrl+OemSemicolon" && punctuation["rift"] == "Ctrl+OemQuotes",
                "US semicolon and apostrophe shortcuts remain distinct");
            var all = Profile(raptor + water + jade + rift);
            Expect(all.Count == 6 && all["dismount"] == "X" && all["raptor"] == "D1" &&
                all["skiff"] == "Ctrl+D0" && all["fishing"] == "Ctrl+OemMinus" &&
                all["jade"] == "Alt+J" && all["rift"] == "Ctrl+R", "mounts with all four mastery skills");
            var older = Retain(raptor + water);
            Expect(older.Keep("jade", "Alt+J") && older.Keep("rift", "Ctrl+R") &&
                !older.Keep("jade", "Ctrl+D0") && !older.Keep("rift", "D1"),
                "older exports preserve only unclaimed Jade and Rift keys");
            var partial = Retain(rift);
            Expect(partial.Keep("dismount", "X") && partial.Keep("raptor", "D1") &&
                partial.Keep("jade", "Alt+J") && partial.Keep("skiff", "Ctrl+D0") &&
                !partial.Keep("fishing", "Ctrl+R"), "Rift-only export preserves independent keys");
            var unbound = Retain(raptor + "<action id='206'/><action id='207'/>");
            Expect(!unbound.Keep("jade", "Alt+J") && !unbound.Keep("rift", "Ctrl+R"),
                "explicitly unbound Jade and Rift clear the corresponding shortcuts");
            Expect(Profile(shared + rift).Count == 0 &&
                Profile(jade + "<action id='207' device='Keyboard' button='74' mod='4'/>").Count == 0,
                "reject conflicting mastery shortcuts including Activate Mastery Skill");
            Expect(Profile(shared + "<action id='208' name='Set Jade Bot Waypoint' device='Keyboard' button='74'/>").Count == 0,
                "ignore misleading labels on shared mastery and Skyscale Leap");
        }

        internal static void Run()
        {
            Fishing();
            Skiff();
            JadeAndRift();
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
