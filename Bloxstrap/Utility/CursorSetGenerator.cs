using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// Draws the built-in cursor sets in code so the mod overlay does not need a
    /// pile of embedded PNGs for every colour and shape. Every image is 64x64 with
    /// the hotspot at the top-left corner, matching Roblox's ArrowCursor textures.
    /// </summary>
    public static class CursorSetGenerator
    {
        public const int CanvasSize = 64;

        public static bool IsGenerated(Enums.CursorType type)
        {
            return type == Enums.CursorType.Clean
                || type == Enums.CursorType.Crosshair
                || type == Enums.CursorType.Dot
                || type == Enums.CursorType.WhiteDot
                || type == Enums.CursorType.TinyDot;
        }

        public static byte[] Render(Enums.CursorType type)
        {
            if (!IsGenerated(type))
                throw new ArgumentException("Cursor type has no generated image", nameof(type));

            using Bitmap bitmap = new(CanvasSize, CanvasSize, PixelFormat.Format32bppArgb);
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.Clear(Color.Transparent);

            switch (type)
            {
                case Enums.CursorType.Clean:
                    DrawArrow(graphics);
                    break;
                case Enums.CursorType.Crosshair:
                    DrawCrosshair(graphics);
                    break;
                case Enums.CursorType.Dot:
                    DrawDot(graphics, 9f, 2.5f);
                    break;
                case Enums.CursorType.WhiteDot:
                    DrawDot(graphics, 5f, 1.25f);
                    break;
                case Enums.CursorType.TinyDot:
                    DrawDot(graphics, 2.5f, 0f);
                    break;
            }

            using MemoryStream stream = new();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        private static void DrawArrow(Graphics graphics)
        {
            PointF[] arrow =
            {
                new(5f, 2f),
                new(5f, 48f),
                new(15f, 38f),
                new(24f, 58f),
                new(33f, 54f),
                new(24f, 35f),
                new(39f, 35f)
            };

            using GraphicsPath outline = new();
            outline.AddPolygon(arrow);
            using Pen outlinePen = new(Color.Black, 4f) { LineJoin = LineJoin.Round };
            using SolidBrush fill = new(Color.White);
            graphics.DrawPath(outlinePen, outline);
            graphics.FillPath(fill, outline);
            graphics.DrawPath(outlinePen, outline);
        }

        private static void DrawCrosshair(Graphics graphics)
        {
            const float center = CanvasSize / 2f;
            const float inner = 10f;
            const float outer = 26f;

            using Pen outlinePen = new(Color.Black, 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using Pen fillPen = new(Color.White, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };

            void Arm(float x1, float y1, float x2, float y2)
            {
                graphics.DrawLine(outlinePen, x1, y1, x2, y2);
                graphics.DrawLine(fillPen, x1, y1, x2, y2);
            }

            Arm(center - outer, center, center - inner, center);
            Arm(center + inner, center, center + outer, center);
            Arm(center, center - outer, center, center - inner);
            Arm(center, center + inner, center, center + outer);

            using SolidBrush centerFill = new(Color.White);
            using Pen centerOutline = new(Color.Black, 2f);
            graphics.FillEllipse(centerFill, center - 2f, center - 2f, 4f, 4f);
            graphics.DrawEllipse(centerOutline, center - 2f, center - 2f, 4f, 4f);
        }

        private static void DrawDot(Graphics graphics, float radius, float outlineWidth)
        {
            const float center = CanvasSize / 2f;
            RectangleF rect = new(center - radius, center - radius, radius * 2f, radius * 2f);

            if (outlineWidth > 0f)
            {
                using Pen outlinePen = new(Color.Black, outlineWidth);
                float half = outlineWidth / 2f;
                graphics.DrawEllipse(outlinePen,
                    rect.X - half, rect.Y - half, rect.Width + half * 2f, rect.Height + half * 2f);
            }

            using SolidBrush fill = new(Color.White);
            graphics.FillEllipse(fill, rect);
        }
    }
}
