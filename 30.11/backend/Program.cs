using GalleryBackend.Data;
using GalleryBackend.Endpoints;
using GalleryBackend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

var storage = new ImageStorageService(builder.Environment);
builder.Services.AddSingleton(storage);
builder.Services.AddSingleton<ImageProcessorService>();

builder.Services.AddDbContext<AppDb>(o =>
    o.UseSqlite($"Data Source={Path.Combine(storage.DataDir, "gallery.db")}"));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    await AppDb.EnsureSchemaAsync(db);
}

// 1. Раздача загруженных фото и миниатюр
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storage.UploadDir),
    RequestPath = "/uploads"
});

// 2. Раздача интерфейса фронтенда при локальном запуске (../frontend или wwwroot)
var frontendDir = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "frontend"));
var wwwrootDir = Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
var staticUiDir = Directory.Exists(frontendDir) ? frontendDir : (Directory.Exists(wwwrootDir) ? wwwrootDir : null);

if (staticUiDir is not null)
{
    var uiProvider = new PhysicalFileProvider(staticUiDir);
    app.UseDefaultFiles(new DefaultFilesOptions
    {
        FileProvider = uiProvider
    });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = uiProvider
    });
}

app.MapImageEndpoints();
app.Run();