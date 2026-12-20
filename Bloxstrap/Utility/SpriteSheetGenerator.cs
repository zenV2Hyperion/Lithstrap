using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bloxstrap.Utility
{
    public enum SpriteShape
    {
        Square,
        RoundedSquare,
        Circle,
        Ring,
        ThinRing,
        ThickRing,
        Triangle,
        Diamond,
        Star,
        Hexagon,
        Plus,
        Cross,
        GapCross,
        DiagonalCross,
        TCross,
        CornerBrackets,
        Arrow,
        Heart,
        SmallDot,
        Dot,
        LargeDot
    }

    public sealed class SpriteSheetPreset
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public SpriteShape[] Shapes { get; init; } = Array.Empty<SpriteShape>();
    }

    public sealed class SpriteSheetOptions
    {
        public string Preset { get; set; } = "icons";
        public int CellSize { get; set; } = 64;
        public int Columns { get; set; } = 4;
        public int Rows { get; set; } = 4;
        public int Padding { get; set; } = 4;
        public int ShapeScale { get; set; } = 82;
        public string FillColor { get; set; } = "#FFFFFF";
        public string AccentColor { get; set; } = "#00A2FF";
        public string OutlineColor { get; set; } = "#000000";
        public int OutlineThickness { get; set; } = 0;
        public bool TransparentBackground { get; set; } = true;
        public string BackgroundColor { get; set; } = "#101218";
    }

    /// <summary>
    /// Renders a grid of vector-shaped sprites into one transparent PNG sheet.
    /// Shapes are laid out row by row in order, cycling through the selected
    /// preset, with a diagonal fill gradient between the two colours.
    /// </summary>
    public static class SpriteSheetGenerator
    {
        public const int MaximumSheetSize = 4096;
        public const int MaximumCells = 144;

        public static IReadOnlyList<SpriteSheetPreset> Presets { get; } = new[]
        {
            new SpriteSheetPreset
            {
                Id = "icons",
                Name = "UI Icons",
                Shapes = new[]
                {
                    SpriteShape.Square, SpriteShape.RoundedSquare, SpriteShape.Circle, SpriteShape.Ring,
                    SpriteShape.Triangle, SpriteShape.Diamond, SpriteShape.Star, SpriteShape.Hexagon,
                    SpriteShape.Plus, SpriteShape.Cross, SpriteShape.Arrow, SpriteShape.Heart,
                    SpriteShape.GapCross, SpriteShape.DiagonalCross, SpriteShape.TCross, SpriteShape.CornerBrackets
                }
            },
            new SpriteSheetPreset
            {
                Id = "crosshairs",
                Name = "Crosshairs",
                Shapes = new[]
                {
                    SpriteShape.Cross, SpriteShape.GapCross, SpriteShape.DiagonalCross, SpriteShape.TCross,
                    SpriteShape.Dot, SpriteShape.Ring, SpriteShape.SmallDot, SpriteShape.CornerBrackets
                }
            },
            new SpriteSheetPreset
            {
                Id = "dots",
                Name = "Dots and Rings",
                Shapes = new[]
                {
                    SpriteShape.SmallDot, SpriteShape.Dot, SpriteShape.LargeDot, SpriteShape.ThinRing,
                    SpriteShape.Ring, SpriteShape.ThickRing, SpriteShape.RoundedSquare, SpriteShape.Square
                }
            }
        };

        public static SpriteSheetPreset GetPreset(string id)
        {
            return Presets.FirstOrDefault(preset => preset.Id == id) ?? Presets[0];
        }

        public static byte[] Render(SpriteSheetOptions options)
        {
            int cell = Math.Clamp(options.CellSize, 8, 256);
            int columns = Math.Clamp(options.Columns, 1, 12);
            int rows = Math.Clamp(options.Rows, 1, 12);

            if (columns * rows > MaximumCells)
                throw new ArgumentException("Sprite sheet has too many cells", nameof(options));

            int padding = Math.Clamp(options.Padding, 0, 64);
            int width = padding * (columns + 1) + cell * columns;
            int height = padding * (rows + 1) + cell * rows;

            if (width > MaximumSheetSize || height > MaximumSheetSize)
                throw new ArgumentException("Sprite sheet is too large", nameof(options));

            SpriteSheetPreset preset = GetPreset(options.Preset);
            Color fill = ParseColor(options.FillColor, Color.White);
            Color accent = ParseColor(options.AccentColor, Color.FromArgb(0, 162, 255));
            Color outline = ParseColor(options.OutlineColor, Color.Black);
            Color background = ParseColor(options.BackgroundColor, Color.FromArgb(16, 18, 24));
            int outlineThickness = Math.Clamp(options.OutlineThickness, 0, 12);
            float scale = Math.Clamp(options.ShapeScale, 20, 100) / 100f;

            using Bitmap bitmap = new(width, height, PixelFormat.Format32bppArgb);
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.Clear(options.TransparentBackground ? Color.Transparent : background);

            int index = 0;

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    SpriteShape shape = preset.Shapes[index % preset.Shapes.Length];
                    index++;

                    int x = padding + column * (cell + padding);
                    int y = padding + row * (cell + padding);
                    float inset = cell * (1f - scale) / 2f;
                    RectangleF bounds = new(x + inset, y + inset, cell * scale, cell * scale);

                    using GraphicsPath path = BuildShape(shape, bounds);

                    if (path.PointCount == 0)
                        continue;

                    using (LinearGradientBrush brush = new(bounds, fill, accent, 45f))
                        graphics.FillPath(brush, path);

                    if (outlineThickness > 0)
                    {
                        using Pen pen = new(outline, outlineThickness) { LineJoin = LineJoin.Round };
                        graphics.DrawPath(pen, path);
                    }
                }
            }

            using MemoryStream stream = new();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        private static GraphicsPath BuildShape(SpriteShape shape, RectangleF bounds)
        {
            GraphicsPath path = new();
            float x = bounds.X;
            float y = bounds.Y;
            float w = bounds.Width;
            float h = bounds.Height;
            float cx = x + w / 2f;
            float cy = y + h / 2f;

            switch (shape)
            {
                case SpriteShape.Square:
                    path.AddRectangle(bounds);
                    break;

                case SpriteShape.RoundedSquare:
                {
                    float radius = Math.Min(w, h) * 0.22f;
                    path = RoundedRectangle(bounds, radius);
                    break;
                }

                case SpriteShape.Circle:
                case SpriteShape.Dot:
                    path.AddEllipse(bounds);
                    break;

                case SpriteShape.SmallDot:
                {
                    float radius = Math.Min(w, h) * 0.14f;
                    path.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                    break;
                }

                case SpriteShape.LargeDot:
                {
                    float radius = Math.Min(w, h) * 0.44f;
                    path.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                    break;
                }

                case SpriteShape.Ring:
                case SpriteShape.ThinRing:
                case SpriteShape.ThickRing:
                {
                    float thickness = shape == SpriteShape.ThinRing ? 0.08f
                        : shape == SpriteShape.ThickRing ? 0.26f : 0.17f;
                    path.FillMode = FillMode.Alternate;
                    path.AddEllipse(bounds);
                    float inset = Math.Min(w, h) * thickness;
                    RectangleF hole = RectangleF.Inflate(bounds, -inset, -inset);
                    path.AddEllipse(hole);
                    break;
                }

                case SpriteShape.Triangle:
                {
                    PointF[] points =
                    {
                        new(cx, y),
                        new(x + w, y + h),
                        new(x, y + h)
                    };
                    path.AddPolygon(points);
                    break;
                }

                case SpriteShape.Diamond:
                {
                    PointF[] points =
                    {
                        new(cx, y),
                        new(x + w, cy),
                        new(cx, y + h),
                        new(x, cy)
                    };
                    path.AddPolygon(points);
                    break;
                }

                case SpriteShape.Star:
                    path.AddPolygon(StarPoints(cx, cy, w / 2f, w * 0.21f, 5));
                    break;

                case SpriteShape.Hexagon:
                    path.AddPolygon(RegularPolygon(cx, cy, Math.Min(w, h) / 2f, 6));
                    break;

                case SpriteShape.Plus:
                    path.AddPolygon(PlusPoints(bounds, 0.32f));
                    break;

                case SpriteShape.Cross:
                    path.AddPolygon(PlusPoints(bounds, 0.2f));
                    break;

                case SpriteShape.GapCross:
                {
                    float arm = Math.Min(w, h) * 0.11f;
                    float gap = Math.Min(w, h) * 0.09f;
                    path.FillMode = FillMode.Winding;
                    path.AddRectangle(new RectangleF(x, cy - arm, w / 2f - gap, arm * 2f));
                    path.AddRectangle(new RectangleF(cx + gap, cy - arm, w / 2f - gap, arm * 2f));
                    path.AddRectangle(new RectangleF(cx - arm, y, arm * 2f, h / 2f - gap));
                    path.AddRectangle(new RectangleF(cx - arm, cy + gap, arm * 2f, h / 2f - gap));
                    break;
                }

                case SpriteShape.DiagonalCross:
                {
                    float arm = Math.Min(w, h) * 0.1f;
                    path.FillMode = FillMode.Winding;
                    using GraphicsPath first = new();
                    first.AddRectangle(new RectangleF(cx - h * 0.7f, cy - arm, h * 1.4f, arm * 2f));
                    Matrix rotate = new();
                    rotate.RotateAt(45f, new PointF(cx, cy));
                    first.Transform(rotate);
                    path.AddPath(first, false);

                    using GraphicsPath second = new();
                    second.AddRectangle(new RectangleF(cx - h * 0.7f, cy - arm, h * 1.4f, arm * 2f));
                    Matrix rotateBack = new();
                    rotateBack.RotateAt(-45f, new PointF(cx, cy));
                    second.Transform(rotateBack);
                    path.AddPath(second, false);
                    break;
                }

                case SpriteShape.TCross:
                {
                    float arm = Math.Min(w, h) * 0.1f;
                    path.FillMode = FillMode.Winding;
                    path.AddRectangle(new RectangleF(x, y + h * 0.18f, w, arm * 2f));
                    path.AddRectangle(new RectangleF(cx - arm, y + h * 0.18f, arm * 2f, h * 0.64f));
                    break;
                }

                case SpriteShape.CornerBrackets:
                {
                    float arm = Math.Min(w, h) * 0.09f;
                    float length = Math.Min(w, h) * 0.3f;
                    path.FillMode = FillMode.Winding;
                    path.AddRectangle(new RectangleF(x, y, length, arm));
                    path.AddRectangle(new RectangleF(x, y, arm, length));
                    path.AddRectangle(new RectangleF(x + w - length, y, length, arm));
                    path.AddRectangle(new RectangleF(x + w - arm, y, arm, length));
                    path.AddRectangle(new RectangleF(x, y + h - arm, length, arm));
                    path.AddRectangle(new RectangleF(x, y + h - length, arm, length));
                    path.AddRectangle(new RectangleF(x + w - length, y + h - arm, length, arm));
                    path.AddRectangle(new RectangleF(x + w - arm, y + h - length, arm, length));
                    break;
                }

                case SpriteShape.Arrow:
                {
                    PointF[] points =
                    {
                        new(x + w * 0.1f, y + h * 0.39f),
                        new(x + w * 0.55f, y + h * 0.39f),
                        new(x + w * 0.55f, y + h * 0.14f),
                        new(x + w * 0.94f, cy),
                        new(x + w * 0.55f, y + h * 0.86f),
                        new(x + w * 0.55f, y + h * 0.61f),
                        new(x + w * 0.1f, y + h * 0.61f)
                    };
                    path.AddPolygon(points);
                    break;
                }

                case SpriteShape.Heart:
                {
                    float top = y + h * 0.22f;
                    float bottom = y + h * 0.9f;
                    float left = x + w * 0.08f;
                    float right = x + w * 0.92f;

                    path.StartFigure();
                    path.AddBezier(new PointF(cx, top), new PointF(cx + w * 0.25f, y - h * 0.02f),
                        new PointF(right, y + h * 0.24f), new PointF(right, y + h * 0.5f));
                    path.AddBezier(path.GetLastPoint(), new PointF(right, y + h * 0.68f),
                        new PointF(cx + w * 0.16f, bottom), new PointF(cx, bottom));
                    path.AddBezier(new PointF(cx, bottom), new PointF(cx - w * 0.16f, bottom),
                        new PointF(left, y + h * 0.68f), new PointF(left, y + h * 0.5f));
                    path.AddBezier(path.GetLastPoint(), new PointF(left, y + h * 0.24f),
                        new PointF(cx - w * 0.25f, y - h * 0.02f), new PointF(cx, top));
                    path.CloseFigure();
                    break;
                }
            }

            return path;
        }

        private static PointF[] PlusPoints(RectangleF bounds, float armRatio)
        {
            float cx = bounds.X + bounds.Width / 2f;
            float cy = bounds.Y + bounds.Height / 2f;
            float armX = bounds.Width * armRatio / 2f;
            float armY = bounds.Height * armRatio / 2f;

            return new[]
            {
                new PointF(cx - armX, bounds.Y),
                new PointF(cx + armX, bounds.Y),
                new PointF(cx + armX, cy - armY),
                new PointF(bounds.Right, cy - armY),
                new PointF(bounds.Right, cy + armY),
                new PointF(cx + armX, cy + armY),
                new PointF(cx + armX, bounds.Bottom),
                new PointF(cx - armX, bounds.Bottom),
                new PointF(cx - armX, cy + armY),
                new PointF(bounds.X, cy + armY),
                new PointF(bounds.X, cy - armY),
                new PointF(cx - armX, cy - armY)
            };
        }

        private static PointF[] StarPoints(float cx, float cy, float outer, float inner, int points)
        {
            PointF[] result = new PointF[points * 2];

            for (int i = 0; i < points * 2; i++)
            {
                double angle = -Math.PI / 2 + i * Math.PI / points;
                float radius = i % 2 == 0 ? outer : inner;
                result[i] = new PointF(cx + (float)Math.Cos(angle) * radius, cy + (float)Math.Sin(angle) * radius);
            }

            return result;
        }

        private static PointF[] RegularPolygon(float cx, float cy, float radius, int sides)
        {
            PointF[] result = new PointF[sides];

            for (int i = 0; i < sides; i++)
            {
                double angle = -Math.PI / 2 + i * 2.0 * Math.PI / sides;
                result[i] = new PointF(cx + (float)Math.Cos(angle) * radius, cy + (float)Math.Sin(angle) * radius);
            }

            return result;
        }

        private static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
        {
            GraphicsPath path = new();
            float diameter = radius * 2f;

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Color ParseColor(string? value, Color fallback)
        {
            if (String.IsNullOrWhiteSpace(value))
                return fallback;

            string hex = value.Trim().TrimStart('#');

            if (hex.Length == 6 && UInt32.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out uint rgb))
                return Color.FromArgb(255, (int)((rgb >> 16) & 0xFF), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF));

            if (hex.Length == 8 && UInt32.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out uint argb))
                return Color.FromArgb((int)((argb >> 24) & 0xFF), (int)((argb >> 16) & 0xFF), (int)((argb >> 8) & 0xFF), (int)(argb & 0xFF));

            return fallback;
        }
    }
}
