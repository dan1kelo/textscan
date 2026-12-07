using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TextScan.Models;

namespace TextScan.Services
{
    public class ImagePreprocessor
    {
        private const int MinWidthForOcr = 1200;

        public Bitmap Process(Bitmap source, ProcessingOptions options)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (options == null) options = new ProcessingOptions();

            Bitmap current = To24bpp(source);

            if (options.UpscaleSmall && current.Width < MinWidthForOcr)
            {
                double factor = Math.Min(3.0, (double)MinWidthForOcr / current.Width);
                Bitmap scaled = Scale(current, factor);
                current.Dispose();
                current = scaled;
            }

            if (!options.Grayscale && !options.Binarize && !options.Denoise) return current;

            byte[] gray = ToGrayArray(current);
            int width = current.Width;
            int height = current.Height;

            if (options.Denoise) gray = MedianFilter3x3(gray, width, height);

            if (options.Binarize)
            {
                int threshold = options.Threshold >= 0 && options.Threshold <= 255
                    ? options.Threshold
                    : OtsuThreshold(gray);
                for (int i = 0; i < gray.Length; i++) gray[i] = gray[i] > threshold ? (byte)255 : (byte)0;
            }

            current.Dispose();
            return FromGrayArray(gray, width, height);
        }
        public static int OtsuThreshold(byte[] gray)
        {
            var histogram = new int[256];
            foreach (byte value in gray) histogram[value]++;

            long total = gray.Length;
            double sumAll = 0;
            for (int i = 0; i < 256; i++) sumAll += i * (double)histogram[i];

            double sumBackground = 0;
            long weightBackground = 0;
            double bestVariance = -1;
            int bestThreshold = 127;

            for (int t = 0; t < 256; t++)
            {
                weightBackground += histogram[t];
                if (weightBackground == 0) continue;
                long weightForeground = total - weightBackground;
                if (weightForeground == 0) break;

                sumBackground += t * (double)histogram[t];
                double meanB = sumBackground / weightBackground;
                double meanF = (sumAll - sumBackground) / weightForeground;
                double diff = meanB - meanF;
                double variance = (double)weightBackground * weightForeground
                                  * diff * diff;
                if (variance > bestVariance)
                { bestVariance = variance; bestThreshold = t; }
            }
            return bestThreshold;
        }

        public static byte[] MedianFilter3x3(byte[] gray, int width, int height)
        {
            var result = new byte[gray.Length];
            var window = new byte[9];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int yy = Clamp(y + dy, 0, height - 1);
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = Clamp(x + dx, 0, width - 1);
                            window[n++] = gray[yy * width + xx];
                        }
                    }
                    Array.Sort(window);
                    result[y * width + x] = window[4];
                }
            }
            return result;
        }

        public static Bitmap Rotate(Bitmap source, bool clockwise)
        {
            var copy = new Bitmap(source);
            copy.RotateFlip(clockwise ? RotateFlipType.Rotate90FlipNone : RotateFlipType.Rotate270FlipNone);
            return copy;
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static Bitmap To24bpp(Bitmap source)
        {
            var result = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.Clear(Color.White);
                g.DrawImage(source, 0, 0, source.Width, source.Height);
            }
            return result;
        }

        private static Bitmap Scale(Bitmap source, double factor)
        {
            int w = (int)Math.Round(source.Width * factor);
            int h = (int)Math.Round(source.Height * factor);
            var result = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(source, 0, 0, w, h);
            }
            return result;
        }

        private static byte[] ToGrayArray(Bitmap bitmap)
        {
            int width = bitmap.Width, height = bitmap.Height;
            var rect = new Rectangle(0, 0, width, height);
            BitmapData data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                var buffer = new byte[stride * height];
                Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);

                var gray = new byte[width * height];
                for (int y = 0; y < height; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < width; x++)
                    {
                        int i = row + x * 3;             
                        int value = (114 * buffer[i] + 587 * buffer[i + 1] + 299 * buffer[i + 2]) / 1000;
                        gray[y * width + x] = (byte)value;
                    }
                }
                return gray;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        private static Bitmap FromGrayArray(byte[] gray, int width, int height)
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly,
                PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                var buffer = new byte[stride * height];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        byte v = gray[y * width + x];
                        int i = y * stride + x * 3;
                        buffer[i] = v;
                        buffer[i + 1] = v;
                        buffer[i + 2] = v;
                    }
                }
                Marshal.Copy(buffer, 0, data.Scan0, buffer.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }
    }
}
