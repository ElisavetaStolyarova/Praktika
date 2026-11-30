namespace GalleryBackend.Services;

public class ImageStorageService
{
    public string DataDir { get; }
    public string UploadDir { get; }
    public string ThumbDir { get; }

    public ImageStorageService(IWebHostEnvironment env)
    {
        DataDir = Path.Combine(env.ContentRootPath, "data");
        UploadDir = Path.Combine(env.ContentRootPath, "uploads");
        ThumbDir = Path.Combine(UploadDir, "thumbs");

        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(UploadDir);
        Directory.CreateDirectory(ThumbDir);
    }

    public string GetOriginalPath(string filename) => Path.Combine(UploadDir, filename);
    public string GetThumbPath(string thumbFilename) => Path.Combine(ThumbDir, thumbFilename);

    public void DeleteFiles(string filename, string? thumbFilename)
    {
        TryDelete(GetOriginalPath(filename));
        if (!string.IsNullOrWhiteSpace(thumbFilename))
            TryDelete(GetThumbPath(thumbFilename));
    }

    private static void TryDelete(string path)
    {
        if (!File.Exists(path)) return;
        try { File.Delete(path); } catch { /* игнорируем блокировку ОС */ }
    }
}