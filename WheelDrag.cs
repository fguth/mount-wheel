using System;

namespace MountSelector
{
    // Only the settings preview has a finite outer edge and a hide target.
    // Gameplay keeps its own tap-to-cancel and flick-past-the-rim semantics.
    internal sealed class WheelDrag
    {
        internal const int Outside = -2, Center = -1;
        private WheelLayout _layout;
        private int _size, _startX, _startY;
        internal int Source { get; private set; } = Outside;
        internal bool Active => _layout != null;

        internal static int Hit(int x, int y, int size, int count, bool portraitOnly = false)
        {
            if (count == 0 || size <= 0) return Outside;
            double scale = (double)Wheel.ArtworkSize / size;
            double dx = (x - size / 2) * scale;
            double dy = (y - size / 2) * scale;
            double r2 = dx * dx + dy * dy;
            if (r2 > 216 * 216) return Outside;
            if (r2 < 78 * 78) return Center;
            int slot = Wheel.Sector(dx, dy, count);
            if (portraitOnly)
            {
                double angle = Wheel.Angle(slot, count);
                dx -= Wheel.PortraitRadius * Math.Sin(angle);
                dy += Wheel.PortraitRadius * Math.Cos(angle);
                if (dx * dx + dy * dy > 54 * 54) return Outside;
            }
            return slot;
        }

        internal void Press(WheelLayout layout, int x, int y, int size)
        {
            Cancel();
            var slot = Hit(x, y, size, layout.Items.Length, true);
            if (slot < 0) return;
            Source = slot;
            _layout = layout;
            _size = size;
            _startX = x;
            _startY = y;
        }

        internal string Release(WheelLayout current, int x, int y, int size)
        {
            int from = Source;
            bool allowed = Active && current == _layout && size == _size;
            Cancel();
            if (!allowed || (Math.Abs(x - _startX) < 4 && Math.Abs(y - _startY) < 4)) return null;
            int to = Hit(x, y, size, current.Items.Length);
            if (to == Center) return current.Toggle(current.Items[from]);
            if (to == Outside || to == from) return null;
            return current.Swap(current.Items[from], current.Items[to]);
        }

        internal void Cancel()
        {
            Source = Outside;
            _layout = null;
        }
    }
}
