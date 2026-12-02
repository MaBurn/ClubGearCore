using Microsoft.EntityFrameworkCore;

namespace ClubGear.Data.Migrations;

/// <summary>
/// CORE-02. Creates the StoredFiles table that holds the metadata of files uploaded through generic
/// plugin pages. Idempotent raw SQL; a database that already has the table is unchanged.
/// </summary>
public static class AddStoredFiles_202611170101
{
    public static async Task ApplyAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            @"CREATE TABLE IF NOT EXISTS StoredFiles (
                Id INTEGER NOT NULL CONSTRAINT PK_StoredFiles PRIMARY KEY AUTOINCREMENT,
                Reference TEXT NOT NULL,
                OwnerModuleId TEXT NOT NULL,
                PageKey TEXT NOT NULL,
                FileName TEXT NOT NULL,
                ContentType TEXT NOT NULL,
                SizeBytes INTEGER NOT NULL,
                Backend TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                CreatedByUserId TEXT NULL
            );",
            cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_StoredFiles_Reference ON StoredFiles (Reference);",
            cancellationToken);

        // Explicit plugin data deletion removes every file of one module.
        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS IX_StoredFiles_OwnerModuleId ON StoredFiles (OwnerModuleId);",
            cancellationToken);
    }
}
