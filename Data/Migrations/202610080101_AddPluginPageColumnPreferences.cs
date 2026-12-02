using Microsoft.EntityFrameworkCore;

namespace ClubGear.Data.Migrations;

/// <summary>
/// Creates the PluginPageColumnPreferences table for databases created before 2026-10-08. The
/// table entered the model with 9b527ff only as a generated EF migration, which the host never runs
/// (startup uses EnsureCreated plus these idempotent steps), so an older database never got it
/// and every generic plugin list page failed with "no such table". Idempotent raw SQL, matching
/// the project's no-EF-Migrations philosophy; a database that already has the table is unchanged.
/// </summary>
public static class AddPluginPageColumnPreferences_202610080101
{
    public static async Task ApplyAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlRawAsync(
            @"CREATE TABLE IF NOT EXISTS PluginPageColumnPreferences (
                Id INTEGER NOT NULL CONSTRAINT PK_PluginPageColumnPreferences PRIMARY KEY AUTOINCREMENT,
                UserId TEXT NOT NULL,
                ModuleId TEXT NOT NULL,
                PageKey TEXT NOT NULL,
                HiddenColumnsJson TEXT NOT NULL,
                UpdatedAtUtc TEXT NOT NULL
            );",
            cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_PluginPageColumnPreferences_UserId_ModuleId_PageKey ON PluginPageColumnPreferences (UserId, ModuleId, PageKey);",
            cancellationToken);
    }
}
