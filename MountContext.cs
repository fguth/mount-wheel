using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    // Availability changes while aiming. Keep it separate from the terrain
    // snapshot so combat never shifts the portraits under the pointer.
    internal readonly struct MountCombat
    {
        private readonly bool _active, _wvw;
        private readonly bool? _combatLaunch;

        internal MountCombat(bool active, MapType map, bool? combatLaunch = null)
        {
            _active = active;
            _wvw = MountContext.IsWvw(map);
            _combatLaunch = combatLaunch;
        }

        // The account API reports zero-based levels. Combat Launch is
        // tier five of Secrets of the Obscure's Flight Training track.
        internal static bool GrantsCombatLaunch(int trackId, int level) => trackId == 36 && level >= 4;

        internal Hint HintFor(Mount mount, Hint shortcut = Hint.Release)
        {
            if (!_active || mount == null) return shortcut;
            if (_wvw) return Hint.InCombat;
            if (mount == Mount.Rift) return shortcut;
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
            return hint == Hint.InCombat || hint == Hint.TrainLaunch;
        }
    }

    // Mumble reports map type and combat directly. Water and flight are
    // estimates from Blish's Z-up position in metres. Never send input here.
    internal sealed class MountContext
    {
        private enum Terrain { Ground, Wvw, Surface, Underwater, Air }
        private Terrain _terrain;
        private bool _masteryMap, _openWorld;
        private float _elevation;
        private int _sampleMap;
        private double _sampleTime;
        private float _x, _y, _z, _startHeight;
        private double _travel, _descentStart;
        private int _descendingSamples;

        internal void Reset()
        {
            _terrain = Terrain.Ground;
            _masteryMap = _openWorld = false;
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

        // Mumble doesn't report waypoint cooldowns or active rifts. GW2 is
        // responsible for those checks when the player releases the trigger.
        internal bool OfferJade => _openWorld && _terrain == Terrain.Ground;
        internal bool OfferRift => _masteryMap;

        internal void Update(double nowMs, int mapId, MapType mapType, float x, float y, float z)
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
            _masteryMap = !wvw && mapType != MapType.Pvp;
            _openWorld = mapType == MapType.Public;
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
