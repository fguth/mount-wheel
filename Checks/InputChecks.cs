using System;
using System.IO;
using System.Linq;
using System.Text;
using Gw2Sharp.Models;
using Microsoft.Xna.Framework.Input;
using static Microsoft.Xna.Framework.Input.ButtonState;

namespace MountSelector
{
    internal static class InputChecks
    {
        private static int _checks;

        private static void Expect(bool ok, string scenario)
        {
            if (!ok) throw new Exception("Wheel input failed for " + scenario);
            _checks++;
        }

        internal static void Run()
        {
            // Both keys may be called backslash. They have different virtual key codes.
            foreach (var (button, vk) in new[] { (4, 0xdc), (111, 0xe2) })
            {
                string xml = $"<InputBindings><action id='157' device='Keyboard' button='{button}' mod='1'/></InputBindings>";
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
                var parts = MountBindings.Read(stream)["skimmer"].Split('+');
                Expect(parts.Length == 2 && parts[0] == "Shift" && Enum.TryParse<Keys>(parts[1], out var primary)
                    && (int)primary == vk && WheelInput.SupportedPrimary(primary), $"Shift + backslash (button {button})");
            }
            foreach (var key in new[] { Keys.None, Keys.Escape, Keys.Enter, Keys.LeftShift, Keys.RightControl, Keys.LeftWindows })
                Expect(!WheelInput.SupportedHold(key) && !WheelInput.SupportedPrimary(key), $"unsupported {key}");
            foreach (var key in new[] { Keys.F13, Keys.F24 })
            {
                var reader = new WheelInput();
                reader.Read(Trigger.Keyboard, key, default, default, true, false, false, out _);
                Expect(reader.Read(Trigger.Keyboard, key, default, new KeyboardState(key), true, false, false, out bool down)
                    && down && !WheelInput.SupportedPrimary(key), $"MMO mouse sending {key} as input only");
            }

            // Existing settings store the mouse choices in this order.
            var buttons = new[]
            {
                new MouseState(0, 0, 0, Released, Pressed, Released, Released, Released),
                new MouseState(0, 0, 0, Released, Released, Released, Pressed, Released),
                new MouseState(0, 0, 0, Released, Released, Released, Released, Pressed)
            };
            for (int selected = 0; selected < buttons.Length; selected++)
            {
                var reader = new WheelInput();
                var source = (Trigger)selected;
                reader.Read(source, Keys.None, default, default, true, false, false, out _);
                for (int pressed = 0; pressed < buttons.Length; pressed++)
                    Expect(reader.Read(source, Keys.None, buttons[pressed], default, true, false, false, out bool down)
                        && down == (pressed == selected), $"{source} with mouse button {pressed}");
            }

            var input = new WheelInput();
            var wheel = new Wheel();
            var mounts = Mount.All.Take(4).ToArray();
            var z = new KeyboardState(Keys.Z);
            var options = new WheelBehavior("raptor");
            Mount Frame(KeyboardState keys = default, bool typing = false, bool focus = true, bool modified = false,
                        Keys key = Keys.Z, Trigger source = Trigger.Keyboard, MouseState mouse = default,
                        int x = 500, MountType riding = MountType.None, int ms = 0, bool visible = true)
            {
                bool valid = input.Read(source, key, mouse, keys, focus, typing, modified, out bool held);
                return wheel.Step(valid, held, x, 500, 1000, 1000, 480, () => mounts, riding, ms, options, cursorVisible: visible);
            }

            Frame();
            Frame();
            Expect(Frame(z, typing: true, riding: MountType.Raptor) == null, "chat never dismounts");
            Expect(Frame(z) == null && Frame(z) == null && !wheel.Open, "Z held past chat closing stays inactive");
            Expect(Frame() == null, "release after typing never quick taps");
            Expect(Frame(z) == null && Frame() == mounts[0], "fresh Z tap after chat");

            foreach (var (reason, keys, typing, focus, modified) in new[]
            {
                ("chat", z, true, true, false),
                ("focus loss", z, false, false, false),
                ("Shift", new KeyboardState(Keys.Z, Keys.LeftShift), false, true, true),
                ("Windows", new KeyboardState(Keys.Z, Keys.LeftWindows), false, true, false)
            })
            {
                Frame(z);
                Frame(z, x: 640);
                Expect(wheel.Highlight == mounts[1], "aim before " + reason);
                Expect(Frame(keys, typing, focus, modified, x: 640) == null && !wheel.Open, "cancel on " + reason);
                Expect(Frame(z) == null && Frame(z) == null && !wheel.Open && Frame() == null, "no carryover after " + reason);
            }

            Frame(z);
            var f = new KeyboardState(Keys.F13);
            Expect(Frame(f, key: Keys.F13) == null && !wheel.Open, "changing Hold never releases onto a mount");
            Expect(Frame(f, key: Keys.F13) == null && !wheel.Open, "new Hold key already down");
            Frame(key: Keys.F13);
            Expect(Frame(f, key: Keys.F13) == null && wheel.Open, "new Hold key after release");
            Expect(Frame(source: Trigger.Mouse4, mouse: buttons[1]) == null && !wheel.Open, "switch to held mouse");
            Expect(Frame(source: Trigger.Mouse4, mouse: buttons[1]) == null && !wheel.Open, "no accidental mouse hold");
            Frame(source: Trigger.Mouse4);
            Frame(source: Trigger.Mouse4, mouse: buttons[1]);
            Expect(Frame(source: Trigger.Mouse4) == mounts[0], "mouse tap after changing source");

            options = new WheelBehavior(actionCamera: true);
            Frame(visible: false);
            Frame(visible: false);
            Expect(Frame(z, riding: MountType.Raptor, visible: false) == mounts[0], "keyboard dismount with hidden cursor");
            Expect(Frame(z, riding: MountType.Raptor, ms: 40) == null && !wheel.Open, "no repeat while waiting for dismount");
            Expect(Frame(z, ms: Wheel.TapMs, x: 640) == null && wheel.Highlight == mounts[1], "aim with cursor visible");
            Expect(Frame(ms: 300, visible: false) == mounts[1] && !wheel.Open, "camera snap uses final visible aim");
            Expect(Frame(ms: 301, visible: false) == null, "single mount on keyboard release");
            foreach (var source in new[] { Trigger.MiddleButton, Trigger.Mouse4, Trigger.Mouse5 })
            {
                var down = buttons[(int)source];
                Frame(source: source, ms: 400);
                Frame(source: source, ms: 410);
                Expect(Frame(source: source, mouse: down, riding: MountType.Raptor, ms: 420) == mounts[0],
                    source + " dismounts on press");
                Frame(source: source, riding: MountType.Raptor, ms: 450);
                Expect(Frame(source: source, mouse: down, riding: MountType.Raptor, ms: 460) == null &&
                    Frame(source: source, mouse: down, ms: 680, x: 640) == null && wheel.Show &&
                    Frame(source: source, ms: 700, x: 640) == mounts[1], source + " click then immediately hold");
                Frame(source: source, focus: false, ms: 710);
                Frame(source: source, ms: 720);
                Expect(Frame(source: source, mouse: down, ms: 730) == null && wheel.Show,
                    source + " one clean release rearms after focus returns");
                Frame(source: source, ms: 740);
            }
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {_checks} input checks.");
        }
    }
}
