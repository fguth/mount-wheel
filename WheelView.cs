using System;
using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Modules.Managers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quoxdoo.UI;

namespace MountSelector
{
    internal sealed class WheelView : Control
    {
        internal WheelArt Art { get; }
        private readonly Wheel _wheel;
        private int _previous = -1;
        private double _start, _hover, _now;
        private Hint _hint;
        private bool _motion;
        private MountCombat _combat;

        internal WheelView(Wheel wheel, ContentsManager content)
        {
            _wheel = wheel;
            Art = new WheelArt(content);
            SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
            Visible = false;
            ZIndex = Screen.TOOLTIP_BASEZINDEX - 1;
            Parent = GameService.Graphics.SpriteScreen;
        }

        protected override CaptureType CapturesInput() => CaptureType.None;

        internal void Display(double now, Hint hint, bool motion, MountCombat combat)
        {
            _combat = combat;
            if (!_wheel.Show) { Visible = false; return; }
            _motion = motion;
            _hint = hint;
            _now = now;
            if (!Visible)
            {
                _start = now;
                _previous = -1;
                Size = new Point(_wheel.Size, _wheel.Size + _wheel.ExtraHeight);
                Location = new Point(_wheel.X - Width / 2, _wheel.Y - Width / 2);
                Visible = true;
            }
            if (_previous != _wheel.Selected)
            {
                _hover = now;
                _previous = _wheel.Selected;
            }
        }

        private static double Ease(double ms) => 1 - Math.Pow(Math.Max(0, 1 - ms / 105.0), 3);

        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            if (!_wheel.Show) return;
            Art.Draw(batch, this, Width, _wheel.Items, _wheel.Selected, _hint,
                _motion ? Ease(_now - _start) : 1, _motion ? Ease(_now - _hover) : 1,
                centerMount: _wheel.Highlight, combat: _combat, tabs: _wheel);
        }

        protected override void DisposeControl()
        {
            Art.Dispose();
            base.DisposeControl();
        }
    }

    // The game and the editor share both the geometry and the loaded textures.
    // Only the gameplay view owns this instance.
    internal sealed class WheelArt : IDisposable
    {
        private readonly Texture2D _dial, _spoke, _fans, _portraits, _smallPortraits, _names, _hints, _skiff, _fishing;

        internal WheelArt(ContentsManager content)
        {
            _dial = content.GetTexture("dial.png");
            _spoke = content.GetTexture("spoke.png");
            _fans = content.GetTexture("fans.png");
            _portraits = content.GetTexture("portraits.png");
            _smallPortraits = content.GetTexture("portraits-small.png");
            _names = content.GetTexture("names.png");
            _hints = content.GetTexture("hints.png");
            _skiff = content.GetTexture("skiff.png");
            _fishing = content.GetTexture("fishing.png");
        }

        private static Rectangle Cell(int index, int size) =>
            new Rectangle(index % 3 * size, index / 3 * size, size, size);

        // Below a third of a full-size portrait, bilinear sampling skips fine
        // detail. Select a smaller baked atlas before applying hover animation.
        private Texture2D Portraits(double pixels) =>
            pixels <= 80 && _smallPortraits != ContentService.Textures.Error ? _smallPortraits : _portraits;

        internal void Portrait(SpriteBatch batch, Control host, Mount mount, Rectangle bounds, Color tint)
        {
            var atlas = Portraits(bounds.Width);
            batch.DrawOnCtrl(host, atlas, bounds, Cell(mount.Art, atlas.Width / 3), tint);
        }

        internal void Draw(SpriteBatch batch, Control host, int size, Mount[] items, int selected, Hint hint,
                           double open = 1, double hover = 1, int dragged = -1, bool hiding = false,
                           Mount centerMount = null, MountCombat combat = default,
                           Wheel tabs = null)
        {
            int count = items.Length;
            // The editor and live view both hit-test in HUD units. Convert once
            // here, before rounding the positions and sizes of the artwork.
            float ui = GameService.Graphics.UIScaleMultiplier;
            var bounds = PixelText.Rect(host, new Rectangle(0, 0, size, size), ui);
            var center = bounds.Center;
            double scale = (double)size * ui / Wheel.ArtworkSize;
            var tint = Color.White * (float)(.72 + .28 * open);

            void Draw(Texture2D image, double width, double height, double x = 0, double y = 0,
                      Rectangle? source = null, double angle = 0, float alpha = 1, bool stationary = false)
            {
                double factor = stationary ? scale : scale * (.95 + .05 * open);
                int w = (int)Math.Round(width * factor), h = (int)Math.Round(height * factor);
                int left = center.X + (int)Math.Round(x * factor);
                int top = center.Y + (int)Math.Round(y * factor);
                if (angle == 0)
                {
                    // A centered origin would put odd-sized sprites half a pixel off.
                    batch.DrawOnCtrl(host, image, new Rectangle(left - w / 2, top - h / 2, w, h), source, tint * alpha);
                    return;
                }
                var origin = new Vector2((source?.Width ?? image.Width) / 2f, (source?.Height ?? image.Height) / 2f);
                batch.DrawOnCtrl(host, image, new Rectangle(left, top, w, h), source,
                    tint * alpha, (float)angle, origin);
            }

            Draw(_dial, 480, 480);
            if (selected >= 0 && !combat.Blocks(items[selected]))
                Draw(_fans, 480, 480, source: Cell(count - 1, 480), angle: Wheel.Angle(selected, count));
            if (count > 1)
            {
                for (int i = 0; i < count; i++)
                {
                    double a = Wheel.Angle(i, count) + Math.PI / count;
                    Draw(_spoke, 32, 240, 120 * Math.Sin(a), -120 * Math.Cos(a), angle: a);
                }
            }
            double side = count > 8 ? 94 : count > 7 ? 106 : 120;
            var atlas = Portraits(side * size * ui / Wheel.ArtworkSize);
            for (int i = 0; i < count; i++)
            {
                double a = Wheel.Angle(i, count);
                double x = Wheel.PortraitRadius * Math.Sin(a), y = -Wheel.PortraitRadius * Math.Cos(a);
                bool blocked = combat.Blocks(items[i]);
                bool unverified = combat.HintFor(items[i]) == Hint.CheckLaunch;
                double width = i == selected && !blocked ? side * (1 + .08 * hover) : side;
                Draw(atlas, width, width, x, y, Cell(items[i].Art, atlas.Width / 3),
                    alpha: i == dragged || blocked ? .32f : unverified ? .62f : i == selected ? 1 : .92f);
            }
            if (tabs?.HasTabs == true)
            {
                // Match the fixed hit region even during the dial's opening animation.
                void Tab(Mount action, Texture2D texture, double angle)
                {
                    bool blocked = !tabs.Available(action) || combat.Blocks(action);
                    bool active = !blocked && centerMount == action;
                    // Two 2x frames stacked vertically, aligned at the outer edge.
                    int frameHeight = texture.Height / 2;
                    double radius = Wheel.TabBottom - frameHeight / 4.0;
                    Draw(texture, texture.Width / 2.0, frameHeight / 2.0, -radius * Math.Sin(angle), radius * Math.Cos(angle),
                         new Rectangle(0, active ? frameHeight : 0, texture.Width, frameHeight),
                         angle, blocked ? .38f : 1f, stationary: true);
                }
                double tilt = tabs.SkiffVisible && tabs.FishingVisible ? Wheel.TabAngle : 0;
                if (tabs.FishingVisible) Tab(Mount.Fishing, _fishing, tilt);
                if (tabs.SkiffVisible) Tab(Mount.Skiff, _skiff, -tilt);
            }
            if ((count == 0 && tabs?.HasTabs != true) || dragged >= 0)
            {
                PixelText.Draw(batch, host, count == 0 ? "Empty" : "Hide", PixelText.Font(14, ui),
                    bounds, hiding ? new Color(255, 160, 123) : new Color(255, 228, 173), HorizontalAlignment.Center);
                return;
            }
            int row = selected < 0 ? centerMount?.Art ?? 9 : items[selected].Art;
            int hintRow = hint switch
            {
                Hint.SetKey => 0, Hint.CheckKey => 1, Hint.InCombat => 2,
                Hint.TrainLaunch => 3, Hint.CheckLaunch => 4, Hint.CombatLaunch => 5,
                Hint.Unavailable => 6,
                _ => -1
            };
            Draw(_names, 144, 34, 0, hintRow >= 0 ? -9 : 0, new Rectangle(0, row * 68, 288, 68));
            if (hintRow >= 0)
                Draw(_hints, 144, 20, 0, 16, new Rectangle(0, hintRow * 40, 288, 40));
        }

        public void Dispose()
        {
            foreach (var sprite in new[] { _dial, _spoke, _fans, _portraits, _smallPortraits, _names, _hints, _skiff, _fishing })
                if (sprite != ContentService.Textures.Error) sprite?.Dispose();
        }
    }
}
