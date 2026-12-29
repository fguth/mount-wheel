using System;
using System.Globalization;

namespace MountSelector
{
    [Flags]
    internal enum Mastery { None = 0, Jade = 1, Rift = 2, Fishing = 4, Skiff = 8, All = Jade | Rift | Fishing | Skiff }

    // Clockwise half-hour stops. Hidden skills keep their positions, so swimming
    // or leaving the shore never moves another target under the cursor.
    internal sealed class MasteryLayout
    {
        internal const int Stops = 24, Radius = 265, Extent = 310;
        private const int Jade = 0, Rift = 1, Fishing = 2, Skiff = 3;
        private const double Degrees = Math.PI / 180;
        internal static readonly MasteryLayout Default = new MasteryLayout(new[] { 18, 6, 13, 11 });
        private readonly int[] _slots;
        private MasteryLayout(int[] slots) => _slots = slots;
        internal int Slot(int index) => _slots[index];
        internal string Save() => string.Join(",", _slots);

        internal static MasteryLayout Read(string saved)
        {
            if (string.IsNullOrEmpty(saved) || saved.Length > 11) return Default;
            var parts = saved.Split(',');
            if (parts.Length != Mount.Masteries.Length) return Default;
            var slots = new int[parts.Length];
            for (int i = 0; i < slots.Length; i++)
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out slots[i]) ||
                    slots[i] >= Stops) return Default;
            if (!Clear(slots)) return Default;
            // Older profiles allowed the water tabs to drift apart. Keep both
            // single tabs fixed and rejoin the pair without rewriting settings.
            if (Math.Abs(Delta(slots[Fishing], slots[Skiff])) != 2 &&
                !Rejoin(slots, Skiff, Fishing) && !Rejoin(slots, Fishing, Skiff)) return Default;
            return new MasteryLayout(slots);
        }

        private static int Wrap(int slot) => (slot % Stops + Stops) % Stops;
        private static int Delta(int from, int to) => Wrap(to - from + Stops / 2) - Stops / 2;
        private static bool Crowded(int a, int b, int gap = 2) => Math.Abs(Delta(a, b)) < gap;
        private static bool Clear(int[] slots)
        {
            for (int i = 0; i < slots.Length; i++)
                for (int j = 0; j < i; j++)
                    if (Crowded(slots[i], slots[j])) return false;
            return true;
        }

        private static bool Rejoin(int[] slots, int anchor, int partner)
        {
            int original = slots[partner];
            int step = Delta(slots[anchor], original) < 0 ? -2 : 2;
            slots[partner] = Wrap(slots[anchor] + step);
            if (Clear(slots)) return true;
            slots[partner] = Wrap(slots[anchor] - step);
            if (Clear(slots)) return true;
            slots[partner] = original;
            return false;
        }

        // Each water tab occupies two stops on its side of the seam.
        // A single tab therefore needs three stops of clearance from the seam.
        // A direct hit pushes away from the drag origin. If that side is
        // occupied, the opposite side is always clear of the one other tab.
        private static int Slide(int position, int origin, int target, int other, int otherGap)
        {
            int offset = Delta(target, position);
            if (Math.Abs(offset) >= 3) return position;
            int side = Math.Sign(offset == 0 ? Delta(origin, target) : offset);
            int nearest = Wrap(target + 3 * side);
            return Crowded(nearest, other, otherGap) ? Wrap(target - 3 * side) : nearest;
        }

        // Drag either water icon as a handle for the same rigid pair. Work
        // from its seam so reversed pairs and crossings at midnight are alike.
        internal MasteryLayout Move(int index, int stop)
        {
            stop = Wrap(stop);
            if (stop == _slots[index]) return this;
            int hand = Join(Fishing);
            int seam = Wrap(_slots[Fishing] - hand);
            var next = (int[])_slots.Clone();
            if (index == Fishing || index == Skiff)
            {
                int old = seam;
                seam = Wrap(stop - Join(index));
                next[Jade] = Slide(next[Jade], old, seam, next[Rift], 2);
                next[Rift] = Slide(next[Rift], old, seam, next[Jade], 2);
            }
            else
            {
                int other = index == Jade ? Rift : Jade;
                if (Crowded(stop, next[other]))
                {
                    // At a shared edge a swap may crowd the drop itself.
                    // Nudge the neighbour one stop, carrying the pair along
                    // if the three tabs were already packed together.
                    if (Crowded(stop, next[index]) || Crowded(stop, seam, 3))
                    {
                        next[other] = Wrap(stop + 2 * Delta(stop, next[other]));
                        seam = Slide(seam, next[index], next[other], stop, 3);
                    }
                    else next[other] = next[index];
                }
                seam = Slide(seam, next[index], stop, next[other], 3);
                next[index] = stop;
            }
            next[Fishing] = Wrap(seam + hand);
            next[Skiff] = Wrap(seam - hand);
            return new MasteryLayout(next);
        }

        // Adjacent Fishing and Skiff sit 13 degrees either side of their seam.
        // Only their frame changes when one disappears. Icons never rotate.
        private int Join(int index)
        {
            if (index < Fishing) return 0;
            int other = index == Fishing ? Skiff : Fishing;
            return Delta(_slots[other], _slots[index]) / 2;
        }
        internal int Frame(int index, Mastery visible)
        {
            const Mastery water = Mastery.Skiff | Mastery.Fishing;
            if ((visible & water) != water) return 0;
            int side = Join(index);
            return side == 0 ? 0 : side > 0 ? 1 : 2;
        }
        internal double Angle(int index) => (15 * _slots[index] - 2 * Join(index)) * Degrees;
        internal static double Direction(double x, double y) => Math.Atan2(x, -y);
        private static double Distance(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 2 * Math.PI));

        internal Mount Hit(double x, double y, Mastery visible)
        {
            double r2 = x * x + y * y;
            if (visible == Mastery.None || r2 < 232 * 232 || r2 > 298 * 298) return null;
            double a = Direction(x, y);
            for (int i = 0; i < Mount.Masteries.Length; i++)
            {
                var m = Mount.Masteries[i];
                if ((visible & m.Skill) == 0) continue;
                double d = Distance(a, Angle(i));
                // Give the exact shared seam to the clockwise-leading half.
                if (d < 13 * Degrees - 1e-9 || (d <= 13 * Degrees + 1e-9 && Frame(i, visible) != 1))
                    return m;
            }
            return null;
        }

        // Project each painted sector onto the four screen axes. Leave space
        // only where the ring actually extends past the 480-unit dial.
        internal int Padding(int axis, Mastery visible)
        {
            double edge = Wheel.ArtworkSize / 2;
            for (int i = 0; i < Mount.Masteries.Length; i++)
            {
                if ((visible & Mount.Masteries[i].Skill) == 0) continue;
                double delta = Math.Max(0, Distance(Angle(i), axis * Math.PI / 2) - 15 * Degrees);
                edge = Math.Max(edge, Extent * Math.Cos(delta));
            }
            return (int)Math.Ceiling(edge) - Wheel.ArtworkSize / 2;
        }
    }

    // The editor previews a new layout without writing settings until release.
    internal sealed class MasteryDrag
    {
        private MasteryLayout _start, _preview;
        private double _x, _y, _offset;
        private int _stop;
        internal int Index { get; private set; } = -1;
        internal bool Active => Index >= 0;
        internal void Press(MasteryLayout layout, Mount action, double x, double y)
        {
            Index = Array.IndexOf(Mount.Masteries, action);
            if (!Active) return;
            _start = _preview = layout;
            _x = x;
            _y = y;
            _stop = layout.Slot(Index);
            _offset = MasteryLayout.Direction(x, y) - _stop * Math.PI / 12;
        }

        internal MasteryLayout Preview(double x, double y)
        {
            if (!Active || x * x + y * y < 135 * 135 || x * x + y * y > 335 * 335) return null;
            if (Math.Abs(x - _x) < 8 && Math.Abs(y - _y) < 8) return _start;
            int stop = (int)Math.Round((MasteryLayout.Direction(x, y) - _offset) * 12 / Math.PI);
            if (_stop != stop)
            {
                _stop = stop;
                _preview = _start.Move(Index, stop);
            }
            return _preview;
        }

        internal void Cancel()
        {
            Index = -1;
            _start = _preview = null;
        }
    }
}
