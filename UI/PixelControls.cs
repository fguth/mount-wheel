using System;
using Blish_HUD;
using Blish_HUD.Content;
using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended.BitmapFonts;

namespace Quoxdoo.UI
{
    internal sealed class PixelLabel : Label
    {
        private readonly int _sizeInHud;
        private string _source, _display;
        private Point _area;
        private BitmapFont _face;
        private float _scale;
        private bool _wrap;

        internal PixelLabel(int fontSize = 14)
        {
            _sizeInHud = fontSize;
            SpriteBatchParameters = new SpriteBatchParameters(transformMatrix: Matrix.Identity);
            ShowShadow = true;
        }

        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            if (string.IsNullOrEmpty(Text)) return;
            float scale = GameService.Graphics.UIScaleMultiplier;
            var area = PixelText.Bounds(this, scale);
            if (area.Width < 1 || area.Height < 1) return;
            if (_source != Text || _area != area.Size || _scale != scale || _wrap != WrapText)
            {
                _source = Text;
                _area = area.Size;
                _scale = scale;
                _wrap = WrapText;
                _face = PixelText.Font(_sizeInHud, scale);
                _display = _wrap ? PixelText.Wrap(Text, ref _face, area.Width, area.Height) : Text;
                if (!_wrap) _face = PixelText.Fit(Text, _face, area.Width);
            }
            if (ShowShadow)
                batch.DrawStringOnCtrl(this, _display, _face, new Rectangle(area.X + 1, area.Y + 1, area.Width, area.Height),
                    ShadowColor, false, HorizontalAlignment, VerticalAlignment);
            batch.DrawStringOnCtrl(this, _display, _face, area, TextColor, false, HorizontalAlignment, VerticalAlignment);
        }
    }

    // Keep Blish in charge of the frame, animation, close button and dragging.
    // Its built-in title always scales the same 32px texture.
    internal abstract class PixelWindow : StandardWindow
    {
        protected string WindowTitle { get; set; }

        protected PixelWindow(AsyncTexture2D background, Rectangle frame, Rectangle content, Point size)
            : base(background, frame, content, size) => Title = "";

        public override void PaintAfterChildren(SpriteBatch batch, Rectangle bounds)
        {
            base.PaintAfterChildren(batch, bounds);
            if (string.IsNullOrEmpty(WindowTitle)) return;
            float scale = GameService.Graphics.UIScaleMultiplier;
            var bar = TitleBarBounds;
            bar.X += 14;
            bar.Width -= 66;
            var area = PixelText.Rect(this, bar, scale);
            var font = PixelText.Fit(WindowTitle, PixelText.Font(32, scale), area.Width);
            PixelText.Draw(batch, this, WindowTitle, font, area, ContentService.Colors.ColonialWhite, batchScale: scale);
        }
    }

    // These stock controls draw their caption from LabelBase._text. Suppress
    // just that pass. The public Text setter would invalidate the layout.
    internal sealed class PixelButton : StandardButton
    {
        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            string caption = _text;
            try { _text = ""; base.Paint(batch, bounds); }
            finally { _text = caption; }
            if (string.IsNullOrEmpty(caption)) return;
            float scale = GameService.Graphics.UIScaleMultiplier;
            var area = PixelText.Bounds(this, scale);
            var font = PixelText.Fit(caption, PixelText.Font(14, scale), area.Width - 8);
            PixelText.Draw(batch, this, caption, font, area, _textColor, HorizontalAlignment.Center, false, scale);
        }
    }

    internal sealed class PixelCheckbox : Checkbox
    {
        public override void RecalculateLayout()
        {
            base.RecalculateLayout();
            if (string.IsNullOrEmpty(_text)) return;
            // The host sizes its caption with the 14px font. At fractional
            // scales the nearest baked font can be wider than that estimate.
            float scale = GameService.Graphics.UIScaleMultiplier;
            var width = PixelText.Font(14, scale).MeasureString(_text).Width;
            _size.X = 22 + (int)Math.Ceiling(width / scale);
        }

        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            string caption = _text;
            try { _text = ""; base.Paint(batch, bounds); }
            finally { _text = caption; }
            if (string.IsNullOrEmpty(caption)) return;
            float scale = GameService.Graphics.UIScaleMultiplier;
            var area = PixelText.Rect(this, new Rectangle(20, 0, Width - 20, Height), scale);
            var font = PixelText.Font(14, scale);
            PixelText.Draw(batch, this, caption, font, area, _textColor, shadow: false, batchScale: scale);
        }
    }

    internal sealed class PixelTextBox : TextBox
    {
        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            // The caret, selection and scrolling must use the host's glyph metrics.
            if (_focused || _text.Length > 0 || string.IsNullOrEmpty(_placeholderText))
            {
                base.Paint(batch, bounds);
                return;
            }
            string hint = _placeholderText;
            try { _placeholderText = ""; base.Paint(batch, bounds); }
            finally { _placeholderText = hint; }
            float scale = GameService.Graphics.UIScaleMultiplier;
            bounds.Inflate(-10, 0);
            var area = PixelText.Rect(this, bounds, scale);
            var font = PixelText.Fit(hint, PixelText.Font(14, scale), area.Width);
            PixelText.Draw(batch, this, hint, font, area, Color.LightGray, shadow: false, batchScale: scale);
        }
    }

    internal sealed class PixelDropdown : Dropdown
    {
        private readonly Texture2D _box = Content.GetTexture("input-box");
        private static readonly MonoGame.Extended.TextureAtlases.TextureAtlas Atlas =
            Blish_HUD.Controls.Resources.Control.TextureAtlasControl;

        protected override void Paint(SpriteBatch batch, Rectangle bounds)
        {
            // The selected caption is private in Dropdown. Use the same frame
            // and arrow sprites here and leave the popup and selection to Blish.
            batch.DrawOnCtrl(this, _box, new Rectangle(0, 0, Width - 5, Height),
                new Rectangle(0, 0, Math.Min(Width, _box.Width) - 5, _box.Height));
            batch.DrawOnCtrl(this, _box, new Rectangle(Width - 5, 0, 5, Height),
                new Rectangle(_box.Width - 5, 0, 5, _box.Height));
            var arrow = Atlas.GetRegion(Enabled && MouseOver ? "inputboxes/dd-arrow-active" : "inputboxes/dd-arrow");
            batch.DrawOnCtrl(this, arrow, new Rectangle(Width - arrow.Width - 5, (Height - arrow.Height) / 2, arrow.Width, arrow.Height));
            if (string.IsNullOrEmpty(SelectedItem)) return;
            float scale = GameService.Graphics.UIScaleMultiplier;
            var area = PixelText.Rect(this, new Rectangle(5, 0, Width - 10 - arrow.Width, Height), scale);
            var font = PixelText.Fit(SelectedItem, PixelText.Font(14, scale), area.Width);
            PixelText.Draw(batch, this, SelectedItem, font, area, Enabled ? new Color(239, 240, 239) : StandardColors.DisabledText,
                shadow: false, batchScale: scale);
        }
    }
}
