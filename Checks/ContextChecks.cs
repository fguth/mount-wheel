using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    internal static class ContextChecks
    {
        internal static void Run()
        {
            int checks = 0;
            var context = new MountContext();
            var all = Mount.All;
            void Expect(bool condition, string scenario)
            {
                if (!condition) throw new Exception("Mount context failed for " + scenario);
                checks++;
            }
            bool Shows(params string[] ids) => context.Filter(all).Select(m => m.Id).SequenceEqual(ids);
            bool Normal() => context.Filter(all) == all;
            void Sample(double time, float z, float x = 0, int map = 15) =>
                context.Update(time, map, MapType.Public, x, 0, z);

            Expect(Normal(), "initial state");
            Sample(0, 0);
            Expect(Normal(), "standing at sea level");
            Sample(100, -.05f);
            Expect(Normal(), "minor shoreline movement");
            Sample(200, -.7f);
            Expect(Shows("skimmer"), "water surface");
            Sample(300, -3);
            Expect(Shows("skimmer", "turtle"), "underwater");
            var reordered = new[] { all[8], all[1], all[4] };
            var snapshot = context.Filter(reordered);
            Expect(snapshot.SequenceEqual(new[] { all[8], all[4] }), "custom order");
            var combat = new MountCombat(true, MapType.Public);
            Sample(400, -6);
            Expect(Shows("skimmer", "turtle") && combat.Blocks(all[8]) && !combat.Blocks(all[4]),
                "underwater combat dims Turtle without shifting Skimmer");
            Expect(snapshot.Length == 2 && snapshot[0] == all[8], "previous selection remains stable");
            Sample(500, 10);
            Expect(Normal() && all.Where(m => !combat.Blocks(m)).Select(m => m.Id)
                .SequenceEqual(new[] { "warclaw", "skimmer", "skyscale" }), "combat on land with unknown mastery");
            Expect(!new MountCombat(true, MapType.Public, true).Blocks(all[7]) &&
                new MountCombat(true, MapType.Public, false).Blocks(all[7]), "Combat Launch required for Skyscale");
            Expect(!new MountCombat(false, MapType.Public, false).Blocks(all[7]) &&
                !combat.Blocks(null) && !all.Any(default(MountCombat).Blocks), "no combat or no target");
            foreach (var type in new[] { MapType.EternalBattlegrounds, MapType.RedBorderlands,
                                         MapType.BlueBorderlands, MapType.GreenBorderlands, MapType.WvwLounge })
            {
                context.Update(600, 38, type, 0, 0, -3);
                Expect(Shows("warclaw"), "WvW precedence on " + type);
                Expect(all.All(new MountCombat(true, type, true).Blocks), "no WvW combat remount on " + type);
            }
            Expect(context.Filter(reordered) == reordered, "hidden Warclaw keeps original roster");
            Expect(context.Filter(Array.Empty<Mount>()).Length == 0, "no unlocked mounts");
            context.Update(700, 38, MapType.Pvp, 0, 0, 10);
            Expect(Normal(), "PvP is distinct from WvW");

            context.Reset();
            Sample(0, 30);
            Sample(100, 28);
            Expect(Normal(), "a single drop");
            Sample(200, 26);
            Expect(Shows("griffon", "skyscale"), "sustained fall");
            Sample(240, 25);
            Expect(Shows("griffon", "skyscale") && combat.Blocks(all[1]) && !combat.Blocks(all[7]),
                "combat changes between movement samples preserve flight positions");
            Sample(300, 26);
            Expect(Normal(), "landing");
            for (int i = 0; i <= 50; i++)
                Sample(400 + i * 20, 26 - .057f * i, .15f * i);
            Expect(Shows("griffon", "skyscale"), "glide at 50 FPS");
            Sample(1500, 15, map: 16);
            Expect(Normal(), "map change");
            Sample(1600, 13, map: 16);
            Sample(2200, 8, map: 16);
            Expect(Normal(), "stale sample interval");
            for (int i = 0; i <= 10; i++)
                Sample(2300 + i * 100, 60 - .2f * i, .7f * i);
            Expect(Normal(), "gentle downhill slope");
            Sample(3400, 56);
            Sample(3500, 54, 300);
            Expect(Normal(), "horizontal teleport breaks descent");
            context.Reset();
            for (int i = 0; i <= 10; i++)
                Sample(i * 100, 60 - .29f * i, .69f * i);
            Expect(Normal(), "running down a slope at glider descent speed");
            foreach (var speed in new[] { 2.03f, 9.91f })
            {
                context.Reset();
                for (int i = 0; i <= 10; i++)
                    Sample(i * 100, 60 - .29f * i, speed * .1f * i);
                Expect(Shows("griffon", "skyscale"), "gliding at " + speed + " m/s");
            }
            Sample(3600, -5);
            context.Reset();
            Expect(Normal(), "disable or focus loss");
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {checks} context checks.");
        }
    }
}
