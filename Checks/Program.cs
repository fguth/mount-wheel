using System;
using System.Linq;
using MountType = Gw2Sharp.Models.MountType;

namespace MountSelector
{
    internal static class Program
    {
        private const int Width = 1920, Height = 1080, X = 960, Y = 540;
        private static readonly Mount[] Four = Mount.All.Take(4).ToArray();
        private static int _checks;

        private static void Expect(bool ok, string scenario)
        {
            if (!ok) throw new Exception("Wheel failed for " + scenario);
            _checks++;
        }

        private static Mount Frame(Wheel wheel, bool held, int x = X, int y = Y,
            bool allowed = true, int width = Width, int height = Height, int size = 480,
            Func<Mount[]> roster = null, MountType riding = MountType.None) =>
            wheel.Step(allowed, held, x, y, width, height, size, roster ?? (() => Four), riding);

        private static bool Closed(Wheel wheel) => !wheel.Open && wheel.Selected == -1 && wheel.Items == null;

        private static void Rosters()
        {
            var ids = new[] { "raptor", "griffon", "warclaw", "jackal", "skimmer", "springer",
                "roller_beetle", "skyscale", "turtle" };
            Expect(Mount.All.Select(m => m.Id).SequenceEqual(ids), "wheel order and API IDs");
            Expect(Mount.All.Select(m => m.Art).SequenceEqual(Enumerable.Range(0, ids.Length)), "artwork indices");
            var account = new[] { "turtle", "raptor", "unknown", "turtle", "roller_beetle" };
            var known = new WheelLayout("", account, _ => throw new Exception("Unexpected manual fallback")).Items;
            Expect(known.Select(m => m.Id).SequenceEqual(new[] { "raptor", "roller_beetle", "turtle" }),
                "account order and duplicates do not rearrange the wheel");
            Expect(new WheelLayout("", Array.Empty<string>(), _ => true).Items.Length == 0, "no unlocks");
            Expect(new WheelLayout("", null, m => m.Art == 7).Items.Single().Id == "skyscale", "manual list without API");
        }

        private static void Directions()
        {
            foreach (var preset in Enum.GetValues<WheelSize>())
            for (int count = 1; count <= Mount.All.Length; count++)
            {
                // Keep the last mounts so their artwork IDs differ from their slots.
                int size = (int)preset;
                var items = Mount.All.TakeLast(count).ToArray();
                var wheel = new Wheel();
                Frame(wheel, false);
                for (int i = 0; i < count; i++)
                {
                    var scenario = $"slot {i} of {count}, size {size}";
                    var arc = 2 * Math.PI / count;
                    Expect(Math.Abs(Wheel.Angle(i, count) - arc * i) < 1e-12, "drawing angle " + scenario);
                    Expect(Frame(wheel, true, size: size, roster: () => items) == null &&
                           wheel.Open && wheel.Selected == -1 && wheel.X == X && wheel.Y == Y && wheel.Size == size,
                        "open at pointer " + scenario);
                    // In screen coordinates slot zero is up, then proceed clockwise.
                    // Probe near both edges of the wedge, including the wraparound.
                    foreach (var fraction in new[] { -.48, 0, .48 })
                    {
                        double angle = (i + fraction) * arc;
                        int x = X + (int)Math.Round(size * .36 * Math.Sin(angle));
                        int y = Y - (int)Math.Round(size * .36 * Math.Cos(angle));
                        Expect(Frame(wheel, true, x, y, size: size) == null && wheel.Selected == i,
                            $"hover {fraction} in " + scenario);
                    }
                    int endX = X + (int)Math.Round(size * .65 * Math.Sin(i * arc));
                    int endY = Y - (int)Math.Round(size * .65 * Math.Cos(i * arc));
                    Frame(wheel, true, endX, endY, size: size);
                    Expect(wheel.Selected == -1 && wheel.Highlight == null && wheel.Show &&
                           Frame(wheel, false, endX, endY, size: size) == null && Closed(wheel),
                        "leaving the rim clears the hover and cancels on release " + scenario);
                    Frame(wheel, true, size: size, roster: () => items);
                    int insideX = X + (int)Math.Round(size * .43 * Math.Sin(i * arc));
                    int insideY = Y - (int)Math.Round(size * .43 * Math.Cos(i * arc));
                    Expect(Frame(wheel, false, insideX, insideY, size: size) == items[i] && Closed(wheel),
                        "release-only flick inside the rim " + scenario);
                }
            }
        }

        private static void Gestures()
        {
            var wheel = new Wheel();
            Frame(wheel, true);
            Frame(wheel, true, X + 200);
            Expect(Closed(wheel) && Frame(wheel, false) == null, "already held at startup");
            Frame(wheel, true);
            Expect(Frame(wheel, false, X + 120) == Four[1], "rapid flick with movement only on release");
            Expect(Frame(wheel, false, X + 120) == null && Closed(wheel), "release only fires once");
            Frame(wheel, true);
            Frame(wheel, true, X, Y - 120);
            Expect(wheel.Selected == 0 && Frame(wheel, false, X - 120) == Four[3], "final position wins");
            Frame(wheel, true);
            Frame(wheel, true, X, Y + 77);
            Expect(wheel.Selected == 2, "outside center dead zone");
            Frame(wheel, true, X, Y + 76);
            Expect(wheel.Selected == -1 && Frame(wheel, false) == null && Closed(wheel), "return to center cancels");
            Frame(wheel, true);
            Expect(Frame(wheel, false) == null && Closed(wheel), "tap cancels");
        }

        private static void Dismounts()
        {
            var types = new[] { MountType.Raptor, MountType.Griffon, MountType.Warclaw, MountType.Jackal,
                MountType.Skimmer, MountType.Springer, MountType.RollerBeetle, MountType.Skyscale, MountType.SiegeTurtle };
            Mount[] NoWheel() => throw new Exception("Unsupported ride tried to open the wheel");
            foreach (var type in types)
            {
                var wheel = new Wheel();
                var current = Mount.All[Array.IndexOf(types, type)];
                Mount Mounted(bool held, bool allowed = true) => Frame(wheel, held, allowed: allowed, riding: type);
                Expect(Mounted(true) == null && Mounted(false) == null, type + " held on startup");
                Expect(Mounted(true) == current && !wheel.Show && Mounted(false) == null && Closed(wheel),
                    type + " dismount on press even for hidden mounts");
                Expect(Mounted(false) == null && Mounted(true) == null && Mounted(true) == null,
                    type + " immediate re-press on a stale ride never repeats a shortcut");
                Expect(Frame(wheel, true, roster: NoWheel) == null && Frame(wheel, false, X + 150) == null &&
                    Closed(wheel), type + " no wheel or remount on release");
                Expect(Frame(wheel, true) == null && wheel.Open && Frame(wheel, false, X + 150) == Four[1],
                    type + " next on-foot gesture works");
                Expect(Mounted(false) == null && Mounted(true) == current && Mounted(false) == null,
                    type + " new mounted press");
                Expect(Mounted(true, false) == null && Mounted(true) == null && Mounted(false) == null && Closed(wheel),
                    type + " interruption requires release");
                Frame(wheel, true);
                Frame(wheel, true, X + 150);
                Expect(wheel.Open && Mounted(true) == null && Closed(wheel) && Mounted(true) == null && Mounted(false) == null,
                    type + " mounting during a drag cancels both actions");
                Frame(wheel, true);
                Expect(wheel.Open && Mounted(false) == null && Closed(wheel), type + " mounting on release");
            }
            foreach (var other in new[] { MountType.Skiff, (MountType)11, (MountType)255 })
            {
                var wheel = new Wheel();
                Frame(wheel, false, riding: other);
                Expect(Frame(wheel, true, roster: NoWheel, riding: other) == null && Closed(wheel) &&
                    Frame(wheel, true, roster: NoWheel, riding: MountType.Raptor) == null &&
                    Frame(wheel, true, roster: NoWheel) == null && Frame(wheel, false) == null,
                    other + " ignored through state changes");
            }
        }

        private static void RosterChanges()
        {
            var wheel = new Wheel();
            var live = Array.Empty<Mount>();
            int reads = 0;
            Mount[] Read() { reads++; return live; }
            Frame(wheel, false, roster: Read);
            Frame(wheel, true, roster: Read);
            live = Four;
            Frame(wheel, true, roster: Read);
            Expect(Closed(wheel) && reads == 1, "empty list cannot open mid-press");
            Frame(wheel, false, roster: Read);
            Frame(wheel, true, roster: Read);
            live = new[] { Mount.All.Last() };
            Frame(wheel, true, X + 120, roster: Read);
            Expect(Frame(wheel, false, X + 120, roster: Read) == Four[1] && reads == 2,
                "unlocks changing mid-gesture preserve the original choices");
            Frame(wheel, true, roster: Read);
            Expect(Frame(wheel, false, X + 120, roster: Read) == live.Single() && reads == 3,
                "next press uses updated unlocks");
        }

        private static void Edges()
        {
            foreach (var (width, height, size) in new[] { (Width, Height, 480), (321, 201, 200), (160, 311, 160) })
            foreach (int x in new[] { 0, width - 1 })
            foreach (int y in new[] { 0, height - 1 })
            {
                var wheel = new Wheel();
                Mount At(bool held, int px, int py) => Frame(wheel, held, px, py, width: width, height: height);
                At(false, x, y);
                At(true, x, y);
                Expect(wheel.Open && wheel.Size == size &&
                       wheel.X == (x == 0 ? size / 2 : width - size / 2) &&
                       wheel.Y == (y == 0 ? size / 2 : height - size / 2), "inset wheel at screen corner");
                Expect(wheel.Selected == -1 && At(false, x, y) == null, "clamping alone cannot select");
                At(true, x, y);
                Expect(At(false, x == 0 ? x + 3 : x - 3, y) == null, "edge jitter cancels");
                At(true, x, y);
                Expect(At(false, wheel.X, wheel.Y - size / 3) == Four[0], "pick relative to shifted center");
            }

            var edge = new Wheel();
            Frame(edge, false, 0);
            Frame(edge, true, 0);
            Frame(edge, true, 19);
            Expect(edge.Selected == -1, "travel below four percent near left edge");
            Expect(Frame(edge, false, 29) == null, "clamped wheel ignores movement outside the gold rim");
            Frame(edge, true, 0);
            Expect(Frame(edge, false, 30) == Four[3], "intentional motion onto the gold rim");
        }

        private static void Interruptions()
        {
            void Interrupt(string scenario, Func<Wheel, Mount> interrupt)
            {
                var wheel = new Wheel();
                Frame(wheel, false);
                Frame(wheel, true);
                Frame(wheel, true, X + 150);
                Expect(wheel.Selected == 1 && interrupt(wheel) == null && Closed(wheel), scenario);
                Frame(wheel, true, X + 150);
                Expect(Closed(wheel) && Frame(wheel, false, X + 150) == null, "no automatic rearm after " + scenario);
                Frame(wheel, true);
                Expect(Frame(wheel, false, X + 150) == Four[1], "fresh gesture after " + scenario);
            }

            Interrupt("lost focus while held", w => Frame(w, true, X + 150, allowed: false));
            Interrupt("mounted on release", w => Frame(w, false, X + 150, allowed: false));
            Interrupt("hidden", w => { w.Cancel(); return null; });
            Interrupt("resize", w => Frame(w, true, X + 150, width: Width - 1));
            Interrupt("resize on release", w => Frame(w, false, X + 150, height: Height + 1));
            Interrupt("outside left", w => Frame(w, true, -1));
            Interrupt("outside top", w => Frame(w, true, X, -1));
            Interrupt("outside right on release", w => Frame(w, false, Width));
            Interrupt("outside bottom on release", w => Frame(w, false, X, Height));

            var paused = new Wheel();
            Frame(paused, false);
            Frame(paused, true, allowed: false);
            Frame(paused, true);
            Expect(Closed(paused), "a press begun while input was blocked stays canceled");
            Frame(paused, false);
            Frame(paused, true, 100, 100, width: 159);
            Expect(Closed(paused), "viewport too small");
        }

        private static void Main(string[] args)
        {
            if (args.Length != 0) throw new ArgumentException("Unexpected command.");
            Rosters();
            LayoutChecks.Run();
            MasteryChecks.Run();
            ContextChecks.Run();
            BehaviorChecks.Run();
            InputChecks.Run();
            Directions();
            Gestures();
            Dismounts();
            RosterChanges();
            Edges();
            Interruptions();
            ImportChecks.Run();
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {_checks} wheel checks and the binding import suite.");
        }
    }
}
