using System.Data;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Data.Migrations;

/// <summary>
/// Contract 1.20.0. Adds PluginPageColumnPreferences.ColumnOrderJson, the user's stored column
/// order, which also marks the columns a preference already knows (see
/// <see cref="ClubGear.Models.PluginPageColumnPreference.ColumnOrderJson"/>). Additive and
/// idempotent via a column-exists guard; existing rows keep NULL, which renders as before.
/// Runs after <see cref="AddPluginPageColumnPreferences_202610080101"/>, which creates the table.
/// </summary>
public static class AddPluginPageColumnOrder_202611200101
{
    public static async Task ApplyAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var existingColumns = await GetTableColumnsAsync(dbContext, "PluginPageColumnPreferences", cancellationToken);
        if (existingColumns.Count == 0 || existingColumns.Contains("ColumnOrderJson"))
        {
            return;
        }

        await dbContext.Database.ExecuteSqlRawAsync(
            "ALTER TABLE PluginPageColumnPreferences ADD COLUMN ColumnOrderJson TEXT NULL;",
            cancellationToken);
    }

    private static async Task<HashSet<string>> GetTableColumnsAsync(ApplicationDbContext dbContext, string tableName, CancellationToken cancellationToken)
    {
        // Do not wrap the DbContext's connection in `await using` here: it is owned and
        // reused by the DbContext, and disposing it prematurely destroys in-memory SQLite
        // databases before the caller's follow-up SQL can run. Only close it if we
        // were the ones who opened it.
        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info({tableName});";

            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!reader.IsDBNull(1))
                {
                    result.Add(reader.GetString(1));
                }
            }

            return result;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}
