using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Playnite.SDK;
using Washabi.Plugin.Core;

namespace Washabi.Plugin
{
    internal static class ThumbnailOptimizer
    {
        private const int OptimizationThresholdBytes = 4 * 1024 * 1024;
        private const int MaxWidth = 600;
        private const int MaxHeight = 900;

        public static ThumbnailPayload Optimize(byte[] bytes, string contentType, ILogger logger)
        {
            var original = new ThumbnailPayload { Bytes = bytes, ContentType = contentType };
            if (bytes == null || bytes.Length <= OptimizationThresholdBytes)
            {
                return original;
            }

            try
            {
                using (var input = new MemoryStream(bytes, writable: false))
                using (var image = Image.FromStream(input, useEmbeddedColorManagement: false, validateImageData: true))
                {
                    var scale = Math.Min(1.0, Math.Min((double)MaxWidth / image.Width, (double)MaxHeight / image.Height));
                    var width = Math.Max(1, (int)Math.Round(image.Width * scale));
                    var height = Math.Max(1, (int)Math.Round(image.Height * scale));

                    using (var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb))
                    using (var graphics = Graphics.FromImage(bitmap))
                    using (var output = new MemoryStream())
                    {
                        bitmap.SetResolution(96, 96);
                        graphics.CompositingQuality = CompositingQuality.HighQuality;
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.SmoothingMode = SmoothingMode.HighQuality;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.Clear(Color.Black);
                        graphics.DrawImage(
                            image,
                            new Rectangle(0, 0, width, height),
                            0,
                            0,
                            image.Width,
                            image.Height,
                            GraphicsUnit.Pixel);

                        var jpegEncoder = ImageCodecInfo.GetImageEncoders()
                            .FirstOrDefault(encoder => encoder.MimeType == "image/jpeg");
                        if (jpegEncoder == null)
                        {
                            return original;
                        }

                        using (var parameters = new EncoderParameters(1))
                        {
                            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
                            bitmap.Save(output, jpegEncoder, parameters);
                        }

                        var optimized = output.ToArray();
                        if (optimized.Length > 0 && optimized.Length < bytes.Length)
                        {
                            return new ThumbnailPayload { Bytes = optimized, ContentType = "image/jpeg" };
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                logger.Warn(exception, "Washabi Sync could not optimize a large thumbnail; uploading the original image.");
            }

            return original;
        }
    }
}
