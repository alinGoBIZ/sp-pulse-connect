using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Monitorizare.Agent;

/// <summary>Captură a tuturor ecranelor, micșorată la max. 1920 px lățime, JPEG calitate 60.</summary>
public static class ScreenshotTaker
{
    public static byte[] Capture()
    {
        var bounds = SystemInformation.VirtualScreen;
        using var full = new Bitmap(bounds.Width, bounds.Height);
        using (var g = Graphics.FromImage(full))
            g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size);

        var scale = Math.Min(1.0, 1920.0 / bounds.Width);
        using var scaled = new Bitmap((int)(bounds.Width * scale), (int)(bounds.Height * scale));
        using (var g = Graphics.FromImage(scaled))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(full, 0, 0, scaled.Width, scaled.Height);
        }

        var encoder = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
        using var p = new EncoderParameters(1);
        p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 60L);
        using var ms = new MemoryStream();
        scaled.Save(ms, encoder, p);
        return ms.ToArray();
    }
}
