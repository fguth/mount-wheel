using System;
using System.Collections.Generic;
using Blish_HUD;
using Blish_HUD.Controls;
using Checkable = Blish_HUD.Controls.Resources.Checkable;
using Blish_HUD.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quoxdoo.UI;

namespace MountSelector
{
    internal sealed class WheelEditor : Control
    {
        private const int Diameter = 236, GridLeft = 248;
        private readonly Preferences _prefs;
        private readonly Func<IReadOnlyCollection<string>> _current;
        private readonly Func<WheelArt> _art;
        private readonly WheelDrag _drag = new WheelDrag();
        private WheelLayout _layout;
        private Mount _pressedTile;
        private IReadOnlyCollection<string> _lastAccount;
        private MountList _lastMode;
        private string _lastSaved;
        private Point _origin;
        private bool _hoveredOnPress;
        private static readonly Color Gold = new Color(250, 216, 149);

        internal WheelEditor(Preferences prefs, Func<IReadOnlyCollection<string>> current, Func<WheelArt> art)
        {
            _prefs = prefs;
            _current = current;
            _art = art;
            SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
            Size = new Point(668, Diameter);
            Sync();
        }

        private void Sync()
        {
            var account = _current();
            var mode = _prefs.List.Value;
            var saved = _prefs.Layout.Value;
            if (_layout != null && account == _lastAccount && mode == _lastMode && saved == _lastSaved) return;
            CancelEdit();
            _layout = _prefs.GetLayout(account);
            _lastSaved = saved;
            _lastMode = mode;
            _lastAccount = account;
        }

        internal void ResetOrder()
        {
            Sync();
            _prefs.Layout.Value = _layout.ResetOrder();
            Sync();
        }

        private static Rectangle Card(int slot) =>
            new Rectangle(GridLeft + slot % 3 * 141, 29 + slot / 3 * 70, 135, 64);

        private static Mount TileAt(Point p)
        {
            for (int slot = 0; slot < MountBindings.ControlOrder.Length; slot++)
                if (Card(slot).Contains(p)) return MountBindings.ControlOrder[slot];
            return null;
        }

        private static bool CanEdit()
        {
            var game = GameService.GameIntegration.Gw2Instance;
            var mouse = GameService.Input.Mouse;
            return game.Gw2IsRunning && game.Gw2HasFocus && mouse.CursorIsVisible && !mouse.CameraDragging &&
                   !GameService.Overlay.InterfaceHidden && !GameService.Input.Keyboard.State.IsKeyDown(Keys.Escape);
        }

        // Blish may keep the last hovered control until the next mouse move.
        internal bool BlocksGameplay
        {
            get
            {
                for (Control c = this; c != null; c = c.Parent)
                    if (!c.Visible) return false;
                return Parent != null && AbsoluteBounds.Contains(GameService.Input.Mouse.Position);
            }
        }

        private void CancelEdit()
        {
            _drag.Cancel();
            _pressedTile = null;
        }

        protected override void OnLeftMouseButtonPressed(MouseEventArgs e)
        {
            base.OnLeftMouseButtonPressed(e);
            CancelEdit();
            Sync();
            if (!CanEdit()) return;
            _origin = AbsoluteBounds.Location;
            _hoveredOnPress = GameService.Input.Mouse.ActiveControl == this;
            var p = RelativeMousePosition;
            var tile = TileAt(p);
            if (tile != null && _layout.CanChoose(tile)) _pressedTile = tile;
            else _drag.Press(_layout, p.X, p.Y, Diameter);
        }

        protected override void OnLeftMouseButtonReleased(MouseEventArgs e)
        {
            base.OnLeftMouseButtonReleased(e);
            Sync();
            var p = RelativeMousePosition;
            string next = null;
            if (CanEdit() && _origin == AbsoluteBounds.Location)
            {
                if (_pressedTile != null && _pressedTile == TileAt(p)) next = _layout.Toggle(_pressedTile);
                else next = _drag.Release(_layout, p.X, p.Y, Diameter);
            }
            CancelEdit();
            if (next == null) return;
            _prefs.Layout.Value = next;
            Sync();
        }

        protected override void OnMouseLeft(MouseEventArgs e)
        {
            CancelEdit();
            base.OnMouseLeft(e);
        }

        protected override void OnHidden(EventArgs e)
        {
            CancelEdit();
            base.OnHidden(e);
        }

        public override void DoUpdate(GameTime gameTime)
        {
            Sync();
            if ((_drag.Active || _pressedTile != null) &&
                (!CanEdit() || _origin != AbsoluteBounds.Location || !BlocksGameplay ||
                 (_hoveredOnPress && GameService.Input.Mouse.ActiveControl != this)))
                CancelEdit();
        }

        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            var art = _art();
            if (art == null) return;
            var p = RelativeMousePosition;
            var items = _layout.Items;
            int target = MouseOver ? WheelDrag.Hit(p.X, p.Y, Diameter, items.Length, !_drag.Active) : WheelDrag.Outside;
            var tile = MouseOver && !_drag.Active ? TileAt(p) : null;
            int selected = tile == null ? target : Array.IndexOf(items, tile);
            art.Draw(batch, this, Diameter, items, selected, Hint.Choose, dragged: _drag.Source,
                hiding: target == WheelDrag.Center);

            string help = tile != null && !_layout.CanChoose(tile) ? $"{tile.Name} is locked on this account." :
                tile?.Id == "skyscale" ? "Combat Launch • Flight Training tier 5 • 3 min recharge" :
                _lastAccount?.Count == 0 ? "No mounts unlocked yet." :
                items.Length == 0 ? "Click a mount to add it." :
                "Drag to swap. Drop in the center to hide.";
            float ui = GameService.Graphics.UIScaleMultiplier;
            var area = PixelText.Rect(this, new Rectangle(GridLeft, 0, Width - GridLeft, 25), ui);
            PixelText.Draw(batch, this, help, PixelText.Fit(help, PixelText.Font(14, ui), area.Width), area, Gold);
            for (int slot = 0; slot < MountBindings.ControlOrder.Length; slot++)
            {
                var mount = MountBindings.ControlOrder[slot];
                DrawCard(batch, art, mount, Card(slot), mount == tile, ui);
            }
            if (_drag.Active)
                art.Portrait(batch, this, items[_drag.Source],
                    PixelText.Rect(this, new Rectangle(p.X + 6, p.Y - 19, 38, 38), ui), Color.White * .9f);
        }

        private void DrawCard(SpriteBatch batch, WheelArt art, Mount m, Rectangle card, bool hover, float ui)
        {
            bool on = _layout.Contains(m), enabled = _layout.CanChoose(m);
            var pixel = ContentService.Textures.Pixel;
            var panel = PixelText.Rect(this, card, ui);
            batch.DrawOnCtrl(this, pixel, panel, Gold * (!enabled ? .08f : hover ? .95f : on ? .5f : .23f));
            int border = Math.Max(1, (int)Math.Round(ui));
            panel.Inflate(-border, -border);
            var fill = hover && enabled ? new Color(72, 62, 43) : on ? new Color(44, 42, 34) : new Color(22, 24, 25);
            batch.DrawOnCtrl(this, pixel, panel, fill * .95f);
            card.Inflate(-1, -1);
            art.Portrait(batch, this, m, PixelText.Rect(this, new Rectangle(card.Center.X - 24, card.Y - 2, 48, 48), ui),
                Color.White * (!enabled ? .23f : on || hover ? 1 : .7f));
            var name = PixelText.Rect(this, new Rectangle(card.X, card.Bottom - 20, card.Width, 20), ui);
            PixelText.Draw(batch, this, m.Name, PixelText.Font(14, ui), name,
                on ? new Color(255, 240, 210) : Color.White * (enabled ? .76f : .4f), HorizontalAlignment.Center);
            int state = (on ? 3 : 0) + (!enabled ? 2 : hover ? 1 : 0);
            batch.DrawOnCtrl(this, Checkable.TextureRegionsCheckbox[state],
                PixelText.Rect(this, new Rectangle(card.Right - 26, card.Y - 4, 32, 32), ui));
        }
    }
}
