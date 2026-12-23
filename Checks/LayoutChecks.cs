using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    internal static class LayoutChecks
    {
        private static int _checks;

        private static void Expect(bool ok, string scenario)
        {
            if (!ok) throw new Exception("Wheel layout failed for " + scenario);
            _checks++;
        }

        private static WheelLayout Load(string saved, string[] account = null) =>
            new WheelLayout(saved, account, m => m.Art < 6);

        internal static void Run()
        {
            var all = Mount.All;
            var controls = MountBindings.ControlOrder;
            Expect(controls.Select(m => m.Id).SequenceEqual(new[] {
                "raptor", "springer", "skimmer", "jackal", "griffon", "roller_beetle", "warclaw", "skyscale", "turtle"
            }), "F11 order for cards, shortcuts and quick tap");
            Expect(controls.OrderBy(m => m.Art).SequenceEqual(all), "settings preserve every atlas cell");
            Expect(controls.All(m => Load("").CanChoose(m)), "unknown unlocks never imply locked");
            Expect(controls.All(m => !Load("", Array.Empty<string>()).CanChoose(m)), "confirmed empty account locks all cards");
            var raptor = all[0];
            var griffon = all[1];
            var warclaw = all[2];
            var turtle = all[8];
            var legacy = new WheelLayout("", null, m => m == griffon || m == turtle);
            Expect(legacy.Items.SequenceEqual(new[] { griffon, turtle }), "existing manual preferences");
            var damaged = Load("unknown,+turtle,,--raptor,-griffon,+griffon,+,turtle,warclaw");
            Expect(damaged.Items.SequenceEqual(new[] { turtle, warclaw, raptor, all[3], all[4], all[5] }),
                "ignore malformed and duplicate IDs, append missing mounts in default order");

            var hidden = Load(Load("").Toggle(griffon));
            Expect(!hidden.Contains(griffon) && hidden.CanChoose(griffon), "hidden mount remains available");
            Expect(Load(hidden.Swap(griffon, raptor)).Items.SequenceEqual(hidden.Items), "ignore hidden source");
            var moved = Load(hidden.Swap(raptor, warclaw));
            Expect(moved.Items.SequenceEqual(new[] { warclaw, raptor, all[3], all[4], all[5] }),
                "swap visible positions across a hidden mount");
            Expect(Load(moved.Toggle(griffon)).Items.Take(3).SequenceEqual(new[] { warclaw, griffon, raptor }),
                "restore original hidden position after swap");
            var added = Load(moved.Toggle(turtle));
            var saved = added.Swap(turtle, warclaw);
            var edited = Load(saved);
            Expect(edited.Items.First() == turtle && edited.Items.Last() == warclaw,
                "explicitly added mount stays selected after swap and reload");
            Expect(Load(edited.ResetOrder()).Items.SequenceEqual(new[] { raptor, warclaw, all[3], all[4], all[5], turtle }),
                "reset order keeps additions and removals");

            var account = new[] { "warclaw", "raptor", "griffon", "raptor" };
            var synced = Load(saved, account);
            Expect(!synced.CanChoose(turtle) && synced.Items.SequenceEqual(new[] { raptor, warclaw }),
                "account filters locked mounts and respects hidden choices");
            var refreshed = account.Append("turtle").Append("skyscale").ToArray();
            var expected = new[] { turtle, raptor, all[7], warclaw };
            Expect(Load(synced.Toggle(turtle), refreshed).Items.SequenceEqual(expected), "locked toggle ignored");
            Expect(Load(synced.Swap(raptor, turtle), refreshed).Items.SequenceEqual(expected), "locked target ignored");
            var changed = synced.Toggle(raptor);
            Expect(Load(changed, refreshed).Items.SequenceEqual(new[] { turtle, all[7], warclaw }),
                "new unlocks join without reviving hidden choices");
            Expect(Load(changed).Items.SequenceEqual(edited.Items.Where(m => m != raptor)),
                "choices survive loss of account access");
            Expect(Load(saved, Array.Empty<string>()).Items.Length == 0, "empty account permits no mounts");

            var unlocked = all.Select(m => m.Id).ToArray();
            var layout = Load("", unlocked);
            Expect(layout.Items.SequenceEqual(all), "all nine mounts initially available");
            for (int count = all.Length; count > 0; count--)
            {
                var first = layout.Items[0];
                var next = Load(layout.Toggle(first), unlocked);
                Expect(next.Items.SequenceEqual(all.Skip(all.Length - count + 1)), $"hide from {count} mounts");
                Expect(Load(next.Toggle(first), unlocked).Items.SequenceEqual(layout.Items), $"restore to {count} mounts");
                layout = next;
            }

            var wheel = new Wheel();
            var live = edited;
            Mount Frame(bool down) => wheel.Step(true, down, 500, down ? 500 : 360, 1000, 1000,
                480, () => live.Items, MountType.None);
            Frame(false);
            Frame(true);
            live = Load(edited.Swap(turtle, raptor));
            Expect(Frame(false) == turtle, "in-flight gesture retains its original top mount");
            Frame(true);
            Expect(Frame(false) == raptor, "next gesture uses the saved top mount");
            Drags();
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {_checks} layout and drag checks.");
        }

        private static void Drags()
        {
            const int size = 236, center = size / 2;
            const double radius = size * 145.0 / 480;
            var drag = new WheelDrag();
            var order = Mount.All.Reverse().ToArray();
            var saved = string.Join(",", order.Select(m => m.Id));
            for (int count = 1; count <= order.Length; count++)
            {
                var account = order.Take(count).Select(m => m.Id).ToArray();
                var layout = Load(saved, account);
                (int x, int y) Portrait(int index)
                {
                    double angle = 2 * Math.PI * index / count;
                    return (center + (int)Math.Round(radius * Math.Sin(angle)),
                        center - (int)Math.Round(radius * Math.Cos(angle)));
                }

                for (int i = 0; i < count; i++)
                {
                    var source = Portrait(i);
                    var scenario = $"slot {i} of {count}";
                    drag.Press(layout, source.x, source.y, size);
                    Expect(drag.Active, "press portrait " + scenario);
                    var hide = drag.Release(layout, center, center, size);
                    Expect(!drag.Active && hide != null && Load(hide, account).Items.SequenceEqual(
                        order.Take(count).Where((m, index) => index != i)), "drop in center " + scenario);

                    if (count == 1) continue;
                    int next = (i + 1) % count;
                    var target = Portrait(next);
                    var expected = order.Take(count).ToArray();
                    (expected[i], expected[next]) = (expected[next], expected[i]);
                    drag.Press(layout, source.x, source.y, size);
                    var swap = drag.Release(layout, target.x, target.y, size);
                    Expect(!drag.Active && swap != null && Load(swap, account).Items.SequenceEqual(expected),
                        "swap clockwise " + scenario);
                }
            }

            var current = Load("");
            int top = center - (int)Math.Round(radius);
            void Start() => drag.Press(current, center, top, size);
            void Ignore(string scenario, string result) => Expect(result == null && !drag.Active, scenario);
            Ignore("release without press", drag.Release(current, center, center, size));
            drag.Press(Load("", Array.Empty<string>()), center, top, size);
            Expect(!drag.Active, "empty wheel cannot start a drag");
            drag.Press(current, center, center, size);
            Expect(!drag.Active, "center cannot start a drag");
            Start();
            Ignore("same slot", drag.Release(current, center, top + 8, size));
            var nine = Load(saved, order.Select(m => m.Id).ToArray());
            drag.Press(nine, center + 23, top + 6, size);
            Expect(drag.Active, "start near a sector boundary");
            Ignore("tiny motion across boundary", drag.Release(nine, center + 25, top + 6, size));
            Start();
            Ignore("outside rim", drag.Release(current, 1, 1, size));
            Start();
            Ignore("resized wheel", drag.Release(current, center, center, size + 2));
            Start();
            Ignore("refreshed layout", drag.Release(Load(""), center, center, size));
            Start();
            drag.Cancel();
            Expect(!drag.Active, "cancel immediately ends the drag");
            Ignore("release after cancel", drag.Release(current, center, center, size));
        }
    }
}
