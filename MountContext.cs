using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    // Availability changes while aiming. Keep it separate from the terrain
    // snapshot so combat never shifts the portraits under the pointer.
    internal readonly struct MountCombat
    {
        private readonly bool _active, _wvw, _pvp;
        private readonly bool? _combatLaunch;

        internal MountCombat(bool active, MapType map, bool? combatLaunch = null, int mapId = 0, bool competitive = false)
        {
            _active = active;
            _wvw = MountContext.IsWvw(map);
            _pvp = !_wvw && (competitive || mapId == 350 || map == MapType.Pvp ||
                map == MapType.Tournament || map == MapType.UserTournament || map == MapType.Gvg);
            _combatLaunch = combatLaunch;
        }

        // The account API reports zero-based levels. Combat Launch is
        // tier five of Secrets of the Obscure's Flight Training track.
        internal static bool GrantsCombatLaunch(int trackId, int level) => trackId == 36 && level >= 4;

        internal Hint HintFor(Mount mount, Hint shortcut = Hint.Release)
        {
            if (mount == null) return shortcut;
            if (_active && _wvw) return Hint.InCombat;
            if (_pvp || (_wvw && mount.Id != "warclaw")) return Hint.Unavailable;
            if (!_active || mount == Mount.Rift) return shortcut;
            if (mount.IsMastery) return Hint.InCombat;
            if (mount.Id != "skyscale")
                return mount.Id == "warclaw" || mount.Id == "skimmer" ? shortcut : Hint.InCombat;
            if (_combatLaunch == false) return Hint.TrainLaunch;
            if (shortcut != Hint.Release) return shortcut;
            // GW2 activates Combat Launch with the normal Skyscale shortcut.
            // Neither owning Skyscale nor training the mastery proves it is off cooldown.
            return _combatLaunch == true ? Hint.CombatLaunch : Hint.CheckLaunch;
        }

        internal bool Blocks(Mount mount)
        {
            var hint = HintFor(mount);
            return hint == Hint.InCombat || hint == Hint.TrainLaunch || hint == Hint.Unavailable;
        }
    }

    // MumbleLink doesn't report the cast result or cooldown. Only estimate
    // recharge for a Scan for Rift shortcut actually sent by this wheel.
    internal sealed class RiftRecharge
    {
        private const int CastMs = 3500;
        private const int RechargeMs = 8000;
        private double _until;

        internal void Sent(Mount item, double now)
        {
            if (item == Mount.Rift) _until = now + CastMs + RechargeMs;
        }

        internal void Reset() => _until = 0;
        internal int RemainingMs(double now) => now >= _until ? 0 : (int)Math.Ceiling(_until - now);

        // Count both phases from one monotonic timestamp, even when the
        // wheel is closed. The cooldown number only appears after the cast.
        internal static Hint Status(int ms) =>
            ms > RechargeMs ? Hint.Scanning : ms > 0 ? Hint.Recharging : Hint.Release;
        internal static string Label(int ms) =>
            Status(ms) != Hint.Recharging ? "" : ms < 1000 ? "<1s" : $"{ms / 1000}s";
    }

    // Only per-item restrictions belong here. A pending dismount or key-up
    // guards dispatch without making the whole roster look unavailable.
    internal readonly struct WheelAvailability
    {
        private readonly MountCombat _combat;
        private readonly Mastery _blocked;
        private readonly Func<Mount, Hint> _binding;
        internal readonly int RiftRemainingMs;

        internal WheelAvailability(MountCombat combat, Mastery eligible, Func<Mount, Hint> binding,
                                   int riftRemainingMs = 0)
        {
            _combat = combat;
            _blocked = Mastery.All & ~eligible;
            _binding = binding;
            RiftRemainingMs = riftRemainingMs;
        }

        internal Hint HintFor(Mount item)
        {
            if (item == null) return Hint.Choose;
            var hint = _combat.HintFor(item, _binding?.Invoke(item) ?? Hint.Release);
            if (Disabled(hint)) return hint;
            if ((_blocked & item.Skill) != 0) return Hint.Unavailable;
            return item == Mount.Rift ? RiftRecharge.Status(RiftRemainingMs) : hint;
        }

        internal static bool Disabled(Hint hint) =>
            hint != Hint.Release && hint != Hint.CombatLaunch && hint != Hint.CheckLaunch;

        internal bool Blocks(Mount item) => item != null && Disabled(HintFor(item));
    }

    // Built off the UI thread and published only after a successful API read.
    // Fishing and Skiff upgrades are sufficient but not required for the base skills.
    internal sealed class WheelTraining
    {
        private Mastery _known;
        internal bool CombatLaunch { get; private set; }
        internal Mastery Locked { get; private set; } = Mastery.Jade;
        internal bool NeedsWaterCheck => ((_known | Locked) & (Mastery.Skiff | Mastery.Fishing)) != (Mastery.Skiff | Mastery.Fishing);
        internal bool NeedsRiftCheck => (_known & Mastery.Rift) == 0;

        internal void Track(int id, int level)
        {
            if (level < 0) return;
            if (MountCombat.GrantsCombatLaunch(id, level)) CombatLaunch = true;
            if (id == 33 && level >= 2) Locked &= ~Mastery.Jade;
            if (id == 38) _known |= Mastery.Rift;
            if (id == 29) _known |= Mastery.Skiff;
            if (id == 31) _known |= Mastery.Fishing;
        }

        // The API lists achievements with progress. Only check for missing
        // one-step unlocks after a successful, complete response.
        internal void WaterAchievements(bool fishing, bool skiff)
        {
            if (!fishing && (_known & Mastery.Fishing) == 0) Locked |= Mastery.Fishing;
            if (!skiff && (_known & Mastery.Skiff) == 0) Locked |= Mastery.Skiff;
        }

        internal void CheckExpansions(string[] access)
        {
            // Janthir and later expansions have alternate routes to Rift scanning.
            if (NeedsRiftCheck && access.Length != 0 && !access.Contains("JanthirWilds") &&
                !access.Contains("VisionsOfEternity")) Locked |= Mastery.Rift;
            if (access.Length != 0 && !access.Contains("EndOfDragons"))
                Locked |= (Mastery.Fishing | Mastery.Skiff) & ~_known;
        }
    }

    internal readonly struct MasteryState
    {
        internal readonly Mastery Visible, Eligible;

        internal MasteryState(Mastery visible, Mastery eligible)
        {
            Visible = visible;
            Eligible = eligible & visible;
        }
    }

    // Mumble reports map type and combat directly. Water and flight are
    // estimates from Blish's Z-up position in metres. Never send input here.
    internal sealed class MountContext
    {
        private enum Terrain { Ground, Wvw, Surface, Underwater, Air }
        private Terrain _terrain;
        private bool _masteryMap, _openWorld, _hasPosition;
        private float _elevation;
        private int _sampleMap;
        private double _sampleTime;
        private float _x, _y, _z, _startHeight;
        private double _travel, _descentStart;
        private int _descendingSamples;

        internal void Reset()
        {
            _terrain = Terrain.Ground;
            _masteryMap = _openWorld = _hasPosition = false;
            _sampleMap = 0;
            _descendingSamples = 0;
        }

        internal static bool IsWvw(MapType type) =>
            type == MapType.EternalBattlegrounds || type == MapType.BlueBorderlands ||
            type == MapType.GreenBorderlands || type == MapType.RedBorderlands ||
            type == MapType.EdgeOfTheMists || type == MapType.ObsidianSanctum || type == MapType.WvwLounge;

        // MumbleLink gives elevation in metres, not shoreline distance or the
        // depth at the cursor. Always also covers inland lakes and high docks.
        internal bool OfferSkiff(SkiffMode mode) =>
            _masteryMap && _terrain != Terrain.Air && _terrain != Terrain.Underwater &&
            (mode == SkiffMode.Always || (mode == SkiffMode.NearWater && _elevation <= 6f));

        // A fishing pole needs footing on land or on an anchored skiff.
        internal bool OfferFishing(SkiffMode mode) => _terrain != Terrain.Surface && OfferSkiff(mode);

        // Scanning in a zone without an active rift can list the active maps.
        // Mumble does not expose a per-skill cooldown or active rift rotation.
        internal bool OfferJade => _openWorld && _terrain == Terrain.Ground;
        internal bool OfferRift => _openWorld;

        internal MasteryState Skills(Mastery configured, SkiffMode fishing, SkiffMode skiff, Mastery locked)
        {
            bool ShowWater(SkiffMode mode) => mode == SkiffMode.Always ||
                (mode == SkiffMode.NearWater && _hasPosition && _elevation <= 6f);
            var visible = configured;
            if (!ShowWater(fishing)) visible &= ~Mastery.Fishing;
            if (!ShowWater(skiff)) visible &= ~Mastery.Skiff;
            var usable = visible & ~locked;
            if (!OfferFishing(fishing)) usable &= ~Mastery.Fishing;
            if (!OfferSkiff(skiff)) usable &= ~Mastery.Skiff;
            if (!OfferJade) usable &= ~Mastery.Jade;
            if (!OfferRift) usable &= ~Mastery.Rift;
            return new MasteryState(visible, usable);
        }

        internal void Update(double nowMs, int mapId, MapType mapType, float x, float y, float z, bool competitive = false)
        {
            if (mapId <= 0 || float.IsNaN(z) || float.IsInfinity(z) ||
                float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
            {
                Reset();
                return;
            }

            // The competitive flag alone would incorrectly include PvP.
            bool wvw = IsWvw(mapType);
            double elapsed = nowMs - _sampleTime;
            if (_sampleMap != mapId || elapsed < 0 || elapsed > 350) Reset();
            _hasPosition = true;
            // Heart of the Mists reports Public. Water skills can also work in
            // PvE instances with fishable water (e.g. guild halls).
            bool pve = !competitive && mapId != 350;
            _openWorld = pve && mapType == MapType.Public;
            _masteryMap = _openWorld || (pve && mapType == MapType.Instance);
            _elevation = z;
            // Only infer swimming below sea level. Elevated lakes and the
            // shallow margin around a shoreline keep the ordinary wheel.
            if (wvw || z < -.1f)
            {
                _sampleMap = 0;
                _descendingSamples = 0;
                _terrain = wvw ? Terrain.Wvw : z <= -1.2f ? Terrain.Underwater : Terrain.Surface;
                return;
            }

            if (_sampleMap == mapId)
            {
                // Average across short bursts of repeated Mumble ticks. A
                // glider descends at roughly 2.9 m/s. Require sustained travel
                // to distinguish it from a single step, jump or waypoint.
                if (elapsed < 100) return;
                double seconds = elapsed / 1000;
                double dx = x - _x, dy = y - _y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double speed = distance / seconds;
                double down = (_z - z) / seconds;
                bool gliding = down >= 2.25 && down <= 3.5 && speed >= 1 && speed <= 12;
                bool falling = down >= 8 && down <= 34 && speed <= 16;
                if (!gliding && !falling)
                {
                    _descendingSamples = 0;
                    _terrain = Terrain.Ground;
                }
                else
                {
                    if (_descendingSamples++ == 0)
                    {
                        _startHeight = _z;
                        _descentStart = _sampleTime;
                        _travel = 0;
                    }
                    _travel += distance;
                    if (_descendingSamples >= 2 && _startHeight - z >= 1.8f &&
                        (falling || GlideSpeed(_travel * 1000 / (nowMs - _descentStart))))
                        _terrain = Terrain.Air;
                }
            }
            _sampleMap = mapId;
            _sampleTime = nowMs;
            _x = x;
            _y = y;
            _z = z;
        }

        // A downhill run can descend just as fast, but slows horizontally.
        // Check the average against the glider's back, normal and forward speeds.
        private static bool GlideSpeed(double speed) =>
            Math.Abs(speed - 2.03) < .4 || Math.Abs(speed - 7.47) < .3 || Math.Abs(speed - 9.91) < .3;

        // Filter once, on open, to preserve the user's layout for the gesture.
        internal Mount[] Filter(Mount[] roster)
        {
            if (_terrain == Terrain.Ground) return roster;
            var choices = roster.Where(Matches).ToArray();
            return choices.Length == 0 ? roster : choices;
        }

        private bool Matches(Mount mount)
        {
            var id = mount.Id;
            if (_terrain == Terrain.Wvw) return id == "warclaw";
            switch (_terrain)
            {
                case Terrain.Air: return id == "griffon" || id == "skyscale";
                case Terrain.Surface: return id == "skimmer";
                case Terrain.Underwater: return id == "skimmer" || id == "turtle";
                default: return true;
            }
        }
    }
}
