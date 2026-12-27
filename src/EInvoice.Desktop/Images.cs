using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EInvoice.Desktop;

public static class Images
{
    private const double MaxLogoPixels = 900;

    public static ImageSource Load(byte[] data)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = new MemoryStream(data);
        image.EndInit();
        image.Freeze();
        return image;
    }

    /// <summary>Reads an image file, scales it down if necessary and returns it as PNG.</summary>
    public static byte[] ReadLogo(string path)
    {
        BitmapSource source = BitmapFrame.Create(new MemoryStream(File.ReadAllBytes(path)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        double scale = MaxLogoPixels / Math.Max(source.PixelWidth, source.PixelHeight);
        if (scale < 1)
            source = new TransformedBitmap(source, new ScaleTransform(scale, scale));

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
