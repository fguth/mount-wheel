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
            bool NoSkiff() => !context.OfferSkiff(SkiffMode.NearWater) && !context.OfferSkiff(SkiffMode.Always);
            bool NoFishing() => !context.OfferFishing(SkiffMode.NearWater) && !context.OfferFishing(SkiffMode.Always);

            Expect(Normal(), "initial state");
            Expect(NoSkiff(), "no skiff before a valid position");
            Expect(NoFishing(), "no fishing before a valid position");
            Sample(0, 0);
            Expect(Normal(), "standing at sea level");
            Expect(context.OfferSkiff(SkiffMode.NearWater) && context.OfferSkiff(SkiffMode.Always) &&
                !context.OfferSkiff(SkiffMode.Off), "shoreline skiff modes without filtering the roster");
            Expect(context.OfferFishing(SkiffMode.NearWater) && context.OfferFishing(SkiffMode.Always) &&
                !context.OfferFishing(SkiffMode.Off), "fish from the shore with independent visibility");
            Sample(100, -.05f);
            Expect(Normal(), "minor shoreline movement");
            Sample(200, -.7f);
            Expect(Shows("skimmer"), "water surface");
            Expect(context.OfferSkiff(SkiffMode.NearWater) && !context.OfferSkiff(SkiffMode.Off),
                "surface skiff accompanies Skimmer");
            Expect(NoFishing(), "can summon a skiff while swimming but cannot fish");
            Sample(300, -3);
            Expect(Shows("skimmer", "turtle"), "underwater");
            Expect(NoSkiff(), "never summon underwater");
            Expect(NoFishing(), "never fish underwater");
            var reordered = new[] { all[8], all[1], all[4] };
            var snapshot = context.Filter(reordered);
            Expect(snapshot.SequenceEqual(new[] { all[8], all[4] }), "custom order");
            var combat = new MountCombat(true, MapType.Public);
            Sample(400, -6);
            Expect(Shows("skimmer", "turtle") && combat.Blocks(all[8]) && !combat.Blocks(all[4]),
                "underwater combat dims Turtle without shifting Skimmer");
            Expect(snapshot.Length == 2 && snapshot[0] == all[8], "previous selection remains stable");
            Sample(500, 10);
            Expect(!context.OfferSkiff(SkiffMode.NearWater) && context.OfferSkiff(SkiffMode.Always),
                "elevated lakes require the always option");
            Expect(!context.OfferFishing(SkiffMode.NearWater) && context.OfferFishing(SkiffMode.Always),
                "can enable Fishing alone for a high dock");
            Expect(combat.HintFor(Mount.Fishing) == Hint.InCombat && combat.Blocks(Mount.Fishing),
                "Fishing explains its combat restriction");
            Expect(Normal() && all.Where(m => !combat.Blocks(m)).Select(m => m.Id)
                .SequenceEqual(new[] { "warclaw", "skimmer", "skyscale" }), "combat on land with unknown mastery");
            Expect(!new MountCombat(true, MapType.Public, true).Blocks(all[7]) &&
                new MountCombat(true, MapType.Public, false).Blocks(all[7]), "Combat Launch required for Skyscale");
            var sky = Mount.Riding(MountType.Skyscale);
            var trained = new MountCombat(true, MapType.Public, true);
            var untrained = new MountCombat(true, MapType.Public, false);
            Expect(!MountCombat.GrantsCombatLaunch(36, 3) && MountCombat.GrantsCombatLaunch(36, 4) &&
                MountCombat.GrantsCombatLaunch(36, 6) && !MountCombat.GrantsCombatLaunch(20, 6),
                "only Flight Training tier five or higher grants Combat Launch");
            Expect(untrained.HintFor(sky) == Hint.TrainLaunch && untrained.Blocks(sky), "explain missing mastery");
            Expect(combat.HintFor(sky) == Hint.CheckLaunch && !combat.Blocks(sky),
                "unknown training is visibly uncertain without locking out manual users");
            Expect(trained.HintFor(sky) == Hint.CombatLaunch && !trained.Blocks(sky), "trained uses normal key");
            Expect(trained.HintFor(sky, Hint.CheckKey) == Hint.CheckKey &&
                combat.HintFor(sky, Hint.SetKey) == Hint.SetKey, "preserve actionable shortcut warnings");
            Expect(new MountCombat(false, MapType.Public, false).HintFor(sky) == Hint.Release,
                "no mastery needed outside combat");
            Expect(new MountCombat(true, MapType.RedBorderlands, false).HintFor(sky) == Hint.InCombat,
                "WvW restriction takes priority");
            Expect(!new MountCombat(false, MapType.Public, false).Blocks(all[7]) &&
                !combat.Blocks(null) && !all.Any(default(MountCombat).Blocks), "no combat or no target");
            foreach (var type in new[] { MapType.EternalBattlegrounds, MapType.RedBorderlands,
                                         MapType.BlueBorderlands, MapType.GreenBorderlands, MapType.WvwLounge })
            {
                context.Update(600, 38, type, 0, 0, -3);
                Expect(Shows("warclaw"), "WvW precedence on " + type);
                Expect(all.All(new MountCombat(true, type, true).Blocks), "no WvW combat remount on " + type);
                context.Update(610, 38, type, 0, 0, 0);
                Expect(NoSkiff(), "WvW excludes skiff even at sea level on " + type);
                Expect(NoFishing(), "WvW excludes fishing on " + type);
            }
            Expect(context.Filter(reordered) == reordered, "hidden Warclaw keeps original roster");
            Expect(context.Filter(Array.Empty<Mount>()).Length == 0, "no unlocked mounts");
            context.Update(700, 38, MapType.Pvp, 0, 0, 10);
            Expect(Normal(), "PvP is distinct from WvW");
            context.Update(710, 38, MapType.Pvp, 0, 0, 0);
            Expect(NoSkiff(), "PvP excludes skiff even at sea level");
            Expect(NoFishing(), "PvP excludes fishing even at sea level");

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
            Expect(NoSkiff(), "glide excludes even an always-visible skiff");
            Expect(NoFishing(), "glide excludes even always-visible fishing");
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
            Sample(0, 6);
            Expect(context.OfferSkiff(SkiffMode.NearWater), "upper shore boundary");
            Sample(100, 6.01f);
            Expect(!context.OfferSkiff(SkiffMode.NearWater), "above the shore boundary");
            Sample(200, -1.19f);
            Expect(context.OfferSkiff(SkiffMode.NearWater), "just above the underwater boundary");
            Sample(300, -1.2f);
            Expect(NoSkiff(), "at the underwater boundary");
            Sample(400, 6);
            Sample(500, 4);
            Sample(600, 2);
            Expect(NoSkiff(), "falling near the ocean does not imply a shoreline");
            Expect(NoFishing(), "cannot fish while falling near the ocean");
            Sample(700, 2);
            Expect(context.OfferSkiff(SkiffMode.NearWater), "landing restores shoreline availability");
            Expect(context.OfferFishing(SkiffMode.NearWater), "landing restores fishing");
            context.Reset();
            Expect(NoSkiff(), "reset forgets a previous shoreline");
            Expect(NoFishing(), "reset forgets a previous fishing spot");
            foreach (float z in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
            {
                Sample(0, 0);
                Sample(100, z);
                Expect(NoSkiff(), "invalid elevation clears skiff proximity " + z);
                Expect(NoFishing(), "invalid elevation clears fishing proximity " + z);
            }
            Sample(0, 0);
            context.Update(100, 15, MapType.Public, float.NaN, 0, 0);
            Expect(NoSkiff(), "unknown horizontal position clears skiff proximity");
            Sample(0, 0);
            context.Update(100, 15, MapType.Public, 0, float.PositiveInfinity, 0);
            Expect(NoSkiff(), "invalid horizontal position clears skiff proximity");
            Sample(0, 0);
            Sample(100, 0, map: 0);
            Expect(NoSkiff(), "invalid map clears skiff proximity");
            Expect(NoFishing(), "invalid map clears fishing proximity");
            Console.WriteLine($"Quoxdoo's Mount Wheel passed {checks} context checks.");
        }
    }
}
