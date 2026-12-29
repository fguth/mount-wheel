using System;
using System.Linq;
using Gw2Sharp.Models;

namespace MountSelector
{
    // Existing profiles store the three mouse choices in this order.
    internal enum Trigger { MiddleButton, Mouse4, Mouse5, Keyboard }
    internal enum WheelSize { Compact = 380, Regular = 480, Large = 580 }
    internal enum MountList { Automatic, Manual }
    internal enum SkiffMode { NearWater, Always, Off }
    internal enum Hint { Release, SetKey, Choose, CheckKey, InCombat, TrainLaunch, CheckLaunch, CombatLaunch, Unavailable, Recharging }

    internal sealed class Mount
    {
        internal readonly string Id, Name;
        internal readonly int Art;
        private readonly MountType _type;
        internal readonly Mastery Skill;
        private Mount(string id, string name, int art, MountType type, Mastery skill = Mastery.None)
        { Id = id; Name = name; Art = art; _type = type; Skill = skill; }
        // Masteries have their own layout and shortcuts, never a mount or dismount slot.
        internal static readonly Mount Skiff = new Mount("skiff", "Summon Skiff", 10, MountType.Skiff, Mastery.Skiff);
        internal static readonly Mount Fishing = new Mount("fishing", "Start Fishing", 11, MountType.None, Mastery.Fishing);
        internal static readonly Mount Jade = new Mount("jade", "Jade Waypoint", 12, MountType.None, Mastery.Jade);
        internal static readonly Mount Rift = new Mount("rift", "Scan for Rift", 13, MountType.None, Mastery.Rift);
        // Stable save and atlas order, independent of the shortcut list.
        internal static readonly Mount[] Masteries = { Jade, Rift, Fishing, Skiff };
        internal bool IsMastery => Skill != Mastery.None;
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
        // Mount sectors end at the gold rim. Beyond it only a painted mastery
        // can be selected, never the mount facing the same direction.
        private const int MountRadius = 210;
        internal const int TapMs = 200;
        // A second press can arrive before Mumble reports the first dismount.
        // Limit duplicate toggles, never the time the player can keep aiming.
        private const int DismountGuardMs = 1000;
        private const int CursorWaitMs = 350;
        private enum Phase { Disarmed, Ready, Pressed, Choosing }
        private Phase _phase;
        private bool _cameraPress, _tapping, _hasCursor, _startedMounted, _aimPaused;
        private MountType _awaitingDismount;
        private double _pressedAt, _dismountUntil;
        private int _pointerX, _pointerY;
        private Mount _tap, _center;
        private int _startX, _startY, _width, _height;
        internal int X { get; private set; }
        internal int Y { get; private set; }
        internal int Size { get; private set; }
        internal MasteryLayout Layout { get; private set; }
        internal Mastery Visible { get; private set; }
        internal WheelAvailability Availability { get; private set; }
        internal bool Shows(Mount item) => (Visible & item.Skill) != 0;
        internal bool Available(Mount item) => !Availability.Blocks(item);
        internal int Left { get; private set; }
        internal int Top { get; private set; }
        internal int ExtraHeight { get; private set; }
        internal int ExtraWidth { get; private set; }
        internal Mount[] Items { get; private set; }
        internal bool Open => _phase == Phase.Choosing;
        internal bool Show => Open && !_tapping && !_aimPaused;
        internal bool Dismounting(double now) => now < _dismountUntil;
        internal int Selected { get; private set; } = -1;
        internal Mount Highlight { get; private set; }

        private void Place(int requested, int width, int height)
        {
            int top = Layout.Padding(0, Visible), right = Layout.Padding(1, Visible);
            int bottom = Layout.Padding(2, Visible), left = Layout.Padding(3, Visible);
            int fit = Math.Min(width * ArtworkSize / (ArtworkSize + left + right),
                               height * ArtworkSize / (ArtworkSize + top + bottom));
            Size = Math.Min(requested, fit) / 2 * 2;
            int Scale(int units) => (units * Size + ArtworkSize - 1) / ArtworkSize;
            // Round each margin out separately, including on small windows.
            while (Size + Scale(left) + Scale(right) > width || Size + Scale(top) + Scale(bottom) > height)
                Size -= 2;
            Left = Scale(left);
            Top = Scale(top);
            ExtraWidth = Left + Scale(right);
            ExtraHeight = Top + Scale(bottom);
            X = Math.Max(Size / 2 + Left, Math.Min(width - Size / 2 - Scale(right), _startX));
            Y = Math.Max(Size / 2 + Top, Math.Min(height - Size / 2 - Scale(bottom), _startY));
        }
        internal static double Angle(int i, int count) => i * 2 * Math.PI / count;
        internal static int Sector(double dx, double dy, int count)
        {
            double sector = Math.Atan2(dx, -dy) / (2 * Math.PI) * count;
            return ((int)Math.Floor(sector + .5) + count) % count;
        }

        internal void Cancel()
        {
            ClearGesture();
            _awaitingDismount = MountType.None;
            _dismountUntil = 0;
        }

        private void ClearGesture()
        {
            Items = null;
            Visible = Mastery.None;
            Availability = default;
            _tap = _center = Highlight = null;
            Selected = -1;
            _phase = Phase.Disarmed;
            _cameraPress = _tapping = _startedMounted = _hasCursor = _aimPaused = false;
        }

        private void Rearm(bool camera)
        {
            // Button-up ends the gesture, but the game may still report the
            // same mount for a few frames after a successful dismount.
            ClearGesture();
            _phase = Phase.Ready;
            _cameraPress = camera;
        }

        internal Mount Step(bool canSelect, bool held, int x, int y, int width, int height,
                            int size, Func<Mount[]> roster, MountType riding,
                            double now = 0, WheelBehavior behavior = default, Mount last = null, bool cursorVisible = true,
                            bool shortcutActive = false, MountCombat combat = default, Mastery eligible = Mastery.None,
                            MasteryLayout layout = null, Mastery? visible = null, Func<Mount, Hint> binding = null,
                            int riftRemainingMs = 0)
        {
            // A camera snap on release must use the last visible aim.
            bool cameraRelease = _cameraPress && behavior.ActionCamera && !cursorVisible && Open && !_aimPaused && !held;
            if (cameraRelease)
            {
                x = _pointerX;
                y = _pointerY;
            }
            bool tracking = _phase == Phase.Pressed || Open;
            bool settling = Dismounting(now);
            bool hidden = !cursorVisible && !cameraRelease;
            bool cursorTransition = settling && hidden &&
                (tracking || !held || riding == MountType.None || riding == _awaitingDismount);
            bool lostPointer = hidden && !cursorTransition && (!behavior.ActionCamera || _hasCursor);
            if (!canSelect || lostPointer ||
                x < 0 || y < 0 || x >= width || y >= height || Math.Min(width, height) < 160 ||
                (tracking && (_width != width || _height != height)) ||
                (tracking && riding != MountType.None && riding != _awaitingDismount))
            {
                Cancel();
                return null;
            }
            if (riding != _awaitingDismount) _awaitingDismount = MountType.None;
            if (cursorTransition && (tracking || !held))
            {
                // GW2 can hide the pointer during a dismount. Keep the wheel's
                // origin and layout, but never act on stale aim.
                if (held) _aimPaused = true;
                else Rearm(behavior.ActionCamera);
                return null;
            }
            _aimPaused = false;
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
                    bool alreadySent = settling && current != null && riding == _awaitingDismount;
                    if (riding != MountType.None && (current == null || (shortcutActive && !alreadySent)))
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
                    if (cursorVisible) SetOrigin(x, y);
                    // The down edge only dismounts. The caller cancels this hold
                    // if it could not send the shortcut.
                    if (current != null && !alreadySent)
                    {
                        _awaitingDismount = riding;
                        _dismountUntil = now + DismountGuardMs;
                        return current;
                    }
                }

                double elapsed = now - _pressedAt;
                if (!_hasCursor && !settling && elapsed > CursorWaitMs)
                {
                    Cancel();
                    return null;
                }
                if (!_hasCursor && cursorVisible) SetOrigin(x, y);
                if (!_hasCursor || (_startedMounted && elapsed < TapMs)) return null;

                var items = roster();
                Visible = visible ?? eligible;
                if (items.Length == 0 && Visible == Mastery.None) { Cancel(); return null; }
                Items = items;
                Layout = layout ?? MasteryLayout.Default;
                _phase = Phase.Choosing;
                if (last != null && !items.Contains(last)) last = null;
                // A mounted hold only accepts a deliberate directional choice.
                _center = !_startedMounted && behavior.CenterLast ? last : null;
                var tap = behavior.QuickTap;
                _tapping = items.Length > 0 && !_startedMounted && !string.IsNullOrEmpty(tap);
                if (_tapping)
                    _tap = tap switch
                    {
                        "first" => items[0],
                        "last" => last,
                        _ => items.FirstOrDefault(m => m.Id == tap)
                    };
                Place(size, width, height);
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
            Availability = new WheelAvailability(combat, eligible & Visible, riding != MountType.None || shortcutActive,
                binding, riftRemainingMs);
            double ax = dx * ArtworkSize / Size, ay = dy * ArtworkSize / Size;
            bool inDial = ax * ax + ay * ay <= MountRadius * MountRadius;
            var tab = moved && !inDial ? Layout.Hit(ax, ay, Visible) : null;
            Selected = inDial && !inCenter && moved && Items.Length > 0 ? Sector(dx, dy, Items.Length) : -1;
            Highlight = tab ?? (inCenter ? _center : Selected < 0 ? null : Items[Selected]);
            if (held) return null;
            // The wheel can be clamped away from the press near a screen edge.
            var choice = _tapping && inDial ? _tap : Highlight;
            // Aiming never waits on a key-up or Mumble tick. Only a release
            // confirmed on foot may send a new shortcut. Never defer it.
            if (!Available(choice)) choice = null;
            Rearm(cameraRelease);
            return choice;
        }

        private void SetOrigin(int x, int y)
        {
            _hasCursor = true;
            _startX = x;
            _startY = y;
        }
    }
}
