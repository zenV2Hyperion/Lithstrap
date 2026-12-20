using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Bloxstrap.Utility
{
    public sealed class SkyboxPreset
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
    }

    /// <summary>
    /// Builds the six 512x512 sky faces Roblox reads from
    /// PlatformContent\pc\textures\sky. Built-in presets are evaluated per cube
    /// direction (gradient, sun disc, stars, aurora); a custom image is sampled
    /// as an equirectangular panorama. Output is PNG bytes, which the client's
    /// content loader accepts under the .tex file names.
    /// </summary>
    public static class SkyboxGenerator
    {
        public const string OffPreset = "off";
        public const string CustomPreset = "custom";
        public const int FaceSize = 512;
        public const int MaximumSourceBytes = 64 * 1024 * 1024;
        public const int MaximumSourcePixels = 64 * 1024 * 1024;

        private const string SkyFolder = @"PlatformContent\pc\textures\sky\";

        public static IReadOnlyList<SkyboxPreset> Presets { get; } = new[]
        {
            new SkyboxPreset { Id = OffPreset, Name = "Off" },
            new SkyboxPreset { Id = "classic", Name = "Classic Blue" },
            new SkyboxPreset { Id = "sunset", Name = "Sunset" },
            new SkyboxPreset { Id = "night", Name = "Night Sky" },
            new SkyboxPreset { Id = "aurora", Name = "Aurora" },
            new SkyboxPreset { Id = "space", Name = "Deep Space" },
            new SkyboxPreset { Id = CustomPreset, Name = "Custom Image" }
        };

        private static readonly (string FileName, int Axis, int Sign)[] Faces =
        {
            ("sky512_bk.tex", 2, -1),
            ("sky512_dn.tex", 1, -1),
            ("sky512_ft.tex", 2, 1),
            ("sky512_lf.tex", 0, -1),
            ("sky512_rt.tex", 0, 1),
            ("sky512_up.tex", 1, 1)
        };

        public static string[] FaceFileNames => Faces.Select(face => face.FileName).ToArray();

        public static string OverlayTarget(string faceFileName) => SkyFolder + faceFileName;

        public static IReadOnlyDictionary<string, byte[]> RenderPreset(string presetId)
        {
            Definition definition = GetDefinition(presetId);
            ConcurrentDictionary<string, byte[]> result = new();

            Parallel.ForEach(Faces, face =>
            {
                byte[] png = RenderFace(definition, face, FaceSize);
                result[face.FileName] = png;
            });

            return result;
        }

        public static byte[]? RenderPreviewFace(string presetId, string? customImagePath, int dimension)
        {
            int size = Math.Clamp(dimension, 32, 512);

            try
            {
                if (presetId == OffPreset)
                    return null;

                (string _, int axis, int sign) = Faces[2]; // front face

                if (presetId == CustomPreset)
                {
                    if (String.IsNullOrWhiteSpace(customImagePath) || !File.Exists(customImagePath))
                        return null;

                    using Bitmap source = LoadBitmap(customImagePath);
                    return RenderPanoramaFace(source, axis, sign, size);
                }

                return RenderFace(GetDefinition(presetId), (Faces[2].FileName, axis, sign), size);
            }
            catch
            {
                return null;
            }
        }

        public static IReadOnlyDictionary<string, byte[]> RenderFromPanorama(string sourcePath)
        {
            if (String.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                throw new InvalidDataException("Skybox image does not exist");

            FileInfo file = new(sourcePath);
            if (file.Length <= 0 || file.Length > MaximumSourceBytes)
                throw new InvalidDataException("Skybox image is empty or too large");

            using Bitmap source = LoadBitmap(sourcePath);

            if (source.Width < 16 || source.Height < 16
                || (long)source.Width * source.Height > MaximumSourcePixels)
                throw new InvalidDataException("Skybox image dimensions are not supported");

            ConcurrentDictionary<string, byte[]> result = new();

            Parallel.ForEach(Faces, face =>
            {
                result[face.FileName] = RenderPanoramaFace(source, face.Axis, face.Sign, FaceSize);
            });

            return result;
        }

        private static Bitmap LoadBitmap(string path)
        {
            // Copy through a memory stream so the file is never kept locked.
            byte[] bytes = File.ReadAllBytes(path);

            using MemoryStream stream = new(bytes);
            using Image image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            return new Bitmap(image);
        }

        private static byte[] RenderFace(Definition definition, (string FileName, int Axis, int Sign) face, int size)
        {
            using Bitmap bitmap = new(size, size, PixelFormat.Format32bppArgb);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            byte[] buffer = new byte[data.Stride * size];

            try
            {
                double half = size / 2.0;

                for (int y = 0; y < size; y++)
                {
                    double v = (y + 0.5 - half) / half;

                    for (int x = 0; x < size; x++)
                    {
                        double u = (x + 0.5 - half) / half;
                        (double dx, double dy, double dz) = CubeDirection(face.Axis, face.Sign, u, v);
                        (double r, double g, double b) = EvaluateSky(definition, dx, dy, dz);

                        int offset = y * data.Stride + x * 4;
                        buffer[offset + 0] = ToByte(b);
                        buffer[offset + 1] = ToByte(g);
                        buffer[offset + 2] = ToByte(r);
                        buffer[offset + 3] = 255;
                    }
                }

                Marshal.Copy(buffer, 0, data.Scan0, buffer.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            using MemoryStream stream = new();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        private static byte[] RenderPanoramaFace(Bitmap source, int axis, int sign, int size)
        {
            using Bitmap bitmap = new(size, size, PixelFormat.Format32bppArgb);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            byte[] buffer = new byte[data.Stride * size];

            try
            {
                double half = size / 2.0;
                int sourceWidth = source.Width;
                int sourceHeight = source.Height;
                BitmapData sourceData = source.LockBits(new Rectangle(0, 0, sourceWidth, sourceHeight), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] sourceBytes = new byte[sourceData.Stride * sourceHeight];

                try
                {
                    Marshal.Copy(sourceData.Scan0, sourceBytes, 0, sourceBytes.Length);

                    for (int y = 0; y < size; y++)
                    {
                        double v = (y + 0.5 - half) / half;

                        for (int x = 0; x < size; x++)
                        {
                            double u = (x + 0.5 - half) / half;
                            (double dx, double dy, double dz) = CubeDirection(axis, sign, u, v);

                            double length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                            dx /= length;
                            dy /= length;
                            dz /= length;

                            // Equirectangular lookup: image centre faces +Z, top is up.
                            double textureU = 0.5 + Math.Atan2(dx, dz) / (2.0 * Math.PI);
                            double textureV = Math.Acos(Math.Clamp(dy, -1.0, 1.0)) / Math.PI;

                            (double r, double g, double b) = SampleBilinear(
                                sourceBytes, sourceData.Stride, sourceWidth, sourceHeight, textureU, textureV);

                            int offset = y * data.Stride + x * 4;
                            buffer[offset + 0] = ToByte(b);
                            buffer[offset + 1] = ToByte(g);
                            buffer[offset + 2] = ToByte(r);
                            buffer[offset + 3] = 255;
                        }
                    }
                }
                finally
                {
                    source.UnlockBits(sourceData);
                }

                Marshal.Copy(buffer, 0, data.Scan0, buffer.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            using MemoryStream stream = new();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        private static (double r, double g, double b) SampleBilinear(
            byte[] pixels, int stride, int width, int height, double u, double v)
        {
            u -= Math.Floor(u);
            v = Math.Clamp(v, 0.0, 1.0);

            double px = u * width - 0.5;
            double py = v * height - 0.5;

            int x0 = (int)Math.Floor(px);
            int y0 = (int)Math.Floor(py);
            double fx = px - x0;
            double fy = py - y0;

            int x1 = Wrap(x0 + 1, width);
            int y1 = Math.Clamp(y0 + 1, 0, height - 1);
            x0 = Wrap(x0, width);
            y0 = Math.Clamp(y0, 0, height - 1);

            (double r00, double g00, double b00) = ReadPixel(pixels, stride, x0, y0);
            (double r10, double g10, double b10) = ReadPixel(pixels, stride, x1, y0);
            (double r01, double g01, double b01) = ReadPixel(pixels, stride, x0, y1);
            (double r11, double g11, double b11) = ReadPixel(pixels, stride, x1, y1);

            double r = Lerp(Lerp(r00, r10, fx), Lerp(r01, r11, fx), fy);
            double g = Lerp(Lerp(g00, g10, fx), Lerp(g01, g11, fx), fy);
            double b = Lerp(Lerp(b00, b10, fx), Lerp(b01, b11, fx), fy);

            return (r, g, b);
        }

        private static (double r, double g, double b) ReadPixel(byte[] pixels, int stride, int x, int y)
        {
            int offset = y * stride + x * 4;
            return (pixels[offset + 2], pixels[offset + 1], pixels[offset + 0]);
        }

        private static int Wrap(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }

        private static (double x, double y, double z) CubeDirection(int axis, int sign, double u, double v)
        {
            double x, y, z;

            if (axis == 0)
            {
                x = sign;
                y = -v;
                z = -u * sign;
            }
            else if (axis == 1)
            {
                x = u;
                y = sign;
                z = -v * sign;
            }
            else
            {
                x = u * sign;
                y = -v;
                z = sign;
            }

            double length = Math.Sqrt(x * x + y * y + z * z);
            return (x / length, y / length, z / length);
        }

        private static (double r, double g, double b) EvaluateSky(Definition def, double x, double y, double z)
        {
            double r, g, b;

            if (y >= 0)
            {
                double t = Math.Pow(y, 0.55);
                r = Lerp(def.Horizon.R, def.Zenith.R, t);
                g = Lerp(def.Horizon.G, def.Zenith.G, t);
                b = Lerp(def.Horizon.B, def.Zenith.B, t);
            }
            else
            {
                double t = Math.Pow(-y, 0.5);
                r = Lerp(def.Horizon.R, def.Ground.R, t);
                g = Lerp(def.Horizon.G, def.Ground.G, t);
                b = Lerp(def.Horizon.B, def.Ground.B, t);
            }

            if (def.AuroraIntensity > 0)
            {
                double longitude = Math.Atan2(x, z);
                double band = Math.Sin(y * 14.0 + longitude * 3.0 + Math.Sin(longitude * 2.0) * 1.5);
                double altitude = 0.30 + 0.12 * Math.Sin(longitude * 2.0 + 0.8);
                double curtain = Math.Max(0.0, 1.0 - Math.Abs(y - altitude) * 3.4);
                double glow = Math.Max(0.0, band) * curtain * def.AuroraIntensity;

                if (glow > 0)
                {
                    double mix = Math.Clamp(y * 2.2, 0.0, 1.0);
                    double ar = Lerp(def.AuroraLow.R, def.AuroraHigh.R, mix);
                    double ag = Lerp(def.AuroraLow.G, def.AuroraHigh.G, mix);
                    double ab = Lerp(def.AuroraLow.B, def.AuroraHigh.B, mix);
                    r = Lerp(r, ar, Math.Min(1.0, glow));
                    g = Lerp(g, ag, Math.Min(1.0, glow));
                    b = Lerp(b, ab, Math.Min(1.0, glow));
                }
            }

            if (def.NebulaIntensity > 0)
            {
                double n = 0.5 + 0.5 * Math.Sin(x * 3.1 + y * 2.3) * Math.Sin(z * 4.1 - x * 1.7);
                double cloud = Math.Pow(Math.Clamp(n, 0.0, 1.0), 2.0) * def.NebulaIntensity;
                r = Lerp(r, def.Nebula.R, cloud);
                g = Lerp(g, def.Nebula.G, cloud);
                b = Lerp(b, def.Nebula.B, cloud);
            }

            if (def.SunDirection is (double sx, double sy, double sz) && def.SunIntensity > 0)
            {
                double dot = Math.Clamp(x * sx + y * sy + z * sz, 0.0, 1.0);
                double halo = Math.Pow(dot, 32.0) * 0.45;
                double disc = Math.Pow(dot, 2048.0) * 1.4;
                double strength = Math.Min(1.0, (halo + disc) * def.SunIntensity);

                if (strength > 0)
                {
                    r = Lerp(r, def.Sun.R, strength);
                    g = Lerp(g, def.Sun.G, strength);
                    b = Lerp(b, def.Sun.B, strength);
                }
            }

            if (def.Stars > 0 && y > 0.015)
            {
                double star = SampleStars(x, y, z);

                if (star > 0)
                {
                    double amount = Math.Min(1.0, star * def.Stars);
                    r = Lerp(r, 255.0, amount);
                    g = Lerp(g, 248.0, amount);
                    b = Lerp(b, 255.0, amount);
                }
            }

            return (Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
        }

        private static double SampleStars(double x, double y, double z)
        {
            double total = 0;

            for (int layer = 0; layer < 2; layer++)
            {
                double scale = layer == 0 ? 110.0 : 210.0;
                double px = x * scale;
                double py = y * scale;
                double pz = z * scale;

                int ix = (int)Math.Floor(px);
                int iy = (int)Math.Floor(py);
                int iz = (int)Math.Floor(pz);

                uint hash = Hash(ix, iy, iz, layer * 7919 + 104729);

                if ((hash & 0x7F) != 0)
                    continue;

                double cx = ((hash >> 8) & 0xFF) / 255.0;
                double cy = ((hash >> 16) & 0xFF) / 255.0;
                double cz = ((hash >> 24) & 0xFF) / 255.0;

                double fx = px - ix - cx;
                double fy = py - iy - cy;
                double fz = pz - iz - cz;

                double distanceSquared = fx * fx + fy * fy + fz * fz;
                double radius = 0.16 + 0.16 * (((hash >> 4) & 0x0F) / 15.0);

                if (distanceSquared >= radius * radius)
                    continue;

                double falloff = 1.0 - Math.Sqrt(distanceSquared) / radius;
                total += falloff * (0.55 + 0.45 * (((hash >> 28) & 0x0F) / 15.0));
            }

            return Math.Min(1.0, total);
        }

        private static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = 2166136261u ^ (uint)seed;

                h = (h ^ (uint)x) * 16777619u;
                h = (h ^ (uint)y) * 16777619u;
                h = (h ^ (uint)z) * 16777619u;

                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;

                return h;
            }
        }

        private static Definition GetDefinition(string presetId)
        {
            switch (presetId)
            {
                case "classic":
                    return new Definition
                    {
                        Zenith = Rgb(36, 96, 190),
                        Horizon = Rgb(170, 214, 255),
                        Ground = Rgb(104, 136, 176),
                        Sun = Rgb(255, 246, 214),
                        SunDirection = Normalize(0.35, 0.55, -0.76),
                        SunIntensity = 0.55
                    };
                case "sunset":
                    return new Definition
                    {
                        Zenith = Rgb(48, 32, 96),
                        Horizon = Rgb(255, 150, 88),
                        Ground = Rgb(42, 28, 56),
                        Sun = Rgb(255, 222, 164),
                        SunDirection = Normalize(0.42, 0.10, 0.90),
                        SunIntensity = 1.1
                    };
                case "night":
                    return new Definition
                    {
                        Zenith = Rgb(4, 9, 22),
                        Horizon = Rgb(24, 40, 74),
                        Ground = Rgb(6, 10, 18),
                        Sun = Rgb(206, 224, 255),
                        SunDirection = Normalize(0.45, 0.62, 0.64),
                        SunIntensity = 0.6,
                        Stars = 1.0
                    };
                case "aurora":
                    return new Definition
                    {
                        Zenith = Rgb(5, 14, 34),
                        Horizon = Rgb(16, 58, 76),
                        Ground = Rgb(4, 14, 24),
                        Stars = 0.7,
                        AuroraIntensity = 1.15,
                        AuroraLow = Rgb(56, 255, 170),
                        AuroraHigh = Rgb(140, 108, 255)
                    };
                case "space":
                    return new Definition
                    {
                        Zenith = Rgb(2, 3, 10),
                        Horizon = Rgb(12, 14, 32),
                        Ground = Rgb(2, 3, 8),
                        Stars = 1.35,
                        NebulaIntensity = 0.38,
                        Nebula = Rgb(96, 58, 170)
                    };
                default:
                    throw new ArgumentException("Unknown skybox preset", nameof(presetId));
            }
        }

        private static (double x, double y, double z) Normalize(double x, double y, double z)
        {
            double length = Math.Sqrt(x * x + y * y + z * z);
            return (x / length, y / length, z / length);
        }

        private static (double R, double G, double B) Rgb(byte r, byte g, byte b) => (r, g, b);

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value), 0.0, 255.0);

        private sealed class Definition
        {
            public (double R, double G, double B) Zenith { get; init; } = (0, 0, 0);
            public (double R, double G, double B) Horizon { get; init; } = (0, 0, 0);
            public (double R, double G, double B) Ground { get; init; } = (0, 0, 0);
            public (double R, double G, double B) Sun { get; init; } = (255, 255, 255);
            public (double X, double Y, double Z)? SunDirection { get; init; }
            public double SunIntensity { get; init; }
            public double Stars { get; init; }
            public double AuroraIntensity { get; init; }
            public (double R, double G, double B) AuroraLow { get; init; } = (56, 255, 170);
            public (double R, double G, double B) AuroraHigh { get; init; } = (140, 108, 255);
            public double NebulaIntensity { get; init; }
            public (double R, double G, double B) Nebula { get; init; } = (96, 58, 170);
        }
    }
}
