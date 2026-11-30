using GalleryBackend.Data;
using GalleryBackend.Models;
using GalleryBackend.Services;
using Microsoft.EntityFrameworkCore;

namespace GalleryBackend.Endpoints;

public static class ImageEndpoints
{
    private const long MaxFileSize = 20L * 1024 * 1024; // 20 МБ

    public static void MapImageEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api");

        // Список изображений с фильтрацией на стороне сервера
        group.MapGet("/images", async (
            string? q,
            string? tag,
            bool? fav,
            AppDb db) =>
        {
            var query = db.Images.AsNoTracking().AsQueryable();

            if (fav == true)
                query = query.Where(x => x.IsFavorite);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                query = query.Where(x => x.Original.ToLower().Contains(term) || x.Tags.ToLower().Contains(term));
            }

            var list = await query.OrderByDescending(x => x.Id).ToListAsync();

            if (!string.IsNullOrWhiteSpace(tag))
            {
                var targetTag = tag.Trim();
                list = list
                    .Where(x => ParseTags(x.Tags).Contains(targetTag, StringComparer.OrdinalIgnoreCase))
                    .ToList();
            }

            return Results.Ok(list.Select(ToDto));
        });

        // Сводная статистика галереи
        group.MapGet("/stats", async (AppDb db) =>
        {
            var items = await db.Images.AsNoTracking().ToListAsync();
            var allTags = items
                .SelectMany(x => ParseTags(x.Tags))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToArray();

            var stats = new GalleryStatsDto(
                TotalCount: items.Count,
                FavoriteCount: items.Count(x => x.IsFavorite),
                TotalSizeBytes: items.Sum(x => x.SizeBytes),
                AllTags: allTags
            );

            return Results.Ok(stats);
        });

        // Загрузка изображения + генерация миниатюры
        group.MapPost("/images", async (
            IFormFile file,
            AppDb db,
            ImageStorageService storage,
            ImageProcessorService processor) =>
        {
            if (file is null || file.Length == 0)
                return Results.BadRequest("Файл пуст");

            if (file.Length > MaxFileSize)
                return Results.BadRequest("Размер файла превышает 20 МБ");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!processor.IsExtensionAllowed(ext))
                return Results.BadRequest("Разрешены только JPG, PNG, GIF и WEBP");

            var header = new byte[12];
            await using (var stream = file.OpenReadStream())
            {
                var read = await stream.ReadAsync(header.AsMemory(0, header.Length));
                if (!processor.IsValidSignature(header.AsSpan(0, read), ext))
                    return Results.BadRequest("Файл повреждён или не является изображением");
            }

            var idToken = Guid.NewGuid().ToString("N");
            var filename = $"{idToken}{ext}";
            var thumbFilename = $"{idToken}.webp";

            var originalPath = storage.GetOriginalPath(filename);
            var thumbPath = storage.GetThumbPath(thumbFilename);

            await using (var fs = File.Create(originalPath))
                await file.CopyToAsync(fs);

            int width = 0, height = 0;
            try
            {
                (width, height) = await processor.GenerateThumbnailAsync(originalPath, thumbPath);
            }
            catch
            {
                thumbFilename = ""; // fallback на оригинал, если формат экзотический
            }

            var safeName = Path.GetFileName(file.FileName);
            var entity = new ImageItem
            {
                Filename = filename,
                ThumbFilename = thumbFilename,
                Original = string.IsNullOrWhiteSpace(safeName) ? filename : safeName,
                SizeBytes = file.Length,
                Width = width,
                Height = height,
                CreatedAt = DateTime.UtcNow
            };

            db.Images.Add(entity);
            await db.SaveChangesAsync();

            return Results.Ok(ToDto(entity));
        }).DisableAntiforgery();

        // Обновление имени, избранного и тегов
        group.MapPatch("/images/{id:int}", async (int id, UpdateImageRequest req, AppDb db) =>
        {
            var item = await db.Images.FindAsync(id);
            if (item is null)
                return Results.NotFound("Изображение не найдено");

            if (req.Name is not null)
            {
                var trimmed = req.Name.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    return Results.BadRequest("Название не может быть пустым");
                if (trimmed.Length > 180)
                    return Results.BadRequest("Название слишком длинное");
                item.Original = trimmed;
            }

            if (req.IsFavorite.HasValue)
                item.IsFavorite = req.IsFavorite.Value;

            if (req.Tags is not null)
            {
                var cleaned = req.Tags
                    .Select(t => t.Trim().TrimStart('#'))
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(12);
                item.Tags = string.Join(',', cleaned);
            }

            await db.SaveChangesAsync();
            return Results.Ok(ToDto(item));
        });

        // Скачивание файла с оригинальным именем
        group.MapGet("/images/{id:int}/download", async (int id, AppDb db, ImageStorageService storage) =>
        {
            var item = await db.Images.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (item is null)
                return Results.NotFound();

            var path = storage.GetOriginalPath(item.Filename);
            if (!File.Exists(path))
                return Results.NotFound();

            return Results.File(path, "application/octet-stream", item.Original);
        });

        // Удаление одного изображения
        group.MapDelete("/images/{id:int}", async (int id, AppDb db, ImageStorageService storage) =>
        {
            var item = await db.Images.FindAsync(id);
            if (item is null)
                return Results.NotFound("Изображение не найдено");

            storage.DeleteFiles(item.Filename, item.ThumbFilename);
            db.Images.Remove(item);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // Массовое удаление
        group.MapPost("/images/bulk-delete", async (BulkDeleteRequest req, AppDb db, ImageStorageService storage) =>
        {
            if (req.Ids is null || req.Ids.Length == 0)
                return Results.BadRequest("Не выбраны элементы");

            var items = await db.Images.Where(x => req.Ids.Contains(x.Id)).ToListAsync();
            foreach (var item in items)
                storage.DeleteFiles(item.Filename, item.ThumbFilename);

            db.Images.RemoveRange(items);
            await db.SaveChangesAsync();

            return Results.Ok(new { deleted = items.Count });
        });
    }

    private static string[] ParseTags(string raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? Array.Empty<string>()
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static ImageDto ToDto(ImageItem x)
    {
        var url = $"/uploads/{x.Filename}";
        var thumbUrl = string.IsNullOrWhiteSpace(x.ThumbFilename)
            ? url
            : $"/uploads/thumbs/{x.ThumbFilename}";

        return new ImageDto(
            x.Id,
            url,
            thumbUrl,
            x.Original,
            x.SizeBytes,
            x.Width,
            x.Height,
            x.IsFavorite,
            ParseTags(x.Tags),
            x.CreatedAt
        );
    }
}