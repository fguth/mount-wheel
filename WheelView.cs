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
        private bool _motion;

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

        internal void Display(double now, bool motion)
        {
            if (!_wheel.Show) { Visible = false; return; }
            _motion = motion;
            _now = now;
            if (!Visible)
            {
                _start = now;
                _previous = -1;
                Size = new Point(_wheel.Size + _wheel.ExtraWidth, _wheel.Size + _wheel.ExtraHeight);
                Location = new Point(_wheel.X - _wheel.Size / 2 - _wheel.Left, _wheel.Y - _wheel.Size / 2 - _wheel.Top);
                Visible = true;
            }
            int highlight = _wheel.Highlight?.Art ?? -1;
            if (_previous != highlight)
            {
                _hover = now;
                _previous = highlight;
            }
        }

        private static double Ease(double ms) => 1 - Math.Pow(Math.Max(0, 1 - ms / 105.0), 3);

        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            if (!_wheel.Show) return;
            Art.Draw(batch, this, _wheel.Size, _wheel.Items, _wheel.Selected, _wheel.CenterHint,
                _motion ? Ease(_now - _start) : 1, _motion ? Ease(_now - _hover) : 1,
                centerMount: _wheel.Highlight, availability: _wheel.Availability, offset: new Point(_wheel.Left, _wheel.Top),
                layout: _wheel.Layout, visible: _wheel.Visible);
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
        private readonly Texture2D _dial, _spoke, _fans, _portraits, _smallPortraits, _names, _hints, _tabs, _icons;

        internal WheelArt(ContentsManager content)
        {
            _dial = content.GetTexture("dial.png");
            _spoke = content.GetTexture("spoke.png");
            _fans = content.GetTexture("fans.png");
            _portraits = content.GetTexture("portraits.png");
            _smallPortraits = content.GetTexture("portraits-small.png");
            _names = content.GetTexture("names.png");
            _hints = content.GetTexture("hints.png");
            _tabs = content.GetTexture("mastery-tabs.png");
            _icons = content.GetTexture("mastery-icons.png");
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

        internal void SkillIcon(SpriteBatch batch, Control host, Mount skill, Rectangle bounds) =>
            batch.DrawOnCtrl(host, _icons, bounds, new Rectangle(Array.IndexOf(Mount.Masteries, skill) * 128, 0, 128, 128), Color.White);

        internal void Draw(SpriteBatch batch, Control host, int size, Mount[] items, int selected, Hint hint,
                           double open = 1, double hover = 1, int dragged = -1, bool hiding = false,
                           Mount centerMount = null, WheelAvailability availability = default,
                           Point offset = default, MasteryLayout layout = null,
                           Mastery visible = Mastery.None,
                           MasteryLayout dragOrigin = null)
        {
            int count = items.Length;
            // The editor and live view both hit-test in HUD units. Convert once
            // here, before rounding the positions and sizes of the artwork.
            float ui = GameService.Graphics.UIScaleMultiplier;
            var bounds = PixelText.Rect(host, new Rectangle(offset.X, offset.Y, size, size), ui);
            var center = bounds.Center;
            double scale = (double)size * ui / Wheel.ArtworkSize;
            var tint = Color.White * (float)(.72 + .28 * open);

            void StatusText(string text, double x, double y, bool overIcon = false)
            {
                int cx = center.X + (int)Math.Round(x * scale);
                int cy = center.Y + (int)Math.Round(y * scale);
                PixelText.Draw(batch, host, text,
                    PixelText.Font(overIcon ? 20 : 14, (float)scale, bold: overIcon),
                    new Rectangle(cx - 50, cy - 15, 100, 30), new Color(255, 222, 156), HorizontalAlignment.Center);
            }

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
            if (selected >= 0 && !availability.Blocks(items[selected]))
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
                var status = availability.HintFor(items[i]);
                bool blocked = WheelAvailability.Disabled(status);
                bool unverified = status == Hint.CheckLaunch;
                double width = i == selected && !blocked ? side * (1 + .08 * hover) : side;
                Draw(atlas, width, width, x, y, Cell(items[i].Art, atlas.Width / 3),
                    alpha: i == dragged || blocked ? .32f : unverified ? .62f : i == selected ? 1 : .92f);
            }
            if (dragOrigin != null)
            {
                for (int i = 0; i < MasteryLayout.Stops; i++)
                {
                    double a = Wheel.Angle(i, MasteryLayout.Stops);
                    Draw(ContentService.Textures.Pixel, 7, 7, MasteryLayout.Radius * Math.Sin(a),
                        -MasteryLayout.Radius * Math.Cos(a), angle: Math.PI / 4, alpha: .55f);
                }
            }
            for (int i = 0; i < Mount.Masteries.Length; i++)
            {
                var action = Mount.Masteries[i];
                if ((visible & action.Skill) == 0) continue;
                double a = layout.Angle(i);
                double x = MasteryLayout.Radius * Math.Sin(a), y = -MasteryLayout.Radius * Math.Cos(a);
                var status = availability.HintFor(action);
                bool blocked = WheelAvailability.Disabled(status);
                bool active = !blocked && centerMount == action;
                // Highlight both linked frames while dragging, but keep the
                // individual icon and center label under the pointer distinct.
                bool linked = dragOrigin != null && (centerMount == Mount.Fishing || centerMount == Mount.Skiff) &&
                    (action == Mount.Fishing || action == Mount.Skiff);
                float opacity = blocked ? .38f : !active && !linked && dragOrigin != null &&
                    dragOrigin.Slot(i) != layout.Slot(i) ? .78f : 1f;
                var frame = new Rectangle(layout.Frame(i, visible) * 320, active || linked ? 192 : 0, 320, 192);
                // Rotate the paint, never the icon. Both stay on their hit target while opening.
                Draw(_tabs, 160, 96, x, y, frame, a - Math.PI, opacity, stationary: true);
                double icon = 70 * (active ? 1 + .065 * hover : 1);
                bool onCooldown = status == Hint.Recharging;
                Draw(_icons, icon, icon, x, y, new Rectangle(i * 128, 0, 128, 128),
                    alpha: onCooldown ? .14f : opacity, stationary: true);
                if (onCooldown) StatusText(RiftRecharge.Label(availability.RiftRemainingMs), x, y, true);
            }
            if ((count == 0 && visible == Mastery.None) || dragged >= 0)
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
            bool wrapped = row == 6 || row == 8 || row == 12 || row == 13;
            string message = hint switch
            {
                Hint.Scanning => "Scanning...",
                Hint.Recharging => "Ready in " + RiftRecharge.Label(availability.RiftRemainingMs),
                _ => null
            };
            bool hasHint = hintRow >= 0 || message != null;
            Draw(_names, 144, 62, 0, !hasHint ? 0 : wrapped ? -12 : -9, new Rectangle(0, row * 124, 288, 124));
            if (message != null)
                StatusText(message, 0, wrapped ? 30 : 16);
            else if (hintRow >= 0)
                Draw(_hints, 144, 20, 0, wrapped ? 30 : 16, new Rectangle(0, hintRow * 40, 288, 40));
        }

        public void Dispose()
        {
            foreach (var sprite in new[] { _dial, _spoke, _fans, _portraits, _smallPortraits, _names, _hints, _tabs, _icons })
                if (sprite != ContentService.Textures.Error) sprite?.Dispose();
        }
    }
}
