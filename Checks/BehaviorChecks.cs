using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    internal static class BehaviorChecks
    {
        private static int _checks;

        private static void Expect(bool ok, string scenario)
        {
            if (!ok) throw new Exception("Wheel behavior failed for " + scenario);
            _checks++;
        }

        internal static void Run()
        {
            var wheel = new Wheel();
            var mounts = Mount.All.Take(4).ToArray();
            var raptor = mounts[0];
            var griffon = mounts[1];
            var last = griffon;
            var options = new WheelBehavior("raptor");
            Mount Frame(double ms, bool held, int x = 500, bool visible = true, bool allowed = true,
                        MountType riding = MountType.None) =>
                wheel.Step(allowed, held, x, 500, 1000, 1000, 480, () => mounts, riding, ms, options, last, visible);

            Frame(0, false);
            Frame(10, true);
            Expect(wheel.Open && !wheel.Show, "no wheel flash on tap");
            Expect(Frame(10 + Wheel.TapMs - 1, false, 505) == raptor && !wheel.Open, "tap tolerates jitter");
            Expect(Frame(211, false) == null, "tap fires once");
            Frame(250, true);
            Expect(Frame(250 + Wheel.TapMs, false) == null, "hold at threshold cancels in center");
            Frame(500, true);
            Expect(Frame(515, false, 640) == griffon, "release-only flick beats tap");
            Frame(550, true);
            Frame(570, true, 525);
            Expect(wheel.Show && wheel.Selected == -1, "early movement shows wheel even in dead zone");
            Expect(Frame(580, false) == null, "backtracking never reactivates tap");
            Frame(600, true);
            Frame(640, true, allowed: false);
            Expect(Frame(660, false) == null && !wheel.Open, "interrupted tap never commits");
            Frame(680, true, 0);
            Expect(Frame(700, false, 0) == null, "tap outside a clamped wheel cancels");
            Frame(710, true, 35);
            Expect(Frame(720, false, 29) == null, "slight jitter across a clamped rim cannot fire a favorite");
            Frame(730, true, 35);
            Expect(Frame(740, false, 34) == raptor, "quick tap inside a clamped wheel");

            options = new WheelBehavior(centerLast: true);
            Frame(800, true);
            Expect(wheel.Show && wheel.Highlight == griffon && wheel.Selected == -1, "center shows actual previous mount");
            Expect(Frame(1100, false) == griffon, "center works without quick tap");
            Frame(1200, true, 0);
            Expect(wheel.Highlight == null && Frame(1600, false, 0) == null, "edge clamping is not a center choice");
            Frame(1700, true);
            Frame(1720, true, 360);
            Expect(wheel.Highlight == mounts[3] && Frame(1800, false) == griffon, "return to center when enabled");
            Frame(1900, true);
            Expect(Frame(1920, false, allowed: false) == null, "escape cancels center");
            last = Mount.All[8];
            Frame(2000, true);
            Expect(wheel.Highlight == null && Frame(2300, false) == null, "last mount hidden or outside context");

            last = griffon;
            options = new WheelBehavior("raptor", centerLast: true);
            Frame(2400, true);
            Expect(Frame(2500, false) == raptor, "short tap wins over center");
            Frame(2600, true);
            Frame(2800, true);
            Expect(wheel.Show && Frame(2810, false) == griffon, "hold reveals last mount");
            options = new WheelBehavior("skimmer", centerLast: true);
            Frame(2900, true);
            Expect(Frame(2950, false) == null, "missing favorite never substitutes center");
            options = new WheelBehavior("last");
            Frame(3000, true);
            last = raptor;
            Expect(Frame(3050, false) == griffon, "last used snapshot taken on press");
            last = null;
            Frame(3100, true);
            Expect(Frame(3150, false) == null, "no ride yet");
            Expect(Frame(3200, true, riding: MountType.Warclaw) == mounts[2] &&
                Frame(3250, false, riding: MountType.Warclaw) == null, "dismount takes priority over favorite");
            Expect(Frame(3300, false) == null, "no tap after dismount");

            var history = new MountHistory();
            history.Observe("A", MountType.Raptor);
            history.Observe("A", MountType.None);
            Expect(history.Last == raptor, "confirmed mount remembered on foot");
            history.Observe("A", MountType.Skiff);
            Expect(history.Last == raptor, "skiff is not a mount choice");
            history.Observe("A", MountType.Griffon);
            Expect(history.Last == griffon, "new confirmed mount replaces old");
            Expect(history.Observe("B", MountType.None) && history.Last == null, "character switch resets last ride");

            options = new WheelBehavior(actionCamera: true);
            Frame(3400, false, visible: false);
            Frame(3410, true, visible: false);
            Expect(!wheel.Open, "wait for visible pointer");
            Frame(3450, true);
            Frame(3500, true, 640);
            Expect(wheel.Show && Frame(3550, false, visible: false) == griffon, "reticle snap preserves final visible sector");
            Frame(3600, false, visible: false);
            Frame(3620, true);
            Frame(3640, true, 640);
            Expect(Frame(3660, false, visible: false) == griffon, "cursor revealed before button-down");
            Frame(3700, false);
            Frame(3720, true);
            Frame(3740, true, 640);
            Expect(Frame(3760, false, visible: false) == null, "ordinary wheel cancels if cursor disappears");
            Frame(3800, false, visible: false);
            Frame(3850, true, visible: false);
            Frame(4300, true);
            Expect(!wheel.Open && Frame(4320, false, 640) == null, "timeout consumes press");
            Frame(4350, false, visible: false);
            Frame(4400, true, visible: false);
            Frame(4420, true, riding: MountType.Raptor);
            Expect(!wheel.Open && Frame(4450, false, 640) == null, "mount changes while waiting");
            Frame(4500, false, visible: false);
            Frame(4510, true);
            Frame(4530, true, 640, visible: false);
            Expect(!wheel.Open && Frame(4560, false, 640) == null, "cursor hidden mid-hold");
            Frame(4600, false, visible: false);
            Frame(4620, true);
            Frame(4650, true, 640);
            Expect(Frame(4670, false, visible: false, allowed: false) == null, "focus loss beats camera release");
            options = new WheelBehavior("raptor", actionCamera: true);
            Frame(4700, false, visible: false);
            Frame(4720, true, visible: false);
            Expect(Frame(4780, false, visible: false) == null, "no cursor ever shown, no action");
            Frame(4800, true, visible: false);
            Frame(4880, true);
            Expect(Frame(4950, false, visible: false) == raptor, "camera tap");
            Frame(5000, true, visible: false);
            Frame(5150, true);
            Expect(Frame(5250, false, visible: false) == null, "time waiting counts toward hold");
            options = default;
            Frame(5300, false, visible: false);
            Frame(5350, true);
            Expect(!wheel.Open && Frame(5400, false, 640) == null, "camera support disabled by default");

            var context = new MountContext();
            context.Update(5450, 38, MapType.EternalBattlegrounds, 0, 0, 10);
            mounts = context.Filter(Mount.All);
            options = new WheelBehavior("first");
            Expect(Frame(5500, true) == null && wheel.Open, "single match still waits for release");
            mounts = Mount.All;
            Expect(Frame(5550, false) == Mount.All[2], "first follows WvW context captured on press");
            Frame(5600, true);
            Expect(Frame(5650, false) == raptor, "ordinary first slot on next press");
            MountedGestures();
            MountedReleaseParity();
            RapidSkyscaleSwitch();
            SkyscaleCombat();
            SkiffGestures();
            FishingGestures();
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {_checks} behavior checks.");
        }

        // The original mounted press, hold and release must give the same
        // result with the mastery ring hidden, shown or rearranged.
        private static void MountedReleaseParity()
        {
            var rides = new[] { MountType.Skyscale, MountType.Raptor, MountType.Warclaw, MountType.Jackal,
                MountType.Skimmer, MountType.RollerBeetle, MountType.Griffon, MountType.Springer, MountType.SiegeTurtle };
            var mounts = rides.Select(Mount.Riding).ToArray();
            var moved = MasteryLayout.Default.Move(1, 13);
            foreach (var layout in new[] { null, MasteryLayout.Default, moved })
            foreach (var ride in rides)
            foreach (bool camera in new[] { false, true })
            for (int i = 0; i < mounts.Length; i++)
            {
                var wheel = new Wheel();
                var current = Mount.Riding(ride);
                var options = new WheelBehavior("first", centerLast: true, actionCamera: camera);
                double angle = Wheel.Angle(i, mounts.Length);
                int x = 500 + (int)Math.Round(Wheel.PortraitRadius * Math.Sin(angle));
                int y = 500 - (int)Math.Round(Wheel.PortraitRadius * Math.Cos(angle));
                Mount Frame(int ms, bool down, MountType riding, bool aim = false, bool busy = false) =>
                    wheel.Step(true, down, aim ? x : 500, aim ? y : 500, 1000, 1000, 480, () => mounts,
                        riding, ms, options, current, cursorVisible: !camera || (down && ms > 10),
                        shortcutActive: busy, eligible: layout == null ? Mastery.None : Mastery.All,
                        layout: layout, riftRemainingMs: 7500);
                Frame(0, false, ride);
                Expect(Frame(10, true, ride) == current && Frame(45, true, ride, busy: true) == null &&
                    Frame(210, true, ride, true) == null && !wheel.Open, "one dismount before choosing");
                Expect(Frame(270, true, MountType.None, true) == null && wheel.Show && wheel.Highlight == mounts[i],
                    "aim after dismount with mastery layout " + layout?.Save());
                Expect(Frame(310, false, MountType.None, !camera) == mounts[i] &&
                    Frame(320, false, MountType.None) == null && !wheel.Open,
                    $"one release from {current.Name} to {mounts[i].Name}");
            }
        }

        private static void RapidSkyscaleSwitch()
        {
            var wheel = new Wheel();
            var sky = Mount.Riding(MountType.Skyscale);
            var mounts = new[] { sky, Mount.All[2], Mount.All[0], Mount.All[4] };
            const MountType ride = MountType.Skyscale;
            Mount Frame(int ms, bool held, MountType riding, int x = 500, int y = 500,
                        bool combat = false, bool busy = false) =>
                wheel.Step(true, held, x, y, 1000, 1000, 480, () => mounts, riding, ms,
                    new WheelBehavior(centerLast: true, actionCamera: true), sky, shortcutActive: busy,
                    combat: new MountCombat(combat, MapType.Public, false), eligible: Mastery.All);

            Frame(0, false, MountType.None);
            Frame(10, true, MountType.None);
            Expect(Frame(90, false, MountType.None, y: 360) == sky, "choose Skyscale");
            Expect(Frame(180, true, ride) == sky, "press again to dismount Skyscale");
            Frame(380, true, ride, 640);
            Expect(!wheel.Open, "wait for the dismount before offering a second action");
            Frame(390, true, MountType.None, 640);
            Expect(wheel.Show && wheel.Highlight == mounts[1] && mounts.All(wheel.Available) &&
                wheel.Available(Mount.Rift) && wheel.CenterHint == Hint.Release,
                "confirmed Skyscale dismount exposes the whole roster immediately");
            Frame(400, true, MountType.None, y: 640, combat: true);
            Expect(wheel.CenterHint == Hint.InCombat, "combat starts during the hold");
            Frame(415, true, MountType.None, 640, combat: true);
            Expect(!wheel.Available(sky) && !wheel.Available(mounts[2]) && wheel.Available(mounts[1]) &&
                wheel.Available(mounts[3]) && wheel.Available(Mount.Rift) && !wheel.Available(Mount.Jade),
                "only real combat restrictions dim icons while aiming");
            Expect(Frame(430, false, MountType.None, 640, combat: true) == mounts[1],
                "release on Warclaw as soon as Skyscale dismount is confirmed");

            Frame(550, true, ride);
            Frame(750, true, ride, 640);
            Expect(Frame(765, false, ride, 640) == null && !wheel.Open, "no action while still mounted");
            Expect(Frame(790, true, ride) == sky, "fresh press can retry a rejected dismount promptly");
            Expect(Frame(1080, true, ride, 640) == null && Frame(1300, true, ride, 640) == null &&
                Frame(1320, false, ride, 640) == null, "no automatic retry, second dismount or deferred mount");
            Expect(Frame(1350, false, MountType.None) == null, "late confirmation cannot trigger a shortcut");
            Frame(1450, true, MountType.None, busy: true);
            Expect(!wheel.Open && Frame(1460, false, MountType.None, 640, busy: true) == null,
                "no second command during an active shortcut");
        }

        private static void SkiffGestures()
        {
            var wheel = new Wheel();
            var mounts = Mount.All.Take(4).ToArray();
            var bottom = mounts[2]; // Warclaw would still be usable if a blocked skiff fell through in combat.
            var last = mounts[1];
            var fighting = new MountCombat(true, MapType.Public);
            var options = new WheelBehavior("first", centerLast: true);
            double now = 0;
            // Skiff stays 2° toward Fishing, even when only Skiff is shown.
            // At this stop its 13° half-width reaches 11° right and 15° left.
            var solo = MasteryLayout.Read("18,6,14,12");
            Mount Frame(bool held, int x = 500, int y = 500, bool available = true, bool combat = false,
                        bool allowed = true, bool visible = true, int size = 480, int height = 1000,
                        MountType riding = MountType.None, int elapsed = 25) =>
                wheel.Step(allowed, held, x, y, 1000, height, size, () => mounts, riding, now += elapsed,
                    options, last, visible, combat: combat ? fighting : default,
                    eligible: available ? Mastery.Skiff : Mastery.None, layout: solo);

            Expect(!Mount.All.Contains(Mount.Skiff) && Mount.Riding(MountType.Skiff) == null,
                "Summon Skiff is not a mount or a dismount shortcut");
            Frame(false);
            Frame(true);
            Expect(wheel.Shows(Mount.Skiff) && wheel.Items.SequenceEqual(mounts), "skiff preserves ordinary slots");
            Expect(Frame(true, y: 795) == null && wheel.Show && wheel.Highlight == Mount.Skiff && wheel.Selected == -1,
                "hover near the tab edge names Skiff without selecting the mount underneath");
            Expect(Frame(false, y: 795) == Mount.Skiff && !wheel.Open && !wheel.Shows(Mount.Skiff) &&
                Frame(false, y: 795) == null, "one summon on release only");
            Frame(true);
            Expect(Frame(false) == mounts[0], "skiff never replaces a quick tap");
            Frame(true);
            Frame(true, y: 762);
            Expect(Frame(false) == last, "backtracking off skiff restores the center action");
            Frame(true);
            Frame(true, y: 762);
            Expect(Frame(false, y: 645) == bottom, "returning to the bottom portrait chooses the mount");
            Frame(true);
            Expect(Frame(false, x: 850) == null, "ordinary flick past the ring cancels");
            Frame(true);
            Expect(Frame(false, y: 238) == null, "empty space opposite the skiff");
            foreach (var (dx, dy, choice) in new[] {
                (0, 210, bottom), (0, 211, null), (0, 231, null),
                (0, 232, Mount.Skiff), (0, 298, Mount.Skiff), (0, 299, null),
                (48, 250, Mount.Skiff), (-66, 250, Mount.Skiff), (49, 250, null), (-67, 250, null)
            })
            {
                Frame(true);
                Frame(true, 500 + dx, 500 + dy);
                Expect(wheel.Highlight == choice, $"single skiff hover at {dx},{dy}");
                Expect(Frame(false, 500 + dx, 500 + dy) == choice, $"bounded skiff sector at {dx},{dy}");
            }

            Frame(true, available: false);
            Frame(true, y: 762);
            Expect(!wheel.Shows(Mount.Skiff) && Frame(false, y: 762) == null, "new proximity cannot fill empty space mid-gesture");
            Frame(true);
            Frame(true, y: 762, available: false);
            Expect(wheel.Shows(Mount.Skiff) && Frame(false, y: 762, available: false) == null,
                "lost proximity cannot fall through to Warclaw");
            Frame(true);
            Frame(true, y: 762);
            Expect(Frame(false, y: 762, combat: true) == null, "combat on release prevents summoning");
            Frame(true, combat: true);
            Frame(true, y: 762, combat: true);
            Expect(Frame(false, y: 762) == Mount.Skiff, "combat ended while aiming at the skiff");
            Frame(true);
            Expect(Frame(false, y: 762) == Mount.Skiff, "fresh eligible gesture after combat");
            Frame(true);
            Frame(true, y: 762);
            Expect(Frame(false, y: 762, allowed: false) == null && !wheel.Shows(Mount.Skiff), "cancel while aiming at skiff");
            Frame(false);
            Frame(true);
            Expect(Frame(false, y: 762, height: 960) == null && !wheel.Open, "resize cancels a skiff flick");

            options = default;
            Frame(false);
            foreach (var preset in Enum.GetValues<WheelSize>())
            {
                int size = (int)preset;
                Frame(true, x: 999, y: 999, size: size);
                int targetY = wheel.Y + 295 * wheel.Size / 480;
                Expect(wheel.Shows(Mount.Skiff) && wheel.ExtraHeight == (70 * size + 479) / 480 &&
                    wheel.Y + 298 * wheel.Size / 480 < 1000 &&
                    Frame(false, wheel.X, targetY, size: size) == Mount.Skiff, "visible skiff at bottom right " + preset);
            }
            Frame(true, y: 958);
            Expect(wheel.Highlight == null && Frame(false, y: 958) == null,
                "inward clamping alone must not trigger a skiff");
            Frame(true, x: 0, y: 0, height: 320);
            Expect(wheel.Size + wheel.ExtraHeight <= 320 && wheel.Y + 298 * wheel.Size / 480 < 320 &&
                Frame(false, wheel.X, wheel.Y + 295 * wheel.Size / 480, height: 320) == Mount.Skiff,
                "short screen scales the outer target together with the wheel");
            Expect(Frame(true, riding: MountType.Skiff) == null && !wheel.Open && Frame(false, y: 762) == null,
                "already on a skiff never triggers a dismount or summon");
            Expect(Frame(true, riding: MountType.Skimmer) == Mount.Riding(MountType.Skimmer),
                "pressing on Skimmer only dismounts");
            Frame(true, y: 762, elapsed: Wheel.TapMs + 1);
            Expect(wheel.Highlight == Mount.Skiff && Frame(false, y: 762) == Mount.Skiff,
                "switch to skiff once dismount is confirmed");

            options = new WheelBehavior(actionCamera: true);
            Frame(false, visible: false);
            Frame(true, visible: false);
            Frame(true);
            Frame(true, y: 762);
            Expect(Frame(false, visible: false) == Mount.Skiff, "skiff uses last visible Action Camera aim");
            mounts = Array.Empty<Mount>();
            options = new WheelBehavior("first", centerLast: true);
            Frame(false);
            Frame(true);
            Expect(wheel.Shows(Mount.Skiff) && wheel.Open && Frame(false) == null, "skiff alone is never the first-mount tap");
            Frame(true);
            Expect(Frame(false, x: 650) == null, "no phantom wedge on skiff-only wheel");
            Frame(true);
            Expect(Frame(false, y: 762) == Mount.Skiff, "skiff works without selected mounts");
            Frame(true, available: false);
            Expect(!wheel.Open && !wheel.Shows(Mount.Skiff), "no wheel when every target is hidden");
        }

        private static void FishingGestures()
        {
            var wheel = new Wheel();
            var mounts = Mount.All.Take(4).ToArray();
            var last = mounts[1];
            var options = new WheelBehavior("first", centerLast: true);
            var combat = new MountCombat(true, MapType.Public);
            double now = 0;
            Mount Frame(bool held, int dx = 0, int dy = 0, bool skiff = true, bool fishing = true,
                        bool fighting = false, MountType riding = MountType.None) =>
                wheel.Step(true, held, 500 + dx, 500 + dy, 1000, 1000, 480, () => mounts, riding,
                    now += 25, options, last, combat: fighting ? combat : default,
                    eligible: (skiff ? Mastery.Skiff : Mastery.None) | (fishing ? Mastery.Fishing : Mastery.None));

            Frame(false);
            Frame(true);
            Expect(wheel.Shows(Mount.Skiff) && wheel.Shows(Mount.Fishing) && !Mount.All.Contains(Mount.Fishing) &&
                wheel.Items.SequenceEqual(mounts), "both mastery actions leave the mount slots intact");
            Expect(Frame(false) == mounts[0], "mastery actions leave Quick tap intact");
            Frame(true);
            Frame(true, 60, 258);
            Expect(wheel.Highlight == Mount.Skiff && wheel.Selected == -1, "right tab highlights Skiff");
            Expect(Frame(true, -60, 258) == null && wheel.Highlight == Mount.Fishing && wheel.Selected == -1,
                "crossing into Fishing on the left updates hover without sending a shortcut");
            Expect(Frame(false, -60, 258) == Mount.Fishing && !wheel.Shows(Mount.Fishing) && !wheel.Shows(Mount.Skiff) &&
                Frame(false, -60, 258) == null, "Fishing fires once on release and clears both tabs");
            Frame(true);
            Frame(true, -90, 246);
            Expect(Frame(false) == last, "backtracking from Fishing restores the previous mount");
            foreach (var (dx, dy, choice) in new[] {
                (-108, 220, null), (-107, 220, Mount.Fishing), (-1, 265, Mount.Fishing),
                (0, 265, Mount.Skiff), (1, 265, Mount.Skiff), (107, 220, Mount.Skiff), (108, 220, null),
                (-60, 224, null), (-60, 225, Mount.Fishing), (-60, 291, Mount.Fishing), (-60, 292, null),
                (60, 224, null), (60, 225, Mount.Skiff), (60, 291, Mount.Skiff), (60, 292, null)
            })
            {
                Frame(true);
                Frame(true, dx, dy);
                Expect(wheel.Highlight == choice, $"paired mastery hover at {dx},{dy}");
                Expect(Frame(false, dx, dy) == choice, $"paired mastery boundary at {dx},{dy}");
            }

            Frame(true, skiff: false);
            Expect(wheel.Shows(Mount.Fishing) && !wheel.Shows(Mount.Skiff) && Frame(false, -45, 255) == Mount.Fishing,
                "Fishing stays at its chosen position when Skiff becomes available");
            Frame(true, fishing: false);
            Expect(Frame(false, 45, 255) == Mount.Skiff, "new Fishing availability cannot split an open Skiff tab");
            Frame(true);
            Frame(true, -45, 255, fishing: false);
            Expect(wheel.Shows(Mount.Fishing) && Frame(false, -45, 255, fishing: false) == null,
                "lost Fishing cannot send Skiff or the mount underneath");
            Frame(true);
            Expect(Frame(false, 45, 255, skiff: false) == null, "lost Skiff cannot send Fishing");
            Frame(true);
            Expect(Frame(false, -90, 246, fighting: true) == null, "combat on release blocks Fishing");
            Frame(true);
            Expect(Frame(false, 90, 246, fighting: true) == null, "combat on release blocks Skiff");
            Frame(true, fighting: true);
            Frame(true, -90, 246, fighting: true);
            Expect(wheel.Highlight == Mount.Fishing && Frame(false, -90, 246) == Mount.Fishing,
                "Fishing becomes usable when combat ends during the gesture");
            Expect(Frame(true, riding: MountType.Skiff) == null && !wheel.Open && Frame(false, 90, 246) == null,
                "neither mastery fires while steering a skiff");

            mounts = Array.Empty<Mount>();
            Frame(true, skiff: false);
            Expect(wheel.Show && wheel.ExtraHeight == 70 && Frame(false, 0, 298, skiff: false) == Mount.Fishing,
                "Fishing alone gets space below the wheel even with all mounts hidden");
            Frame(true, skiff: false);
            Expect(Frame(false, -108, 220, skiff: false) == null, "solo Fishing has the same outer edge as paired Fishing");
        }

        private static void SkyscaleCombat()
        {
            var sky = Mount.Riding(MountType.Skyscale);
            var mounts = new[] { sky };
            var wheel = new Wheel();
            var options = new WheelBehavior("skyscale", centerLast: true);
            var combat = new MountCombat(true, MapType.Public, false);
            Mount Frame(int ms, bool held, int x = 500, MountType riding = MountType.None) =>
                wheel.Step(true, held, x, 500, 1000, 1000, 480, () => mounts, riding, ms, options, sky, combat: combat);

            Frame(0, false);
            Frame(10, true);
            Expect(Frame(70, false) == null, "untrained Skyscale quick tap");
            Frame(100, true);
            Frame(350, true);
            Expect(wheel.Highlight == sky && Frame(360, false) == null, "untrained Skyscale center");
            Frame(400, true);
            Frame(650, true, 640);
            Expect(wheel.Highlight == sky && Frame(660, false, 640) == null, "untrained Skyscale wedge");
            Expect(Frame(700, true, riding: MountType.Skyscale) == sky, "dismount never needs Combat Launch");
            Frame(720, false);
            Frame(800, true);
            combat = new MountCombat(true, MapType.Public, true);
            Expect(Frame(850, false) == sky, "mastery confirmed mid-gesture");
            Frame(900, true);
            combat = new MountCombat(true, MapType.Public, false);
            Expect(Frame(950, false) == null, "new information blocks the same release");
            Frame(1000, true);
            combat = default;
            Expect(Frame(1050, false) == sky, "combat ended while holding");
        }

        private static void MountedGestures()
        {
            var wheel = new Wheel();
            var mounts = Mount.All.Take(4).ToArray();
            var raptor = mounts[0];
            var griffon = mounts[1];
            var options = new WheelBehavior("raptor", centerLast: true, actionCamera: true);
            const MountType ride = MountType.Raptor;
            var combat = new MountCombat(true, MapType.Public);
            Mount Frame(double ms, bool held, MountType riding = MountType.None, int x = 500,
                        bool allowed = true, bool visible = true, bool busy = false, bool fighting = false, int width = 1000) =>
                wheel.Step(allowed, held, x, 500, width, 1000, 480, () => mounts, riding, ms,
                    options, raptor, visible, busy, fighting ? combat : default);

            Frame(0, false, ride);
            Expect(Frame(10, true, ride) == raptor && !wheel.Open, "dismount on mouse down");
            Expect(Frame(40, true, ride, busy: true) == null &&
                Frame(80, false, x: 640) == null && !wheel.Open, "quick click cannot remount even with movement");
            Expect(Frame(100, true) == null && Frame(140, false) == raptor, "next on-foot tap still uses favorite");

            Frame(200, true, ride);
            Frame(240, true, ride, busy: true);
            Frame(270, true, x: 640);
            Expect(Frame(399, true, x: 640) == null && !wheel.Show, "wait for hold threshold");
            Expect(Frame(400, true, x: 640) == null && wheel.Show && wheel.Highlight == griffon,
                "held wheel remembers original pointer");
            Expect(Frame(450, true, x: 640) == null && Frame(500, false, x: 640) == griffon &&
                Frame(530, false, x: 640) == null, "ride only on directional release, once");
            Frame(600, true, ride);
            Frame(830, true);
            Expect(wheel.Show && wheel.Highlight == null && Frame(870, false) == null,
                "no automatic center or favorite after dismount");
            Frame(900, true, ride);
            Expect(Frame(1150, true, ride, 640) == null && !wheel.Open, "wait for Mumble dismount");
            Expect(Frame(1200, true, x: 640, busy: true) == null && !wheel.Open, "no overlapping stroke");
            Frame(1250, true, x: 640);
            Expect(wheel.Show && Frame(1280, false, x: 360) == mounts[3], "last direction wins after delayed dismount");
            Frame(1300, true, ride);
            Expect(Frame(1600, false, ride, 640) == null && Frame(1660, false) == null,
                "early release never queues a ride");

            void Interrupt(string reason, Action interrupt)
            {
                Frame(2000, false, ride);
                Expect(Frame(2010, true, ride) == raptor, reason + " starts with one dismount");
                interrupt();
                Expect(Frame(3000, true, x: 640) == null && !wheel.Open &&
                    Frame(3050, false, x: 640) == null, reason + " consumes the hold");
            }
            Interrupt("missing shortcut", wheel.Cancel);
            Interrupt("Escape or lost focus", () => Frame(2100, true, allowed: false));
            Interrupt("unexpected ride", () => Frame(2100, true, MountType.Skimmer));
            Interrupt("failed dismount", () => Frame(2800, true, ride));
            Interrupt("late dismount", () => Frame(2800, true));
            Interrupt("resize", () => Frame(2100, true, width: 900));
            Interrupt("remount during hold", () => { Frame(2090, true); Frame(2130, true, ride); });
            Interrupt("lost focus while aiming", () => { Frame(2300, true); Frame(2310, true, allowed: false); });
            Interrupt("empty roster", () => { var full = mounts; mounts = Array.Empty<Mount>(); Frame(2300, true); mounts = full; });

            Frame(3100, false, ride, visible: false);
            Expect(Frame(3110, true, ride, visible: false) == raptor, "Action Camera dismount on press");
            Frame(3200, true, x: 300);
            Frame(3350, true, x: 440);
            Expect(wheel.Show && wheel.X == 300 && Frame(3410, false, visible: false) == griffon,
                "Action Camera uses first visible origin and last visible aim");
            Frame(3500, true, ride, visible: false);
            Frame(3910, true, visible: false);
            Expect(Frame(4000, true, x: 640) == null && !wheel.Show &&
                Frame(4050, false, x: 640) == null, "no remount after cursor timeout");
            Frame(4100, true, ride, 0);
            Frame(4340, true, x: 0);
            Expect(wheel.Show && Frame(4400, false, x: 0) == null, "screen edge alone cannot remount");

            Expect(Frame(4500, true, ride, fighting: true) == raptor, "combat permits dismount");
            Frame(4740, true, x: 640, fighting: true);
            Expect(wheel.Highlight == griffon && Frame(4800, false, x: 640, fighting: true) == null,
                "blocked portrait can be inspected but never mounts");
            Frame(4900, true, fighting: true);
            Expect(Frame(4950, false, fighting: true) == null, "combat blocks quick tap");
            Frame(5000, true);
            Frame(5210, true, fighting: true);
            Expect(wheel.Highlight == raptor && Frame(5230, false, fighting: true) == null, "combat blocks center");
            Frame(5300, true);
            Frame(5340, true, x: 640);
            Expect(Frame(5400, false, x: 640, fighting: true) == null, "combat started on release");
            Frame(5500, true, fighting: true);
            Frame(5540, true, x: 640, fighting: true);
            Expect(Frame(5600, false, x: 640) == griffon, "combat ended on release");
            options = default;
            Frame(5700, true, ride);
            Frame(5900, true);
            Expect(wheel.Show && Frame(5950, false, x: 640) == griffon, "switch works with all options off");

            mounts = new[] { Mount.All[2] };
            Frame(6000, true, ride, fighting: true);
            Frame(6220, true, x: 640, fighting: true);
            Expect(wheel.Highlight == mounts[0] && Frame(6250, false, x: 640, fighting: true) == mounts[0],
                "a combat-eligible Warclaw can be selected on release");
            combat = new MountCombat(true, MapType.EternalBattlegrounds);
            Expect(Frame(6300, true, MountType.Warclaw, fighting: true) == mounts[0],
                "WvW combat allows dismount");
            Frame(6520, true, x: 640, fighting: true);
            Expect(wheel.Highlight == mounts[0] && Frame(6550, false, x: 640, fighting: true) == null,
                "WvW combat blocks the same Warclaw remount");
        }
    }
}
