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
            Expect(Frame(700, false, 0) == raptor, "tap at clamped edge");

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
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {_checks} behavior checks.");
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
