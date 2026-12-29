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
        internal const int GridLeft = 316;
        private const int BoardHeight = 272, CenterX = 156;
        internal bool ShowMasteries { get; set; }
        // Use all available height at rest. While dragging, reserve the full
        // orbit so the clock marks stay put even when crossing twelve o'clock.
        private readonly struct Dial
        {
            internal readonly int Size;
            internal readonly Point Offset;
            internal Dial(MasteryLayout positions)
            {
                const int full = MasteryLayout.Extent - Wheel.ArtworkSize / 2;
                int top = positions?.Padding(0, Mastery.All) ?? full;
                int bottom = positions?.Padding(2, Mastery.All) ?? full;
                Size = Math.Min(230, (BoardHeight - 8) * Wheel.ArtworkSize / (Wheel.ArtworkSize + top + bottom)) / 2 * 2;
                int centerY = BoardHeight / 2 + (top - bottom) * Size / (2 * Wheel.ArtworkSize);
                Offset = new Point(CenterX - Size / 2, centerY - Size / 2);
            }
            internal double X(Point p) => (p.X - CenterX) * (double)Wheel.ArtworkSize / Size;
            internal double Y(Point p) => (p.Y - Offset.Y - Size / 2) * (double)Wheel.ArtworkSize / Size;
        }
        private Dial _dial;
        private static readonly Dial DragDial = new Dial(null);
        private Point _grab;
        private readonly Preferences _prefs;
        private readonly Func<IReadOnlyCollection<string>> _current;
        private readonly Func<WheelArt> _art;
        private readonly WheelDrag _drag = new WheelDrag();
        private readonly MasteryDrag _mastery = new MasteryDrag();
        private MasteryLayout _positions;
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
            Size = new Point(568, BoardHeight);
            Sync();
        }

        private void Sync()
        {
            var account = _current();
            var mode = _prefs.List.Value;
            var saved = _prefs.Layout.Value;
            if (_layout != null && account == _lastAccount && mode == _lastMode && saved == _lastSaved &&
                _positions == _prefs.Positions) return;
            CancelEdit();
            _positions = _prefs.Positions;
            _dial = new Dial(_positions);
            _layout = _prefs.GetLayout(account);
            _lastSaved = saved;
            _lastMode = mode;
            _lastAccount = account;
        }

        internal void ResetOrder()
        {
            Sync();
            _prefs.Layout.Value = _layout.ResetOrder();
            _prefs.MasteryPositions.Value = "";
            Sync();
        }

        private static Rectangle Card(int slot) =>
            new Rectangle(GridLeft + slot % 3 * 85, 36 + slot / 3 * 60, 81, 56);

        private Mount TileAt(Point p)
        {
            if (ShowMasteries || p.X < GridLeft) return null;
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
            _mastery.Cancel();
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
            var skill = _positions.Hit(_dial.X(p), _dial.Y(p), Mastery.All);
            if (skill != null)
            {
                _grab = p;
                _mastery.Press(_positions, skill, _dial.X(p), _dial.Y(p));
                return;
            }
            var tile = TileAt(p);
            if (tile != null && _layout.CanChoose(tile)) _pressedTile = tile;
            else _drag.Press(_layout, p.X - _dial.Offset.X, p.Y - _dial.Offset.Y, _dial.Size);
        }

        protected override void OnLeftMouseButtonReleased(MouseEventArgs e)
        {
            base.OnLeftMouseButtonReleased(e);
            Sync();
            var p = RelativeMousePosition;
            string next = null;
            if (CanEdit() && _origin == AbsoluteBounds.Location)
            {
                if (_mastery.Active)
                {
                    var preview = PreviewAt(p);
                    if (preview != null && preview != _positions)
                        _prefs.MasteryPositions.Value = preview.Save();
                }
                else if (_pressedTile != null && _pressedTile == TileAt(p)) next = _layout.Toggle(_pressedTile);
                else next = _drag.Release(_layout, p.X - _dial.Offset.X, p.Y - _dial.Offset.Y, _dial.Size);
            }
            CancelEdit();
            if (next != null) _prefs.Layout.Value = next;
            Sync();
        }

        private bool DragStarted(Point p) => Math.Abs(p.X - _grab.X) >= 4 || Math.Abs(p.Y - _grab.Y) >= 4;

        private MasteryLayout PreviewAt(Point p) => !DragStarted(p) ? _positions :
            _mastery.Preview(DragDial.X(p), DragDial.Y(p));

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
            if ((_drag.Active || _mastery.Active || _pressedTile != null) &&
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
            int target = MouseOver && !_mastery.Active
                ? WheelDrag.Hit(p.X - _dial.Offset.X, p.Y - _dial.Offset.Y, _dial.Size, items.Length, !_drag.Active)
                : WheelDrag.Outside;
            var tile = MouseOver && !_drag.Active && !_mastery.Active ? TileAt(p) : null;
            int selected = tile == null ? target : Array.IndexOf(items, tile);
            double x = _dial.X(p), y = _dial.Y(p);
            var skill = _mastery.Active ? Mount.Masteries[_mastery.Index] :
                MouseOver && !_drag.Active ? _positions.Hit(x, y, Mastery.All) : null;
            bool moving = _mastery.Active && DragStarted(p);
            var preview = moving ? PreviewAt(p) : _positions;
            var dial = moving ? DragDial : _dial;
            art.Draw(batch, this, dial.Size, items, selected, Hint.Choose, dragged: _drag.Source,
                hiding: target == WheelDrag.Center, centerMount: skill, offset: dial.Offset,
                layout: preview ?? _positions, visible: Mastery.All, dragOrigin: moving ? _positions : null);

            bool water = skill == Mount.Fishing || skill == Mount.Skiff;
            string help = _mastery.Active ? preview == null ? "Release to cancel." :
                water ? "Release to place Fishing and Skiff.\nMove to the center to cancel." :
                    "Release to place the icon.\nMove to the center to cancel." :
                skill != null ? _prefs.Status(skill) == Hint.SetKey ? $"{skill.Name} needs a key in Shortcuts." :
                    water ? "Drag either icon to move Fishing and Skiff together." :
                    "Drag around the rim to move this icon." :
                _drag.Active ? "Drop on a mount to swap.\nDrop in the center to hide." :
                ShowMasteries ? "Drag icons around the rim.\nFishing and Skiff move together." :
                tile != null && !_layout.CanChoose(tile) ? $"{tile.Name} is locked on this account." :
                tile?.Id == "skyscale" ? "Combat Launch needs Flight Training tier 5." :
                tile != null ? $"Click to {(_layout.Contains(tile) ? "hide" : "show")} {tile.Name}." :
                _lastAccount?.Count == 0 ? "No mounts unlocked yet." :
                items.Length == 0 ? "Click a mount to add it." :
                "Drag icons on the wheel to rearrange.\nClick a mount to show or hide it.";
            float ui = GameService.Graphics.UIScaleMultiplier;
            var area = PixelText.Rect(this, new Rectangle(GridLeft, 219, Width - GridLeft, 50), ui);
            var font = PixelText.Font(12, ui);
            var wrapped = PixelText.Wrap(help, ref font, area.Width, area.Height);
            PixelText.Draw(batch, this, wrapped, font, area, skill != null || _drag.Active ? Gold : new Color(176, 175, 168));
            for (int slot = 0; !ShowMasteries && slot < MountBindings.ControlOrder.Length; slot++)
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
            var fill = hover && enabled ? new Color(103, 84, 50) : new Color(17, 19, 20);
            batch.DrawOnCtrl(this, pixel, panel, fill * (!enabled ? .24f : hover ? .78f : .51f));
            if (hover && enabled)
                batch.DrawOnCtrl(this, pixel, new Rectangle(panel.X, panel.Bottom - 2, panel.Width, 2), Gold * .8f);
            art.Portrait(batch, this, m, PixelText.Rect(this, new Rectangle(card.Center.X - 19, card.Y, 38, 38), ui),
                Color.White * (!enabled ? .23f : on || hover ? 1 : .7f));
            var name = PixelText.Rect(this, new Rectangle(card.X + 2, card.Bottom - 21, card.Width - 4, 20), ui);
            PixelText.Draw(batch, this, m.Name, PixelText.Fit(m.Name, PixelText.Font(13, ui), name.Width), name,
                on ? new Color(255, 240, 210) : Color.White * (enabled ? .76f : .4f), HorizontalAlignment.Center);
            int state = (on ? 3 : 0) + (!enabled ? 2 : hover ? 1 : 0);
            batch.DrawOnCtrl(this, Checkable.TextureRegionsCheckbox[state],
                PixelText.Rect(this, new Rectangle(card.Right - 21, card.Y - 3, 26, 26), ui));
        }
    }
}
