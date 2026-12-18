using System;
using System.Text;
using Blish_HUD;
using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended.BitmapFonts;

namespace Quoxdoo.UI
{
    // Control layout, input and clipping stay in Blish units. Paint glyphs once,
    // at the closest baked Menomonia size, on integer screen pixels.
    internal static class PixelText
    {
        // DrawOnCtrl adds the logical origin. Subtract it here so identity
        // batches end up at the physical origin of Blish's scissor rectangle.
        internal static Rectangle Bounds(Control ctrl, float scale) =>
            Rect(ctrl, new Rectangle(Point.Zero, ctrl.Size), scale);

        internal static Rectangle Rect(Control ctrl, Rectangle rect, float scale)
        {
            var origin = ctrl.AbsoluteBounds.Location;
            rect.Offset(origin);
            int x = (int)Math.Floor(rect.X * scale), y = (int)Math.Floor(rect.Y * scale);
            return new Rectangle(x - origin.X, y - origin.Y,
                (int)Math.Floor(rect.Right * scale) - x, (int)Math.Floor(rect.Bottom * scale) - y);
        }

        // Sizes 32 and 34 ship in regular weight only.
        private static readonly int[] RegularSizes = { 8, 11, 12, 14, 16, 18, 20, 22, 24, 32, 34, 36 };
        private static readonly int[] BoldSizes = { 8, 11, 12, 14, 16, 18, 20, 22, 24, 36 };
        private static readonly BitmapFont[] Regular = new BitmapFont[RegularSizes.Length];
        private static readonly BitmapFont[] Bold = new BitmapFont[BoldSizes.Length];

        private static BitmapFont Load(int index, bool bold)
        {
            var size = (bold ? BoldSizes : RegularSizes)[index];
            return (bold ? Bold : Regular)[index] ??= GameService.Content.GetFont(ContentService.FontFace.Menomonia,
                (ContentService.FontSize)size, bold ? ContentService.FontStyle.Bold : ContentService.FontStyle.Regular);
        }

        internal static BitmapFont Font(int nominalSize, float scale, bool bold = false)
        {
            float target = nominalSize * scale;
            var sizes = bold ? BoldSizes : RegularSizes;
            int i = 0;
            while (i + 1 < sizes.Length && target * 2 >= sizes[i] + sizes[i + 1]) i++;
            return Load(i, bold);
        }

        internal static BitmapFont Smaller(BitmapFont font)
        {
            int i = Array.IndexOf(Regular, font);
            if (i >= 0) return i == 0 ? null : Load(i - 1, false);
            i = Array.IndexOf(Bold, font);
            return i <= 0 ? null : Load(i - 1, true);
        }

        internal static BitmapFont Fit(string text, BitmapFont font, int width)
        {
            while (font.MeasureString(text).Width > width && Smaller(font) is BitmapFont next)
                font = next;
            return font;
        }

        internal static string Wrap(string text, ref BitmapFont font, int width, int height)
        {
            if (string.IsNullOrEmpty(text)) return "";
            // Measure whole lines. Adding separate word widths loses the
            // advance between words, especially on a high-DPI display.
            var lines = new StringBuilder(text.Length);
            while (true)
            {
                lines.Clear();
                int start = 0, space = -1;
                for (int i = 0; i <= text.Length; i++)
                {
                    bool end = i == text.Length || text[i] == '\n';
                    if (!end && text[i] != ' ') continue;
                    if (space > start && font.MeasureString(text.Substring(start, i - start)).Width > width)
                    {
                        lines.Append(text, start, space - start).Append('\n');
                        start = space + 1;
                    }
                    if (end)
                    {
                        lines.Append(text, start, i - start);
                        if (i < text.Length) lines.Append('\n');
                        start = i + 1;
                    }
                    space = i;
                }
                string wrapped = lines.ToString();
                var size = font.MeasureString(wrapped);
                if ((size.Width <= width && size.Height <= height) || !(Smaller(font) is BitmapFont next))
                    return wrapped;
                font = next;
            }
        }

        internal static void Draw(SpriteBatch batch, Control ctrl, string text, BitmapFont font,
            Rectangle area, Color color, HorizontalAlignment align = HorizontalAlignment.Left, bool shadow = true,
            float batchScale = 1)
        {
            if (string.IsNullOrEmpty(text)) return;
            var size = font.MeasureString(text);
            int x = area.X;
            if (align == HorizontalAlignment.Right) x += area.Width - (int)size.Width;
            if (align == HorizontalAlignment.Center) x += (area.Width - (int)size.Width) / 2;
            var origin = ctrl.AbsoluteBounds.Location;
            var pos = new Vector2(origin.X + x, origin.Y + area.Y + (area.Height - (int)size.Height) / 2);
            float opacity = ctrl.AbsoluteOpacity();
            // Stock controls keep their scaled batch for borders and backgrounds.
            // Cancel its transform for the glyphs only, without restarting the batch.
            if (shadow) Paint(pos + Vector2.One, Color.Black);
            Paint(pos, color);

            void Paint(Vector2 point, Color tint)
            {
                if (batchScale == 1) batch.DrawString(font, text, point, tint * opacity);
                else batch.DrawString(font, text, point / batchScale, tint * opacity, 0f,
                    Vector2.Zero, 1f / batchScale, SpriteEffects.None, 0f);
            }
        }
    }
}
