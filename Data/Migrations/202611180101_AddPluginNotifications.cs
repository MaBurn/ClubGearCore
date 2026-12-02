using System.Data;
using Microsoft.EntityFrameworkCore;

namespace ClubGear.Data.Migrations;

/// <summary>
/// CORE-04 (K-02). Schema for plugin notifications. Idempotent raw SQL; every statement is guarded,
/// so a database that already has the change is left as it is.
/// </summary>
public static class AddPluginNotifications_202611180101
{
    public static async Task ApplyAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        // The notification kinds a plugin declares, stored at install next to PermissionsJson.
        var pluginColumns = await GetTableColumnsAsync(dbContext, "PluginStatusRecords", cancellationToken);
        if (pluginColumns.Count > 0 && !pluginColumns.Contains("NotificationKindsJson"))
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                "ALTER TABLE PluginStatusRecords ADD COLUMN NotificationKindsJson TEXT NOT NULL DEFAULT '[]';",
                cancellationToken);
        }

        // Delivery correlation. NotificationRecords is a baseline table, so it always exists; rows
        // from before K-02 keep NULL in all four columns, which the unique index allows.
        var notificationColumns = await GetTableColumnsAsync(dbContext, "NotificationRecords", cancellationToken);
        if (notificationColumns.Count > 0)
        {
            foreach (var (column, sql) in new[]
                     {
                         ("DeliveryId", "ALTER TABLE NotificationRecords ADD COLUMN DeliveryId TEXT NULL;"),
                         ("MessageId", "ALTER TABLE NotificationRecords ADD COLUMN MessageId INTEGER NULL;"),
                         ("SourceModuleId", "ALTER TABLE NotificationRecords ADD COLUMN SourceModuleId TEXT NULL;"),
                         ("MemberId", "ALTER TABLE NotificationRecords ADD COLUMN MemberId INTEGER NULL;"),
                     })
            {
                if (!notificationColumns.Contains(column))
                {
                    await dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken);
                }
            }

            await dbContext.Database.ExecuteSqlRawAsync(
                "CREATE UNIQUE INDEX IF NOT EXISTS IX_NotificationRecords_DeliveryId ON NotificationRecords (DeliveryId);",
                cancellationToken);
            await dbContext.Database.ExecuteSqlRawAsync(
                "CREATE INDEX IF NOT EXISTS IX_NotificationRecords_SourceModuleId_CreatedAtUtc ON NotificationRecords (SourceModuleId, CreatedAtUtc);",
                cancellationToken);
        }

        // The host-built link to the originating plugin page, shown as "Öffnen" in the inbox.
        var messageColumns = await GetTableColumnsAsync(dbContext, "Messages", cancellationToken);
        if (messageColumns.Count > 0 && !messageColumns.Contains("LinkUrl"))
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                "ALTER TABLE Messages ADD COLUMN LinkUrl TEXT NULL;",
                cancellationToken);
        }

        // Member channel preferences per plugin notification kind. The table replaces the retired
        // Members.NotifyViaEmail flag: an explicit opt-out becomes the member's e-mail baseline
        // ('*', '*'). Seeding happens only in the run that creates the table, so a later re-run
        // never overwrites what the member chose since; a new database (EnsureCreated already
        // made the table) seeds nothing.
        if ((await GetTableColumnsAsync(dbContext, "MemberNotificationPreferences", cancellationToken)).Count == 0)
        {
            var memberColumns = await GetTableColumnsAsync(dbContext, "Members", cancellationToken);
            await using var transaction = dbContext.Database.CurrentTransaction is null
                ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
                : null;

            await dbContext.Database.ExecuteSqlRawAsync(
                @"CREATE TABLE IF NOT EXISTS MemberNotificationPreferences (
                    Id INTEGER NOT NULL CONSTRAINT PK_MemberNotificationPreferences PRIMARY KEY AUTOINCREMENT,
                    MemberId INTEGER NOT NULL,
                    SourceModuleId TEXT NOT NULL,
                    Kind TEXT NOT NULL,
                    Channel TEXT NOT NULL,
                    Enabled INTEGER NOT NULL,
                    UpdatedAtUtc TEXT NOT NULL,
                    CONSTRAINT FK_MemberNotificationPreferences_Members_MemberId FOREIGN KEY (MemberId) REFERENCES Members (Id) ON DELETE CASCADE
                );",
                cancellationToken);

            if (memberColumns.Contains("NotifyViaEmail"))
            {
                await dbContext.Database.ExecuteSqlRawAsync(
                    @"INSERT INTO MemberNotificationPreferences (MemberId, SourceModuleId, Kind, Channel, Enabled, UpdatedAtUtc)
                      SELECT Id, '*', '*', 'email', 0, {0} FROM Members WHERE NotifyViaEmail = 0;",
                    [DateTime.UtcNow],
                    cancellationToken);
            }

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }

        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_MemberNotificationPreferences_MemberId_SourceModuleId_Kind_Channel ON MemberNotificationPreferences (MemberId, SourceModuleId, Kind, Channel);",
            cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS IX_MemberNotificationPreferences_SourceModuleId ON MemberNotificationPreferences (SourceModuleId);",
            cancellationToken);
    }

    private static async Task<HashSet<string>> GetTableColumnsAsync(ApplicationDbContext dbContext, string tableName, CancellationToken cancellationToken)
    {
        // Do not dispose the DbContext's connection: it is owned and reused by the DbContext, and
        // disposing it destroys in-memory SQLite databases. Only close it if we opened it.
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
