using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace GalleryBackend.Services;

public class ImageProcessorService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    public bool IsExtensionAllowed(string ext) => AllowedExtensions.Contains(ext);

    public bool IsValidSignature(ReadOnlySpan<byte> h, string ext) => ext.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF,
        ".png"            => h.Length >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47,
        ".gif"            => h.Length >= 6 && h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x38,
        ".webp"           => h.Length >= 12 && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46
                                            && h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50,
        _ => false
    };

    public async Task<(int Width, int Height)> GenerateThumbnailAsync(
        string sourcePath,
        string thumbPath,
        int maxWidth = 480)
    {
        using var image = await Image.LoadAsync(sourcePath);
        var width = image.Width;
        var height = image.Height;

        if (image.Width > maxWidth)
        {
            var ratio = (double)maxWidth / image.Width;
            var targetHeight = Math.Max(1, (int)Math.Round(image.Height * ratio));
            image.Mutate(x => x.Resize(maxWidth, targetHeight));
        }

        await image.SaveAsWebpAsync(thumbPath, new WebpEncoder { Quality = 80 });
        return (width, height);
    }
}