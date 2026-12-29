using System;
using Gw2Sharp.Models;

namespace MountSelector
{
    internal static class MasteryChecks
    {
        private static int _checks;
        private static void Expect(bool test, string reason)
        {
            if (!test) throw new Exception("Mastery failed: " + reason);
            _checks++;
        }

        private static void BoundedSelection()
        {
            // The right-hand mount, favorite and last ride would each be
            // valid choices were an empty release to fall through to them.
            var options = new WheelBehavior("first", centerLast: true);
            var mounts = Mount.All[..4];
            foreach (var preset in Enum.GetValues<WheelSize>())
            {
                var wheel = new Wheel();
                int size = (int)preset;
                Mount Frame(bool held, double radius = 0, double angle = Math.PI / 2, Mastery eligible = Mastery.All)
                {
                    int x = 600 + (int)Math.Round(radius * size / 480 * Math.Sin(angle));
                    int y = 600 - (int)Math.Round(radius * size / 480 * Math.Cos(angle));
                    return wheel.Step(true, held, x, y, 1200, 1200, size, () => mounts,
                        MountType.None, behavior: options, last: mounts[2], eligible: eligible);
                }

                Frame(false);
                Frame(true);
                Frame(true, 265);
                Expect(wheel.Highlight == Mount.Rift && wheel.Selected == -1, "point at Rift " + preset);
                Frame(true, 330);
                Expect(wheel.Highlight == null && wheel.Selected == -1 && wheel.Show &&
                    Frame(false, 330) == null, "overshooting Rift cancels instead of mounting " + preset);
                Frame(true);
                Frame(true, 265);
                Expect(Frame(false, 301) == null, "release-only overshoot past Rift " + preset);
                Frame(true);
                Frame(true, 265);
                Frame(true, 330);
                Expect(Frame(false, 265) == Mount.Rift, "return from empty space to Rift " + preset);
                Frame(true);
                Frame(true, 265);
                Frame(true, 220);
                Expect(wheel.Highlight == null && wheel.Selected == -1 &&
                    Frame(false, 145) == mounts[1], "return through the gap to the mount " + preset);

                foreach (var skill in Mount.Masteries)
                {
                    double angle = MasteryLayout.Default.Angle(Array.IndexOf(Mount.Masteries, skill));
                    Frame(true);
                    Frame(true, 265, angle);
                    Expect(wheel.Highlight == skill && Frame(false, 307, angle) == null,
                        "outer edge of " + skill.Name + " " + preset);
                    Frame(true, eligible: Mastery.All ^ skill.Skill);
                    Expect(Frame(false, 265, angle) == null, "hidden tab stays empty " + skill.Name + " " + preset);
                }
                for (int i = 0; i < 24; i++)
                {
                    double angle = Wheel.Angle(i, 24);
                    Frame(true);
                    Frame(true, 220, angle);
                    Expect(wheel.Highlight == null && wheel.Selected == -1 &&
                        Frame(false, 220, angle) == null, $"gap {i} cancels {preset}");
                }
            }
        }

        private static void PairedWaterTabs()
        {
            var start = MasteryLayout.Default;
            Expect(start.Move(2, 11).Save() == "18,6,11,9" && start.Move(3, 13).Save() == "18,6,15,13",
                "dragging either water icon moves both without reversing them");
            Expect(start.Move(0, 13).Save() == "13,6,11,9" && start.Move(0, 11).Save() == "11,6,15,13",
                "Jade nudges both water tabs away from the hovered half");
            Expect(start.Move(0, 12).Save() == "12,6,10,8" && start.Move(1, 12).Save() == "18,12,16,14",
                "the seam moves aside in the drag direction");
            Expect(start.Move(2, 18).Save() == "20,6,18,16" && start.Move(3, 18).Save() == "16,6,20,18",
                "moving the pair over Jade pushes it to the nearer side");
            Expect(start.Move(2, 0).Save() == "18,6,0,22" && start.Move(3, 23).Save() == "18,6,1,23",
                "both handles cross midnight");
            var packed = MasteryLayout.Read("18,9,13,11");
            Expect(packed.Move(0, 10).Save() == "10,8,14,12", "shared edge nudges both by one stop");
            Expect(packed.Move(0, 13).Save() == "13,9,17,15", "pair chooses open side beside a third tab");
            Expect(MasteryLayout.Read("4,6,13,11").Move(2, 6).Save() == "2,8,6,4",
                "a pair dragged over two singles slides them to opposite sides");

            var reverse = MasteryLayout.Read("18,6,11,13");
            Expect(reverse.Frame(3, Mastery.All) == 1 && reverse.Hit(0, 265, Mastery.All) == Mount.Fishing &&
                reverse.Move(2, 0).Save() == "18,6,0,2", "old reversed pairs retain their order and seam");
            Expect(MasteryLayout.Read("18,6,15,12").Save() == "18,6,14,12", "rejoin a separated save beside Skiff");
            Expect(MasteryLayout.Read("22,2,14,0").Save() == "22,2,14,16", "rejoin beside Fishing if Skiff is boxed in");

            // Rotation removes one degree of freedom. Try every legal relative
            // placement and drop, including both halves crossing midnight.
            for (int jade = 3; jade <= 21; jade++)
            for (int rift = 3; rift <= 21; rift++)
            {
                if (Math.Abs(jade - rift) < 2) continue;
                foreach (var pair in new[] { "1,23", "23,1" })
                {
                    var before = MasteryLayout.Read($"{jade},{rift},{pair}");
                    for (int i = 0; i < 4; i++)
                    for (int stop = 0; stop < MasteryLayout.Stops; stop++)
                    {
                        var after = before.Move(i, stop);
                        Expect(after != null && after.Slot(i) == stop, "all stops accept the dragged icon");
                        Expect((after.Slot(2) - after.Slot(3) - before.Slot(2) + before.Slot(3)) % 24 == 0,
                            "pair stays joined in the same order");
                        string saved = after.Save();
                        Expect(MasteryLayout.Read(saved).Save() == saved, $"overlap moving {i} in {before.Save()} to {saved}");
                    }
                }
            }
        }

        internal static void Run()
        {
            BoundedSelection();
            PairedWaterTabs();
            var start = MasteryLayout.Default;
            Expect(start.Save() == "18,6,13,11", "default positions");
            foreach (var bad in new[] { null, "", "2,4,6", "1,3,5,7,9", "24,2,4,6", "1,3,-5,7",
                                        "1,3,3,7", "0,23,4,6", "0,1,7,9", "a,2,4,6" })
                Expect(MasteryLayout.Read(bad) == start, "reject " + bad);
            Expect(start.Move(0, 6).Save() == "6,18,13,11", "Jade and Rift swap");
            Expect(start.Move(2, 13) == start, "unchanged");
            Expect(start.Move(1, -1).Slot(1) == 23, "wrap before midnight");
            Expect(start.Frame(2, Mastery.All) == 1 && start.Frame(3, Mastery.All) == 2 &&
                   start.Frame(3, Mastery.Skiff) == 0, "joined and separate frame art");
            Expect(start.Hit(-60, 258, Mastery.Skiff) == null && start.Hit(60, 258, Mastery.Skiff) == Mount.Skiff,
                   "Skiff keeps its own position while swimming");
            var drag = new MasteryDrag();
            drag.Press(start, Mount.Jade, -265, 0);
            Expect(drag.Preview(-263, 1) == start && drag.Preview(0, 0) == null &&
                   drag.Preview(390, 0) == null, "cancel unsafe drops");
            Expect(drag.Preview(0, 265).Save() == "12,6,10,8" && start.Save() == "18,6,13,11" &&
                   drag.Preview(-265, 0) == start, "preview slides the pair and restores it on retreat");
            Expect(drag.Preview(265, 0).Save() == "6,18,13,11" && drag.Preview(0, -265).Save() == "0,6,13,11",
                   "preview always uses original order");
            drag.Cancel();
            Expect(!drag.Active && drag.Preview(265, 0) == null, "canceled drag discards preview");
            for (int turn = 0; turn < 24; turn++)
            {
                var layout = MasteryLayout.Read($"{(18 + turn) % 24},{(6 + turn) % 24},{(13 + turn) % 24},{(11 + turn) % 24}");
                for (int i = 0; i < Mount.Masteries.Length; i++)
                {
                    double a = layout.Angle(i);
                    var item = Mount.Masteries[i];
                    foreach (int size in new[] {204, 230, 380, 480, 580})
                    {
                        double scale = size / 480d;
                        double dx = Math.Round(265 * Math.Sin(a) * scale) / scale;
                        double dy = Math.Round(-265 * Math.Cos(a) * scale) / scale;
                        Expect(layout.Hit(dx, dy, Mastery.All) == item && layout.Hit(dx, dy, item.Skill) == item &&
                               layout.Hit(dx, dy, Mastery.All ^ item.Skill) == null, "visible icon hit");
                    }
                    drag.Press(layout, item, 265 * Math.Sin(a), -265 * Math.Cos(a));
                    for (int slot = 0; slot < 24; slot++)
                    {
                        double target = slot * Math.PI / 12;
                        var preview = drag.Preview(265 * Math.Sin(target), -265 * Math.Cos(target));
                        var moved = layout.Move(i, slot);
                        Expect(preview != null && preview.Save() == moved.Save(), "drag snap agrees with storage");
                        Expect(moved.Slot(i) == slot && MasteryLayout.Read(moved.Save()).Save() == moved.Save(),
                               "valid layout survives reload");
                    }
                    drag.Cancel();
                    foreach (var (width, height) in new[] { (160, 160), (319, 235), (1920, 1080) })
                    {
                        var wheel = new Wheel();
                        Mount Step(bool hold, int x, int y, Mastery eligible) => wheel.Step(true, hold, x, y,
                            width, height, 580, () => Mount.All, MountType.None, eligible: eligible, layout: layout);
                        int x = (int)(width / 2d * (1 - Math.Sin(a)));
                        int y = (int)(height / 2d * (1 + Math.Cos(a)));
                        x = Math.Min(x, width - 1);
                        y = Math.Min(y, height - 1);
                        Step(false, x, y, Mastery.All);
                        Step(true, x, y, Mastery.All);
                        int left = wheel.X - wheel.Size / 2 - wheel.Left;
                        int top = wheel.Y - wheel.Size / 2 - wheel.Top;
                        Expect(left >= 0 && top >= 0 && left + wheel.Size + wheel.ExtraWidth <= width &&
                               top + wheel.Size + wheel.ExtraHeight <= height, "clamp painted bounds to screen");
                        int tx = wheel.X + (int)Math.Round(265 * Math.Sin(a) * wheel.Size / 480);
                        int ty = wheel.Y - (int)Math.Round(265 * Math.Cos(a) * wheel.Size / 480);
                        Expect(Step(false, tx, ty, Mastery.All) == item, "release on relocated tab");
                        Step(true, x, y, Mastery.All);
                        Step(true, tx, ty, Mastery.None);
                        Expect(wheel.Highlight == item && !wheel.Available(item) &&
                               Step(false, tx, ty, Mastery.None) == null, "blocked tab never falls through");
                    }
                }
            }
            var context = new MountContext();
            context.Update(1, 15, MapType.Public, 0, 0, 20);
            Expect(context.OfferJade && context.OfferRift, "public land");
            context.Update(2, 15, MapType.Public, 0, 0, -2);
            Expect(!context.OfferJade, "no underwater placement");
            foreach (var area in new[] { MapType.Pvp, MapType.EternalBattlegrounds })
            {
                context.Update(3, 15, area, 0, 0, 20);
                Expect(!context.OfferJade && !context.OfferRift, "competitive map");
            }
            context.Reset();
            Expect(!context.OfferJade && !context.OfferRift, "no telemetry");
            var combat = new MountCombat(true, MapType.Public);
            Expect(combat.Blocks(Mount.Jade) && !combat.Blocks(Mount.Rift), "Rift is a scan, not a mount");
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {_checks} mastery checks.");
        }
    }
}
