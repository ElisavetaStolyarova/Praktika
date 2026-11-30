using GalleryBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace GalleryBackend.Data;

public class AppDb : DbContext
{
    public AppDb(DbContextOptions<AppDb> options) : base(options)
    {
    }

    public DbSet<ImageItem> Images => Set<ImageItem>();

    public static async Task EnsureSchemaAsync(AppDb db)
    {
        await db.Database.EnsureCreatedAsync();

        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync();
        }

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA table_info(Images);";

        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(1));
        }

        await EnsureColumnAsync(conn, columns, "ThumbFilename", "TEXT NOT NULL DEFAULT ''");
        await EnsureColumnAsync(conn, columns, "SizeBytes", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(conn, columns, "Width", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(conn, columns, "Height", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(conn, columns, "IsFavorite", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(conn, columns, "Tags", "TEXT NOT NULL DEFAULT ''");
    }

    private static async Task EnsureColumnAsync(
        System.Data.Common.DbConnection conn,
        HashSet<string> existingColumns,
        string columnName,
        string definition)
    {
        if (existingColumns.Contains(columnName))
        {
            return;
        }

        await using var alterCmd = conn.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE Images ADD COLUMN {columnName} {definition};";
        await alterCmd.ExecuteNonQueryAsync();
    }
}