using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    // Existing profiles store the three mouse choices in this order.
    internal enum Trigger { MiddleButton, Mouse4, Mouse5, Keyboard }
    internal enum WheelSize { Compact = 380, Regular = 480, Large = 580 }
    internal enum MountList { Automatic, Manual }
    internal enum Hint { Release, SetKey, Choose, CheckKey, InCombat }

    internal sealed class Mount
    {
        internal readonly string Id, Name;
        internal readonly int Art;
        private readonly MountType _type;
        private Mount(string id, string name, int art, MountType type)
        { Id = id; Name = name; Art = art; _type = type; }
        internal static readonly Mount[] All =
        {
            new Mount("raptor", "Raptor", 0, MountType.Raptor),
            new Mount("griffon", "Griffon", 1, MountType.Griffon),
            new Mount("warclaw", "Warclaw", 2, MountType.Warclaw),
            new Mount("jackal", "Jackal", 3, MountType.Jackal),
            new Mount("skimmer", "Skimmer", 4, MountType.Skimmer),
            new Mount("springer", "Springer", 5, MountType.Springer),
            new Mount("roller_beetle", "Roller Beetle", 6, MountType.RollerBeetle),
            new Mount("skyscale", "Skyscale", 7, MountType.Skyscale),
            new Mount("turtle", "Siege Turtle", 8, MountType.SiegeTurtle)
        };

        // The wheel order and MumbleLink's mount indices are unrelated.
        // Skiffs and future unknown types never send a shortcut.
        internal static Mount Riding(MountType type)
        {
            foreach (var m in All)
                if (m._type == type) return m;
            return null;
        }
    }

    // Confirm the last successful ride from Mumble, including mounts chosen
    // outside the wheel. Do not persist character names or speculative picks.
    internal sealed class MountHistory
    {
        private string _character;
        internal Mount Last { get; private set; }

        internal bool Observe(string character, MountType riding)
        {
            bool changed = character != _character;
            if (changed)
            {
                Last = null;
                _character = character;
            }
            if (!string.IsNullOrEmpty(character) && riding != MountType.None)
                Last = Mount.Riding(riding) ?? Last;
            return changed;
        }
    }

    internal readonly struct WheelBehavior
    {
        internal readonly string QuickTap;
        internal readonly bool CenterLast, ActionCamera;

        internal WheelBehavior(string quickTap = "", bool centerLast = false, bool actionCamera = false)
        {
            QuickTap = quickTap;
            CenterLast = centerLast;
            ActionCamera = actionCamera;
        }
    }

    // Pure input logic, in Blish HUD's scaled coordinates. The same frame that
    // sees button-up performs the final hit test so fast flicks aren't dropped.
    internal sealed class Wheel
    {
        internal const int ArtworkSize = 480, PortraitRadius = 145;
        internal const int TapMs = 200;
        private const int DismountWaitMs = 700;
        private const int CursorWaitMs = 350;
        private enum Phase { Disarmed, Ready, Pressed, Choosing }
        private Phase _phase;
        private bool _cameraPress, _tapping, _hasCursor, _startedMounted;
        private MountType _awaitingDismount;
        private double _pressedAt;
        private int _pointerX, _pointerY;
        private Mount _tap, _center;
        private int _startX, _startY, _width, _height;
        internal int X { get; private set; }
        internal int Y { get; private set; }
        internal int Size { get; private set; }
        internal Mount[] Items { get; private set; }
        internal bool Open => _phase == Phase.Choosing;
        internal bool Show => Open && !_tapping;
        internal int Selected { get; private set; } = -1;
        internal Mount Highlight { get; private set; }
        internal static double Angle(int i, int count) => i * 2 * Math.PI / count;
        internal static int Sector(double dx, double dy, int count)
        {
            double sector = Math.Atan2(dx, -dy) / (2 * Math.PI) * count;
            return ((int)Math.Floor(sector + .5) + count) % count;
        }

        internal void Cancel()
        {
            Items = null;
            _tap = _center = Highlight = null;
            Selected = -1;
            _phase = Phase.Disarmed;
            _cameraPress = _tapping = _startedMounted = _hasCursor = false;
            _awaitingDismount = MountType.None;
        }

        private void Rearm(bool camera)
        {
            Cancel();
            _phase = Phase.Ready;
            _cameraPress = camera;
        }

        internal Mount Step(bool canSelect, bool held, int x, int y, int width, int height,
                            int size, Func<Mount[]> roster, MountType riding,
                            double now = 0, WheelBehavior behavior = default, Mount last = null, bool cursorVisible = true,
                            bool shortcutActive = false, MountCombat combat = default)
        {
            // A camera snap on release must use the last visible aim.
            bool cameraRelease = _cameraPress && behavior.ActionCamera && !cursorVisible && Open && !held;
            if (cameraRelease)
            {
                x = _pointerX;
                y = _pointerY;
            }
            bool tracking = _phase == Phase.Pressed || Open;
            if (!canSelect || (!cursorVisible && !cameraRelease && (!behavior.ActionCamera || _hasCursor)) ||
                x < 0 || y < 0 || x >= width || y >= height || Math.Min(width, height) < 160 ||
                (tracking && (_width != width || _height != height)) ||
                (Open && (riding != MountType.None || shortcutActive)))
            {
                Cancel();
                return null;
            }
            if (!Open)
            {
                if (!held)
                {
                    // Releasing before the wheel opens ends the dismount.
                    Rearm(behavior.ActionCamera && !cursorVisible);
                    return null;
                }
                if (_phase == Phase.Disarmed) return null;
                if (_phase == Phase.Ready)
                {
                    var current = Mount.Riding(riding);
                    if (shortcutActive || (riding != MountType.None && current == null))
                    {
                        Cancel();
                        return null;
                    }
                    _pressedAt = now;
                    _width = width;
                    _height = height;
                    _phase = Phase.Pressed;
                    _cameraPress |= behavior.ActionCamera && !cursorVisible;
                    _startedMounted = current != null;
                    _awaitingDismount = riding;
                    if (cursorVisible) SetOrigin(x, y);
                    // The down edge only dismounts. The caller cancels this hold
                    // if it could not send the shortcut.
                    if (current != null) return current;
                }

                double elapsed = now - _pressedAt;
                if ((!_hasCursor && elapsed > CursorWaitMs) ||
                    (_awaitingDismount != MountType.None && elapsed > DismountWaitMs) ||
                    (riding != MountType.None && riding != _awaitingDismount))
                {
                    Cancel();
                    return null;
                }
                if (!_hasCursor && cursorVisible) SetOrigin(x, y);
                if (riding == MountType.None) _awaitingDismount = MountType.None;
                if (!_hasCursor || shortcutActive || riding != MountType.None || (_startedMounted && elapsed < TapMs))
                    return null;

                var items = roster();
                if (items.Length == 0) { Cancel(); return null; }
                Items = items;
                _phase = Phase.Choosing;
                if (last != null && !items.Contains(last)) last = null;
                // A mounted hold only accepts a deliberate directional choice.
                _center = !_startedMounted && behavior.CenterLast ? last : null;
                var tap = behavior.QuickTap;
                _tapping = !_startedMounted && !string.IsNullOrEmpty(tap);
                if (_tapping)
                    _tap = tap switch
                    {
                        "first" => items[0],
                        "last" => last,
                        _ => items.FirstOrDefault(m => m.Id == tap)
                    };
                Size = Math.Min(size, Math.Min(width, height)) / 2 * 2;
                X = Math.Max(Size/2, Math.Min(width - Size/2, _startX));
                Y = Math.Max(Size/2, Math.Min(height - Size/2, _startY));
            }
            _pointerX = x;
            _pointerY = y;
            double dx = x - X, dy = y - Y, tx = x - _startX, ty = y - _startY;
            // An inward shift near the screen edge must not select a wedge
            // or trigger the center action without actual movement to it.
            var dead = Size * .16;
            var travel = Size * .04;
            bool moved = tx * tx + ty * ty >= travel * travel;
            // The first intentional movement permanently turns a tap into a
            // normal gesture, even on the release frame or after backtracking.
            if (moved || now - _pressedAt >= TapMs) _tapping = false;
            bool inCenter = dx * dx + dy * dy < dead * dead;
            Selected = !inCenter && moved ? Sector(dx, dy, Items.Length) : -1;
            Highlight = inCenter ? _center : Selected < 0 ? null : Items[Selected];
            if (held) return null;
            var choice = _tapping ? _tap : Highlight;
            Rearm(cameraRelease);
            return combat.Blocks(choice) ? null : choice;
        }

        private void SetOrigin(int x, int y)
        {
            _hasCursor = true;
            _startX = x;
            _startY = y;
        }
    }
}
