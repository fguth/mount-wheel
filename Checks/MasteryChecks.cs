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

        private static void LiveAvailability()
        {
            var fight = new MountCombat(true, MapType.Public);
            foreach (var layout in new[] { MasteryLayout.Default, MasteryLayout.Default.Move(1, 13) })
            for (int i = 0; i < Mount.Masteries.Length; i++)
            {
                var item = Mount.Masteries[i];
                var wheel = new Wheel();
                double a = layout.Angle(i);
                int dx = (int)Math.Round(265 * Math.Sin(a)), dy = -(int)Math.Round(265 * Math.Cos(a));
                Mount Frame(bool held, bool aim, bool combat, Mastery usable = Mastery.All) =>
                    wheel.Step(true, held, 500 + (aim ? dx : 0), 500 + (aim ? dy : 0), 1000, 1000, 480,
                        () => Mount.All, MountType.None, combat: combat ? fight : default,
                        eligible: usable, layout: layout, visible: Mastery.All);

                Frame(false, false, false);
                Frame(true, false, false);
                Frame(true, true, true);
                bool scan = item == Mount.Rift;
                Expect(wheel.Show && wheel.Highlight == item && wheel.Available(item) == scan &&
                    wheel.Availability.HintFor(item) == (scan ? Hint.Release : Hint.InCombat),
                    item.Name + " combat hint and target");
                Expect(Frame(false, true, true) == (scan ? item : null), item.Name + " combat release");
                Frame(true, false, true);
                Frame(true, true, true);
                Expect(Frame(false, true, false) == item, item.Name + " combat ended on release");
                Frame(true, false, false, Mastery.None);
                Frame(true, true, false, Mastery.None);
                Expect(wheel.Shows(item) && wheel.Highlight == item && !wheel.Available(item) &&
                    Frame(false, true, false, Mastery.None) == null, item.Name + " locked and no fallback");
            }
            foreach (var reason in new[] { Hint.CheckKey, Hint.SetKey })
            {
                var blocked = new WheelAvailability(fight, Mastery.All, _ => reason);
                Expect(blocked.Blocks(Mount.Rift) && blocked.Blocks(Mount.All[2]) &&
                    blocked.HintFor(Mount.Rift) == reason, "invalid keys override a usable action");
            }
            foreach (var area in new[] { new MountCombat(false, MapType.Public, mapId: 350),
                         new MountCombat(true, MapType.Public, competitive: true), new MountCombat(false, MapType.Pvp) })
                Expect(area.Blocks(Mount.Rift) && Array.TrueForAll(Mount.All, area.Blocks), "PvP overrides PvE rules");
            var wvw = new MountCombat(false, MapType.RedBorderlands, competitive: true);
            Expect(wvw.Blocks(Mount.Rift) && !wvw.Blocks(Mount.All[2]) && wvw.Blocks(Mount.All[0]),
                "only Warclaw in WvW");
        }

        private static void Recharge()
        {
            var timer = new RiftRecharge();
            var wheel = new Wheel();
            Mount Frame(int now, bool held, int x, bool combat = true) =>
                wheel.Step(true, held, x, 500, 1000, 1000, 480, () => Mount.All, MountType.None, now,
                    combat: new MountCombat(combat, MapType.Public), eligible: Mastery.All,
                    riftRemainingMs: timer.RemainingMs(now));
            Frame(0, false, 500);
            Frame(10, true, 500);
            Frame(20, true, 765);
            Expect(Frame(30, false, 850) == null && timer.RemainingMs(30) == 0, "aim and cancel");
            Frame(40, true, 500);
            var scan = Frame(100, false, 765);
            Expect(scan == Mount.Rift, "combat scan");
            timer.Sent(scan, 100);
            timer.Sent(Mount.Jade, 150);
            Expect(RiftRecharge.Label(timer.RemainingMs(100)) == "" &&
                RiftRecharge.Label(timer.RemainingMs(3599.9)) == "", "no countdown during the scan");
            Frame(200, true, 500);
            Frame(300, true, 765);
            Expect(wheel.Highlight == Mount.Rift && !wheel.Available(Mount.Rift) &&
                wheel.Available(Mount.All[2]), "only the scan is busy");
            Expect(Frame(400, false, 765, false) == null && !wheel.Open, "no repeat scan during cast");
            Frame(3500, true, 500);
            Frame(3599, true, 765);
            Expect(!wheel.Available(Mount.Rift) && wheel.CenterHint == Hint.Scanning, "still casting at 3499 ms");
            Frame(3600, true, 765);
            Expect(wheel.CenterHint == Hint.Recharging && RiftRecharge.Label(timer.RemainingMs(3600)) == "8s" &&
                RiftRecharge.Label(timer.RemainingMs(3601)) == "7s", "countdown starts at cast completion");
            Expect(Frame(8100, false, 765, false) == null, "still blocked eight seconds after the trigger");
            Frame(11300, true, 500);
            Frame(11599, true, 765);
            Expect(!wheel.Available(Mount.Rift) && RiftRecharge.Label(timer.RemainingMs(11599.9)) == "<1s" &&
                Frame(11600, false, 765) == Mount.Rift, "expires on release eight seconds after scan finishes");
            timer.Sent(Mount.Rift, 11600);
            timer.Reset();
            Expect(timer.RemainingMs(11700) == 0, "character change clears the estimate during a scan");
            timer.Sent(Mount.Rift, 12000);
            timer.Reset();
            Expect(timer.RemainingMs(16000) == 0, "reset leaves no scheduled cooldown");
        }

        private static void TrainingAndTerrain()
        {
            var trained = new WheelTraining();
            trained.Track(33, 1);
            trained.Track(36, 3);
            Expect(trained.Locked == Mastery.Jade && !trained.CombatLaunch, "incomplete training");
            trained.Track(33, 2);
            trained.Track(36, 4);
            trained.Track(38, 0);
            trained.Track(29, 0);
            trained.Track(31, 0);
            Expect(trained.Locked == Mastery.None && trained.CombatLaunch && !trained.NeedsRiftCheck &&
                !trained.NeedsWaterCheck, "trained skills require no fallback lookups");
            var baseSkills = new WheelTraining();
            baseSkills.CheckExpansions(new[] { "EndOfDragons", "JanthirWilds" });
            baseSkills.WaterAchievements(fishing: true, skiff: false);
            Expect(baseSkills.Locked == (Mastery.Jade | Mastery.Skiff), "alternate Rift access and basic fishing");
            var core = new WheelTraining();
            core.CheckExpansions(new[] { "GuildWars2" });
            Expect(core.Locked == Mastery.All && !core.NeedsWaterCheck, "no expansion access");

            var context = new MountContext();
            MasteryState At(float z, MapType type = MapType.Public, int map = 15, Mastery locked = Mastery.None)
            {
                context.Update(100, map, type, 0, 0, z);
                return context.Skills(Mastery.All, SkiffMode.Always, SkiffMode.Always, locked);
            }
            Expect(At(1).Eligible == Mastery.All && At(1, locked: Mastery.Jade).Eligible == (Mastery.All & ~Mastery.Jade),
                "training changes on land");
            var swim = At(-.5f);
            Expect(swim.Visible == Mastery.All && swim.Eligible == (Mastery.Rift | Mastery.Skiff), "surface");
            Expect(At(-2).Eligible == Mastery.Rift, "no placement underwater");
            Expect(At(1, MapType.Instance).Eligible == (Mastery.Skiff | Mastery.Fishing), "instance");
            Expect(At(1, map: 350).Eligible == Mastery.None && At(1, MapType.Pvp).Eligible == Mastery.None,
                "competitive areas");
            At(20);
            var hidden = context.Skills(Mastery.All & ~Mastery.Jade, SkiffMode.Off, SkiffMode.NearWater, Mastery.None);
            Expect(hidden.Visible == Mastery.Rift && hidden.Eligible == Mastery.Rift, "off, unbound and far from water");
        }

        internal static void Run()
        {
            LiveAvailability();
            Recharge();
            TrainingAndTerrain();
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
