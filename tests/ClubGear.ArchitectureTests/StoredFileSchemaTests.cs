using ClubGear.Data;
using ClubGear.Data.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// CORE-02. A fresh database gets StoredFiles from the EF model; an existing database gets it from
/// the idempotent step, which keeps its rows when it runs again.
/// </summary>
public sealed class StoredFileSchemaTests
{
    [Fact]
    public async Task EnsureCreatedAsync_OnNewDatabase_HasStoredFilesWithBothIndexes()
    {
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateContext(connection);

        await dbContext.Database.EnsureCreatedAsync();

        Assert.Contains("IX_StoredFiles_Reference", await GetIndexNamesAsync(connection));
        Assert.Contains("IX_StoredFiles_OwnerModuleId", await GetIndexNamesAsync(connection));
        Assert.Equal(0, await dbContext.StoredFiles.CountAsync());
    }

    [Fact]
    public async Task ApplyAsync_AgainstPreFeatureDb_CreatesTheTable_AndIsIdempotent()
    {
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.EnsureCreatedAsync();
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE StoredFiles;");

        await AddStoredFiles_202611170101.ApplyAsync(dbContext);
        dbContext.StoredFiles.Add(NewRow("0123456789abcdef0123456789abcdef"));
        await dbContext.SaveChangesAsync();

        await AddStoredFiles_202611170101.ApplyAsync(dbContext);

        var row = Assert.Single(await dbContext.StoredFiles.AsNoTracking().ToListAsync());
        Assert.Equal("0123456789abcdef0123456789abcdef", row.Reference);
        Assert.Equal("plugin.a", row.OwnerModuleId);
        Assert.Equal(42, row.SizeBytes);

        // The unique index on Reference holds after the upgrade path too.
        dbContext.StoredFiles.Add(NewRow("0123456789abcdef0123456789abcdef"));
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    private static Models.StoredFile NewRow(string reference) => new()
    {
        Reference = reference,
        OwnerModuleId = "plugin.a",
        PageKey = "page",
        FileName = "beleg.pdf",
        ContentType = "application/pdf",
        SizeBytes = 42,
        Backend = "local",
    };

    private static ApplicationDbContext CreateContext(SqliteConnection connection)
        => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);

    private static async Task<List<string>> GetIndexNamesAsync(SqliteConnection connection)
    {
        var names = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index' AND tbl_name = 'StoredFiles';";
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }
}
