namespace GalleryBackend.Models;

public class ImageItem
{
    public int Id { get; set; }
    public string Filename { get; set; } = "";
    public string ThumbFilename { get; set; } = "";
    public string Original { get; set; } = "";
    public long SizeBytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsFavorite { get; set; }
    public string Tags { get; set; } = ""; // храним через запятую
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public record ImageDto(
    int Id,
    string Url,
    string ThumbUrl,
    string Name,
    long SizeBytes,
    int Width,
    int Height,
    bool IsFavorite,
    string[] Tags,
    DateTime CreatedAt
);

public record UpdateImageRequest(
    string? Name,
    bool? IsFavorite,
    string[]? Tags
);

public record BulkDeleteRequest(int[] Ids);

public record GalleryStatsDto(
    int TotalCount,
    int FavoriteCount,
    long TotalSizeBytes,
    string[] AllTags
);